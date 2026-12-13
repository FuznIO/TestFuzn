using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

internal class RandomLoadConfiguration : ILoadConfiguration
{
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }
    public int MinRate { get; }
    public int MaxRate { get; }
    public TimeSpan Duration { get; }

    // Every worker draws the same total rate from the same seed and runs its part of it,
    // so the cluster total keeps the single-node distribution.
    public int? Seed { get; private init; }
    public int WorkerIndex { get; private init; }
    public int WorkerCount { get; private init; } = 1;

    public RandomLoadConfiguration(int minRate, int maxRate, TimeSpan duration)
    {
        SimulationGuard.NotNegative(minRate, nameof(minRate));
        SimulationGuard.NotNegative(maxRate, nameof(maxRate));
        SimulationGuard.NotAbove(minRate, maxRate, nameof(minRate), nameof(maxRate));
        SimulationGuard.Positive(duration, nameof(duration));
        MinRate = minRate;
        MaxRate = maxRate;
        Duration = duration;
    }

    public SimulationState Describe() => new() { Type = SimulationState.RandomLoad, MinRate = MinRate, MaxRate = MaxRate, Duration = Duration, IsWarmup = IsWarmup, Stage = Stage };

    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed)
    {
        return new RandomLoadConfiguration(MinRate, MaxRate, Duration)
        {
            IsWarmup = IsWarmup,
            Stage = Stage,
            Seed = seed,
            WorkerIndex = workerIndex,
            WorkerCount = workerCount
        };
    }
}
