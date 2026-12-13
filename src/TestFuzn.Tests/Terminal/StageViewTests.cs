using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Contracts.Results.Load;
using Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;
using Fuzn.TestFuzn.Internals.Terminal;

namespace Fuzn.TestFuzn.Tests.Terminal;

[TestClass]
[Tags("unit")]
public class StageViewTests : Test
{
    private static readonly DateTime Start = new DateTime(2026, 9, 20, 12, 4, 21, DateTimeKind.Utc);

    [Test]
    public async Task Verify_the_summary_shows_the_stages()
    {
        await Scenario()
            .Step("The phases name the stage of each simulation, and a Stages table follows the iterations", context =>
            {
                var results = LoadViewSamples.SummaryResults();
                var scenario = results.Keys.Single();
                scenario.SimulationsInternal[1].Stage = "Peak";
                results[scenario].Stages = new List<StageLoadResult>
                {
                    Stage("Peak", Start.AddSeconds(32), Start.AddSeconds(305), ok: 16001, failed: 7999)
                };

                var text = LoadSummaryLayout.Render(results, 120, ColorMode.None).Select(line => line.Text).ToList();

                Assert.Contains(line => line.Contains("Peak: Fixed Load - Rate: 400"), text);
                var header = text.FindIndex(line => line.TrimStart().StartsWith(StagesLayout.Header + " "));
                Assert.IsGreaterThan(text.FindIndex(line => line.TrimStart().StartsWith(LiveDashboardLayout.IterationsHeader)), header);
                Assert.Contains("Iterations", text[header + 1]);
                Assert.Contains("Peak", text[header + 2]);
                Assert.Contains("4m 33s", text[header + 2]);
                Assert.Contains("24000", text[header + 2]);
                Assert.Contains("7999", text[header + 2]);
            })
            .Step("A scenario without stages has no Stages table", context =>
            {
                var text = LoadSummaryLayout.Render(LoadViewSamples.SummaryResults(), 120, ColorMode.None).Select(line => line.Text).ToList();
                Assert.DoesNotContain(line => line.TrimStart().StartsWith(StagesLayout.Header + " "), text);
            });
    }

    [Test]
    public async Task Verify_the_live_view_shows_the_stages()
    {
        await Scenario()
            .Step("One scenario shows a Stages table; the running stage's duration counts up to now", context =>
            {
                var snapshot = Staged(LoadViewSamples.RunningSnapshot());

                var text = LiveDashboardLayout.Render(new[] { snapshot }, 120, 60, ColorMode.None).Select(line => line.Text).ToList();

                Assert.Contains(line => line.Contains("Ramp up: Fixed Load - Rate: 400"), text);
                var header = text.FindIndex(line => line.TrimStart().StartsWith(StagesLayout.Header + " "));
                Assert.IsGreaterThanOrEqualTo(0, header);
                Assert.Contains("Ramp up", text[header + 2]);
                Assert.Contains("20s", text[header + 2]);
                Assert.Contains("Peak", text[header + 3]);
                Assert.Contains("1m 23s", text[header + 3]);
            })
            .Step("Several scenarios show the running stage in the phase column", context =>
            {
                var text = LiveDashboardLayout.Render(new[] { Staged(LoadViewSamples.RunningSnapshot()), LoadViewSamples.SecondSnapshot() }, 140, 30, ColorMode.None)
                    .Select(line => line.Text).ToList();

                Assert.Contains(line => line.Contains("Checkout flow") && line.Contains("Measurement - Peak"), text);
            });
    }

    [Test]
    public async Task Verify_live_metrics_take_the_stages_from_the_result()
    {
        await Scenario()
            .Step("The snapshot has every stage, and the running one is the current stage", context =>
            {
                var metrics = new ScenarioLiveMetrics("Checkout flow");
                var result = LoadViewSamples.SummaryResults().Values.Single();
                result.Stages = new List<StageLoadResult>
                {
                    Stage("Ramp up", Start, Start.AddSeconds(20), ok: 10, failed: 0),
                    Stage("Peak", Start.AddSeconds(20), default, ok: 5, failed: 1)
                };

                metrics.Record(result, Start.AddSeconds(30));

                Assert.HasCount(2, metrics.Current.Stages);
                Assert.AreEqual(6, metrics.Current.Stages[1].OkCount + metrics.Current.Stages[1].FailedCount);
                Assert.AreEqual("Peak", metrics.Current.CurrentStage);
            });
    }

    private static LiveMetricsSnapshot Staged(LiveMetricsSnapshot snapshot)
    {
        var measurementStart = snapshot.PhaseTimes.MeasurementStart;
        return new LiveMetricsSnapshot
        {
            ScenarioName = snapshot.ScenarioName,
            Phase = snapshot.Phase,
            Duration = snapshot.Duration,
            Timestamp = snapshot.Timestamp,
            PhaseTimes = snapshot.PhaseTimes,
            HasWarmup = snapshot.HasWarmup,
            Simulations = snapshot.Simulations
                .Select(simulation => new SimulationState { Type = simulation.Type, Rate = simulation.Rate, StartRate = simulation.StartRate, EndRate = simulation.EndRate, Interval = simulation.Interval, Duration = simulation.Duration, IsWarmup = simulation.IsWarmup, Stage = simulation.IsWarmup ? null : "Ramp up" })
                .ToList(),
            PerSecond = snapshot.PerSecond,
            Ok = snapshot.Ok,
            Failed = snapshot.Failed,
            Steps = snapshot.Steps,
            Stages = new[]
            {
                new LiveStageMetrics { Name = "Ramp up", StartTime = measurementStart, EndTime = measurementStart.AddSeconds(20), OkCount = 1000, PerSecond = 50, OkPercentile95 = TimeSpan.FromMilliseconds(40) },
                new LiveStageMetrics { Name = "Peak", StartTime = measurementStart.AddSeconds(20), OkCount = 11480, FailedCount = 32, PerSecond = 138, OkPercentile95 = TimeSpan.FromMilliseconds(75) }
            }
        };
    }

    private static StageLoadResult Stage(string name, DateTime start, DateTime end, int ok, int failed)
    {
        return new StageLoadResult
        {
            Name = name,
            StartTime = start,
            EndTime = end,
            PerSecond = 88,
            Ok = LoadViewSamples.CoreStats(ok, 60, 12, 38, 15, 35, 48, 72, 94, 312),
            Failed = LoadViewSamples.CoreStats(failed, 28, 88, 102, 20, 99, 110, 140, 160, 201)
        };
    }
}
