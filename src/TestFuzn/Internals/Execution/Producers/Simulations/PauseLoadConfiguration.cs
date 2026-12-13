using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

internal class PauseLoadConfiguration : ILoadConfiguration
{
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }
    public TimeSpan Duration { get; }

    public PauseLoadConfiguration(TimeSpan duration)
    {
        SimulationGuard.NotNegative(duration, nameof(duration));
        Duration = duration;
    }

    public SimulationState Describe() => new() { Type = SimulationState.Pause, Duration = Duration, IsWarmup = IsWarmup, Stage = Stage };

    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed)
    {
        return new PauseLoadConfiguration(Duration) { IsWarmup = IsWarmup, Stage = Stage };
    }
}
