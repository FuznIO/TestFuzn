using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Contracts.Results.Standard;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Execution;

namespace Fuzn.TestFuzn.Internals.Results.Load;

internal class ScenarioLoadCollector
{
    private readonly object _lock = new object();
    private string _scenarioName;
    private string _description;
    private string _id;
    private DateTime _initStartTime;
    private DateTime _initEndTime;
    private DateTime _warmupStartTime;
    private DateTime _warmupEndTime;
    private DateTime _measurementStartTime;
    private DateTime _measurementEndTime;
    private DateTime _cleanupStartTime;
    private DateTime _cleanupEndTime;
    private bool _isCompleted;
    private TestStatus _status;
    private IterationStatsCollector _stats;
    private List<StageCollector> _stages = new();
    private Dictionary<string, StepLoadCollector> _hooks = new();
    private int _warmupOkCount = 0;
    private int _warmupFailedCount = 0;
    private ScenarioLoadResult _cachedCurrentResult;
    private DateTime _lastUpdated;
    private Exception _assertWhileWarmingUpException;
    private Exception _assertWhileRunningException;
    private Exception _assertWhenDoneException;
    private List<Asserts.LoadAssertResult> _asserts = new();
    private List<SimulationState> _simulations = new();
    private int? _inputDataCount;
    private string? _inputDataHash;
    private TimeSpan? _mergedMeasurementDuration;
    private readonly DateTime _created = DateTime.UtcNow;
    private int _runningCount;
    private long _runningStartTicks;
    private long? _mergedRunningTicks;

    public string ScenarioName { get => _scenarioName; set => _scenarioName = value; }
    public string Id { get => _id; set => _id = value; }

    public ScenarioLoadCollector(Scenario scenario)
    {
        _scenarioName = scenario.Name;
        _id = scenario.Id;
        _description = scenario.Description;
        _status = TestStatus.Passed;
        _stats = new IterationStatsCollector(scenario.Steps);
    }

    internal void CacheSimulations(Scenario scenario)
    {
        _simulations = scenario.SimulationsInternal.Select(simulation => simulation.Describe()).ToList();

        // Every stage exists from the start, so an assert can read a stage that has not started yet.
        _stages = scenario.SimulationsInternal
            .Select(simulation => simulation.Stage)
            .OfType<string>()
            .Distinct()
            .Select(name => new StageCollector(name, new IterationStatsCollector(scenario.Steps)))
            .ToList();
    }

    internal void MarkStageStarted(string name, DateTime timestamp)
    {
        lock (_lock)
        {
            var stage = FindStage(name);
            if (stage != null)
                stage.StartTime = timestamp;
        }
    }

    internal void MarkStageCompleted(string name, DateTime timestamp)
    {
        lock (_lock)
        {
            var stage = FindStage(name);
            if (stage != null)
                stage.EndTime = timestamp;
        }
    }

    private StageCollector? FindStage(string name)
    {
        return _stages.FirstOrDefault(stage => stage.Name == name);
    }

    internal void SetInputDataInfo(int count, string hash)
    {
        lock (_lock)
        {
            _inputDataCount = count;
            _inputDataHash = hash;
        }
    }

    internal void MarkIterationRunning(DateTime startTime)
    {
        lock (_lock)
        {
            _runningCount++;
            _runningStartTicks += (startTime - _created).Ticks;
        }
    }

    // How long the iterations that run now have run so far, added up. An iteration counts in the totals
    // only when it ends, so without this a hang shows as 0 virtual users and then as a spike.
    internal long RunningTicks()
    {
        lock (_lock)
            return RunningTicksNow();
    }

    private long RunningTicksNow()
    {
        if (_mergedRunningTicks != null)
            return _mergedRunningTicks.Value;

        return Math.Max(0, _runningCount * (DateTime.UtcNow - _created).Ticks - _runningStartTicks);
    }

