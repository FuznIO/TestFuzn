using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Terminal;
using Fuzn.TestFuzn.Runner;
using Fuzn.TestFuzn.Tests.Terminal;

namespace Fuzn.TestFuzn.Tests.Runner;

[TestClass]
[Tags("integration")]
public class TestFuznRunnerCoreTests : Test
{
    private static readonly string UsageEvent = FakeTestFrameworkAdapter.MarkupEventPrefix + "[red]" + TestFuznRunnerCore.NoTestNameUsage + "[/]";

    private const string EnterSequence = AnsiCodes.EnterAlternateScreen + AnsiCodes.HideCursor + AnsiCodes.DisableAutoWrap;

    private const string FakeTestName = "Fuzn.Shop.Tests.CheckoutTests.Verify_checkout";

    private static readonly string BannerTitleWrite = TestFuznTestRunner.RunningTestLabel + " " + FakeTestName + Environment.NewLine;

    private static readonly string RejectionHeadlineWrite = "Exception: Test class 'NotATestClass' must implement ITest interface." + Environment.NewLine;

    private static FakeLiveViewHost LiveHost()
    {
        var host = new FakeLiveViewHost(new TerminalCapabilities(isInteractive: true, supportsAnsi: true, colorMode: ColorMode.None));
        host.Writer.WindowWidth = 120;
        host.Writer.WindowHeight = 40;
        return host;
    }

    private static FakeLiveViewHost RedirectedHost()
    {
        return new FakeLiveViewHost(TerminalCapabilities.Resolve(isOutputRedirected: true, isInputRedirected: true, isVirtualTerminalEnabled: true, term: "xterm-256color", colorTerm: "truecolor", noColor: null));
    }

    private static TestFuznRunnerCore CoreOverFakeTest(FakeLiveViewHost host)
    {
        return new TestFuznRunnerCore(host, new FakeDiscoverTests(FakeTestName));
    }

    private static int AssertBannerThenRejection(FakeTerminalWriter writer, int bannerStart)
    {
        Assert.IsGreaterThan(bannerStart + StartupBanner.Height, writer.Writes.Count);
        Assert.AreEqual(BannerTitleWrite, writer.Writes[bannerStart]);

        var headline = bannerStart + StartupBanner.Height;
        Assert.AreEqual(RejectionHeadlineWrite, writer.Writes[headline]);
        Assert.IsGreaterThan(headline + 1, writer.Writes.Count);
        Assert.StartsWith("   at ", writer.Writes[headline + 1]);
        for (var index = headline; index < writer.Writes.Count; index++)
        {
            Assert.EndsWith(Environment.NewLine, writer.Writes[index]);
            Assert.DoesNotContain(AnsiCodes.Escape, writer.Writes[index]);
        }

        return headline;
    }

    [Test]
    public async Task Verify_help_lists_the_arguments_and_runs_nothing()
    {
        await Scenario()
            .Step("testfuzn --help, -h and -? exit 0 and write every help line through the adapter, and nothing else", async context =>
            {
                foreach (var helpArgument in new[] { "--help", "-h", "-?", "--HELP" })
                {
                    var events = new List<string>();
                    var exitCode = await new TestFuznRunnerCore().Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", helpArgument }, () => new FakeTestFrameworkAdapter(events));

                    Assert.AreEqual(0, exitCode);
                    CollectionAssert.AreEqual(TestFuznRunnerCore.HelpLines.Select(line => FakeTestFrameworkAdapter.MarkupEventPrefix + MarkupParser.Escape(line)).ToList(), events);
                }
            })
            .Step("The help names the commands and every option the runner reads", context =>
            {
                var help = string.Join(Environment.NewLine, TestFuznRunnerCore.HelpLines);
                foreach (var argument in new[] { "testfuzn <test name>", "testfuzn list", "--cockpit ", "--cluster ", "--cockpit-open-browser=", "--target-environment=", "--execution-environment=", "--keep-last-n-runs=", "dotnet test --help" })
                    Assert.Contains(argument, help);
                foreach (var removed in new[] { "--runner", "--test-name", "--mode", "picker" })
                    Assert.DoesNotContain(removed, help);
                foreach (var setting in Settings.All)
                    Assert.Contains("--" + setting.Flag, help);
            });
    }

    [Test]
    public async Task Verify_the_first_word_testfuzn_picks_the_runner()
    {
        await Scenario()
            .Step("testfuzn as the first word, in any case, gets the TestFuzn runner, and so do the worker flags", context =>
            {
                foreach (var args in new[] { new[] { "testfuzn", "A.B" }, new[] { "TestFuzn", "list" }, new[] { "testfuzn" }, new[] { "--cluster-run=run.json" }, new[] { "--cluster-controller=c.json" } })
                    Assert.IsTrue(TestFuznRunnerCore.IsTestFuznRunner(args), string.Join(" ", args));
            })
            .Step("Everything else is MSTest: no arguments, TestFuzn settings, help, a test host, and testfuzn later on", context =>
            {
                foreach (var args in new[]
                {
                    Array.Empty<string>(),
                    new[] { "--target-environment=dev" },
                    new[] { "--cockpit" },
                    new[] { "--cluster" },
                    new[] { "--help" },
                    new[] { "--filter", "Name~X" },
                    new[] { "--results-directory=out" },
                    new[] { "--server", "dotnettestcli", "--dotnet-test-pipe", "x" },
                    new[] { "--cockpit", "testfuzn" }
                })
                    Assert.IsFalse(TestFuznRunnerCore.IsTestFuznRunner(args), string.Join(" ", args));
            });
    }

