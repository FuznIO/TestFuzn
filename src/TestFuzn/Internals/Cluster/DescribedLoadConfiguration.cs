namespace Fuzn.TestFuzn.Internals.Cluster;

internal class DescribedLoadConfiguration : ILoadConfiguration
{
    private readonly SimulationState _simulation;

    public DescribedLoadConfiguration(SimulationState simulation)
    {
        _simulation = simulation;
        IsWarmup = simulation.IsWarmup;
        Stage = simulation.Stage;
    }

    public bool IsWarmup { get; set; }
    public string? Stage { get; set; }

    public SimulationState Describe() => _simulation;

    public ILoadConfiguration Split(int workerIndex, int workerCount, int seed)
    {
        throw new InvalidOperationException("A described simulation runs on another worker and cannot be split.");
    }
}
