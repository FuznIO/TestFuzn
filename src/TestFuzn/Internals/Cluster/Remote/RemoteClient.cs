using System.Reflection;
using Fuzn.TestFuzn.Internals.Terminal;
using Fuzn.TestFuzn.Internals.Cluster.Protocol;
using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.ConsoleOutput;
using Fuzn.TestFuzn.Internals.Execution;
using Fuzn.TestFuzn.Internals.Logger;
using Fuzn.TestFuzn.Internals.State;
using Microsoft.Extensions.DependencyInjection;

namespace Fuzn.TestFuzn.Internals.Cluster.Remote;

internal sealed class RemoteClient
{
    private static readonly TimeSpan ControllerJobPoll = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan QueuePoll = TimeSpan.FromSeconds(5);

    private readonly TestExecutionState _state;
    private readonly IServiceProvider _serviceProvider;
    private readonly TestSession _session;
    private readonly ClusterOptions _options;
    private string _cockpitUrl = "";

    public RemoteClient(TestExecutionState state, IServiceProvider serviceProvider)
    {
        _state = state;
        _serviceProvider = serviceProvider;
        _session = state.TestSession;
        _options = ClusterOptions.Load(_session);
    }

    public async Task<bool> Run()
    {
        var cancellationToken = _state.CancellationToken;
        using var cockpit = CockpitClientSettings.Connect(_session);
        _cockpitUrl = cockpit.Url;

        var compatible = CheckPool(await PoolWorkers(cockpit, cancellationToken));
        var builds = await UploadBuilds(cockpit, compatible, cancellationToken);

        var runId = Guid.NewGuid().ToString("N").Substring(0, 8);
        var job = CreateJob(runId, builds);
        var liveUrl = await SubmitJob(cockpit, job, cancellationToken);
        if (_session.Mode.IsDetach)
        {
            Write($"Run [bold]{runId}[/] is sent to pool \"{_options.Pool}\" ({_options.Workers} worker{(_options.Workers == 1 ? "" : "s")}). It runs on the workers: you can close this terminal.");
            Write(_session.Mode.IsSave
                ? "Follow or stop it on the live page in Cockpit. It is added to Test runs when it ends."
                : "Follow or stop it on the live page in Cockpit. It is not added to Test runs: to keep it, click Add to Test runs on the live page.");
            _state.TestResult.Status = TestStatus.Passed;
            return false;
        }

        Write($"Run [bold]{runId}[/] started on pool \"{_options.Pool}\" ({_options.Workers} worker{(_options.Workers == 1 ? "" : "s")}).");

        var attachment = new RunAttachment(cockpit, runId, ClusterProtocol.DefaultConnectionTimeout, liveUrl);
        attachment.Attach(_state);

        var entry = await attachment.WaitForEnd(cancellationToken, CancellationToken.None, elapsed => Write($"Running… {RunAttachment.FormatElapsed(elapsed)}"));
        Complete(_state, _session, attachment, entry);
        return true;
    }

    private async Task<List<WorkerInfo>> PoolWorkers(CockpitConnection cockpit, CancellationToken cancellationToken)
    {
        var workers = await cockpit.Get<List<WorkerInfo>>(CockpitPaths.PoolWorkers(_options.Pool), cancellationToken);
        if (workers == null)
            return new List<WorkerInfo>();
        return workers;
    }

    private List<WorkerInfo> CheckPool(List<WorkerInfo> workers)
    {
        if (workers.Count == 0)
            throw new InvalidOperationException($"No worker in pool \"{_options.Pool}\" is connected to Cockpit at {_cockpitUrl}. Start one with: testfuzn-worker --pool {_options.Pool}");

        var compatible = workers.Where(worker => worker.Protocol == ClusterProtocol.Version).ToList();
        if (compatible.Count == 0)
            throw new InvalidOperationException($"The workers in pool \"{_options.Pool}\" use another protocol version than this TestFuzn version ({ClusterProtocol.Version}). Update the worker app.");

        if (compatible.Count < _options.Workers)
            throw new InvalidOperationException($"Pool \"{_options.Pool}\" has {compatible.Count} worker{(compatible.Count == 1 ? "" : "s")}; the run needs {_options.Workers}. Start more workers, or lower the workers setting (--cluster-workers, TESTFUZN_CLUSTER_WORKERS or TestFuzn:Cluster:Workers).");

        return compatible;
    }

