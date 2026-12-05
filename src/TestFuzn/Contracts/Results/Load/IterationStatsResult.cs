namespace Fuzn.TestFuzn.Contracts.Results.Load;

internal class IterationStatsResult
{
    public int Count
    {
        get
        {
            return Ok.Count + Failed.Count;
        }
    }
    public TimeSpan TotalExecutionDuration
    {
        get
        {
            return Ok.TotalExecutionDuration + Failed.TotalExecutionDuration;
        }
    }
    public double PerSecond { get; internal set; }
    public Stats Ok { get; internal set; }
    public Stats Failed { get; internal set; }
    public Dictionary<string, StepLoadResult> Steps { get; internal set; } = new();

    public double OkPercentage
    {
        get
        {
            return 100.0 * Ok.Count / Math.Max(1, Count);
        }
    }
}
