using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Execution;

namespace Fuzn.TestFuzn.Internals.Terminal;

internal sealed class LiveMetricsSnapshot
{
    public string ScenarioName { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public LoadTestPhase Phase { get; init; }

    public TimeSpan Duration { get; init; }

    public DateTime Timestamp { get; init; }

    public TestPhasesLayout.PhaseTimes PhaseTimes { get; init; }

    public bool HasWarmup { get; init; }

    public IReadOnlyList<SimulationState> Simulations { get; init; } = Array.Empty<SimulationState>();

    public bool IsCompleted { get; init; }

    public TestStatus Status { get; init; }

    public string? StatusDetail { get; init; }

    public Exception? AssertWhileWarmingUpException { get; init; }

    public Exception? AssertWhileRunningException { get; init; }

    public Exception? AssertWhenDoneException { get; init; }

    public IReadOnlyList<Asserts.LoadAssertResult> Asserts { get; init; } = Array.Empty<Asserts.LoadAssertResult>();

    public int OkCount { get; init; }

    public int FailedCount { get; init; }

    public int WarmupOkCount { get; init; }

    public int WarmupFailedCount { get; init; }

    public double PerSecond { get; init; }

    public LiveStats Ok { get; init; } = LiveStats.Empty;

    public LiveStats Failed { get; init; } = LiveStats.Empty;

    public IReadOnlyList<LiveMetricsSample> Samples { get; init; } = Array.Empty<LiveMetricsSample>();

    public IReadOnlyList<double> PerSecondSeries { get; init; } = Array.Empty<double>();

    public IReadOnlyList<LiveErrorEntry> Errors { get; init; } = Array.Empty<LiveErrorEntry>();

    public IReadOnlyList<LiveStepMetrics> Steps { get; init; } = Array.Empty<LiveStepMetrics>();

    public IReadOnlyList<LiveStageMetrics> Stages { get; init; } = Array.Empty<LiveStageMetrics>();

    public string? CurrentStage
    {
        get
        {
            var running = Stages.LastOrDefault(stage => stage.IsRunning);
            if (running == null)
                return null;

            return running.Name;
        }
    }
}
