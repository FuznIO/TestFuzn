using Fuzn.TestFuzn.Contracts.Results.Load;

namespace Fuzn.TestFuzn;

/// <summary>
/// Provides assertion capabilities for the statistics of one stage of a load test scenario.
/// </summary>
public class AssertStageStats : AssertIterationStats
{
    /// <summary>
    /// Gets the name of the stage.
    /// </summary>
    public string Name { get; }

    internal AssertStageStats(string name, StageLoadResult stageResult) : base(stageResult)
    {
        Name = name;
    }
}
