using System.Text;
using Fuzn.TestFuzn.Internals.Reports.Standard;

namespace Fuzn.TestFuzn.Tests.Reports;

[TestClass]
public class StandardReportSummaryTests : Test
{
    [Test]
    public async Task The_ring_and_the_pass_rate_count_only_the_tests_that_ran()
    {
        await Scenario()
            .Step("One test of 400 ran and failed: the pass rate is 0%, not the share of skipped tests", context =>
            {
                var b = new StringBuilder();
                StandardHtmlReportWriter.WriteDashboard(b, testsTotal: 400, testsPassed: 0, testsFailed: 1, testsSkipped: 399);
                var html = b.ToString();

                Assert.Contains("1 test failed", html);
                Assert.Contains(@"<span class=""tile-label"">Pass rate</span><span class=""tile-line""><span class=""tile-value"">0%</span>", html);
            })
            .Step("The ring has a slice only for the tests that ran, and the center counts them", context =>
            {
                var b = new StringBuilder();
                StandardHtmlReportWriter.WriteResultDonut(b, passed: 3, failed: 1, skipped: 396);
                var html = b.ToString();

                Assert.Contains("seg ok", html);
                Assert.Contains("seg bad", html);
                Assert.DoesNotContain("seg neu", html);
                Assert.Contains("<b>4</b><span>ran</span>", html);
                Assert.Contains(@"<span class=""legend-label"">Passed</span><span class=""legend-count"">3</span><span class=""legend-pct"">75%</span>", html);
                Assert.Contains(@"<span class=""legend-label"">Skipped</span><span class=""legend-count"">396</span><span class=""legend-pct""></span>", html);
            })
            .Step("When every test was skipped, the header says no tests ran and there is no ring", context =>
            {
                var dashboard = new StringBuilder();
                StandardHtmlReportWriter.WriteDashboard(dashboard, testsTotal: 400, testsPassed: 0, testsFailed: 0, testsSkipped: 400);
                var donut = new StringBuilder();
                StandardHtmlReportWriter.WriteResultDonut(donut, passed: 0, failed: 0, skipped: 400);

                Assert.Contains("No tests ran", dashboard.ToString());
                Assert.DoesNotContain("All tests passed", dashboard.ToString());
                Assert.AreEqual(string.Empty, donut.ToString());
            });
    }
}
