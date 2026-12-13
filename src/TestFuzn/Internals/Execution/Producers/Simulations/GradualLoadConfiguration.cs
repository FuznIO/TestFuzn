using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

internal class GradualLoadConfiguration : ILoadConfiguration
{
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }
    public int StartRate { get; }
    public int EndRate { get; }
    public TimeSpan Duration { get; }

    public GradualLoadConfiguration(int startRate, int endRate, TimeSpan duration)
    {
        SimulationGuard.NotNegative(startRate, nameof(startRate));
        SimulationGuard.NotNegative(endRate, nameof(endRate));
        SimulationGuard.Positive(duration, nameof(duration));
        StartRate = startRate;
        EndRate = endRate;
        Duration = duration;
    }

    public SimulationState Describe() => new() { Type = SimulationState.GradualLoad, StartRate = StartRate, EndRate = EndRate, Duration = Duration, IsWarmup = IsWarmup, Stage = Stage };

    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed)
    {
        return new GradualLoadConfiguration(
            LoadSplit.Part(StartRate, workerIndex, workerCount, IsWarmup),
            LoadSplit.Part(EndRate, workerIndex, workerCount, IsWarmup),
            Duration) { IsWarmup = IsWarmup, Stage = Stage };
    }
}
