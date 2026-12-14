using Fuzn.TestFuzn.Contracts.Results.Load;

namespace Fuzn.TestFuzn;

/// <summary>
/// Provides the statistics of a load test scenario.
/// </summary>
public class ScenarioStats : IterationStats
{
    private readonly Dictionary<string, StageStats> _stages = new();

    internal ScenarioStats(ScenarioLoadResult scenarioResult) : base(scenarioResult)
    {
        foreach (var stage in scenarioResult.Stages)
        {
            if (stage.Name != null)
                _stages.Add(stage.Name, new StageStats(stage.Name, stage));
        }
    }

    /// <summary>
    /// Gets the statistics of the iterations that a stage made.
    /// </summary>
    /// <param name="stageName">The name of the stage.</param>
    /// <returns>The stage statistics. They are zero until the stage starts.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when the scenario has no stage with the specified name.</exception>
    public StageStats GetStage(string stageName)
    {
        if (_stages.TryGetValue(stageName, out var stage))
            return stage;
        throw new KeyNotFoundException($"No stage found with the name: {stageName}");
    }

    internal StageStats? FindStage(string stageName)
    {
        if (_stages.TryGetValue(stageName, out var stage))
            return stage;
        return null;
    }
}
