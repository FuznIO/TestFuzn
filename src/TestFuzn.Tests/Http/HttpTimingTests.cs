using Fuzn.TestFuzn.Contracts.Results.Standard;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Results.Load;
using Fuzn.TestFuzn.Plugins.Http;

namespace Fuzn.TestFuzn.Tests.Http;

[TestClass]
public class HttpTimingTests : Test
{
    [Test]
    [Tags("unit")]
    public async Task Verify_http_timing_adds_up_per_step_and_across_workers()
    {
        await Scenario()
            .Step("Requests add up, and a merged state keeps the parts apart", context =>
            {
                var workerA = new StepLoadCollector("Call", "call");
                var workerB = new StepLoadCollector("Call", "call");
                var start = DateTime.UtcNow;
                workerA.Record(Result(Timing(0, 10, 2, 100, 1000), Timing(0, 30, 4, 100, 1000)), start, start);
                workerB.Record(Result(Timing(40, 20, 0, 0, 500)), start, start);

                var single = workerA.GetCurrentResult().Http!;
                Assert.AreEqual(2, single.Requests);
                Assert.AreEqual(TimeSpan.Zero, single.WaitForConnection.Mean);
                Assert.AreEqual(TimeSpan.Zero, single.WaitForConnection.Percentile95);
                Assert.AreEqual(TimeSpan.FromMilliseconds(20), single.Server.Mean);
                Assert.AreEqual(TimeSpan.FromMilliseconds(30), single.Server.Max);

                var merged = new StepLoadCollector("Call", "call");
                merged.Add(workerA.GetState());
                merged.Add(workerB.GetState());
                var http = merged.GetCurrentResult().Http!;
                Assert.AreEqual(3, http.Requests);
                Assert.AreEqual(200, http.BytesSent);
                Assert.AreEqual(2500, http.BytesReceived);
                Assert.AreEqual(TimeSpan.FromMilliseconds(20), http.Server.Mean);
                Assert.AreEqual(TimeSpan.FromMilliseconds(40), http.WaitForConnection.Max);
                Assert.AreEqual(TimeSpan.FromMilliseconds(2), http.Download.Mean);
            });
    }

    [Test]
    [Tags("unit")]
    public async Task Verify_a_step_without_http_requests_has_no_http_timing()
    {
        await Scenario()
            .Step("No requests, no timing", context =>
            {
                var collector = new StepLoadCollector("Call", "call");
                var start = DateTime.UtcNow;
                collector.Record(Result(), start, start);

                Assert.IsNull(collector.GetCurrentResult().Http);
                Assert.IsNull(collector.GetState().Http);
            });
    }

    [Test]
    [Tags("integration")]
    public async Task Verify_a_slow_server_shows_as_server_time()
    {
        await Scenario()
            .Step("Call an endpoint that waits 300 ms", async context =>
            {
                var response = await context.CreateHttpRequest("/api/Ping/slow?delayMs=300").Get<string>();
                Assert.IsTrue(response.IsSuccessful);

                Assert.HasCount(1, context.StepInfo.HttpTimings!);
                var timing = context.StepInfo.HttpTimings![0];
                Assert.IsGreaterThan(TimeSpan.FromMilliseconds(250), timing.Server);
                Assert.IsLessThan(TimeSpan.FromMilliseconds(250), timing.Download);
                Assert.IsGreaterThan(0, timing.BytesReceived);
            });
    }

    [Test]
    [Tags("integration")]
    public async Task Verify_a_busy_connection_shows_as_wait_for_connection()
    {
        await Scenario()
            .Step("Two requests at the same time on a client with one connection", async context =>
            {
                var first = context.CreateHttpRequest<SingleConnectionHttpClient>("/api/Ping/slow?delayMs=400").Get<string>();
                var second = context.CreateHttpRequest<SingleConnectionHttpClient>("/api/Ping/slow?delayMs=400").Get<string>();
                await Task.WhenAll(first, second);

                Assert.HasCount(2, context.StepInfo.HttpTimings!);
                var longestWait = context.StepInfo.HttpTimings!.Max(timing => timing.WaitForConnection);
                Assert.IsGreaterThan(TimeSpan.FromMilliseconds(300), longestWait);

                // The wait is not counted as server time too
                foreach (var timing in context.StepInfo.HttpTimings!)
                    Assert.IsLessThan(TimeSpan.FromMilliseconds(700), timing.Server);
            });
    }

    [Test]
    [Tags("integration")]
    public async Task Verify_requests_carry_no_trace_header()
    {
        await Scenario()
            .Step("The server sees no traceparent header", async context =>
            {
                var response = await context.CreateHttpRequest("/api/Ping/traceparent").Get<string>();
                Assert.AreEqual("none", response.Data);

                var single = await context.CreateHttpRequest<SingleConnectionHttpClient>("/api/Ping/traceparent").Get<string>();
                Assert.AreEqual("none", single.Data);
            });
    }

    [Test]
    [Tags("unit")]
    public async Task Verify_an_interval_has_the_mean_of_its_own_requests_only()
    {
        await Scenario()
            .Step("The second interval does not show the slow first one", context =>
            {
                var collector = new StepLoadCollector("Call", "call");
                var start = DateTime.UtcNow;
                collector.Record(Result(Timing(100, 10, 2, 0, 0)), start, start);
                var first = new ScenarioStatsState { Name = "Scenario", Steps = [collector.GetState()] };
                collector.Record(Result(Timing(0, 30, 4, 0, 0), Timing(0, 50, 6, 0, 0)), start, start);
                var second = new ScenarioStatsState { Name = "Scenario", Steps = [collector.GetState()] };

                var firstPoints = IntervalStats.Points(first, null, 1000);
                Assert.AreEqual(100, firstPoints[0].Http!.WaitForConnectionMs);
                Assert.AreEqual(10, firstPoints[1].Http!.ServerMs);

                var points = IntervalStats.Points(second, first, 2000);
                foreach (var point in points)
                {
                    Assert.AreEqual(2, point.Http!.Requests);
                    Assert.AreEqual(0, point.Http.WaitForConnectionMs);
                    Assert.AreEqual(40, point.Http.ServerMs);
                    Assert.AreEqual(5, point.Http.DownloadMs);
                }

                Assert.IsNull(IntervalStats.Points(second, second, 3000)[0].Http);
            });
    }

    private static HttpTiming Timing(int waitMs, int serverMs, int downloadMs, long sent, long received) =>
        new(TimeSpan.FromMilliseconds(waitMs), TimeSpan.FromMilliseconds(serverMs), TimeSpan.FromMilliseconds(downloadMs), sent, received);

    private static StepStandardResult Result(params HttpTiming[] timings) => new()
    {
        Name = "Call",
        Status = StepStatus.Passed,
        Duration = TimeSpan.FromMilliseconds(5),
        HttpTimings = timings.Length == 0 ? null : timings.ToList()
    };
}
