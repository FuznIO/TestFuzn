using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Terminal;
using Fuzn.TestFuzn.Runner;
using Fuzn.TestFuzn.Tests.Terminal;

namespace Fuzn.TestFuzn.Tests.Runner;

[TestClass]
[Tags("integration")]
public class TestFuznRunnerCoreTests : Test
{
    private static readonly string UsageEvent = FakeTestFrameworkAdapter.MarkupEventPrefix + "[#dc2626]" + TestFuznRunnerCore.NoTestNameUsage + "[/]";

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
            .Step("load --help, -h and -? exit 0 and write every help line through the adapter, and nothing else", async context =>
            {
                foreach (var helpArgument in new[] { "--help", "-h", "-?", "--HELP" })
                {
                    var events = new List<string>();
                    var exitCode = await new TestFuznRunnerCore().Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", helpArgument }, () => new FakeTestFrameworkAdapter(events));

                    Assert.AreEqual(0, exitCode);
                    CollectionAssert.AreEqual(TestFuznRunnerCore.HelpLines.Select(line => FakeTestFrameworkAdapter.MarkupEventPrefix + MarkupParser.Escape(line)).ToList(), events);
                }
            })
            .Step("The help names the commands and every option the runner reads", context =>
            {
                var help = string.Join(Environment.NewLine, TestFuznRunnerCore.HelpLines);
                foreach (var argument in new[] { "load <test name>", "load list", "--mode=<mode>", "cluster-save-detach", "--cockpit-send-results ", "--target-environment=", "--execution-environment=", "--keep-last-n-runs=", "dotnet test --help" })
                    Assert.Contains(argument, help);
                foreach (var removed in new[] { "--runner", "--test-name", "testfuzn <", "picker", "--cockpit-open-browser", "COCKPIT_ENABLED", "Cockpit:Enabled", "--cockpit ", "--cluster " })
                    Assert.DoesNotContain(removed, help);
                foreach (var setting in Settings.All)
                    Assert.Contains("--" + setting.Option, help);
            });
    }

    [Test]
    public async Task Verify_the_first_word_load_picks_the_runner()
    {
        await Scenario()
            .Step("load as the first word, in any case, gets the load runner, and so do the worker flags", context =>
            {
                foreach (var args in new[] { new[] { "load", "A.B" }, new[] { "Load", "list" }, new[] { "load" }, new[] { "--cluster-run=run.json" }, new[] { "--cluster-controller=c.json" } })
                    Assert.IsTrue(TestFuznRunnerCore.IsTestFuznRunner(args), string.Join(" ", args));
            })
            .Step("Everything else is MSTest: no arguments, TestFuzn settings, help, a test host, the old word testfuzn, and load later on", context =>
            {
                foreach (var args in new[]
                {
                    Array.Empty<string>(),
                    new[] { "--target-environment=dev" },
                    new[] { "--mode=cluster" },
                    new[] { "testfuzn", "A.B" },
                    new[] { "--help" },
                    new[] { "--filter", "Name~X" },
                    new[] { "--results-directory=out" },
                    new[] { "--server", "dotnettestcli", "--dotnet-test-pipe", "x" },
                    new[] { "--mode=cluster", "load" }
                })
                    Assert.IsFalse(TestFuznRunnerCore.IsTestFuznRunner(args), string.Join(" ", args));
            });
    }

    [Test]
    public async Task Verify_list_prints_every_test_by_its_full_name()
    {
        await Scenario()
            .Step("Without a terminal, load list writes only the full names, in order, and exits 0", async context =>
            {
                var events = new List<string>();
                var core = new TestFuznRunnerCore(RedirectedHost(), new FakeDiscoverTests("B.Tests.Second", "A.Tests.First"));

                var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "list" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(0, exitCode);
                CollectionAssert.AreEqual(new[] { "A.Tests.First", "B.Tests.Second" }.Select(name => FakeTestFrameworkAdapter.MarkupEventPrefix + name).ToList(), events);
            })
            .Step("In a terminal, the namespace and class are light gray, the match is underlined, and a count ends the list", async context =>
            {
                var events = new List<string>();
                var core = new TestFuznRunnerCore(LiveHost(), new FakeDiscoverTests("B.Tests.Second", "A.Tests.First"));

                var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "list", "tests.f" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(0, exitCode);
                CollectionAssert.AreEqual(new[] { "[#999999]A.[/][#999999 underline]Tests.[/][underline]F[/]irst", "[#999999]1 test[/]" }.Select(line => FakeTestFrameworkAdapter.MarkupEventPrefix + line).ToList(), events);
                Assert.AreEqual("[#999999]A.Tests.[/]First", TestFuznRunnerCore.ListLineMarkup("A.Tests.First", "A.Check*"));
                Assert.AreEqual("[#999999]A.Tests.[/]First", TestFuznRunnerCore.ListLineMarkup("A.Tests.First", null));
            });
    }

    [Test]
    public async Task Verify_list_and_the_test_name_take_a_part_of_the_name()
    {
        await Scenario()
            .Step("load list <text> prints the tests that contain the text, in any case", async context =>
            {
                var events = new List<string>();
                var core = new TestFuznRunnerCore(RedirectedHost(), new FakeDiscoverTests("B.Checkout.Peak", "A.Checkout.Warmup", "A.Search.Peak"));

                var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "list", "checkout" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(0, exitCode);
                CollectionAssert.AreEqual(new[] { "A.Checkout.Warmup", "B.Checkout.Peak" }.Select(name => FakeTestFrameworkAdapter.MarkupEventPrefix + name).ToList(), events);
            })
            .Step("* matches any text, and the pattern must match the whole name", context =>
            {
                var tests = new[] { "A.Checkout.Peak", "A.Checkout.Warmup", "A.Search.Peak" }.Select(FakeDiscoverTests.Test).ToList();

                CollectionAssert.AreEqual(new[] { "A.Checkout.Peak", "A.Search.Peak" }, TestFuznRunnerCore.Match(tests, "*peak").Select(t => t.Name).ToList());
                CollectionAssert.AreEqual(new[] { "A.Checkout.Peak" }, TestFuznRunnerCore.Match(tests, "A.Check*Peak").Select(t => t.Name).ToList());
                Assert.IsEmpty(TestFuznRunnerCore.Match(tests, "Check*Peak"));
                Assert.IsEmpty(TestFuznRunnerCore.Match(tests, "A.(Search)"));
            })
            .Step("Without a terminal, a part that matches more than one test runs nothing and lists the matches", async context =>
            {
                var host = RedirectedHost();
                var events = new List<string>();
                var core = new TestFuznRunnerCore(host, new FakeDiscoverTests("A.Checkout.Peak", "A.Search.Peak"));

                var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "Peak" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.HasCount(3, events);
                Assert.Contains("'Peak' matches 2 tests. Use more of the name:", events[0]);
                Assert.AreEqual(FakeTestFrameworkAdapter.MarkupEventPrefix + "  A.Checkout.Peak", events[1]);
                Assert.AreEqual(FakeTestFrameworkAdapter.MarkupEventPrefix + "  A.Search.Peak", events[2]);
                Assert.IsEmpty(host.Writer.Writes);
            })
            .Step("In a terminal, no name or a part that matches more tests opens the menu; Esc quits with exit 0 and runs nothing", async context =>
            {
                foreach (var args in new[] { new[] { "load" }, new[] { "load", "Peak" } })
                {
                    var host = LiveHost();
                    host.Reader.Press(ConsoleKey.Escape);
                    var events = new List<string>();
                    var core = new TestFuznRunnerCore(host, new FakeDiscoverTests("A.Checkout.Peak", "A.Search.Peak"));

                    var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, args, () => new FakeTestFrameworkAdapter(events));

                    Assert.AreEqual(0, exitCode, string.Join(" ", args));
                    Assert.IsEmpty(events);
                    Assert.AreEqual(AnsiCodes.EnterAlternateScreen + AnsiCodes.HideCursor + AnsiCodes.DisableAutoWrap, host.Writer.Writes[0]);
                }
            })
            .Step("In a terminal without --mode, a mode menu opens after the test; Esc quits with exit 0 and runs nothing", async context =>
            {
                var host = LiveHost();
                host.Reader.Press(ConsoleKey.Escape);
                var events = new List<string>();

                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", FakeTestName }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(0, exitCode);
                Assert.IsEmpty(events);
                Assert.AreEqual(AnsiCodes.EnterAlternateScreen + AnsiCodes.HideCursor + AnsiCodes.DisableAutoWrap, host.Writer.Writes[0]);
                Assert.DoesNotContain(BannerTitleWrite, host.Writer.Writes);
            })
            .Step("Enter in the mode menu runs the test", async context =>
            {
                var host = LiveHost();
                host.Reader.Press(ConsoleKey.Enter);
                var events = new List<string>();

                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", FakeTestName }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.AreEqual(AnsiCodes.EnterAlternateScreen + AnsiCodes.HideCursor + AnsiCodes.DisableAutoWrap, host.Writer.Writes[0]);
                Assert.Contains(BannerTitleWrite, host.Writer.Writes);
            })
            .Step("A method name that only one test has wins over a part of other names", async context =>
            {
                var events = new List<string>();
                var core = new TestFuznRunnerCore(LiveHost(), new FakeDiscoverTests("A.Tests.Long", "A.Tests.LongTwo", "B.Tests.LongThree"));

                var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "long", "--mode=nope" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.IsFalse(events.Any(e => e.Contains("matches")));
                Assert.IsTrue(events.Any(e => e.Contains("nope")));
            })
            .Step("A full name wins over a part, also when it is part of another name", async context =>
            {
                var events = new List<string>();
                var core = new TestFuznRunnerCore(LiveHost(), new FakeDiscoverTests("A.Peak", "A.Peak2"));

                var exitCode = await core.Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "A.Peak", "--mode=nope" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.IsFalse(events.Any(e => e.Contains("matches")));
                Assert.IsTrue(events.Any(e => e.Contains("nope")));
            });
    }

    [Test]
    public async Task Verify_a_missing_or_unknown_test_name_is_an_invocation_error()
    {
        await Scenario()
            .Step("Without a terminal, load with no test name exits 1 with the usage, and nothing else", async context =>
            {
                foreach (var args in new[] { new[] { "load" }, new[] { "load", "--mode=local-cockpit" } })
                {
                    var events = new List<string>();
                    var exitCode = await CoreOverFakeTest(RedirectedHost()).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, args, () => new FakeTestFrameworkAdapter(events));

                    Assert.AreEqual(1, exitCode, string.Join(" ", args));
                    Assert.AreEqual(UsageEvent, Assert.ContainsSingle(events));
                }
            })
            .Step("Two test names is the same error", async context =>
            {
                var events = new List<string>();
                var exitCode = await CoreOverFakeTest(LiveHost()).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", FakeTestName, "Other.Test" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.AreEqual(UsageEvent, Assert.ContainsSingle(events));
            })
            .Step("An unknown name exits 1 and points to load list; no banner, the terminal is never asked for", async context =>
            {
                var host = LiveHost();
                var events = new List<string>();
                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "Does.Not.Exist" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                var error = Assert.ContainsSingle(events);
                Assert.Contains("No test matches 'Does.Not.Exist'. load list prints the full name of every test.", error);
                Assert.IsEmpty(host.Writer.Writes);
                Assert.AreEqual(0, host.DetectCapabilitiesCallCount);
                Assert.AreEqual(0, host.CreateTerminalWriterCallCount);
                Assert.AreEqual(0, host.CreateTerminalReaderCallCount);
            })
            .Step("A wrong --mode exits 1 and shows every mode", async context =>
            {
                var events = new List<string>();
                var exitCode = await CoreOverFakeTest(LiveHost()).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", FakeTestName, "--mode=live" }, () => new FakeTestFrameworkAdapter(events));

                Assert.AreEqual(1, exitCode);
                Assert.Contains("--mode is 'live'", events[0]);
                Assert.AreEqual(1 + RunMode.All.Length, events.Count);
                foreach (var mode in RunMode.All)
                    Assert.IsTrue(events.Any(line => line.Contains(mode.Name + " ")), mode.Name);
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

                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", FakeTestName, "--mode=local" }, () => new FakeTestFrameworkAdapter(events));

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

                var exitCode = await CoreOverFakeTest(host).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", FakeTestName }, () => new FakeTestFrameworkAdapter(events));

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

                await new TestFuznRunnerCore(host, discoverTests).Run<FakeStartup>(typeof(TestFuznRunnerCoreTests).Assembly, new[] { "load", "Does.Not.Exist" }, () => new FakeTestFrameworkAdapter(new List<string>()));

                var assembly = Assert.ContainsSingle(discoverTests.Assemblies);
                Assert.AreSame(typeof(TestFuznRunnerCoreTests).Assembly, assembly);
                Assert.ThrowsExactly<ArgumentNullException>(() => new TestFuznRunnerCore(host, null!));
            });
    }
}
