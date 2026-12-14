using Fuzn.TestFuzn.Contracts.Results.Load;

namespace Fuzn.TestFuzn;

/// <summary>
/// Provides the load test statistics of one step.
/// </summary>
public class StepStats
{
    /// <summary>
    /// Gets the name of the step.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the number of times the step ran.
    /// </summary>
    public int Count { get; }

    /// <summary>
    /// Gets the statistics of the ok step runs.
    /// </summary>
    public LoadStats Ok { get; }

    /// <summary>
    /// Gets the statistics of the failed step runs.
    /// </summary>
    public LoadStats Failed { get; }

    /// <summary>
    /// Gets the share of ok step runs (0.0 to 1.0).
    /// </summary>
    public double OkRate { get; }

    /// <summary>
    /// Gets the share of failed step runs (0.0 to 1.0).
    /// </summary>
    public double FailedRate { get; }

    internal StepStats(StepLoadResult stepResult)
    {
        Name = stepResult.Name;
        Ok = new LoadStats(stepResult.Ok);
        Failed = new LoadStats(stepResult.Failed);
        Count = Ok.Count + Failed.Count;
        OkRate = Count == 0 ? 0 : (double)Ok.Count / Count;
        FailedRate = Count == 0 ? 0 : (double)Failed.Count / Count;
    }
}
