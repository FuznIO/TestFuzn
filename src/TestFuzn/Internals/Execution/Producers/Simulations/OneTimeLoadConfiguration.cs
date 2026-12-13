using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

internal class OneTimeLoadConfiguration : ILoadConfiguration
{
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }
    public int Count { get; private set; }

    public OneTimeLoadConfiguration(int count)
    {
        SimulationGuard.NotNegative(count, nameof(count));
        Count = count;
    }

    public SimulationState Describe() => new() { Type = SimulationState.OneTimeLoad, Count = Count, IsWarmup = IsWarmup, Stage = Stage };

    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed)
    {
        return new OneTimeLoadConfiguration(LoadSplit.Part(Count, workerIndex, workerCount, IsWarmup)) { IsWarmup = IsWarmup, Stage = Stage };
    }
}
