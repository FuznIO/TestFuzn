using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Logging;
using Microsoft.Extensions.Logging;

namespace Fuzn.TestFuzn.Tests.Logging;

[TestClass]
[Tags("unit")]
public class ParallelLogTests : Test
{
    [Test]
    public async Task Verify_parallel_tests_with_parallel_scenarios_each_keep_only_their_own_lines()
    {
        await Scenario()
            .Step("8 tests at once, each with 4 scenarios of 500 lines, and lines that belong to no test", async context =>
            {
                var directory = Path.Combine(Path.GetTempPath(), "testfuzn-parallel-log-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(directory);
                var runLog = new LogCapture();
                var captures = new LogCapture[8];

                try
                {
                    using (var provider = new FileLoggerProvider(new FileSystem(), Path.Combine(directory, "TestFuzn_Log.log"), runLog))
                    {
                        var logger = provider.CreateLogger("TestFuzn");

                        async Task RunTest(int index)
                        {
                            var capture = new LogCapture("Test" + index);
                            captures[index] = capture;
                            LogCapture.SetCurrent(capture);
                            await Task.Yield();

                            var scenarios = Enumerable.Range(0, 4).Select(scenario => Task.Run(async () =>
                            {
                                for (var line = 0; line < 500; line++)
                                {
                                    logger.LogInformation("Test{Index} scenario {Scenario} line {Line}", index, scenario, line);
                                    if (line % 50 == 0)
                                        await Task.Yield();
                                }
                            }));
                            await Task.WhenAll(scenarios);
                        }

                        var noTest = Task.Run(() =>
                        {
                            LogCapture.SetCurrent(null);
                            for (var line = 0; line < 1000; line++)
                                logger.LogInformation("No test line {Line}", line);
                        });

                        await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Run(() => RunTest(index))).Append(noTest));
                    }

                    for (var index = 0; index < 8; index++)
                    {
                        Assert.AreEqual(2000, captures[index].Lines, $"Test{index}");
                        var lines = captures[index].ToText(true, "x")!.Split('\n').Skip(1).Where(line => !line.StartsWith("…")).ToList();
                        Assert.IsTrue(lines.Count > 0);
                        Assert.IsTrue(lines.All(line => line.Contains($"[Test{index}]") && line.Contains($"Test{index} scenario")), $"Test{index} has a line of another test.");
                    }

                    Assert.AreEqual(1000, runLog.Lines);
                    var fileLines = File.ReadAllLines(Path.Combine(directory, "TestFuzn_Log.log"));
                    Assert.AreEqual(8 * 2000 + 1000 + 1, fileLines.Length);
                }
                finally
                {
                    Directory.Delete(directory, true);
                }
            });
    }
}