    // The raw totals of the ok iterations, for the report's timeline.
    internal StatsState GetOkState()
    {
        lock (_lock)
            return _stats.GetOkState();
    }

    internal ScenarioStatsState GetState()
    {
        lock (_lock)
        {
            var state = new ScenarioStatsState();
            state.Name = _scenarioName;
            state.Phase = CurrentPhase();
            state.Simulations = new List<SimulationState>(_simulations);
            state.MeasurementDurationTicks = MeasurementDuration().Ticks;
            state.RunningTicks = RunningTicksNow();
            state.WarmupOk = _warmupOkCount;
            state.WarmupFailed = _warmupFailedCount;
            _stats.WriteState(state);
            foreach (var stage in _stages)
                state.Stages.Add(stage.GetState(_measurementStartTime));
            foreach (var hook in _hooks)
                state.Hooks.Add(hook.Value.GetState());
            state.InputDataCount = _inputDataCount;
            state.InputDataHash = _inputDataHash;
            return state;
        }
    }

    private string CurrentPhase()
    {
        if (_isCompleted)
            return ScenarioPhase.Completed;
        if (_measurementStartTime != default)
            return ScenarioPhase.Measurement;
        if (_warmupStartTime != default)
            return ScenarioPhase.Warmup;

        return ScenarioPhase.Init;
    }

    private TimeSpan MeasurementDuration()
    {
        if (_mergedMeasurementDuration != null)
            return _mergedMeasurementDuration.Value;
        if (_measurementStartTime == default)
            return TimeSpan.Zero;

        var end = _isCompleted ? _measurementEndTime : DateTime.UtcNow;
        if (end < _measurementStartTime)
            return TimeSpan.Zero;

        return end - _measurementStartTime;
    }

    // Replaces the recorded stats with the sum of the given states, e.g. one per load worker.
    internal void LoadMerged(IReadOnlyList<ScenarioStatsState> states, TimeSpan measurementDuration)
    {
        lock (_lock)
        {
            var stats = _stats.Empty();
            var stages = new List<StageCollector>();
            _warmupOkCount = 0;
            _warmupFailedCount = 0;
            var hooks = new Dictionary<string, StepLoadCollector>();

            foreach (var state in states)
            {
                stats.Add(state);
                foreach (var stageState in state.Stages)
                {
                    var stage = stages.FirstOrDefault(s => s.Name == stageState.Name);
                    if (stage == null)
                    {
                        stage = new StageCollector(stageState.Name, stats.Empty());
                        stages.Add(stage);
                    }

                    stage.Stats.Add(stageState);
                }
                _warmupOkCount += state.WarmupOk;
                _warmupFailedCount += state.WarmupFailed;

                foreach (var hookState in state.Hooks)
                {
                    if (!hooks.TryGetValue(hookState.Name, out var hook))
                    {
                        hook = new StepLoadCollector(hookState.Name, hookState.Id);
                        hooks.Add(hookState.Name, hook);
                    }

                    hook.Add(hookState);
                }

                if (_simulations.Count == 0 && state.Simulations.Count > 0)
                    _simulations = new List<SimulationState>(state.Simulations);
            }

            stats.SetPerSecond(measurementDuration);
            _stats = stats;
            foreach (var stage in stages)
                stage.SetMerged(states.SelectMany(state => state.Stages).Where(stageState => stageState.Name == stage.Name).ToList());
            _stages = stages;
            _hooks = hooks;
            _mergedMeasurementDuration = measurementDuration;
            _mergedRunningTicks = states.Sum(state => state.RunningTicks);
            _lastUpdated = DateTime.UtcNow;
        }
    }

    internal IReadOnlyList<SimulationState> Simulations()
    {
        lock (_lock)
            return new List<SimulationState>(_simulations);
    }

