using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Contracts.Results.Load;

internal class ScenarioLoadResult : IterationStatsResult
{
    public string Name { get; internal set; }
    public string Id { get; internal set; }
    public string Description { get; internal set; }
    public List<SimulationState> Simulations { get; internal set; } = new();
    public DateTime InitStartTime { get; internal set; }
    public DateTime InitEndTime { get; internal set; }
    public DateTime WarmupStartTime { get; internal set; }
    public DateTime WarmupEndTime { get; internal set; }
    public DateTime MeasurementStartTime { get; internal set; }
    public DateTime MeasurementEndTime { get; internal set; }
    public DateTime CleanupStartTime { get; internal set; }
    public DateTime CleanupEndTime { get; internal set; }
    internal bool IsCompleted { get; set; }
    public DateTime Created { get; internal set; }
    public TestStatus Status { get; internal set; }
    public int WarmupOkCount { get; internal set; }
    public int WarmupFailedCount { get; internal set; }
    public List<StepLoadResult> Hooks { get; internal set; } = new();
    public List<StageLoadResult> Stages { get; internal set; } = new();
    public Exception? AssertWhileWarmingUpException { get; internal set; }
    public Exception? AssertWhileRunningException { get; internal set; }
    public Exception? AssertWhenDoneException { get; internal set; }
    public List<Internals.Asserts.LoadAssertResult> Asserts { get; internal set; } = new();

    internal bool HasWarmupStep()
    {
        if (WarmupOkCount > 0 || WarmupFailedCount > 0)
            return true;

        return false;
    }

    internal List<SimulationState> WarmupSimulations()
    {
        return Simulations.Where(simulation => simulation.IsWarmup).ToList();
    }

    internal bool HasWarmup()
    {
        return WarmupStartTime != default || Simulations.Any(simulation => simulation.IsWarmup);
    }

    internal List<StageLoadResult> StagesWithDefault()
    {
        if (Stages.Count > 0)
            return Stages;

        return
        [
            new StageLoadResult
            {
                Name = null,
                StartTime = MeasurementStartTime,
                EndTime = MeasurementEndTime,
                PerSecond = PerSecond,
                Ok = Ok,
                Failed = Failed,
                Steps = Steps,
                Simulations = Simulations.Where(simulation => !simulation.IsWarmup).ToList()
            }
        ];
    }

    internal TimeSpan InitTotalDuration()
    {
        return InitEndTime - InitStartTime;
    }

    internal TimeSpan WarmupTotalDuration()
    {
        return WarmupEndTime - WarmupStartTime;
    }

    internal TimeSpan MeasurementTotalDuration()
    {
        return MeasurementEndTime - MeasurementStartTime;
    }

    internal TimeSpan CleanupTotalDuration()
    {
        return CleanupEndTime - CleanupStartTime;
    }

    internal DateTime StartTime()
    {
        return InitStartTime;
    }

    internal DateTime EndTime()
    {
        return CleanupEndTime;
    }

    internal TimeSpan TestRunTotalDuration()
    {
        return EndTime() - StartTime();
    }
}
