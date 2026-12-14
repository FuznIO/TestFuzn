namespace Fuzn.TestFuzn.Tests.Assertions;

[TestClass]
[Tags("integration", "load")]
public class StepExceptionLoadTests : Test
{
    [Test]
    public async Task ShouldFail_Verify_a_step_exception_fails_the_assert_when_done()
    {
        var iterations = 0;
        var caught = false;

        try
        {
            await Scenario()
                .Step("Place the order", context =>
                {
                    if (Interlocked.Increment(ref iterations) % 5 == 0)
                        throw new InvalidOperationException("The order service answered 500.");
                })
                .Load().Warmup((context, simulations) => simulations.OneTimeLoad(10))
                .Load().Simulations((context, simulations) => simulations.FixedLoad(10, TimeSpan.FromSeconds(3)))
                .Load().AssertWhileWarmingUp((context, asserts) => asserts
                    .FailedRate(max: 0.8))
                .Load().AssertWhileRunning((context, asserts) => asserts
                    .FailedRate(max: 0.5))
                .Load().AssertWhenDone((context, asserts) => asserts
                    .Failed.Count(max: 0)
                    .Step("Place the order", step => step.FailedRate(max: 0.01)));
        }
        catch (LoadAssertException ex)
        {
            caught = true;
            Assert.Contains("AssertWhenDone failed", ex.Message);
        }

        Assert.IsTrue(caught);
    }
}
