using Fuzn.TestFuzn.Contracts.Results.Load;

namespace Fuzn.TestFuzn;

/// <summary>
/// Provides the statistics of one stage of a load test scenario.
/// </summary>
public class StageStats : IterationStats
{
    /// <summary>
    /// Gets the name of the stage.
    /// </summary>
    public string Name { get; }

    internal StageStats(string name, StageLoadResult stageResult) : base(stageResult)
    {
        Name = name;
    }
}
