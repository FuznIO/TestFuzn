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
                //.Load().Simulations((context, simulations) => simulations.FixedLoad(1, TimeSpan.FromSeconds(1) , TimeSpan.FromSeconds(5)))
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(1))
                .Load().AssertWhileRunning((context, stats) =>
                {
                    assertWhileRunningExecuted = true;
                    Assert.AreEqual(0, stats.Failed.Count);
                });
        }
        catch (AssertFailedException)
        {
            catchExecuted = true;
        }
        finally
        {
            // Expected failure due to assertion in AssertWhileRunning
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
                .Load().AssertWhileRunning((context, stats) =>
                {
                    Assert.AreEqual(0, stats.Failed.Count);
                });
        }
        catch (AssertFailedException)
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
            .Load().AssertWhileRunning((context, stats) =>
            {
                Interlocked.Increment(ref assertCount);
                Volatile.Write(ref lastSeenCount, stats.Count);
            })
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(2000, lastSeenCount);
                Assert.IsLessThan(2000, assertCount);
            });
    }

    [Test]
    public async Task Verify_ok_rate_and_failed_rate_all_ok()
    {
        await Scenario()
            .Step("Step 1", (context) =>
            {
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10))
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(1.0, stats.OkRate);
                Assert.AreEqual(0.0, stats.FailedRate);
            });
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
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(0.0, stats.OkRate);
                Assert.AreEqual(1.0, stats.FailedRate);
            });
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
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(0.5, stats.OkRate);
                Assert.AreEqual(0.5, stats.FailedRate);
            });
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
                    //Assert.Fail();
                });
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(5))
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(5, stats.Count);
                Assert.AreEqual(0, stats.Failed.Count);
                Assert.AreEqual(5, stats.Ok.Count);

                Assert.AreEqual(5, stats.GetStep("Step 1").Ok.Count);
                Assert.AreEqual(0, stats.GetStep("Step 1").Failed.Count);

                Assert.AreEqual(0, stats.GetStep("Step 2").Failed.Count);
                Assert.AreEqual(5, stats.GetStep("Step 2").Ok.Count);
                Assert.AreEqual(5, stats.GetStep("Step 2.1").Ok.Count);
                Assert.AreEqual(0, stats.GetStep("Step 2.1").Failed.Count);
                Assert.AreEqual(5, stats.GetStep("Step 2.2").Ok.Count);
                Assert.AreEqual(0, stats.GetStep("Step 2.2").Failed.Count);
            });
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
            .Load().AssertWhenDone((context, stats) =>
            {
                Assert.AreEqual(5, stats.Count);
                Assert.AreEqual(5, stats.Failed.Count);
                Assert.AreEqual(0, stats.Ok.Count);
                Assert.AreEqual(5, stats.GetStep("Step 1").Ok.Count);
                Assert.AreEqual(0, stats.GetStep("Step 1").Failed.Count);
                Assert.AreEqual(5, stats.GetStep("Step 2").Failed.Count);
                Assert.AreEqual(0, stats.GetStep("Step 2").Ok.Count);
                Assert.AreEqual(5, stats.GetStep("Step 2.1").Ok.Count);
                Assert.AreEqual(0, stats.GetStep("Step 2.1").Failed.Count);
                Assert.AreEqual(0, stats.GetStep("Step 2.2").Ok.Count);
                Assert.AreEqual(5, stats.GetStep("Step 2.2").Failed.Count);
            });
    }
}