    // One build per OS family in the pool (usually one); the controller may land on any worker of the pool.
    private async Task<Dictionary<string, string>> UploadBuilds(CockpitConnection cockpit, List<WorkerInfo> workers, CancellationToken cancellationToken)
    {
        var source = BuildDirectory();
        var builds = new Dictionary<string, string>();
        foreach (var osFamily in workers.Select(worker => worker.Os).Distinct())
        {
            var files = BuildPackager.Files(source, osFamily);
            var hash = BuildPackager.Hash(source, files);
            var size = files.Sum(file => new FileInfo(Path.Combine(source, file)).Length);
            Write($"Build for {osFamily} workers: {files.Count} files, {size / (1024.0 * 1024.0):0.#} MB, hash {hash.Substring(0, 12)}.");

            if (await BuildPackager.UploadIfMissing(cockpit, source, files, hash, cancellationToken))
                Write("Uploaded the build to Cockpit.");
            else
                Write("Cockpit already has this build; nothing to upload.");

            builds[osFamily] = hash;
        }

        return builds;
    }

    private string BuildDirectory()
    {
        var ownDirectory = AppContext.BaseDirectory;
        if (string.IsNullOrWhiteSpace(_options.PackagePath))
            return ownDirectory;

        var packagePath = Path.GetFullPath(_options.PackagePath);
        if (!Directory.Exists(packagePath))
            throw new InvalidOperationException($"The cluster package path '{packagePath}' does not exist.");

        var entryAssembly = EntryAssemblyFileName();
        var packaged = Path.Combine(packagePath, entryAssembly);
        if (!File.Exists(packaged))
            throw new InvalidOperationException($"The cluster package path '{packagePath}' has no {entryAssembly}.");

        if (File.GetLastWriteTimeUtc(packaged) < File.GetLastWriteTimeUtc(Path.Combine(ownDirectory, entryAssembly)))
            Write("[" + BrandColors.WarningStyle + "]PackagePath is older than your build. Did you forget to publish?[/]");

        return packagePath;
    }

    private static string EntryAssemblyFileName()
    {
        var entry = Assembly.GetEntryAssembly();
        if (entry == null)
            throw new InvalidOperationException("No entry assembly to upload.");
        return Path.GetFileName(entry.Location);
    }

    private ControllerJob CreateJob(string runId, Dictionary<string, string> builds)
    {
        var now = DateTime.UtcNow;
        var testName = _state.TestClassInstance.TestInfo.FullName;
        var entry = new RunEntry
        {
            RunId = runId,
            TestName = testName,
            StartedBy = Environment.UserName,
            FromMachine = Environment.MachineName,
            Pool = _options.Pool,
            Workers = _options.Workers,
            TargetEnvironment = _session.Configuration.TargetEnvironment,
            StartedUtc = now,
            ConnectionTimeoutSeconds = (int) ClusterProtocol.DefaultConnectionTimeout.TotalSeconds
        };

        var cockpit = Cockpit.CockpitSettings.Load(_session.SettingValues);

        return new ControllerJob
        {
            RunId = runId,
            TestName = testName,
            GroupName = _state.TestClassInstance.TestInfo.Group?.Name,
            DisplayName = _state.TestClassInstance.TestInfo.Name,
            EntryAssembly = EntryAssemblyFileName(),
            Builds = builds,
            Pool = _options.Pool,
            Workers = _options.Workers,
            ConnectionTimeoutSeconds = entry.ConnectionTimeoutSeconds,
            TargetEnvironment = _session.Configuration.TargetEnvironment,
            Seed = Random.Shared.Next(),
            Entry = entry,
            Suite = cockpit.Suite,
            Branch = cockpit.Branch,
            Commit = cockpit.Commit,
            BuildNumber = cockpit.BuildNumber,
            BuildUrl = cockpit.BuildUrl,
            PullRequest = cockpit.PullRequest,
            PullRequestTarget = cockpit.PullRequestTarget,
            PullRequestUrl = cockpit.PullRequestUrl,
            PullRequestTitle = cockpit.PullRequestTitle,
            Save = _session.Mode.IsSave
        };
    }

