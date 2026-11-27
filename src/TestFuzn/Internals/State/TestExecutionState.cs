using System.Collections.Concurrent;
using Fuzn.TestFuzn.Contracts;
using Fuzn.TestFuzn.Contracts.Adapters;
using Fuzn.TestFuzn.Contracts.Results.Standard;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Execution;
using Fuzn.TestFuzn.Internals.Reports.Load;
using Fuzn.TestFuzn.Internals.Results.Load;

namespace Fuzn.TestFuzn.Internals.State;

internal class TestExecutionState : IDisposable
{
    private volatile ExecutionStatus _executionStatus = ExecutionStatus.NotStarted;
    private CancellationTokenSource? _cancellationTokenSource;
    private long _maxIterationStartLagTicks;
    private volatile List<WorkerSummary> _workers = new();
    private static readonly TimeSpan AssertWhileRunningInterval = TimeSpan.FromSeconds(1);
    private readonly ConcurrentDictionary<string, long> _lastAssertWhileRunning = new();

    public ITestFrameworkAdapter TestFramework { get; private set; } = null!;
    public List<Scenario> Scenarios { get; private set; } = new();
    public ITest TestClassInstance { get; private set; } = null!;
    public TestResult TestResult { get; private set; } = null!;
    public TestType TestType => TestResult.TestType;
    public Dictionary<string, ScenarioLoadCollector> LoadCollectors = new();
    public InMemorySnapshotCollector LoadSnapshotCollector { get; } = new();
    public ExecutionStatus ExecutionStatus
    {
        get => _executionStatus;
        set => _executionStatus = value;
    }
    public CancellationToken CancellationToken => _cancellationTokenSource?.Token ?? CancellationToken.None;
    public Exception? ExecutionStoppedReason { get; set; }
    public Exception? FirstException { get; set; }
    public string? FailedIn { get; set; }
    public BlockingCollection<ExecuteScenarioMessage> MessageQueue { get; } = new();
    public Dictionary<string, ConcurrentDictionary<Guid, bool>> ConstantMessageQueue { get; } = new();
    public Dictionary<string, SemaphoreSlim> ConstantSlotFreed { get; } = new();
    public ConcurrentDictionary<string, int> MessageCountPerScenario { get; } = new();
    public ConcurrentDictionary<string, bool> ProducersCompleted { get; } = new();
    public bool IsConsumingCompleted { get; private set; }
    public readonly ConcurrentDictionary<string, DateTime> LastSinkWrite = new();
    public readonly ConcurrentDictionary<string, SemaphoreSlim> SinkSemaphores = new();
    public TestSession TestSession { get; internal set; }

    // Load workers of a cluster run; replaced as a whole on every tick so readers never see a half update.
    public List<WorkerSummary> Workers
    {
        get => _workers;
        set => _workers = value;
    }

    public List<string> Warnings { get; } = new();

    // What each scenario's sinks got last time, so the next write can send only the interval since then.
    public ConcurrentDictionary<string, ScenarioStatsState> PreviousSinkStates { get; } = new();
    public LocalWorker LocalWorker { get; } = new();

    public TestExecutionState(TestSession testSession)
    {
        TestSession = testSession;
    }

    public void Init(
        ITestFrameworkAdapter testFramework,
        ITest test, 
        params Scenario[] scenarios
        )
    {
        ArgumentNullException.ThrowIfNull(testFramework);
        ArgumentNullException.ThrowIfNull(test);
        if (scenarios == null || scenarios.Length == 0)
            throw new ArgumentException("At least one scenario must be provided.", nameof(scenarios));

        TestFramework = testFramework;
        TestResult = new TestResult(test.TestInfo, scenarios.First());
        TestResult.MarkPhaseAsStarted(StandardTestPhase.Init, DateTime.UtcNow);
        
        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(testFramework.CancellationToken);
        _cancellationTokenSource.Token.Register(() => _executionStatus = ExecutionStatus.Stopped);
        ExecutionStatus = ExecutionStatus.Running;
        TestClassInstance = test;
        Scenarios.AddRange(scenarios);

        foreach (var scenario in scenarios)
        {
            if (!ConstantMessageQueue.ContainsKey(scenario.Name))
                ConstantMessageQueue.TryAdd(scenario.Name, new ConcurrentDictionary<Guid, bool>());

            if (!ConstantSlotFreed.ContainsKey(scenario.Name))
                ConstantSlotFreed.TryAdd(scenario.Name, new SemaphoreSlim(0));

            MessageCountPerScenario[scenario.Name] = 0;

            LoadCollectors.Add(scenario.Name, new ScenarioLoadCollector(scenario));
        }
    }

