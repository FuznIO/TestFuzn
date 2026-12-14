namespace Fuzn.TestFuzn.Tests.ExecutionType.Load.Simulations;

[TestClass]
[Tags("integration", "load")]
public class OneTimeLoadTests : Test
{
    [Test]
    public async Task Test()
    {
        var stepExecutionCount = 0;

        await Scenario("Verify one time load simulation")
            .Step("Test", (context) =>
            {
                Interlocked.Increment(ref stepExecutionCount);
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(50))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Ok.Count(equal: 50));

        Assert.AreEqual(50, stepExecutionCount);
    }

    [Test]
    public async Task TestFailed()
    {
        var stepExecutionCount = 0;

        await Scenario("Verify one time load simulation with failing steps")
            .Step("Test", (context) =>
            {
                Interlocked.Increment(ref stepExecutionCount);

                if (stepExecutionCount >= 25 && stepExecutionCount <= 29)
                    throw new Exception($"Simulated failure at step {stepExecutionCount}");
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(50))
            .Load().AssertWhenDone((context, asserts) => asserts
                .Ok.Count(equal: 45)
                .Failed.Count(equal: 5));

        Assert.AreEqual(50, stepExecutionCount);
    }
}