    // The run waits in the pool's queue until enough workers are free; Cockpit then gives it to a worker of the
    // pool, which starts the controller. Ctrl+C takes it out of the queue.
    private async Task<string?> SubmitJob(CockpitConnection cockpit, ControllerJob job, CancellationToken cancellationToken)
    {
        var reply = await cockpit.Post<SubmitRunReply>(CockpitPaths.Runs, job, cancellationToken);
        string? liveUrl = null;
        if (reply != null)
            liveUrl = reply.LiveUrl;
        if (liveUrl != null)
            Write($"Live: {liveUrl}");
        if (_session.Mode.IsDetach)
            return liveUrl;

        int? shownPosition = null;
        try
        {
            while (true)
            {
                var entry = await cockpit.Get<RunEntry>(CockpitPaths.Run(job.RunId), cancellationToken);
                if (entry != null && entry.IsEnded)
                    throw new InvalidOperationException(entry.Error ?? $"Run {job.RunId} ended before it started ({entry.Result}).");
                if (entry != null && entry.ControllerWorkerId != null)
                    return liveUrl;

                var position = entry?.QueuePosition;
                if (position != null && position != shownPosition)
                {
                    Write($"Queued: {QueuePlace(position.Value)} in line for {_options.Workers} worker{(_options.Workers == 1 ? "" : "s")} of pool \"{_options.Pool}\".");
                    shownPosition = position;
                }

                await Task.Delay(position > 1 ? QueuePoll : ControllerJobPoll, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            await cockpit.Post<RunControlReply>(CockpitPaths.Stop(job.RunId), new RunControlRequest { RequestedBy = Environment.UserName + "@" + Environment.MachineName }, CancellationToken.None);
            throw;
        }
    }

    private static DateTime First(IEnumerable<DateTime> times, DateTime fallback)
    {
        var set = times.Where(time => time != default).ToList();
        return set.Count > 0 ? set.Min() : fallback;
    }

    private static DateTime Last(IEnumerable<DateTime> times, DateTime fallback)
    {
        var set = times.Where(time => time != default).ToList();
        return set.Count > 0 ? set.Max() : fallback;
    }

    private static string QueuePlace(int position)
    {
        if (position == 1)
            return "next";
        var suffix = (position % 100) is 11 or 12 or 13 ? "th" : (position % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return position + suffix;
    }

    internal static void Complete(TestExecutionState state, TestSession session, RunAttachment attachment, RunEntry entry)
    {
        if (attachment.Latest != null)
            RunAttachment.Apply(state, attachment.Latest, DateTime.UtcNow);
        session.Cluster.RemoteRunUrl = entry.RunUrl;

        var now = DateTime.UtcNow;
        var times = state.LoadCollectors.Values.Select(collector => collector.GetTimes()).ToList();
        var initStart = First(times.Select(t => t.InitStartTime), state.TestResult.InitStartTime);
        var initEnd = Last(times.Select(t => t.InitEndTime), now);
        var cleanupStart = First(times.Select(t => t.CleanupStartTime), now);
        var cleanupEnd = Last(times.Select(t => t.CleanupEndTime), now);
        if (cleanupStart < initEnd)
            cleanupStart = initEnd;
        if (cleanupEnd < cleanupStart)
            cleanupEnd = cleanupStart;

        state.TestResult.MarkPhaseAsStarted(StandardTestPhase.Init, initStart);
        state.TestResult.MarkPhaseAsCompleted(StandardTestPhase.Init, initEnd);
        state.TestResult.MarkPhaseAsStarted(StandardTestPhase.Execute, initEnd);
        state.TestResult.MarkPhaseAsCompleted(StandardTestPhase.Execute, cleanupStart);
        state.TestResult.MarkPhaseAsStarted(StandardTestPhase.Cleanup, cleanupStart);
        state.TestResult.MarkPhaseAsCompleted(StandardTestPhase.Cleanup, cleanupEnd);

        if (entry.Result == RunResults.Passed)
        {
            state.TestResult.Status = TestStatus.Passed;
            return;
        }

        state.TestResult.Status = TestStatus.Failed;

        if (entry.Result == RunResults.Stopped && state.CancellationToken.IsCancellationRequested)
            return;

        var message = entry.Error;
        if (message == null)
            message = entry.Result == RunResults.Stopped ? $"Run {entry.RunId} was stopped." : $"Run {entry.RunId} failed.";
        if (state.FirstException == null)
            state.FirstException = new RemoteRunException(message);
    }

    private void Write(string markup)
    {
        _state.TestFramework.WriteMarkup(markup);
    }
}
