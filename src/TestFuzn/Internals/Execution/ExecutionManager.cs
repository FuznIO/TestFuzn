using Fuzn.TestFuzn.Internals.State;
using Fuzn.TestFuzn.Internals.Execution.Consumers;
using Fuzn.TestFuzn.Internals.Execution.Producers;
using Fuzn.TestFuzn.Contracts;
using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Execution;

internal class ExecutionManager
{
    private readonly IServiceProvider _serviceProvider;
    private readonly TestExecutionState _testExecutionState;
    private readonly ProducerManager _producerManager;
    private readonly ConsumerManager _consumerManager;
    private readonly ExecuteScenarioMessageHandler _executeScenarioMessageHandler;

    private static readonly TimeSpan IdleWriteCheck = TimeSpan.FromSeconds(1);

    public ExecutionManager(
        IServiceProvider serviceProvider,
        TestExecutionState testExecutionState,
        ProducerManager producerManager,
        ConsumerManager consumerManager,
        ExecuteScenarioMessageHandler executeScenarioMessageHandler)
    {
        _executeScenarioMessageHandler = executeScenarioMessageHandler;
        _serviceProvider = serviceProvider;
        _testExecutionState = testExecutionState;
        _producerManager = producerManager;
        _consumerManager = consumerManager;
    }

    public async Task Run()
    {
        _producerManager.StartProducers();

        _consumerManager.StartConsumers();

        using var idleWrites = new CancellationTokenSource();
        var idleWriter = WriteStatsWhileNoIterationEnds(idleWrites.Token);

        try
        {
            await _producerManager.WaitForProducersToComplete();
        }
        catch (OperationCanceledException)
        {
            _testExecutionState.MessageQueue.CompleteAdding();
        }

        try
        {
            await _consumerManager.WaitForConsumersToFinish();
        }
        catch (OperationCanceledException)
        {
            // Consumer was cancelled — expected during test cancellation
        }

        await idleWrites.CancelAsync();
        await idleWriter;

        ExecuteLastAssertWhileRunning();
        ExecuteAssertWhenDone();

        _testExecutionState.TestResult.MarkPhaseAsCompleted(StandardTestPhase.Execute, DateTime.UtcNow);
    }

    // Stats are written when an iteration ends. This writes them also when none ends, e.g. in a pause or
    // when the system under test hangs, so the charts show the gap as 0 and not as one long point.
    private async Task WriteStatsWhileNoIterationEnds(CancellationToken cancellationToken)
    {
        if (_testExecutionState.TestResult.TestType != TestType.Load
            || _testExecutionState.TestSession.Cluster.Role != ClusterRole.None)
            return;

        try
        {
            while (true)
            {
                await Task.Delay(IdleWriteCheck, cancellationToken);

                foreach (var scenario in _testExecutionState.Scenarios)
                {
                    var collector = _testExecutionState.LoadCollectors[scenario.Name];
                    var times = collector.GetTimes();
                    if (times.MeasurementStartTime == default || times.IsCompleted)
                        continue;

                    await _executeScenarioMessageHandler.WriteToSinksAndSnapshotCollector(_testExecutionState, scenario, () => collector.GetCurrentResult(true), false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (_testExecutionState.FirstException == null)
                _testExecutionState.FirstException = ex;
            _testExecutionState.TestResult.Status = TestStatus.Failed;
        }
    }

    // AssertWhileRunning runs now and then, not after every iteration. This run sees the last iterations too.
    private void ExecuteLastAssertWhileRunning()
    {
        if (_testExecutionState.TestResult.TestType == TestType.Standard)
            return;

        if (_testExecutionState.TestSession.Cluster.Role == ClusterRole.LoadChild)
            return;

        foreach (var scenario in _testExecutionState.Scenarios)
        {
            if (_testExecutionState.ExecutionStatus == ExecutionStatus.Stopped)
                return;

            if (scenario.AssertWhileRunningAction == null)
                continue;

            var result = _testExecutionState.LoadCollectors[scenario.Name].GetCurrentResult(true);
            AssertWhileRunning(_testExecutionState, _serviceProvider, scenario, result);
        }
    }

    internal static void AssertWhileRunning(TestExecutionState state, IServiceProvider serviceProvider, Scenario scenario, Contracts.Results.Load.ScenarioLoadResult result)
    {
        try
        {
            var context = ContextFactory.CreateScenarioContext(state.TestSession, serviceProvider, state.TestFramework, state.TestResult.Name, "AssertWhileRunning", state.CancellationToken, scenario);
            scenario.AssertWhileRunningAction!(context, new AssertScenarioStats(result));
        }
        catch (Exception ex)
        {
            var collector = state.LoadCollectors[scenario.Name];
            state.ExecutionStatus = ExecutionStatus.Stopped;
            state.ExecutionStoppedReason = ex;
            state.TestResult.Status = TestStatus.Failed;
            state.FirstException = ex;
            collector.SetAssertWhileRunningException(ex);
            collector.SetStatus(TestStatus.Failed);
        }
    }

    private void ExecuteAssertWhenDone()
    {
        if (_testExecutionState.TestResult.TestType == TestType.Standard)
            return;

        if (_testExecutionState.ExecutionStatus == ExecutionStatus.Stopped)
            return;

        if (_testExecutionState.TestSession.Cluster.Role == ClusterRole.LoadChild)
            return;

        AssertWhenDone(_testExecutionState, _serviceProvider);
    }

    internal static void AssertWhenDone(TestExecutionState state, IServiceProvider serviceProvider)
    {
        foreach (var scenario in state.Scenarios)
        {
            var scenarioCollector = state.LoadCollectors[scenario.Name];
            var scenarioResult = scenarioCollector.GetCurrentResult();
            if (scenario.AssertWhenDoneAction != null)
            {
                try
                {
                    var context = ContextFactory.CreateScenarioContext(state.TestSession, serviceProvider, state.TestFramework, state.TestResult.Name, "AssertWhenDoneAction", state.CancellationToken, scenario);
                    scenario.AssertWhenDoneAction(context, new AssertScenarioStats(scenarioResult));
                }
                catch (Exception e)
                {
                    state.FirstException = e;
                    state.TestResult.Status = TestStatus.Failed;
                    scenarioCollector.SetAssertWhenDoneException(e);
                    scenarioCollector.SetStatus(TestStatus.Failed);
                }
            }
        }
    }
}
