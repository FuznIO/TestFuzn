namespace Fuzn.TestFuzn.Tests.ExecutionType.Load.Warmup;

[TestClass]
[Tags("integration", "load")]
public class WarmupTests : Test
{
    [Test]
    public async Task Verify()
    {
        var executionCount = 0;

        await Scenario()
            .Step("Step 1", async (context) =>
            {
                Interlocked.Increment(ref executionCount);
            })
            .Load().Warmup((context, simulations) =>
            {
                simulations.OneTimeLoad(10);
            })
            .Load().Simulations((context, simulations) =>
            {
                simulations.OneTimeLoad(20);
            })
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(30, executionCount);
                Assert.AreEqual(20, stats.Count);
            });
    }

    [Test]
    public async Task Verify_warmup_ends_before_the_first_measurement_simulation()
    {
        await Scenario()
            .Step("Step 1", (context) =>
            {
            })
            .Load().Warmup((context, simulations) =>
            {
                simulations.OneTimeLoad(5);
            })
            .Load().Simulations((context, simulations) =>
            {
                simulations.OneTimeLoad(5);
                simulations.Pause(TimeSpan.FromMilliseconds(300));
                simulations.OneTimeLoad(5);
            })
            .AssertInternalState(state =>
            {
                var result = state.TestExecutionState.LoadCollectors.Values.Single().GetCurrentResult(true);
                Assert.AreEqual(10, result.Count);
                Assert.IsLessThanOrEqualTo(result.MeasurementStartTime, result.WarmupEndTime);
            });
    }
}
