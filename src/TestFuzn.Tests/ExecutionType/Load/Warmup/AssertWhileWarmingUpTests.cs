namespace Fuzn.TestFuzn.Tests.ExecutionType.Load.Warmup;

[TestClass]
[Tags("integration", "load")]
public class AssertWhileWarmingUpTests : Test
{
    [Test]
    public async Task ShouldFail_Verify_stops_when_assert_fails()
    {
        var stepExecutionCount = 0;
        var measurementExecutionCount = 0;
        var catchExecuted = false;

        try
        {
            await Scenario()
                .Step("Step 1", (context) =>
                {
                    Interlocked.Increment(ref stepExecutionCount);
                    Assert.Fail("Simulated failure");
                })
                .Load().Warmup((context, simulations) =>
                {
                    simulations.OneTimeLoad(20);
                })
                .Load().AssertWhileWarmingUp((context, asserts) => asserts
                    .FailedRate(max: 0.5, afterIterations: 5))
                .Load().Simulations((context, simulations) =>
                {
                    simulations.OneTimeLoad(10);
                })
                .Load().AssertWhenDone((context, asserts) => asserts
                    .IsTrue("Measurement is reached", stats =>
                    {
                        Interlocked.Increment(ref measurementExecutionCount);
                        return true;
                    }));
        }
        catch
        {
            catchExecuted = true;
        }

        Assert.IsTrue(catchExecuted, "Test should have failed due to warmup assertion");
        Assert.AreEqual(20, stepExecutionCount, "Only the warmup iterations should have run");
        Assert.AreEqual(0, measurementExecutionCount, "Measurement phase should not have been reached");
    }

    [Test]
    public async Task Verify_does_not_stop_when_assertion_passes()
    {
        var executionCount = 0;

        await Scenario()
            .Step("Step 1", (context) =>
            {
                Interlocked.Increment(ref executionCount);
            })
            .Load().Warmup((context, simulations) =>
            {
                simulations.OneTimeLoad(10);
            })
            .Load().AssertWhileWarmingUp((context, asserts) => asserts
                .FailedRate(max: 0.5, afterIterations: 5))
            .Load().Simulations((context, simulations) =>
            {
                simulations.OneTimeLoad(20);
            })
            .Load().AssertWhenDone((context, asserts) => asserts
                .Value("Executions with warmup", stats => executionCount, equal: 30)
                .Count(equal: 20));
    }

    [Test]
    public async Task Verify_warmup_stats_properties()
    {
        var capturedStats = new List<WarmupStats>();

        await Scenario()
            .Step("Step 1", (context) =>
            {
                // All iterations pass
            })
            .Load().Warmup((context, simulations) =>
            {
                simulations.OneTimeLoad(5);
            })
            .Load().AssertWhileWarmingUp((context, asserts) => asserts
                .IsTrue("Warmup stats are read", warmup =>
                {
                    lock (capturedStats)
                    {
                        capturedStats.Add(warmup);
                    }
                    return true;
                }))
            .Load().Simulations((context, simulations) =>
            {
                simulations.OneTimeLoad(1);
            });

        Assert.IsNotEmpty(capturedStats);

        var lastStats = capturedStats.OrderByDescending(s => s.Count).First();
        Assert.AreEqual(5, lastStats.Count);
        Assert.AreEqual(5, lastStats.Ok.Count);
        Assert.AreEqual(0, lastStats.Failed.Count);
        Assert.AreEqual(1.0, lastStats.OkRate);
        Assert.AreEqual(0.0, lastStats.FailedRate);
        Assert.IsGreaterThan(TimeSpan.Zero, lastStats.Elapsed);
    }

    [Test]
    public async Task Verify_without_assert_while_warming_up_works_as_before()
    {
        var executionCount = 0;

        await Scenario()
            .Step("Step 1", (context) =>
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
            .Load().AssertWhenDone((context, asserts) => asserts
                .Value("Executions with warmup", stats => executionCount, equal: 30)
                .Count(equal: 20));
    }
}
