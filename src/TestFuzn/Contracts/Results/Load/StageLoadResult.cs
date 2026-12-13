using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Contracts.Results.Load;

internal class StageLoadResult : IterationStatsResult
{
    public string? Name { get; internal set; }
    public DateTime StartTime { get; internal set; }
    public DateTime EndTime { get; internal set; }
    public List<SimulationState> Simulations { get; internal set; } = new();
}
