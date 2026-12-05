using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Contracts.Results.Standard;
using Fuzn.TestFuzn.Internals.Cluster;

namespace Fuzn.TestFuzn.Internals.Results.Load;

// The ok, failed and step stats of a set of measured iterations. Not thread safe: the owner locks.
internal class IterationStatsCollector
{
    private readonly StatsCollector _ok = new();
    private readonly StatsCollector _failed = new();
    private readonly Dictionary<string, StepLoadCollector> _steps = new();
    private double _perSecond;

    public IterationStatsCollector(IEnumerable<Step> steps)
    {
        foreach (var step in steps)
            _steps.Add(step.Name, new StepLoadCollector(step.Name, step.Id));
    }

    private IterationStatsCollector(Dictionary<string, StepLoadCollector> steps)
    {
        foreach (var step in steps)
            _steps.Add(step.Key, new StepLoadCollector(step.Key, step.Value.Id));
    }

    public int Count => _ok.Count + _failed.Count;

    // An empty collector with the same steps, in the same order.
    public IterationStatsCollector Empty()
    {
        return new IterationStatsCollector(_steps);
    }

    public void Record(TestStatus status, IterationResult result, DateTime startTime, DateTime endTime)
    {
        if (status == TestStatus.Passed)
            _ok.Record(result.ExecuteDuration(), startTime, endTime);
        else if (status == TestStatus.Failed)
            _failed.Record(result.ExecuteDuration(), startTime, endTime);
        else
            throw new Exception($"Invalid scenario status: {status}");

        _perSecond = StatsCollector.PerSecond(Count, endTime - startTime);

        foreach (var step in _steps)
        {
            if (!result.StepResults.TryGetValue(step.Key, out var stepIterationResult))
                continue;

            step.Value.Record(stepIterationResult, startTime, endTime);
        }
    }

    public StatsState GetOkState()
    {
        return _ok.GetState();
    }

    public void WriteState(IterationStatsState state)
    {
        state.Ok = _ok.GetState();
        state.Failed = _failed.GetState();
        state.Steps = _steps.Values.Select(step => step.GetState()).ToList();
    }

    public void Add(IterationStatsState state)
    {
        _ok.Add(state.Ok);
        _failed.Add(state.Failed);

        foreach (var stepState in state.Steps)
        {
            if (!_steps.TryGetValue(stepState.Name, out var step))
            {
                step = new StepLoadCollector(stepState.Name, stepState.Id);
                _steps.Add(stepState.Name, step);
            }

            step.Add(stepState);
        }
    }

    // Merged stats come from several machines, so the rates use the measured duration, not the last record time.
    public void SetPerSecond(TimeSpan duration)
    {
        _ok.SetPerSecond(duration);
        _failed.SetPerSecond(duration);
        foreach (var step in _steps.Values)
            step.SetPerSecond(duration);
        _perSecond = StatsCollector.PerSecond(Count, duration);
    }

    public void WriteResult(IterationStatsResult result)
    {
        result.PerSecond = _perSecond;
        result.Ok = _ok.GetCurrentResult();
        result.Failed = _failed.GetCurrentResult();
        result.Steps = _steps.ToDictionary(step => step.Key, step => step.Value.GetCurrentResult());
    }
}
