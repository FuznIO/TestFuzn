using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

internal class FixedConcurrentLoadConfiguration : ILoadConfiguration
{
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }
    public readonly int FixedCount;
    public readonly TimeSpan Duration;
    internal readonly int TotalCount;

    public FixedConcurrentLoadConfiguration(int fixedCount, TimeSpan duration)
    {
        SimulationGuard.NotNegative(fixedCount, "count");
        SimulationGuard.Positive(duration, nameof(duration));
        FixedCount = fixedCount;
        Duration = duration;
    }

    public FixedConcurrentLoadConfiguration(int fixedCount, int totalCount)
    {
        FixedCount = fixedCount;
        TotalCount = totalCount;
        Duration = TimeSpan.Zero;
    }

    private FixedConcurrentLoadConfiguration(int fixedCount, TimeSpan duration, int totalCount)
    {
        FixedCount = fixedCount;
        Duration = duration;
        TotalCount = totalCount;
    }

    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed)
    {
        return new FixedConcurrentLoadConfiguration(
            LoadSplit.Part(FixedCount, workerIndex, workerCount, IsWarmup),
            Duration,
            LoadSplit.Part(TotalCount, workerIndex, workerCount, IsWarmup)) { IsWarmup = IsWarmup, Stage = Stage };
    }

    public SimulationState Describe() => TotalCount > 0
        ? new() { Type = SimulationState.FixedConcurrentLoad, Count = FixedCount, TotalCount = TotalCount, IsWarmup = IsWarmup, Stage = Stage }
        : new() { Type = SimulationState.FixedConcurrentLoad, Count = FixedCount, Duration = Duration, IsWarmup = IsWarmup, Stage = Stage };
}
