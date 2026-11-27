using System.Collections.Concurrent;
using Fuzn.TestFuzn.Internals.Logging;
using Microsoft.Extensions.Logging;

namespace Fuzn.TestFuzn.Tests.Logging;

[TestClass]
[Tags("integration")]
public class TestLogTests : Test
{
    [Test]
    public async Task Verify_a_step_logs_into_its_own_tests_log()
    {
        await Scenario()
            .Step("Log a line", context =>
            {
                var capture = LogCapture.Current;
                Assert.IsNotNull(capture);
                Assert.AreEqual(typeof(TestLogTests).FullName + "." + nameof(Verify_a_step_logs_into_its_own_tests_log), capture.TestName);

                var before = capture.Lines;
                context.Logger.LogInformation("A line for this test");
                Assert.AreEqual(before + 1, capture.Lines);
            });
    }

    [Test]
    [Tags("load")]
    public async Task Verify_every_load_iteration_logs_into_the_load_tests_log()
    {
        var testNames = new ConcurrentBag<string?>();

        await Scenario()
            .Step("Log a line", context =>
            {
                testNames.Add(LogCapture.Current?.TestName);
                context.Logger.LogInformation("An iteration");
            })
            .Load().Simulations((context, simulations) => simulations.OneTimeLoad(50));

        Assert.AreEqual(50, testNames.Count);
        var expected = typeof(TestLogTests).FullName + "." + nameof(Verify_every_load_iteration_logs_into_the_load_tests_log);
        Assert.IsTrue(testNames.All(name => name == expected), string.Join(", ", testNames.Distinct()));
    }
}
