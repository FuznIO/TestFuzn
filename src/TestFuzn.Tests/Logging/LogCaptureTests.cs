using Fuzn.TestFuzn.Internals.Logging;
using Microsoft.Extensions.Logging;

namespace Fuzn.TestFuzn.Tests.Logging;

[TestClass]
[Tags("unit")]
public class LogCaptureTests : Test
{
    [Test]
    public async Task Verify_a_short_log_keeps_every_line_with_the_counts_and_the_full_log_location()
    {
        await Scenario()
            .Step("Three lines, one warning, one error", context =>
            {
                var capture = new LogCapture("My.Tests.Checkout");
                capture.Append(LogLevel.Information, "first");
                capture.Append(LogLevel.Warning, "second");
                capture.Append(LogLevel.Error, "third");

                var text = capture.ToText(false, @"C:\results\TestFuzn_Log.log on LAPTOP");

                Assert.AreEqual("3 lines, 1 warnings, 1 errors. Full log: C:\\results\\TestFuzn_Log.log on LAPTOP\nfirst\nsecond\nthird", text);
            });
    }

    [Test]
    public async Task Verify_nothing_logged_gives_no_log()
    {
        await Scenario()
            .Step("No lines", context =>
            {
                Assert.IsNull(new LogCapture().ToText(true, "x"));
            });
    }

    [Test]
    public async Task Verify_a_huge_log_keeps_only_its_start_and_its_end()
    {
        await Scenario()
            .Step("100,000 lines", context =>
            {
                var capture = new LogCapture();
                for (var line = 1; line <= 100_000; line++)
                    capture.Append(LogLevel.Information, $"line {line}");

                var large = capture.ToText(true, "x")!;
                var small = capture.ToText(false, "x")!;

                StringAssert.StartsWith(large, "100,000 lines, 0 warnings, 0 errors. Full log: x\nline 1\nline 2\n");
                StringAssert.EndsWith(large, "\nline 99999\nline 100000");
                StringAssert.Contains(large, " lines cut …\n");
                Assert.IsTrue(large.Length <= LogCapture.LargeHeadChars + LogCapture.LargeTailChars + 200, $"Large log is {large.Length} characters.");
                Assert.IsTrue(large.Length > LogCapture.LargeTailChars, $"Large log is {large.Length} characters.");

                StringAssert.EndsWith(small, "\nline 100000");
                Assert.IsTrue(small.Length <= LogCapture.SmallHeadChars + LogCapture.SmallTailChars + 200, $"Small log is {small.Length} characters.");

                var kept = small.Split('\n').Count(line => line.StartsWith("line "));
                var cut = long.Parse(small.Split('\n').Single(line => line.EndsWith(" lines cut …")).Split(' ')[1].Replace(",", ""));
                Assert.AreEqual(100_000, kept + cut);
            });
    }

    [Test]
    public async Task Verify_one_line_longer_than_the_tail_keeps_its_end()
    {
        await Scenario()
            .Step("One huge line", context =>
            {
                var capture = new LogCapture();
                capture.Append(LogLevel.Information, new string('a', 100_000) + "END");

                var text = capture.ToText(true, "x")!;

                StringAssert.EndsWith(text, "aaaEND");
                Assert.IsTrue(text.Length <= LogCapture.LargeTailChars + 100);
            });
    }
}
