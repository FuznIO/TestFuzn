using Fuzn.TestFuzn.Contracts.Results.Load;

namespace Fuzn.TestFuzn;

/// <summary>
/// Provides the statistics of a set of load test iterations.
/// </summary>
public abstract class IterationStats
{
    /// <summary>
    /// Gets the number of iterations.
    /// </summary>
    public int Count { get; }

    /// <summary>
    /// Gets the statistics of the ok iterations.
    /// </summary>
    public LoadStats Ok { get; }

    /// <summary>
    /// Gets the statistics of the failed iterations.
    /// </summary>
    public LoadStats Failed { get; }

    /// <summary>
    /// Gets the share of ok iterations (0.0 to 1.0).
    /// </summary>
    public double OkRate { get; }

    /// <summary>
    /// Gets the share of failed iterations (0.0 to 1.0).
    /// </summary>
    public double FailedRate { get; }

    private Dictionary<string, StepStats> _assertStepMetrics { get; set; }

    internal IterationStats(IterationStatsResult result)
    {
        Count = result.Count;
        Ok = new LoadStats(result.Ok);
        Failed = new LoadStats(result.Failed);
        OkRate = Count == 0 ? 0 : (double)Ok.Count / Count;
        FailedRate = Count == 0 ? 0 : (double)Failed.Count / Count;

        _assertStepMetrics = new();
        foreach (var step in result.Steps)
        {
            AddStepStats(step.Key, step.Value);
        }
    }

    private void AddStepStats(string name, StepLoadResult loadResult)
    {
        _assertStepMetrics.TryAdd(name, new StepStats(loadResult));

        if (loadResult.Steps == null || loadResult.Steps.Count == 0)
            return;

        foreach (var step in loadResult.Steps)
        {
            AddStepStats(step.Name, step);
        }
    }

    /// <summary>
    /// Gets the statistics for a specific step by name.
    /// </summary>
    /// <param name="stepName">The name of the step to retrieve statistics for.</param>
    /// <returns>The step statistics.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when no step with the specified name exists.</exception>
    public StepStats GetStep(string stepName)
    {
        if (_assertStepMetrics.TryGetValue(stepName, out var metrics))
            return metrics;
        throw new KeyNotFoundException($"No step metrics found for step: {stepName}");
    }

    internal StepStats? FindStep(string stepName)
    {
        if (_assertStepMetrics.TryGetValue(stepName, out var metrics))
            return metrics;
        return null;
    }
}
