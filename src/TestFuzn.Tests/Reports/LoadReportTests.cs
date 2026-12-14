namespace Fuzn.TestFuzn.Tests.Reports;

[TestClass]
[Tags("integration", "load")]
public class LoadReportTests : Test
{
    [Test( Description = "Test of description")]
    [Tags("Category1", "Category2", "Category3")]
    [Metadata("MetadataKey1", "MetadataValue1")]
    [Metadata("ClassMetaKey1", "ClassMetaValue1")]
    public async Task ShortRunning_NoErrors()
    {
        await Scenario()
            .Id("ID-1234")
            .Step("Test Step 1", (context) =>
            {
            })
            .Step("Test Step 2", (context) =>
            {
            })
            .Step("Test Step 3", (context) =>
            {
            })
            .Step("Test Step 4", (context) =>   
            {
            })
            .Step("Test Step 5", (context) =>
            {
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(50));
    }

    [Test]
    [Metadata("MetaKey", "MetaValue")]
    public async Task ShortRunning_WithErrors_NoAssert()
    {
        await Scenario()
            .Id("ScenarioId-1234")
            .Step("Step 1", "Test-1234", (context) =>
            {
                return Task.CompletedTask;
            })
            .Step("Step 2", (context) =>
            {
                if (Random.Shared.NextDouble() < 0.33)
                    Assert.Fail();
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(50));
    }

    [Test]
    [Metadata("MetaKey", "MetaValue")]
    public async Task ShouldFail_ShortRunning_WithErrors_WithFailingAssertWhenDone()
    {
        bool catchWasRun = false;

        try
        {
            await Scenario("Short running report with errors and failing assert")
                .Id("ScenarioId-1234")
                .Step("Step 1", "Test-1234", (context) =>
                {
                })
                .Step("Step 2", (context) =>
                {
                })
                .Step("Step 3", (context) =>
                {
                    if (Random.Shared.NextDouble() < 0.33)
                    {
                        throw new Exception("Some random error: " + Guid.NewGuid().ToString());
                    }
                })
                .Step("Step 4", (context) =>
                {
                })
                .Load().Simulations((context, simulations) => simulations.OneTimeLoad(50))
                .Load().AssertWhenDone((context, asserts) => asserts
                    .Failed.Count(max: 0)
                    .IsTrue("There are no failing steps", stats => stats.GetStep("Step 3").Failed.Count == 0));
        }
        catch (LoadAssertException ex)
        {
            catchWasRun = true;
            Assert.Contains("There are no failing steps: returned false", ex.Message);
        }

        Assert.IsTrue(catchWasRun);
    }

    [Test]
    public async Task ZLongRunning()
    {
        int i = 0;

        await Scenario()
            .Step("Step 1", (context) => { })
            .Step("Step 2", (context) => { })
            .Step("Step 3", (context) => { })
            .Step("Step 4", (context) => { })
            .Step("Step 5", (context) =>
            {
                Interlocked.Increment(ref i);
                if (i % 3 == 0)
                    Assert.Fail();
            })
            .Step("Step 6", (context) => { })
            .Step("Step 7", (context) => { })
            .Load().Simulations((context, simulations) => simulations.FixedLoad(300, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(15)));
    }

    // About 90 seconds, so the report and Cockpit get charts with a band for each stage.
    [Test]
    public async Task ZLongRunningWithStages()
    {
        var running = 0;

        await Scenario("Checkout with stages")
            .Id("checkout-with-stages")
            .Step("Open cart", async context => await Pause(10, 20))
            .Step("Pay", async context =>
            {
                // The more iterations run at once, the slower and less reliable the payment gets.
                var now = Interlocked.Increment(ref running);
                try
                {
                    await Pause(20 + now * 3, 40 + now * 5);
                    if (now > 30 && Random.Shared.Next(100) < 8)
                        throw new TimeoutException("Payment service timed out");
                }
                finally
                {
                    Interlocked.Decrement(ref running);
                }
            })
            .Step("Send receipt", async context => await Pause(5, 10))
            .Load().Simulations((context, simulations) => simulations
                .Stage("Ramp up", stage => stage.GradualConcurrentLoad(1, 20, TimeSpan.FromSeconds(20)))
                .Stage("Peak", stage => stage.FixedConcurrentLoad(20, TimeSpan.FromSeconds(30)))
                .Stage("Spike", stage => stage.FixedConcurrentLoad(45, TimeSpan.FromSeconds(10)))
                .Stage("Recovery", stage => stage.FixedConcurrentLoad(10, TimeSpan.FromSeconds(20)))
                .Stage("Ramp down", stage => stage.GradualConcurrentLoad(10, 1, TimeSpan.FromSeconds(10))))
            .Load().AssertWhileRunning((context, asserts) => asserts
                .FailedRate(max: 0.2, afterIterations: 50)
                .Stage("Peak", stage => stage.Failed.Count(max: 0)))
            .Load().AssertWhenDone((context, asserts) => asserts
                .FailedRate(max: 0.05)
                .Ok.DurationPercentile95(max: TimeSpan.FromSeconds(2))
                .Stage("Ramp up", stage => stage.Failed.Count(equal: 0))
                .Stage("Peak", stage => stage
                    .Ok.DurationPercentile95(max: TimeSpan.FromSeconds(1))
                    .Step("Pay", step => step.Ok.DurationMean(max: TimeSpan.FromMilliseconds(500))))
                .Step("Send receipt", step => step.FailedRate(equal: 0))
                .Value("Spike P95 over Peak P95", stats =>
                    (stats.GetStage("Spike").Ok.DurationPercentile95 - stats.GetStage("Peak").Ok.DurationPercentile95).TotalMilliseconds, min: 0)
                .IsTrue("Recovery is faster than Spike", stats =>
                    stats.GetStage("Recovery").Ok.DurationMean < stats.GetStage("Spike").Ok.DurationMean));
    }

    [Test]
    [Tags("Checkout", "Catalog", "Nightly")]
    public async Task ZLongRunningTwoScenarios()
    {
        var orders = 0;

        var placeOrder = Scenario("Place order")
            .Id("place-order")
            .Step("Open cart", async context => await Pause(20, 40))
            .Step("Check stock", async context =>
            {
                await Pause(10, 60);
                if (Random.Shared.Next(100) < 4)
                    throw new TimeoutException("Stock service timed out");
            })
            .Step("Apply discount", async context => await Pause(5, 15))
            .Step("Calculate shipping", async context => await Pause(10, 30))
            .Step("Pay", async context =>
            {
                await Pause(40, 80);
                if (Interlocked.Increment(ref orders) % 12 == 0)
                    throw new InvalidOperationException("Payment declined");
            })
            .Step("Confirm order", async context => await Pause(10, 20))
            .Step("Send receipt", async context => await Pause(5, 10))
            .Load().Simulations((context, simulations) => simulations.FixedConcurrentLoad(10, TimeSpan.FromSeconds(40)));

        await Scenario("Browse products")
            .Id("browse-products")
            .Step("Open start page", async context => await Pause(5, 15))
            .Step("Search", async context => await Pause(15, 40))
            .Step("Filter results", async context => await Pause(5, 20))
            .Step("Open product", async context =>
            {
                await Pause(10, 30);
                if (Random.Shared.Next(100) < 3)
                    throw new InvalidOperationException("Product not found");
            })
            .Step("Read reviews", async context => await Pause(10, 25))
            .Step("Compare prices", async context => await Pause(5, 15))
            .Step("Add to cart", async context => await Pause(10, 20))
            .Load().Simulations((context, simulations) =>
            {
                simulations.GradualLoad(5, 40, TimeSpan.FromSeconds(20));
                simulations.FixedLoad(40, TimeSpan.FromSeconds(20));
            })
            .Load().IncludeScenario(placeOrder);
    }

    private static Task Pause(int minMs, int maxMs) => Task.Delay(Random.Shared.Next(minMs, maxMs + 1));
}
