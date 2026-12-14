using Fuzn.TestFuzn.Internals.State;
using Fuzn.TestFuzn.Internals.Execution.Consumers;
using Fuzn.TestFuzn.Internals.Execution.Producers;
using Fuzn.TestFuzn.Contracts;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Asserts;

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
            // Consumer was cancelled - expected during test cancellation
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

    // The AssertWhileRunning asserts are checked now and then, not after every iteration. This check sees the last iterations too.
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

            if (!LoadAssertRunner.Has(scenario, LoadAssertPhase.WhileRunning))
                continue;

            var result = _testExecutionState.LoadCollectors[scenario.Name].GetCurrentResult(true);
            AssertWhileRunning(_testExecutionState, scenario, result);
        }
    }

    internal static void AssertWhileWarmingUp(TestExecutionState state, Scenario scenario)
    {
        var collector = state.LoadCollectors[scenario.Name];
        var failure = LoadAssertRunner.CheckWarmup(scenario, collector, collector.GetWarmupStats());
        if (failure == null)
            return;

        state.ExecutionStatus = ExecutionStatus.Stopped;
        state.ExecutionStoppedReason = failure;
        state.TestResult.Status = TestStatus.Failed;
        state.FirstException = failure;
        collector.SetAssertWhileWarmingUpException(failure);
        collector.SetStatus(TestStatus.Failed);
    }

    internal static void AssertWhileRunning(TestExecutionState state, Scenario scenario, Contracts.Results.Load.ScenarioLoadResult result)
    {
        var collector = state.LoadCollectors[scenario.Name];
        var failure = LoadAssertRunner.CheckWhileRunning(scenario, collector, result);
        if (failure == null)
            return;

        state.ExecutionStatus = ExecutionStatus.Stopped;
        state.ExecutionStoppedReason = failure;
        state.TestResult.Status = TestStatus.Failed;
        state.FirstException = failure;
        collector.SetAssertWhileRunningException(failure);
        collector.SetStatus(TestStatus.Failed);
    }

    private void ExecuteAssertWhenDone()
    {
        if (_testExecutionState.TestResult.TestType == TestType.Standard)
            return;

        if (_testExecutionState.ExecutionStatus == ExecutionStatus.Stopped)
            return;

        if (_testExecutionState.TestSession.Cluster.Role == ClusterRole.LoadChild)
            return;

        AssertWhenDone(_testExecutionState);
    }

    internal static void AssertWhenDone(TestExecutionState state)
    {
        foreach (var scenario in state.Scenarios)
        {
            if (!LoadAssertRunner.Has(scenario, LoadAssertPhase.WhenDone))
                continue;

            var collector = state.LoadCollectors[scenario.Name];
            var failure = LoadAssertRunner.CheckWhenDone(scenario, collector, collector.GetCurrentResult());
            if (failure == null)
                continue;

            if (state.FirstException == null)
                state.FirstException = failure;
            state.TestResult.Status = TestStatus.Failed;
            collector.SetAssertWhenDoneException(failure);
            collector.SetStatus(TestStatus.Failed);
        }
    }
}