    internal ScenarioTimesState GetTimes()
    {
        lock (_lock)
        {
            return new ScenarioTimesState
            {
                InitStartTime = _initStartTime,
                InitEndTime = _initEndTime,
                WarmupStartTime = _warmupStartTime,
                WarmupEndTime = _warmupEndTime,
                MeasurementStartTime = _measurementStartTime,
                MeasurementEndTime = _measurementEndTime,
                CleanupStartTime = _cleanupStartTime,
                CleanupEndTime = _cleanupEndTime,
                IsCompleted = _isCompleted,
                Status = _status.ToString(),
                AssertWhileWarmingUpError = _assertWhileWarmingUpException != null ? _assertWhileWarmingUpException.Message : null,
                AssertWhileRunningError = _assertWhileRunningException != null ? _assertWhileRunningException.Message : null,
                AssertWhenDoneError = _assertWhenDoneException != null ? _assertWhenDoneException.Message : null,
                Asserts = new List<Asserts.LoadAssertResult>(_asserts)
            };
        }
    }

    // The times come from the controller's clock; offset moves them onto this machine's clock.
    internal void ApplyTimes(ScenarioTimesState times, TimeSpan offset)
    {
        lock (_lock)
        {
            _initStartTime = Shift(times.InitStartTime, offset);
            _initEndTime = Shift(times.InitEndTime, offset);
            _warmupStartTime = Shift(times.WarmupStartTime, offset);
            _warmupEndTime = Shift(times.WarmupEndTime, offset);
            _measurementStartTime = Shift(times.MeasurementStartTime, offset);
            _measurementEndTime = Shift(times.MeasurementEndTime, offset);
            _cleanupStartTime = Shift(times.CleanupStartTime, offset);
            _cleanupEndTime = Shift(times.CleanupEndTime, offset);
            _isCompleted = times.IsCompleted;
            if (Enum.TryParse<TestStatus>(times.Status, out var status))
                _status = status;
            _assertWhileWarmingUpException = RemoteError(times.AssertWhileWarmingUpError);
            _assertWhileRunningException = RemoteError(times.AssertWhileRunningError);
            _assertWhenDoneException = RemoteError(times.AssertWhenDoneError);
            if (times.Asserts != null)
                _asserts = new List<Asserts.LoadAssertResult>(times.Asserts);
            _lastUpdated = DateTime.UtcNow;
        }
    }

    private static DateTime Shift(DateTime time, TimeSpan offset)
    {
        if (time == default)
            return default;

        return DateTime.SpecifyKind(time + offset, DateTimeKind.Utc);
    }

    private static Exception? RemoteError(string? message)
    {
        if (message == null)
            return null;

        return new RemoteRunException(message);
    }

    internal void RecordWarmup(TestStatus status)
    {
        lock (_lock)
        {
            if (status == TestStatus.Passed)
                _warmupOkCount++;
            else if (status == TestStatus.Failed)
                _warmupFailedCount++;
        }
    }

    internal WarmupStats GetWarmupStats()
    {
        lock (_lock)
        {
            var duration = _warmupStartTime != default ? DateTime.UtcNow - _warmupStartTime : TimeSpan.Zero;
            return new WarmupStats(_warmupOkCount, _warmupFailedCount, duration);
        }
    }

    internal void RecordMeasurement(TestStatus status, IterationResult result, DateTime? runningSince = null, string? stageName = null)
    {
        lock (_lock)
        {
            if (runningSince != null)
            {
                _runningCount--;
                _runningStartTicks -= (runningSince.Value - _created).Ticks;
            }

            // Do not update _status here, only AssertWhileRunning and AssertWhenDone can fail the scenario
            _lastUpdated = DateTime.UtcNow;
            _stats.Record(status, result, _measurementStartTime, _lastUpdated);

            if (stageName != null)
            {
                var stage = FindStage(stageName);
                if (stage != null)
                    stage.Stats.Record(status, result, stage.StartTime, _lastUpdated);
            }
        }
    }

