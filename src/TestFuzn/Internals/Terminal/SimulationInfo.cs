namespace Fuzn.TestFuzn.Internals.Terminal;

internal sealed class SimulationInfo
{
    public string Description { get; init; } = string.Empty;

    public bool IsWarmup { get; init; }

    public string? Stage { get; init; }
}
