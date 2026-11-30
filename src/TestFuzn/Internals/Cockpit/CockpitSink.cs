using System.Net.Http.Json;
using System.Text.Json;
using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Contracts.Sinks;
using Fuzn.TestFuzn.Internals;
using Microsoft.Extensions.Logging;

namespace Fuzn.TestFuzn.Internals.Cockpit;

// --cockpit: live points while the load test runs (one per session), into one live run (each point names its test).
// At the end the session sends the report (ReportUploader), and Cockpit links these points to the run by the
// test run id. When the load test is done, the live run also gets its result and each scenario's result.
// A failed send is not retried: the live chart gets a gap, and the end result comes from the report.
internal class CockpitSink : ISinkPlugin
{
    internal const string LivePath = "/api/testfuzn/live";
    internal const string ApiKeyHeader = "X-Api-Key";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly CockpitSettings _settings;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private bool _isStarted;
    private bool _isLiveDisabled;
    private bool _hasWarned;
    private string? _liveUrl;

    public CockpitSink(CockpitSettings settings)
    {
        _settings = settings;
    }

    public Task InitSuite()
    {
        _http.DefaultRequestHeaders.Add(ApiKeyHeader, _settings.ApiKey);
        return Task.CompletedTask;
    }

    // Opens the live run before the load starts, so the link can be printed first. Null when Cockpit sent no link.
    public async Task<string?> Start(string testRunId)
    {
        await EnsureStarted(testRunId);
        return _liveUrl;
    }

    public async Task WriteStats(SinkStats stats)
    {
        if (_isLiveDisabled)
            return;

        if (!await EnsureStarted(stats.TestRunId))
            return;

        var tick = new
        {
            type = "tick",
            testRunId = stats.TestRunId,
            testName = stats.TestFullName,
            groupName = stats.GroupName,
            displayName = stats.TestName,
            points = stats.Points.Select(point => new
            {
                path = point.Path,
                phase = point.Phase,
                tMs = point.TimeMs,
                okCount = point.OkCount,
                failedCount = point.FailedCount,
                durationMeanMs = point.MeanMs,
                durationP50Ms = point.P50Ms,
                durationP90Ms = point.P90Ms,
                durationP95Ms = point.P95Ms,
                durationP99Ms = point.P99Ms,
                virtualUsers = point.VirtualUsers,
                targetPerSecond = point.TargetPerSecond,
                targetVirtualUsers = point.TargetVirtualUsers,
                statusCodes = point.StatusCodes,
                httpWaitForConnectionMs = point.Http != null ? (double?) point.Http.WaitForConnectionMs : null,
                httpServerMs = point.Http != null ? (double?) point.Http.ServerMs : null,
                httpDownloadMs = point.Http != null ? (double?) point.Http.DownloadMs : null
            }),
            errors = Internals.Cluster.LiveErrors.Of(stats.Scenario).Select(error => new
            {
                path = error.Path,
                message = error.Message,
                count = error.Count,
                isOther = error.IsOther
            }),
            stoppedReason = Internals.Cluster.LiveErrors.StoppedReason(stats.Scenario),
            generators = stats.Generators.Select(generator => new
            {
                generatorName = generator.Id,
                tMs = stats.Points.Count > 0 ? stats.Points[0].TimeMs : 0,
                cpuPercent = generator.CpuPercent,
                memoryMb = generator.MemoryMb,
                startLagMs = generator.IterationStartLagMs
            })
        };

        await Post(LivePath, tick);
    }

    // One Cockpit run per test session: created on the first live data.
    private async Task<bool> EnsureStarted(string testRunId)
    {
        if (_isStarted)
            return true;

        await _startLock.WaitAsync();
        try
        {
            if (_isStarted)
                return true;

            var session = TestSession.Current;
            var suite = _settings.Suite;
            string? targetEnvironment = null;
            string? executionEnvironment = null;
            string? nodeName = null;
            if (session != null)
            {
                var configuration = session.Configuration;
                if (configuration != null)
                {
                    targetEnvironment = configuration.TargetEnvironment;
                    executionEnvironment = configuration.ExecutionEnvironment;
                }
                nodeName = session.NodeName;
            }

            var start = new
            {
                type = "start",
                testRunId,
                framework = "testfuzn",
                suite,
                source = _settings.Source,
                branch = _settings.Branch,
                commit = _settings.Commit,
                buildNumber = _settings.BuildNumber,
                targetEnvironment,
                executionEnvironment,
                nodeName
            };

            var response = await Send(LivePath, start);
            if (response == null)
            {
                _isLiveDisabled = true;
                return false;
            }
            _liveUrl = await ReadLiveUrl(response);

            _isStarted = true;
            return true;
        }
        finally
        {
            _startLock.Release();
        }
    }

    // Sends the load test's result once its asserts ran, so the live page shows it without waiting for the report.
    public async Task SendResult(string testRunId, TestStatus status, IEnumerable<ScenarioLoadResult> scenarios)
    {
        if (_isLiveDisabled || !_isStarted)
            return;

        var result = new
        {
            type = "result",
            testRunId,
            result = status.ToString(),
            scenarios = scenarios.Select(scenario => new
            {
                name = scenario.ScenarioName,
                status = scenario.Status.ToString(),
                reason = (scenario.AssertWhenDoneException ?? scenario.AssertWhileRunningException
                    ?? scenario.AssertWhileWarmingUpException)?.Message
            })
        };

        await Post(LivePath, result);
    }

    public Task CleanupSuite()
    {
        return Task.CompletedTask;
    }

    private async Task<bool> Post(string path, object body)
    {
        var response = await Send(path, body);
        if (response == null)
            return false;

        response.Dispose();
        return true;
    }

    private async Task<HttpResponseMessage?> Send(string path, object body)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(_settings.Url + path, body, JsonOptions);
            if (response.IsSuccessStatusCode)
                return response;

            Warn($"Cockpit answered {(int) response.StatusCode} {response.ReasonPhrase} to {path}.");
            response.Dispose();
            return null;
        }
        catch (Exception ex)
        {
            Warn($"Could not reach Cockpit at {_settings.Url}: {ex.Message}");
            return null;
        }
    }

    private static async Task<string?> ReadLiveUrl(HttpResponseMessage response)
    {
        using (response)
        {
            try
            {
                var reply = await response.Content.ReadFromJsonAsync<StartReply>(JsonOptions);
                if (reply == null || string.IsNullOrWhiteSpace(reply.LiveUrl))
                    return null;
                return reply.LiveUrl;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    private class StartReply
    {
        public string? LiveUrl { get; set; }
    }

    // Once per session, in the log only: Cockpit being down must never fail a load test.
    private void Warn(string message)
    {
        if (_hasWarned)
            return;

        _hasWarned = true;
        var session = TestSession.Current;
        if (session == null)
            return;

        var logger = session.Logger;
        if (logger != null)
            logger.LogWarning(message);
    }
}
