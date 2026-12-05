using Microsoft.Extensions.Logging;

namespace Fuzn.TestFuzn.Tests.Cluster;

// Load tests that run the same locally and on a cluster; ClusterRunTests runs them on the cluster.
[TestClass]
[Tags("integration", "load")]
public class ClusterLoadTests : Test
{
    [Test]
    public async Task Load_test()
    {
        var testerRuns = 0;

        await Scenario()
            .Step("Test", async context => await Task.Delay(5))
            .Step("Tester", async context =>
            {
                await Task.Delay(5);
                if (Interlocked.Increment(ref testerRuns) % 4 == 0)
                    throw new InvalidOperationException("Every 4th run fails.");
            })
            .Step("Testerer", context =>
            {
                context.Step("Testerer inner en", subContext => { });
                context.Step("Testerert inner to", subContext => { });
            })
            .Load().Warmup((context, simulations) => simulations.OneTimeLoad(2))
            .Load().Simulations((context, simulations) => simulations.FixedLoad(100, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(120)));
    }

    [Test]
    public async Task Fixed_load_with_warmup()
    {
        await Scenario()
            .Step("Work", async context =>
            {
                context.Logger.LogInformation("Iteration on worker {WorkerIndex}", context.Info.WorkerIndex);
                await Task.Delay(5);
            })
            .Load().Warmup((context, simulations) => simulations.OneTimeLoad(2))
            .Load().Simulations((context, simulations) => simulations.FixedLoad(10, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)))
            .Load().AssertWhenDone((context, stats) => Assert.AreEqual(30, stats.Count));
    }

    [Test]
    public async Task Once_data_feeds_the_input_data()
    {
        await Scenario()
            .Load().BeforeScenarioOnce(context => Enumerable.Range(1, 10).ToList())
            .InputDataFromList(context => context.OnceData<List<int>>().Cast<object>().ToList())
            .Step("Use item", context =>
            {
                if (context.InputData<int>() < 1)
                    throw new InvalidOperationException("The input data did not come from the once data.");
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(10, stats.Count);
                Assert.AreEqual(10, stats.Ok.Count);
            })
            .Load().AfterScenarioOnce(context => context.Logger.LogInformation("Cleaned up the once data."));
    }

    [Test]
    public async Task Gradual_load_adds_up_over_the_workers()
    {
        await Scenario()
            .Step("Work", async context => await Task.Delay(5))
            .Load().Simulations((context, simulations) => simulations.GradualLoadIncrease(4, 9, TimeSpan.FromSeconds(3)))
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.IsGreaterThan(18, stats.Count);
                Assert.IsLessThan(23, stats.Count);
            });
    }

    [Test]
    public async Task Random_load_adds_up_over_the_workers()
    {
        await Scenario()
            .Step("Work", async context => await Task.Delay(5))
            .Load().Simulations((context, simulations) => simulations.RandomLoadPerSecond(6, 6, TimeSpan.FromSeconds(2)))
            .Load().AssertWhenDone((context, stats) => Assert.AreEqual(12, stats.Count));
    }

    [Test]
    public async Task Concurrent_load_adds_up_over_the_workers()
    {
        await Scenario()
            .Step("Work", async context => await Task.Delay(200))
            .Load().Simulations((context, simulations) => simulations.FixedConcurrentLoad(6, TimeSpan.FromSeconds(2)))
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.IsGreaterThan(49, stats.Count);
                Assert.IsLessThan(73, stats.Count);
            });
    }

    [Test]
    public async Task Stages_add_up_over_the_workers()
    {
        await Scenario()
            .Step("Work", async context => await Task.Delay(5))
            .Load().Simulations((context, simulations) => simulations
                .Stage("First", stage => stage.OneTimeLoad(6))
                .Stage("Second", stage => stage.OneTimeLoad(9)))
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(15, stats.Count);
                Assert.AreEqual(6, stats.GetStage("First").Count);
                Assert.AreEqual(9, stats.GetStage("Second").Count);
                Assert.AreEqual(9, stats.GetStage("Second").GetStep("Work").Ok.Count);
            });
    }

    // About 90 seconds with three scenarios, so the report and Cockpit get charts with stage bands for each scenario.
    [Test]
    public async Task Long_running_three_scenarios_with_stages()
    {
        var paying = 0;

        var checkout = Scenario("Checkout")
            .Id("checkout")
            .Step("Open cart", async context => await Pause(10, 20))
            .Step("Pay", async context =>
            {
                // The more payments run at once, the slower and less reliable they get.
                var now = Interlocked.Increment(ref paying);
                try
                {
                    await Pause(20 + now * 3, 40 + now * 5);
                    if (now > 30 && Random.Shared.Next(100) < 8)
                        throw new TimeoutException("Payment service timed out");
                }
                finally
                {
                    Interlocked.Decrement(ref paying);
                }
            })
            .Step("Send receipt", async context => await Pause(5, 10))
            .Load().Simulations((context, simulations) => simulations
                .Stage("Ramp up", stage => stage.GradualConcurrentLoadIncrease(3, 20, TimeSpan.FromSeconds(20)))
                .Stage("Peak", stage => stage.FixedConcurrentLoad(20, TimeSpan.FromSeconds(40)))
                .Stage("Spike", stage => stage.FixedConcurrentLoad(45, TimeSpan.FromSeconds(10)))
                .Stage("Recovery", stage => stage.FixedConcurrentLoad(10, TimeSpan.FromSeconds(20))))
            .Load().AssertWhenDone((context, stats) => AssertStagesAddUp(stats, "Ramp up", "Peak", "Spike", "Recovery"));

        var search = Scenario("Search")
            .Id("search")
            .Step("Search", async context =>
            {
                await Pause(15, 60);
                if (Random.Shared.Next(100) < 2)
                    throw new InvalidOperationException("Search index is busy");
            })
            .Step("Open result", async context => await Pause(10, 25))
            .Load().Simulations((context, simulations) => simulations
                .Stage("Quiet", stage => stage.FixedLoad(15, TimeSpan.FromSeconds(30)))
                .Stage("Busy", stage => stage.RandomLoadPerSecond(30, 60, TimeSpan.FromSeconds(60))))
            .Load().AssertWhenDone((context, stats) => AssertStagesAddUp(stats, "Quiet", "Busy"));

        await Scenario("Browse products")
            .Id("browse-products")
            .Step("Open start page", async context => await Pause(5, 15))
            .Step("Open product", async context => await Pause(10, 30))
            .Step("Read reviews", async context => await Pause(10, 25))
            .Load().Simulations((context, simulations) => simulations
                .Stage("Ramp up", stage => stage.GradualLoadIncrease(6, 60, TimeSpan.FromSeconds(20)))
                .Stage("Steady", stage => stage.FixedLoad(60, TimeSpan.FromSeconds(50)))
                .Stage("Ramp down", stage => stage.GradualLoadIncrease(60, 6, TimeSpan.FromSeconds(20))))
            .Load().AssertWhenDone((context, stats) => AssertStagesAddUp(stats, "Ramp up", "Steady", "Ramp down"))
            .Load().IncludeScenario(checkout)
            .Load().IncludeScenario(search);
    }

    private static void AssertStagesAddUp(AssertScenarioStats stats, params string[] stages)
    {
        foreach (var stage in stages)
            Assert.IsGreaterThan(0, stats.GetStage(stage).Count, stage);
        Assert.AreEqual(stats.Count, stages.Sum(stage => stats.GetStage(stage).Count));
    }

    private static Task Pause(int minMs, int maxMs) => Task.Delay(Random.Shared.Next(minMs, maxMs + 1));

    // Long enough to be stopped from another process in the end-to-end tests.
    [Test]
    public async Task Steady_load()
    {
        await Scenario()
            .Step("Work", async context => await Task.Delay(5))
            .Load().Simulations((context, simulations) => simulations.FixedLoad(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(20)));
    }

    // Fails only on a cluster (the controller sees WorkerCount 2), so a local run of the suite stays green.
    [Test]
    public async Task ShouldFail_in_cluster_assert_while_running()
    {
        await Scenario()
            .Step("Work", async context => await Task.Delay(5))
            .Load().Simulations((context, simulations) => simulations.FixedLoad(10, TimeSpan.FromSeconds(4)))
            .Load().AssertWhileRunning((context, stats) =>
            {
                if (context.Info.WorkerCount > 1 && stats.Count > 5)
                    throw new InvalidOperationException("Too many iterations for this test.");
            });
    }
}
