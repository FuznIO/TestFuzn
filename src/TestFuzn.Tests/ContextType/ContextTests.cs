
namespace Fuzn.TestFuzn.Tests.ContextType;

[TestClass]
[Tags("integration", "load")]
public class ContextTests : Test, IBeforeTest, IAfterTest
{
    public Task BeforeTest(Context context)
    {
        Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
        Assert.AreEqual("BeforeTest", context.StepInfo.Name);
        Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestName));
        return Task.CompletedTask;
    }

    public Task AfterTest(Context context)
    {
        Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
        Assert.AreEqual("AfterTest", context.StepInfo.Name);
        Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestName));
        return Task.CompletedTask;
    }

    [Test]
    public async Task VerifyContext()
    {
        await Scenario()
            .BeforeScenario(context =>
            {
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
                Assert.AreEqual("BeforeScenario", context.StepInfo.Name);
                Assert.AreEqual("VerifyContext", context.Info.TestName);
            })
            .BeforeIteration(context =>             
            {
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.CorrelationId));
                Assert.AreEqual("BeforeIteration", context.StepInfo.Name);
                Assert.AreEqual("VerifyContext", context.Info.TestName);
            })
            .Step("Step 1", context =>
            {
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.CorrelationId));
                Assert.AreEqual("Step 1", context.StepInfo.Name);
                Assert.AreEqual("VerifyContext", context.Info.TestName);
            })
            .Step("Step 2", "ID2", context =>
            {
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.CorrelationId));
                Assert.AreEqual("Step 2", context.StepInfo.Name);
                Assert.AreEqual("VerifyContext", context.Info.TestName);
                Assert.AreEqual("ID2", context.StepInfo.Id);
            })
            .AfterIteration(context =>
            {
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.CorrelationId));
                Assert.AreEqual("AfterIteration", context.StepInfo.Name);
                Assert.AreEqual("VerifyContext", context.Info.TestName);
            })
            .AfterScenario(context =>
            {
                Assert.IsFalse(string.IsNullOrEmpty(context.Info.TestRunId));
                Assert.AreEqual("AfterScenario", context.StepInfo.Name);
                Assert.AreEqual("VerifyContext", context.Info.TestName);
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(10));
    }

    [Test]
    public async Task Scenario_name_is_the_test_name_in_a_standard_test()
    {
        await Scenario("Named scenario")
            .Step("Step 1", context =>
            {
                Assert.AreEqual("Named scenario", context.Info.TestName);
            });
    }
}