    internal void RecordHookFailure(string hook, Exception exception)
    {
        lock (_lock)
        {
            if (!_hooks.TryGetValue(hook, out var collector))
            {
                collector = new StepLoadCollector(hook, hook);
                _hooks.Add(hook, collector);
            }

            collector.Record(new StepStandardResult { Name = hook, Id = hook, Status = StepStatus.Failed, Exception = exception }, _measurementStartTime, _lastUpdated);
        }
    }

    internal void MarkPhaseAsStarted(LoadTestPhase testPhase, DateTime timestamp)
    {
        lock (_lock)
        {
            switch (testPhase)
            {
                case LoadTestPhase.Init:
                    _initStartTime = timestamp;
                    break;
                case LoadTestPhase.Warmup:
                    _warmupStartTime = timestamp;
                    break;
                case LoadTestPhase.Measurement:
                    _measurementStartTime = timestamp;
                    break;
                case LoadTestPhase.Cleanup:
                    _cleanupStartTime = timestamp;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(testPhase), testPhase, null);
            }
        }
    }

    internal void MarkPhaseAsCompleted(LoadTestPhase testPhase, DateTime timestamp)
    {
        lock (_lock)
        {
            switch (testPhase)
            {
                case LoadTestPhase.Init:
                {
                    _initEndTime = timestamp;
                    break;
                }
                case LoadTestPhase.Warmup:
                {
                    _warmupEndTime = timestamp;
                    break;
                }
                case LoadTestPhase.Measurement:
                {
                    // Merged stats end where the longest worker's measurement ended, not when the controller noticed.
                    if (_mergedMeasurementDuration != null && _measurementStartTime != default)
                        _measurementEndTime = _measurementStartTime + _mergedMeasurementDuration.Value;
                    else
                        _measurementEndTime = _lastUpdated != default ? _lastUpdated : timestamp;
                    _isCompleted = true;
                    _ = GetCurrentResult(true);
                    break;
                }
                case LoadTestPhase.Cleanup:
                {
                    _cleanupEndTime = timestamp;
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(testPhase), testPhase, null);
            }
        }
    }

    internal ScenarioLoadResult GetCurrentResult(bool forceRefresh = false)
    {
        lock (_lock)
        {
            if (!forceRefresh)
            {
                if (_cachedCurrentResult != null && _cachedCurrentResult.Created == _lastUpdated)
                    return _cachedCurrentResult;

                if (_cachedCurrentResult != null)
                {
                    if (_lastUpdated.AddSeconds(1) < DateTime.UtcNow)
                        return _cachedCurrentResult;
                }
            }

            var result = new ScenarioLoadResult();
            result.Name = _scenarioName;
            result.Id = _id;
            result.Description = _description;

            result.Simulations = new List<SimulationState>(_simulations);
            result.InitStartTime = _initStartTime;
            result.InitEndTime = _initEndTime;
            // Warmup phase.
            result.WarmupStartTime = _warmupStartTime;
            result.WarmupOkCount = _warmupOkCount;
            result.WarmupFailedCount = _warmupFailedCount;
            result.WarmupEndTime = _warmupEndTime;
            // Measurement phase.
            result.MeasurementStartTime = _measurementStartTime;
            result.MeasurementEndTime = _measurementEndTime;
            
            result.Created = _lastUpdated;
            result.Status = _status;
            _stats.WriteResult(result);
            result.Hooks = _hooks.Values.Select(hook => hook.GetCurrentResult()).ToList();
            result.Stages = _stages.Select(stage => stage.GetCurrentResult(_measurementStartTime)).ToList();
            foreach (var stage in result.Stages)
                stage.Simulations = _simulations.Where(simulation => !simulation.IsWarmup && simulation.Stage == stage.Name).ToList();
            result.AssertWhileWarmingUpException = _assertWhileWarmingUpException;
            result.AssertWhileRunningException = _assertWhileRunningException;
            result.AssertWhenDoneException = _assertWhenDoneException;
            result.Asserts = new List<Asserts.LoadAssertResult>(_asserts);
            // Cleanup phase.
            result.CleanupStartTime = _cleanupStartTime;
            result.CleanupEndTime = _cleanupEndTime;

            result.IsCompleted = _isCompleted;
            _cachedCurrentResult = result;

            return result;
        }
    }

    internal void SetAsserts(List<Asserts.LoadAssertResult> asserts)
    {
        lock (_lock)
        {
            _asserts = asserts;
            _lastUpdated = DateTime.UtcNow;
        }
    }

    internal void SetAssertWhileWarmingUpException(Exception exception)
    {
        lock (_lock)
        {
            _assertWhileWarmingUpException = exception;
            _lastUpdated = DateTime.UtcNow;
        }
    }

    internal void SetAssertWhileRunningException(Exception exception)
    {
        lock (_lock)
        {
            _assertWhileRunningException = exception;
            _lastUpdated = DateTime.UtcNow;
        }
    }

    internal void SetAssertWhenDoneException(Exception exception)
    {
        lock (_lock)
        {
            _assertWhenDoneException = exception;
            _lastUpdated = DateTime.UtcNow;
        }
    }

    internal void SetStatus(TestStatus status)
    {
        lock (_lock)
        {
            _status = status;
            _lastUpdated = DateTime.UtcNow;
        }
    }

    private class StageCollector
    {
        private TimeSpan? _mergedStartOffset;
        private TimeSpan? _mergedDuration;
        private bool? _mergedIsCompleted;

        public string Name { get; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public IterationStatsCollector Stats { get; }

        public StageCollector(string name, IterationStatsCollector stats)
        {
            Name = name;
            Stats = stats;
        }

        // Workers start a stage at about the same time; the merged stage runs from the earliest start for the longest duration.
        public void SetMerged(IReadOnlyList<StageStatsState> states)
        {
            var offsets = states.Where(state => state.StartOffsetTicks != null).Select(state => state.StartOffsetTicks!.Value).ToList();
            _mergedStartOffset = offsets.Count > 0 ? TimeSpan.FromTicks(offsets.Min()) : null;
            _mergedDuration = TimeSpan.FromTicks(states.Count > 0 ? states.Max(state => state.DurationTicks) : 0);
            _mergedIsCompleted = states.Count > 0 && states.All(state => state.IsCompleted);
            Stats.SetPerSecond(_mergedDuration.Value);
        }

        private TimeSpan? StartOffset(DateTime measurementStartTime)
        {
            if (_mergedStartOffset != null)
                return _mergedStartOffset;
            if (StartTime == default || measurementStartTime == default)
                return null;

            return StartTime - measurementStartTime;
        }

        private TimeSpan Duration()
        {
            if (_mergedDuration != null)
                return _mergedDuration.Value;
            if (StartTime == default)
                return TimeSpan.Zero;

            return (EndTime != default ? EndTime : DateTime.UtcNow) - StartTime;
        }

        private bool IsCompleted()
        {
            if (_mergedIsCompleted != null)
                return _mergedIsCompleted.Value;

            return EndTime != default;
        }

        public StageStatsState GetState(DateTime measurementStartTime)
        {
            var state = new StageStatsState { Name = Name, DurationTicks = Duration().Ticks, IsCompleted = IsCompleted() };
            var offset = StartOffset(measurementStartTime);
            if (offset != null)
                state.StartOffsetTicks = offset.Value.Ticks;
            Stats.WriteState(state);
            return state;
        }

        public StageLoadResult GetCurrentResult(DateTime measurementStartTime)
        {
            var result = new StageLoadResult { Name = Name };
            var offset = StartOffset(measurementStartTime);
            if (offset != null && measurementStartTime != default)
            {
                result.StartTime = measurementStartTime + offset.Value;
                if (IsCompleted())
                    result.EndTime = result.StartTime + Duration();
            }
            Stats.WriteResult(result);
            return result;
        }
    }
}
