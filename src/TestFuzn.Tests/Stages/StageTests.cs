using Fuzn.TestFuzn.Internals.Execution.Producers.Simulations;

namespace Fuzn.TestFuzn.Tests.Stages;

[TestClass]
[Tags("integration", "load")]
public class StageTests : Test
{
    [Test]
    public async Task Verify_each_stage_counts_the_iterations_it_made()
    {
        await Scenario()
            .Step("Call", context => { })
            .Load().Simulations((context, simulations) => simulations
                .Stage("Ramp up", stage => stage.OneTimeLoad(2))
                .Stage("Peak", stage => stage.OneTimeLoad(3))
                .Stage("Recovery", stage => stage.OneTimeLoad(4).Pause(TimeSpan.FromMilliseconds(100))))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Count(equal: 9)
                .Stage("Ramp up", stage => stage.Count(equal: 2))
                .Stage("Peak", stage => stage
                    .Count(equal: 3)
                    .Ok.Count(equal: 3)
                    .IsTrue("Stage has its name", stats => stats.Name == "Peak")
                    .Step("Call", step => step.Ok.Count(equal: 3)))
                .Stage("Recovery", stage => stage
                    .Count(equal: 4)
                    .Failed.Count(equal: 0)
                    .OkRate(equal: 1.0))
                .IsTrue("Stats give the same counts", stats =>
                    stats.GetStage("Peak").GetStep("Call").Ok.Count == 3 && stats.GetStage("Recovery").Count == 4));
    }

    [Test]
    public async Task Verify_a_stage_counts_failed_iterations()
    {
        await Scenario()
            .Step("Call", context => Assert.Fail())
            .Load().Simulations((context, simulations) => simulations
                .Stage("Peak", stage => stage.OneTimeLoad(3)))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Stage("Peak", stage => stage
                    .Failed.Count(equal: 3)
                    .FailedRate(equal: 1.0)));
    }

    [Test]
    public async Task Verify_a_stage_that_has_not_started_has_no_iterations()
    {
        var sawEmptyStage = false;
        var checkedEmptyStage = false;

        await Scenario()
            .Step("Call", context => { })
            .Load().Simulations((context, simulations) => simulations
                .Stage("Peak", stage => stage.OneTimeLoad(1))
                .Stage("Gap", stage => stage.Pause(TimeSpan.FromMilliseconds(500)))
                .Stage("Recovery", stage => stage.OneTimeLoad(1)))
            .Load().AssertWhileRunning((context, asserts) => asserts
                .IsTrue("Recovery is read", stats =>
                {
                    if (stats.GetStage("Recovery").Count == 0)
                        sawEmptyStage = true;
                    return true;
                })
                .Stage("Recovery", stage => stage.IsTrue("Recovery has iterations", stats =>
                {
                    if (stats.Count == 0)
                        checkedEmptyStage = true;
                    return true;
                })));

        Assert.IsTrue(sawEmptyStage);
        Assert.IsFalse(checkedEmptyStage);
    }

    [Test]
    public async Task Verify_an_unknown_stage_throws()
    {
        await Scenario()
            .Step("Call", context => { })
            .Load().Simulations((context, simulations) => simulations
                .Stage("Peak", stage => stage.OneTimeLoad(1)))
            .Load().AssertWhenDone((context, asserts) => asserts
                .IsTrue("An unknown stage throws", stats =>
                {
                    Assert.ThrowsExactly<KeyNotFoundException>(() => stats.GetStage("Spike"));
                    return true;
                }));
    }

    [Test]
    public async Task ShouldFail_Verify_an_assert_on_an_unknown_stage_is_refused()
    {
        var stepRuns = 0;

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Scenario()
                .Step("Call", context => { Interlocked.Increment(ref stepRuns); })
                .Load().Simulations((context, simulations) => simulations
                    .Stage("Peak", stage => stage.OneTimeLoad(1)))
                .Load().AssertWhenDone((context, asserts) => asserts
                    .Stage("Spike", stage => stage.Failed.Count(equal: 0))));

        Assert.Contains("reads the stage 'Spike'", exception.Message);
        Assert.AreEqual(0, stepRuns);
    }

    [Test]
    public async Task ShouldFail_Verify_a_stage_in_warmup_is_refused()
    {
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Scenario()
                .Step("Call", context => { })
                .Load().Warmup((context, simulations) => simulations
                    .Stage("Peak", stage => stage.OneTimeLoad(1)))
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(1)));

        Assert.Contains("is in the warmup", exception.Message);
    }

    [Test]
    public async Task ShouldFail_Verify_a_nested_stage_is_refused()
    {
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Scenario()
                .Step("Call", context => { })
                .Load().Simulations((context, simulations) => simulations
                    .Stage("Peak", stage => stage.Stage("Spike", inner => inner.OneTimeLoad(1)))));

        Assert.Contains("Stages cannot be nested", exception.Message);
    }

    [Test]
    public async Task ShouldFail_Verify_a_stage_name_used_twice_is_refused()
    {
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Scenario()
                .Step("Call", context => { })
                .Load().Simulations((context, simulations) => simulations
                    .Stage("Peak", stage => stage.OneTimeLoad(1))
                    .Stage("Peak", stage => stage.OneTimeLoad(1))));

        Assert.Contains("already has a stage named 'Peak'", exception.Message);
    }

    [Test]
    public async Task ShouldFail_Verify_a_stage_without_simulations_is_refused()
    {
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Scenario()
                .Step("Call", context => { })
                .Load().Simulations((context, simulations) => simulations
                    .OneTimeLoad(1)
                    .Stage("Peak", stage => { })));

        Assert.Contains("Stage 'Peak' has no simulations", exception.Message);
    }

    [Test]
    public async Task ShouldFail_Verify_a_simulation_outside_a_stage_is_refused()
    {
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Scenario()
                .Step("Call", context => { })
                .Load().Simulations((context, simulations) => simulations
                    .Stage("Peak", stage => stage.OneTimeLoad(1))
                    .OneTimeLoad(1)));

        Assert.Contains("uses stages, so every simulation must be in a stage. 'One Time Load - Count: 1' is not in a stage.", exception.Message);
    }

    [Test]
    public async Task Verify_warmup_needs_no_stage()
    {
        await Scenario()
            .Step("Call", context => { })
            .Load().Warmup((context, simulations) => simulations.OneTimeLoad(1))
            .Load().Simulations((context, simulations) => simulations
                .Stage("Peak", stage => stage.OneTimeLoad(2)))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Stage("Peak", stage => stage.Count(equal: 2)));
    }

    [Test]
    public async Task ShouldFail_Verify_a_pause_outside_a_stage_is_refused()
    {
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await Scenario()
                .Step("Call", context => { })
                .Load().Simulations((context, simulations) => simulations
                    .Stage("Peak", stage => stage.OneTimeLoad(1))
                    .Pause(TimeSpan.FromMilliseconds(50))
                    .Stage("Recovery", stage => stage.OneTimeLoad(1))));

        Assert.Contains("'Pause - Duration: 50ms' is not in a stage", exception.Message);
        Assert.Contains("put the pause in a stage of its own", exception.Message);
    }

    [Test]
    public async Task Verify_a_stage_with_only_a_pause_counts_no_iterations()
    {
        await Scenario()
            .Step("Call", context => { })
            .Load().Simulations((context, simulations) => simulations
                .Stage("Peak", stage => stage.OneTimeLoad(2))
                .Stage("Gap", stage => stage.Pause(TimeSpan.FromMilliseconds(50)))
                .Stage("Recovery", stage => stage.OneTimeLoad(1)))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Stage("Peak", stage => stage.Count(equal: 2))
                .Stage("Gap", stage => stage.Count(equal: 0))
                .Stage("Recovery", stage => stage.Count(equal: 1)));
    }

    [Test]
    public void Verify_a_split_keeps_the_stage()
    {
        var simulations = new List<Internals.ILoadConfiguration>
        {
            new OneTimeLoadConfiguration(4),
            new FixedLoadConfiguration(4, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)),
            new GradualLoadConfiguration(1, 4, TimeSpan.FromSeconds(1)),
            new FixedConcurrentLoadConfiguration(4, TimeSpan.FromSeconds(1)),
            new GradualConcurrentLoadConfiguration(1, 4, TimeSpan.FromSeconds(1)),
            new RandomLoadConfiguration(1, 4, TimeSpan.FromSeconds(1)),
            new PauseLoadConfiguration(TimeSpan.FromSeconds(1)),
        };

        foreach (var simulation in simulations)
        {
            simulation.Stage = "Peak";
            Assert.AreEqual("Peak", simulation.Split(0, 2, 1).Stage, simulation.GetType().Name);
        }
    }
}
