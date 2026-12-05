namespace Fuzn.TestFuzn.Internals.Terminal;

internal sealed class LiveStageMetrics
{
    public string Name { get; init; } = string.Empty;

    public DateTime StartTime { get; init; }

    public DateTime EndTime { get; init; }

    public int OkCount { get; init; }

    public int FailedCount { get; init; }

    public double PerSecond { get; init; }

    public TimeSpan OkPercentile95 { get; init; }

    public bool IsRunning => StartTime != default && EndTime == default;
}
