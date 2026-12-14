namespace Fuzn.TestFuzn.Tests.Assertions;

[TestClass]
[Tags("integration", "load")]
public class AssertionTests : Test
{
    [Test]
    public async Task ShouldFail_Verify_assert_while_running()
    {
        var stepExecutionCount = 0;
        var assertWhileRunningExecuted = false;
        var catchExecuted = false;

        try
        {
            await Scenario()
                .Step("Test", (context) =>
                {
                    Interlocked.Increment(ref stepExecutionCount);
                    Assert.Fail();
                })
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(1))
                .Load().AssertWhileRunning((context, asserts) => asserts
                    .IsTrue("Assert is checked", stats =>
                    {
                        assertWhileRunningExecuted = true;
                        return true;
                    })
                    .Failed.Count(equal: 0));
        }
        catch (LoadAssertException ex)
        {
            catchExecuted = true;
            Assert.Contains("AssertWhileRunning failed", ex.Message);
            Assert.Contains("Failed count: 1 is not equal to 0", ex.Message);
        }
        finally
        {
            Assert.IsTrue(assertWhileRunningExecuted);
            Assert.IsTrue(catchExecuted);
        }
    }

    [Test]
    public async Task ShouldFail_Verify_assert_while_running_sees_a_failure_in_the_last_iteration()
    {
        var stepExecutionCount = 0;
        var catchExecuted = false;

        try
        {
            await Scenario()
                .Step("Test", (context) =>
                {
                    if (Interlocked.Increment(ref stepExecutionCount) == 200)
                        Assert.Fail();
                })
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(200))
                .Load().AssertWhileRunning((context, asserts) => asserts
                    .Failed.Count(equal: 0));
        }
        catch (LoadAssertException)
        {
            catchExecuted = true;
        }
        finally
        {
            Assert.IsTrue(catchExecuted);
        }
    }

    [Test]
    public async Task Verify_assert_while_running_runs_now_and_then_and_sees_all_iterations()
    {
        var assertCount = 0;
        var lastSeenCount = 0;

        await Scenario()
            .Step("Step 1", (context) =>
            {
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(2000))
            .Load().AssertWhileRunning((context, asserts) => asserts
                .IsTrue("Count is read", stats =>
                {
                    Interlocked.Increment(ref assertCount);
                    Volatile.Write(ref lastSeenCount, stats.Count);
                    return true;
                }))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Value("Last seen count", stats => lastSeenCount, equal: 2000)
                .Value("Assert checks", stats => assertCount, max: 1999));
    }

    [Test]
    public async Task Verify_the_asserts_are_declared_one_time_before_the_load_starts()
    {
        var declared = 0;
        var stepsWhenDeclared = -1;
        var stepExecutionCount = 0;

        await Scenario()
            .Step("Step 1", (context) =>
            {
                Interlocked.Increment(ref stepExecutionCount);
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(500))
            .Load().AssertWhileRunning((context, asserts) =>
            {
                declared++;
                stepsWhenDeclared = stepExecutionCount;
                asserts.Failed.Count(equal: 0);
            });

        Assert.AreEqual(1, declared);
        Assert.AreEqual(0, stepsWhenDeclared);
    }

    [Test]
    public async Task Verify_ok_rate_and_failed_rate_all_ok()
    {
        await Scenario()
            .Step("Step 1", (context) =>
            {
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
            .Load().AssertWhenDone((context, asserts) => asserts
                .OkRate(equal: 1.0)
                .FailedRate(equal: 0.0));
    }

    [Test]
    public async Task Verify_ok_rate_and_failed_rate_all_failed()
    {
        await Scenario()
            .Step("Step 1", (context) =>
            {
                Assert.Fail();
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
            .Load().AssertWhenDone((context, asserts) => asserts
                .OkRate(equal: 0.0)
                .FailedRate(equal: 1.0));
    }

    [Test]
    public async Task Verify_ok_rate_and_failed_rate_mixed()
    {
        var counter = 0;

        await Scenario()
            .Step("Step 1", (context) =>
            {
                var current = Interlocked.Increment(ref counter);
                if (current % 2 == 0)
                    Assert.Fail();
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
            .Load().AssertWhenDone((context, asserts) => asserts
                .OkRate(min: 0.5, max: 0.5)
                .FailedRate(equal: 0.5));
    }

    [Test]
    public async Task Verify_assert_sub_steps_all_ok()
    {
        await Scenario()
            .Step("Step 1", (context) =>
            {

            })
            .Step("Step 2", (context) =>
            {
                context.Step("Step 2.1", (subContext) =>
                {
                });
                context.Step("Step 2.2", (subContext) =>
                {
                });
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(5))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Count(equal: 5)
                .Failed.Count(equal: 0)
                .Ok.Count(equal: 5)
                .Step("Step 1", step => step.Ok.Count(equal: 5).Failed.Count(equal: 0))
                .Step("Step 2", step => step.Ok.Count(equal: 5).Failed.Count(equal: 0))
                .Step("Step 2.1", step => step.Ok.Count(equal: 5).Failed.Count(equal: 0))
                .Step("Step 2.2", step => step.Ok.Count(equal: 5).Failed.Count(equal: 0)));
    }

    [Test]
    public async Task Verify_assert_sub_steps_fails()
    {
        await Scenario()
            .Step("Step 1", (context) =>
            {

            })
            .Step("Step 2", (context) =>
            {
                context.Step("Step 2.1", (subContext) =>
                {
                });
                context.Step("Step 2.2", (subContext) =>
                {
                    Assert.Fail();
                });
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(5))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Count(equal: 5)
                .Failed.Count(equal: 5)
                .Ok.Count(equal: 0)
                .Step("Step 1", step => step.Ok.Count(equal: 5).Failed.Count(equal: 0))
                .Step("Step 2", step => step.Ok.Count(equal: 0).Failed.Count(equal: 5).FailedRate(equal: 1.0))
                .Step("Step 2.1", step => step.Ok.Count(equal: 5).Failed.Count(equal: 0))
                .Step("Step 2.2", step => step.Ok.Count(equal: 0).Failed.Count(equal: 5)));
    }

    [Test]
    public async Task ShouldFail_Verify_assert_when_done_checks_every_assert()
    {
        var lastAssertChecked = false;
        var message = "";

        try
        {
            await Scenario()
                .Step("Step 1", (context) =>
                {
                })
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
                .Load().AssertWhenDone((context, asserts) => asserts
                    .Ok.Count(equal: 11)
                    .Ok.Count(min: 12)
                    .Ok.DurationPercentile95(max: TimeSpan.FromSeconds(30))
                    .Value("Open orders", stats => 3, max: 0)
                    .IsTrue("Queue is empty", stats => false)
                    .IsTrue("Code works", stats => throw new InvalidOperationException("Broken check"))
                    .IsTrue("Last assert", stats =>
                    {
                        lastAssertChecked = true;
                        return true;
                    }));
        }
        catch (LoadAssertException ex)
        {
            message = ex.Message;
        }

        Assert.IsTrue(lastAssertChecked);
        Assert.Contains("AssertWhenDone failed", message);
        Assert.Contains("Ok count: 10 is not equal to 11", message);
        Assert.Contains("Ok count: 10 is under min 12", message);
        Assert.Contains("Open orders: 3 is over max 0", message);
        Assert.Contains("Queue is empty: returned false", message);
        Assert.Contains("Code works: InvalidOperationException: Broken check", message);
        Assert.DoesNotContain("Ok P95", message);
        Assert.DoesNotContain("Last assert", message);
    }

    [Test]
    public async Task Verify_durations_and_free_values()
    {
        await Scenario()
            .Step("Step 1", async (context) =>
            {
                await Task.Delay(20);
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Ok.DurationMin(min: TimeSpan.FromMilliseconds(10))
                .Ok.DurationMean(min: TimeSpan.FromMilliseconds(10), max: TimeSpan.FromSeconds(30))
                .Ok.DurationPercentile99(max: TimeSpan.FromSeconds(30))
                .Failed.DurationMax(equal: TimeSpan.Zero)
                .Ok.PerSecond(min: 0.01)
                .Value("Longest ok duration", stats => stats.Ok.DurationMax, max: TimeSpan.FromSeconds(30))
                .Step("Step 1", step => step
                    .Ok.DurationMedian(min: TimeSpan.FromMilliseconds(10))
                    .Value("Step spread", stats => (stats.Ok.DurationMax - stats.Ok.DurationMin).TotalMilliseconds, max: 30000)
                    .IsTrue("Step has a name", stats => stats.Name == "Step 1")));
    }

    [Test]
    public async Task Verify_an_assert_waits_for_after_iterations()
    {
        await Scenario()
            .Step("Step 1", (context) =>
            {
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
            .Load().AssertWhileRunning((context, asserts) => asserts
                .Ok.Count(equal: 999, afterIterations: 100))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Ok.Count(equal: 999, afterIterations: 100)
                .Ok.Count(equal: 10, afterIterations: 10));
    }

    [Test]
    public async Task ShouldFail_Verify_an_assert_without_a_limit_fails_before_the_load_starts()
    {
        var stepExecutionCount = 0;
        var message = "";

        try
        {
            await Scenario()
                .Step("Step 1", (context) =>
                {
                    Interlocked.Increment(ref stepExecutionCount);
                })
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
                .Load().AssertWhenDone((context, asserts) => asserts
                    .Ok.DurationPercentile95());
        }
        catch (Exception ex)
        {
            message = ex.Message;
        }

        Assert.Contains("'Ok P95' in AssertWhenDone has no limit", message);
        Assert.AreEqual(0, stepExecutionCount);
    }

    [Test]
    public async Task ShouldFail_Verify_an_assert_on_a_missing_step_fails_when_done()
    {
        var message = "";

        try
        {
            await Scenario()
                .Step("Step 1", (context) =>
                {
                })
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
                .Load().AssertWhileRunning((context, asserts) => asserts
                    .Step("Missing", step => step.Failed.Count(equal: 0)))
                .Load().AssertWhenDone((context, asserts) => asserts
                    .Step("Missing", step => step.Failed.Count(equal: 0)));
        }
        catch (LoadAssertException ex)
        {
            message = ex.Message;
        }

        Assert.Contains("AssertWhenDone failed", message);
        Assert.Contains("Step Missing - Failed count: no step named 'Missing' ran", message);
    }

    [Test]
    public async Task ShouldFail_Verify_a_short_run_stops_when_one_of_the_asserts_while_running_fails()
    {
        var iterations = 0;

        var exception = await Assert.ThrowsExactlyAsync<LoadAssertException>(async () =>
            await Scenario("Stops while running")
                .Step("Call", async (context) =>
                {
                    await Task.Delay(50);
                    if (Interlocked.Increment(ref iterations) > 100)
                        Assert.Fail("Service is down");
                })
                .Load().Simulations((context, simulations) => simulations.FixedConcurrentLoad(5, TimeSpan.FromSeconds(8)))
                .Load().AssertWhileRunning((context, asserts) => asserts
                    .Ok.DurationPercentile95(max: TimeSpan.FromSeconds(2))
                    .Ok.PerSecond(min: 1)
                    .FailedRate(max: 0.1))
                .Load().AssertWhenDone((context, asserts) => asserts
                    .Ok.Count(min: 50)
                    .Failed.Count(max: 0)));

        Assert.Contains("AssertWhileRunning failed", exception.Message);
        Assert.Contains("Failed rate", exception.Message);
        Assert.DoesNotContain("AssertWhenDone", exception.Message);
    }

    [Test]
    public async Task Verify_a_short_run_passes_the_asserts_while_running_and_when_done()
    {
        await Scenario("Passes while running and when done")
            .Step("Call", async (context) =>
            {
                await Task.Delay(50);
            })
            .Load().Simulations((context, simulations) => simulations.FixedConcurrentLoad(5, TimeSpan.FromSeconds(4)))
            .Load().AssertWhileRunning((context, asserts) => asserts
                .Ok.DurationPercentile95(max: TimeSpan.FromSeconds(2))
                .Ok.PerSecond(min: 1)
                .FailedRate(max: 0.1))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Ok.Count(min: 50)
                .Failed.Count(max: 0));
    }

    [Test]
    public async Task Verify_a_short_run_passes_the_asserts_in_all_three_phases()
    {
        await Scenario("Passes in all three phases")
            .Step("Call", async (context) =>
            {
                await Task.Delay(50);
            })
            .Load().Warmup((context, simulations) => simulations.FixedConcurrentLoad(5, TimeSpan.FromSeconds(2)))
            .Load().Simulations((context, simulations) => simulations.FixedConcurrentLoad(5, TimeSpan.FromSeconds(4)))
            .Load().AssertWhileWarmingUp((context, asserts) => asserts
                .FailedRate(max: 0.5)
                .Failed.Count(max: 0))
            .Load().AssertWhileRunning((context, asserts) => asserts
                .Ok.DurationPercentile95(max: TimeSpan.FromSeconds(2))
                .FailedRate(max: 0.1))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Ok.Count(min: 50)
                .Failed.Count(max: 0));
    }
}
