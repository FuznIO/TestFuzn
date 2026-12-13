using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals;

internal interface ILoadConfiguration
{
    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }
    public SimulationState Describe();

    // This worker's part of the total load when the run is spread over several workers.
    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed);
}
