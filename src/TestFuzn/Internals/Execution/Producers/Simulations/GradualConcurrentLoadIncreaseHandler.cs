using System.Diagnostics;
using Fuzn.TestFuzn.Internals.State;

namespace Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

internal class GradualConcurrentLoadIncreaseHandler : ILoadHandler
{
    // The count is checked this often, so it changes in small steps.
    private static readonly TimeSpan CountCheck = TimeSpan.FromMilliseconds(50);

    private readonly GradualConcurrentLoadIncreaseConfiguration _configuration;
    private readonly TestExecutionState _testExecutionState;
    private readonly Scenario _scenario;

    public GradualConcurrentLoadIncreaseHandler(
        GradualConcurrentLoadIncreaseConfiguration configuration,
        Scenario scenario,
        TestExecutionState testExecutionState)
    {
        _configuration = configuration;
        _scenario = scenario;
        _testExecutionState = testExecutionState;
    }

    public async Task Execute()
    {
        var duration = _configuration.Duration;
        var slotFreed = _testExecutionState.ConstantSlotFreed[_scenario.Name];
        var stopwatch = Stopwatch.StartNew();

        while (_testExecutionState.ExecutionStatus != ExecutionStatus.Stopped)
        {
            var elapsed = stopwatch.Elapsed;
            if (elapsed >= duration)
                break;

            // When the count goes down, nothing starts until enough iterations have ended.
            var addCount = _configuration.CountAt(elapsed) - _testExecutionState.GetConstantQueueCount(_scenario.Name);
            while (addCount > 0)
            {
                if (_testExecutionState.ExecutionStatus == ExecutionStatus.Stopped)
                    return;

                addCount--;

                var message = new ExecuteScenarioMessage(_scenario, _configuration.IsWarmup);

                _testExecutionState.AddToConstantQueue(message);
                _testExecutionState.EnqueueScenarioExecution(message);
            }

            var wait = duration - stopwatch.Elapsed;
            if (wait > CountCheck)
                wait = CountCheck;

            if (wait > TimeSpan.Zero)
                await slotFreed.WaitAsync(wait, _testExecutionState.CancellationToken);
        }
    }
}