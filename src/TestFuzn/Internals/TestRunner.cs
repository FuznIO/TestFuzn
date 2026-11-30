using Fuzn.TestFuzn.Contracts;
using Fuzn.TestFuzn.Contracts.Adapters;
using Fuzn.TestFuzn.Internals.Cleanup;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Execution;
using Fuzn.TestFuzn.Internals.Init;
using Fuzn.TestFuzn.Internals.Logger;
using Fuzn.TestFuzn.Internals.Reports.Load;
using Fuzn.TestFuzn.Internals.State;
using System.Runtime.ExceptionServices;

namespace Fuzn.TestFuzn.Internals;

internal class TestRunner
{

    private readonly IServiceProvider _serviceProvider;
    private readonly TestExecutionState _testExecutionState;
    private readonly ConsoleManager _consoleManager;
    private readonly InitManager _initManager;
    private readonly ExecutionManager _executionManager;
    private readonly CleanupManager _cleanupManager;
    private readonly LoadReportManager _loadReportManager;

    public TestRunner(
        IServiceProvider serviceProvider,
        TestExecutionState testExecutionState,
        ConsoleManager consoleManager,
        InitManager initManager,
        ExecutionManager executionManager,
        CleanupManager cleanupManager,
        LoadReportManager loadReportManager)
    {
        _serviceProvider = serviceProvider;
        _testExecutionState = testExecutionState;
        _consoleManager = consoleManager;
        _initManager = initManager;
        _executionManager = executionManager;
        _cleanupManager = cleanupManager;
        _loadReportManager = loadReportManager;
    }

