using Fuzn.TestFuzn.Contracts.Results.Standard;
using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Results.Standard;
using TestResult = Fuzn.TestFuzn.Contracts.Results.Standard.TestResult;

namespace Fuzn.TestFuzn.Tests.Reports;

[TestClass]
public class NotRunTestsTests : Test
{
    private const string SampleSession = "not-run-sample";

    [Test]
    public async Task A_test_that_did_not_run_is_reported_as_skipped()
    {
        var results = new StandardResultManager();
        var group = typeof(NotRunSampleTests).FullName!;

        await Scenario()
            .Step("One of the two sample tests ran and passed", context =>
            {
                var method = typeof(NotRunSampleTests).GetMethod(nameof(NotRunSampleTests.Ran))!;
                var source = (ITestInfoSource) method.GetCustomAttributes(inherit: false).OfType<TestAttribute>().Single();
                var ran = new TestResult(source.GetTestInfo(method), null!) { Status = TestStatus.Passed };
                results.AddTestResults(ran);
            })
            .Step("Adding the tests that did not run keeps the result that ran and adds the other as skipped", context =>
            {
                NotRunTests.AddAsSkipped(results, typeof(NotRunSampleTests).Assembly, SampleSession);

                var tests = results.GetSuiteResults().GroupResults[group].TestResults;
                Assert.HasCount(2, tests);
                Assert.AreEqual(TestStatus.Passed, tests[group + "." + nameof(NotRunSampleTests.Ran)].Status);
                Assert.AreEqual(TestStatus.Skipped, tests[group + "." + nameof(NotRunSampleTests.Did_not_run)].Status);
            })
            .Step("Tests of other sessions are left out", context =>
            {
                Assert.HasCount(1, results.GetSuiteResults().GroupResults);
            });
    }

    // No [TestClass]: MSTest never runs these, only the not-run scan finds them.
    public class NotRunSampleTests : Test
    {
        [Test(TestSessionId = SampleSession)]
        public Task Ran() => Task.CompletedTask;

        [Test(TestSessionId = SampleSession)]
        public Task Did_not_run() => Task.CompletedTask;
    }
}
