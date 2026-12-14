using Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;
using Fuzn.TestFuzn.Internals.State;

namespace Fuzn.TestFuzn.Internals.Execution.Producers;

internal class ProducerManager
{
    private TestExecutionState _testExecutionState = null!;
    private List<Task> _producerTasks = new();

    public ProducerManager(TestExecutionState testExecutionState)
    {
        _testExecutionState = testExecutionState;
    }

    public void StartProducers()
    {
        foreach (var scenario in _testExecutionState.Scenarios)
        {
            var producerTask = Task.Run(async () => await Produce(scenario), _testExecutionState.CancellationToken);
            _producerTasks.Add(producerTask);
        }
    }

    private async Task Produce(Scenario scenario)
    {
        // The producer is used for both standard tests and load tests.
        var testType = _testExecutionState.TestType;

        var loadCollector = (testType == Contracts.TestType.Load) ? _testExecutionState.LoadCollectors[scenario.Name] : null;
        var hasWarmupPhase = false;
        var measurementPhaseStarted = false;
        string? stage = null;

        foreach (var loadSimulation in scenario.SimulationsInternal)
        {
            if (_testExecutionState.ExecutionStatus == ExecutionStatus.Stopped)
                break;

            ILoadHandler handler = loadSimulation switch
            {
                OneTimeLoadConfiguration oneTimeLoad => new OneTimeLoadHandler(oneTimeLoad, scenario, _testExecutionState),
                GradualConcurrentLoadConfiguration gradualConcurrent => new GradualConcurrentLoadHandler(gradualConcurrent, scenario, _testExecutionState),
                FixedConcurrentLoadConfiguration fixedConcurrent => new FixedConcurrentLoadHandler(fixedConcurrent, scenario, _testExecutionState),
                FixedLoadConfiguration fixedLoad => new FixedLoadHandler(fixedLoad, scenario, _testExecutionState),
                RandomLoadConfiguration randomLoad => new RandomLoadHandler(randomLoad, scenario, _testExecutionState),
                GradualLoadConfiguration gradualLoad => new GradualLoadHandler(gradualLoad, scenario, _testExecutionState),
                PauseLoadConfiguration pauseLoad => new PauseLoadHandler(pauseLoad, _testExecutionState),
                _ => throw new NotSupportedException($"Load simulation type {loadSimulation.GetType().Name} is not supported."),
            };

            if (testType == Contracts.TestType.Load)
            {
                if (loadSimulation.IsWarmup && !hasWarmupPhase)
                {
                    hasWarmupPhase = true;
                    loadCollector!.MarkPhaseAsStarted(LoadTestPhase.Warmup, DateTime.UtcNow);
                }
            
                // Only before the first measurement simulation: later ones follow each other without a wait.
                if (hasWarmupPhase && !loadSimulation.IsWarmup && !measurementPhaseStarted)
                {
                    while (_testExecutionState.IsExecutionQueueEmpty(scenario.Name) == false
                        && _testExecutionState.ExecutionStatus != ExecutionStatus.Stopped)
                        await Task.Delay(TimeSpan.FromMilliseconds(100), _testExecutionState.CancellationToken);

                    if (_testExecutionState.TestSession.Cluster.Role != Cluster.ClusterRole.LoadChild
                        && _testExecutionState.ExecutionStatus == ExecutionStatus.Running
                        && Asserts.LoadAssertRunner.Has(scenario, Asserts.LoadAssertPhase.WhileWarmingUp))
                        Execution.ExecutionManager.AssertWhileWarmingUp(_testExecutionState, scenario);

                    loadCollector!.MarkPhaseAsCompleted(LoadTestPhase.Warmup, DateTime.UtcNow);

                    if (_testExecutionState.ExecutionStatus == ExecutionStatus.Stopped)
                        break;

                    var loadChild = _testExecutionState.TestSession.Cluster.LoadChild;
                    if (loadChild != null)
                        await loadChild.WarmupDoneAndWaitForMeasurement(scenario.Name);
                }
            }

            if (!loadSimulation.IsWarmup && !measurementPhaseStarted)
            {
                measurementPhaseStarted = true;
                var timestamp = DateTime.UtcNow;

                if (testType == Contracts.TestType.Load)
                    loadCollector!.MarkPhaseAsStarted(LoadTestPhase.Measurement, timestamp);
            }

            if (testType == Contracts.TestType.Load && loadSimulation.Stage != stage)
            {
                var timestamp = DateTime.UtcNow;
                if (stage != null)
                    loadCollector!.MarkStageCompleted(stage, timestamp);
                if (loadSimulation.Stage != null)
                    loadCollector!.MarkStageStarted(loadSimulation.Stage, timestamp);
                stage = loadSimulation.Stage;
            }

            await handler.Execute();
        }

        if (stage != null)
            loadCollector!.MarkStageCompleted(stage, DateTime.UtcNow);

        _testExecutionState.MarkScenarioProducersCompleted(scenario.Name);
    }

    public async Task WaitForProducersToComplete()
    {
        await Task.WhenAll(_producerTasks);
        _testExecutionState.MessageQueue.CompleteAdding();
    }
}