    public Task RequestStop()
    {
        if (_cancellationTokenSource == null)
            throw new InvalidOperationException("The test execution state has not been initialized; there is no run to stop.");

        if (_cancellationTokenSource.IsCancellationRequested)
            return Task.CompletedTask;

        return _cancellationTokenSource.CancelAsync();
    }

    public void EnqueueScenarioExecution(ExecuteScenarioMessage message)
    {
        MessageQueue.Add(message);

        MessageCountPerScenario.AddOrUpdate(message.ScenarioName, 1, (key, oldValue) => oldValue + 1);
    }

    public void AddToConstantQueue(ExecuteScenarioMessage message)
    {
        var queue = ConstantMessageQueue[message.ScenarioName];

        queue.TryAdd(message.MessageId, true);
    }

    public int GetConstantQueueCount(string scenarioName)
    {
        var queue = ConstantMessageQueue[scenarioName];
        return queue.Count;
    }

    public void RemoveFromQueues(ExecuteScenarioMessage message)
    {
        MessageCountPerScenario.AddOrUpdate(message.ScenarioName, 0, (key, oldValue) => oldValue - 1);

        var queue = ConstantMessageQueue[message.ScenarioName];
        if (queue.Remove(message.MessageId, out _))
            ConstantSlotFreed[message.ScenarioName].Release();
    }

    public void MarkScenarioProducersCompleted(string scenarioName)
    {
        ProducersCompleted.AddOrUpdate(scenarioName, key => true, (key, oldValue) => true);
    }

    public bool IsScenarioExecutionComplete(string scenarioName)
    {
        if (!ProducersCompleted.ContainsKey(scenarioName))
            return false;

        if (MessageCountPerScenario[scenarioName] == 0)
            return true;

        return false;
    }

    public bool IsExecutionQueueEmpty(string scenarioName)
    {
        if (MessageCountPerScenario[scenarioName] == 0)
            return true;

        return false;
    }

    public void MarkConsumingCompleted()
    {
        foreach (var scenario in Scenarios)
        {
            if (!ProducersCompleted.ContainsKey(scenario.Name))
                throw new InvalidOperationException($"Scenario '{scenario.Name}' producers have not been marked as completed.");
            if (MessageCountPerScenario[scenario.Name] > 0)
                throw new InvalidOperationException($"Scenario '{scenario.Name}' has pending executions in the queue.");
        }

        IsConsumingCompleted = true;
    }

    public TimeSpan TestRunDuration()
    {
        var start = TestResult.StartTime();
        var end = TestResult.EndTime();

        if (end == default)
            return DateTime.UtcNow - start;

        return end - start;
    }

    public void RecordIterationStartLag(TimeSpan lag)
    {
        var ticks = lag.Ticks;
        var current = Interlocked.Read(ref _maxIterationStartLagTicks);
        while (ticks > current)
        {
            var previous = Interlocked.CompareExchange(ref _maxIterationStartLagTicks, ticks, current);
            if (previous == current)
                return;

            current = previous;
        }
    }

    // AssertWhileRunning builds the full stats, so it runs at most this often and not after every iteration.
    public bool TryClaimAssertWhileRunning(string scenarioName)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!_lastAssertWhileRunning.TryGetValue(scenarioName, out var last))
            return _lastAssertWhileRunning.TryAdd(scenarioName, now);

        if (System.Diagnostics.Stopwatch.GetElapsedTime(last, now) < AssertWhileRunningInterval)
            return false;

        return _lastAssertWhileRunning.TryUpdate(scenarioName, now, last);
    }

    public TimeSpan TakeMaxIterationStartLag()
    {
        return TimeSpan.FromTicks(Interlocked.Exchange(ref _maxIterationStartLagTicks, 0));
    }

    public void Dispose()
    {
        _cancellationTokenSource?.Dispose();
    }
}