    [Test]
    public async Task Verify_list_prints_every_test_by_its_full_name()
    {
        await Scenario()
            .Step("testfuzn list writes the full names in order and exits 0", async context =>
            {
                var events = new List<string>();
                var core = new TestFuznRunnerCore(LiveHost(), new FakeDiscoverTests("B.Tests.Second", "A.Tests.First"));

                var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", "list" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(0, exitCode);
                CollectionAssert.AreEqual(new[] { "A.Tests.First", "B.Tests.Second" }.Select(name => FakeTestFrameworkAdapter.MarkupEventPrefix + name).ToList(), events);
            });
    }

    [Test]
    public async Task Verify_a_missing_or_unknown_test_name_is_an_invocation_error()
    {
        await Scenario()
            .Step("testfuzn with no test name exits 1 with the usage, and nothing else", async context =>
            {
                foreach (var args in new[] { new[] { "testfuzn" }, new[] { "testfuzn", "--cockpit" } })
                {
                    var events = new List<string>();
                    var exitCode = await CoreOverFakeTest(LiveHost()).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, args, () => new FakeTestFrameworkAdapter(events));

                    Assert.AreEqual(1, exitCode, string.Join(" ", args));
                    Assert.AreEqual(UsageEvent, Assert.ContainsSingle(events));
                }
            })
            .Step("Two test names is the same error", async context =>
            {
                var events = new List<string>();
                var exitCode = await CoreOverFakeTest(LiveHost()).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", FakeTestName, "Other.Test" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.AreEqual(UsageEvent, Assert.ContainsSingle(events));
            })
            .Step("An unknown name exits 1 and points to testfuzn list; no banner, the terminal is never asked for", async context =>
            {
                var host = LiveHost();
                var events = new List<string>();
                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", "Does.Not.Exist" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                var error = Assert.ContainsSingle(events);
                Assert.Contains("Test 'Does.Not.Exist' not found. testfuzn list prints the full name of every test.", error);
                Assert.IsEmpty(host.Writer.Writes);
                Assert.AreEqual(0, host.DetectCapabilitiesCallCount);
                Assert.AreEqual(0, host.CreateTerminalWriterCallCount);
                Assert.AreEqual(0, host.CreateTerminalReaderCallCount);
            })
            .Step("A bad --cluster value exits 1 with the usage of the switch", async context =>
            {
                var events = new List<string>();
                var exitCode = await CoreOverFakeTest(LiveHost()).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", FakeTestName, "--cluster=maybe" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.Contains("--cluster takes true or false", Assert.ContainsSingle(events));
            });
    }

    [Test]
    public async Task Verify_the_startup_banner_is_written_once_the_test_is_resolved()
    {
        await Scenario()
            .Step("The banner is the only terminal output before the run starts: no alternate screen, no reader, no size read; the run then fails on its test class with exit 1, the failure after the banner", async context =>
            {
                var host = LiveHost();
                var events = new List<string>();
                var defaultSessionBefore = TestSession.Default;

                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", FakeTestName }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                AssertBannerThenRejection(host.Writer, 0);
                Assert.DoesNotContain(EnterSequence, host.Writer.Writes);
                Assert.IsEmpty(events);
                Assert.AreSame(defaultSessionBefore, TestSession.Default);
                Assert.AreEqual(2, host.DetectCapabilitiesCallCount);
                Assert.AreEqual(0, host.CreateTerminalReaderCallCount);
                Assert.AreEqual(0, host.Writer.WindowWidthReadCount);
                Assert.AreEqual(0, host.Writer.WindowHeightReadCount);
            })
            .Step("On a redirected terminal: the plain banner and the plain failure with no escape byte, no reader, no size read", async context =>
            {
                var host = RedirectedHost();
                var events = new List<string>();

                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", FakeTestName }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                AssertBannerThenRejection(host.Writer, 0);
                foreach (var write in host.Writer.Writes)
                    Assert.DoesNotContain(AnsiCodes.Escape, write);

                Assert.AreEqual(0, host.CreateTerminalReaderCallCount);
                Assert.AreEqual(0, host.Writer.WindowWidthReadCount);
                Assert.AreEqual(0, host.Writer.WindowHeightReadCount);
            })
            .Step("Discovery is asked for the given assembly, once", async context =>
            {
                var host = RedirectedHost();
                var discoverTests = new FakeDiscoverTests(FakeTestName);

                await new TestFuznRunnerCore(host, discoverTests).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "testfuzn", "Does.Not.Exist" }, () => new FakeTestFrameworkAdapter(new List<string>()));

                var assembly = Assert.ContainsSingle(discoverTests.Assemblies);
                Assert.AreSame(typeof(TestFuznRunnerCoreTests).Assembly, assembly);
                Assert.ThrowsExactly<ArgumentNullException>(() => new TestFuznRunnerCore(host, null!));
            });
    }
}