    public async Task Run(
        ITestFrameworkAdapter testFramework,
        ITest test,
        Action<AssertInternalState>? assertInternalState,
        params Scenario[] scenarios)
    {
        ArgumentNullException.ThrowIfNull(testFramework);
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(scenarios);

        // This test's log lines, from here to the end. Set inside this async method, so it follows the test's
        // own code (all iterations included) and the caller gets its own value back afterwards.
        var testLog = new LogCapture(test.TestInfo.FullName);
        LogCapture.SetCurrent(testLog);

        Exception? failure = null;
        try
        {
            _testExecutionState.Init(testFramework, test, scenarios);

            var session = _testExecutionState.TestSession;
            var cluster = session.Cluster;
            var isLoadTest = _testExecutionState.TestType == TestType.Load;

            if (isLoadTest && cluster.Role == ClusterRole.Controller)
            {
                await session.Configuration.ClusterRuntime.RunController(_testExecutionState, _serviceProvider);
            }
            else
            {
                // --cluster runs one load test and nothing else: a standard test's result would reach Cockpit nowhere.
                if (session.IsClusterEnabled && !isLoadTest)
                    throw new InvalidOperationException($"--cluster runs one load test. '{test.TestInfo.FullName}' is a standard test: run it without --cluster.");

                // --cockpit and --cluster send one load test per run: a second one fails without running.
                // With --cockpit, standard tests run here as normal and go into the report.
                if ((session.IsClusterEnabled || session.IsCockpitEnabled) && isLoadTest && !session.TryStartSentLoadTest())
                {
                    var flag = session.IsClusterEnabled ? "--cluster" : "--cockpit";
                    throw new InvalidOperationException($"{flag} runs one load test per run. '{test.TestInfo.FullName}' was not run: run one load test only, or run this one without {flag}.");
                }

                // --cluster sends the load test to the workers.
                if (session.IsClusterEnabled && isLoadTest)
                {

                    var isAttached = await session.Configuration.ClusterRuntime.RunRemote(_testExecutionState, _serviceProvider);
                    if (!isAttached)
                        return;
                }
                else
                {
                    if (session.LiveSink != null && isLoadTest)
                        await ShowLivePage(testFramework, session);

                    await RunLocally(cluster);

                    if (session.LiveSink != null && isLoadTest)
                        await session.LiveSink.SendResult(session.TestRunId, _testExecutionState.TestResult.Status,
                            _testExecutionState.Scenarios.Select(scenario => _testExecutionState.LoadCollectors[scenario.Name].GetCurrentResult()));
                }
            }

            if (_testExecutionState.TestResult.Status == TestStatus.Failed && _testExecutionState.FirstException != null)
            {
                _testExecutionState.TestResult.Failure = _testExecutionState.FirstException;
                _testExecutionState.TestResult.FailedIn = _testExecutionState.FailedIn;
            }
            _testExecutionState.TestSession.ResultManager.AddTestResults(_testExecutionState.TestResult);
            await _loadReportManager.WriteLoadReports(_testExecutionState);
            await _consoleManager.Complete();

            if (assertInternalState != null)
                assertInternalState(new AssertInternalState(_testExecutionState));

            if (_testExecutionState.FirstException != null)
                ExceptionDispatchInfo.Capture(_testExecutionState.FirstException).Throw();

            if (_testExecutionState.CancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(_testExecutionState.CancellationToken);
        }
        catch (OperationCanceledException ex) when (_testExecutionState.CancellationToken.IsCancellationRequested)
        {
            failure = ex;
            throw;
        }
        catch (Exception ex)
        {
            failure = ex;
            if (_testExecutionState.ExecutionStoppedReason != null)
            {
                throw _testExecutionState.ExecutionStoppedReason;
            }

            throw;
        }
        finally
        {
            await _consoleManager.StopRealtimeConsoleOutput();
            var log = WriteShortLog(testLog, failure);
            var loadChild = _testExecutionState.TestSession.Cluster.LoadChild;
            if (loadChild != null)
            {
                loadChild.Log = log;
                loadChild.Finish(failure);
            }
            _testExecutionState.Dispose();
        }
    }

    // Passed standard tests keep a small log; failed tests and load tests a large one. On the controller, each
    // worker's own short log of the test follows the controller's.
    private string? WriteShortLog(LogCapture testLog, Exception? failure)
    {
        var testResult = _testExecutionState.TestResult;
        if (testResult == null)
            return null;

        var session = _testExecutionState.TestSession;
        var isLarge = testResult.TestType == TestType.Load || testResult.Status == TestStatus.Failed || failure != null;
        var log = testLog.ToText(isLarge, session.FullLogLocation);

        if (session.Cluster.Role == ClusterRole.Controller && _testExecutionState.Workers != null)
        {
            foreach (var worker in _testExecutionState.Workers.Where(worker => !string.IsNullOrEmpty(worker.Log)))
                log = (log == null ? "" : log + "\n\n") + $"--- Worker {worker.Id} ---\n{worker.Log}";
        }

        testResult.Log = log;
        return log;
    }

    // One live page per run. Under MSTest the test output shows only at the end, so the browser opens it, once.
    private static async Task ShowLivePage(ITestFrameworkAdapter testFramework, TestSession session)
    {
        var liveUrl = await session.LiveSink!.Start(session.TestRunId);
        if (liveUrl == null)
            return;

        testFramework.WriteMarkup($"Live: {Terminal.MarkupParser.Escape(liveUrl)}");
        if (!session.TryOpenLivePage())
            return;
        if (!Cluster.Remote.LivePageOpener.ShouldOpen(session.CockpitSettings!.OpenBrowser, liveUrl, new EnvironmentWrapper()))
            return;

        var error = Cluster.Remote.LivePageOpener.TryOpen(liveUrl);
        if (error != null)
            session.Logger.LogWarning($"Could not open the live page in a browser: {error}");
    }

    private async Task RunLocally(ClusterSessionInfo cluster)
    {
        var loadChild = cluster.LoadChild;
        if (loadChild != null)
            loadChild.Attach(_testExecutionState);

        try
        {
            _consoleManager.StartRealtimeConsoleOutputIfEnabled();
            await _initManager.Run();

            if (loadChild != null)
                await loadChild.ReadyAndWaitForStart();

            await _executionManager.Run();
        }
        catch (OperationCanceledException) when (_testExecutionState.CancellationToken.IsCancellationRequested)
        {
            // Cancellation was requested — fall through to run cleanup
        }

        await _cleanupManager.Run();
    }
}
