using System.Text;
using System.Text.RegularExpressions;
using Fuzn.TestFuzn.Contracts.Adapters;

using Fuzn.TestFuzn.Internals.AppConfiguration;

using Fuzn.TestFuzn.Internals.Cluster;

using Fuzn.TestFuzn.Internals.Cluster.LoadChild;

using Fuzn.TestFuzn.Internals.Terminal;

using System.Reflection;

using System.Text;

namespace Fuzn.TestFuzn.Runner;

internal class TestFuznRunnerCore

{

    internal const string Command = "load";
    internal const string ListCommand = "list";

    internal const string NoTestNameUsage = "load runs one test: load <test name>. load list prints the names.";

    internal static readonly string[] HelpArguments = ["--help", "-h", "-?"];

    internal static readonly string[] HelpLines =
    [
        "Load run: runs one load test, with live output in the terminal.",
        "",
        "Usage:",
        "  <test exe> load <test name> [options]",
        "  <test exe> load list [text]",
        "  dotnet run --project <test project> -- load <test name> [options]",
        "",
        "  <test name>                     The test's full name, e.g. MyTests.Checkout.Peak, or a part",
        "                                  of it that matches one test, e.g. Peak. * matches any text.",
        "                                  No name, or a part that matches more tests: a terminal shows",
        "                                  a menu to pick the test from.",
        "  list [text]                     Print the full name of every test, or of the tests that match.",
        "",
        "Options:",
        "  --mode=<mode>                   Where the load runs and what goes to Cockpit. See Modes.",
        "                                  Without it, a terminal shows a menu to pick the mode from.",
        "  --target-environment=<name>     The system under test, e.g. dev, staging.",
        "  --execution-environment=<name>  Where the tests run, e.g. local, ci.",
        "  --tags-filter-include=<a,b>     Run only tests with all of these tags.",
        "  --tags-filter-exclude=<a,b>     Skip tests with any of these tags.",
        "  --results-directory=<path>      Where result folders go.",
        "  --keep-last-n-runs=<n>          How many old result folders to keep.",
        "  --cockpit-url=<url>             Cockpit's address.",
        "  --cockpit-api-key=<key>         A project API key from Cockpit.",
        "  --cockpit-suite=<key>           The key of the Cockpit suite that gets the results.",
        "  --cockpit-send-results          Send the report to Cockpit after a test run. A load run uses --mode.",
        "  --cluster-pool=<name>           The worker pool.",
        "  --cluster-workers=<n>           How many workers run the load.",
        "  --cluster-package-path=<path>   A published build to send to the workers.",
        "  --help, -h, -?                  Show this help.",
        "",
        "Modes:",
        .. RunMode.TableLines(),
        "",
        "Test runs is the run history in Cockpit. A run that is not added stays on the live page in Cockpit,",
        "where Add to Test runs keeps it. The cluster modes need a worker in the pool.",
        "",
        "--mode exists only here, on the command line. Every other option is also a",
        "variable and an appsettings key, e.g. --cockpit-url is TESTFUZN_COCKPIT_URL and",
        "TestFuzn:Cockpit:Url. An option wins, then a variable, then appsettings",
        "(appsettings.node-<node name>.json wins over the other files). Values take '=': --cluster-pool=<name>.",
        "",
        "Without load, the MSTest runner runs the tests: dotnet test, Test Explorer, or <test exe>.",
        "They take the same options, but not --mode; dotnet test --help lists them."
    ];

    internal const string TestSkippedMessage = "Test skipped.";

    internal const string RunStoppedMessage = "Run stopped (OperationCanceledException): the run was cancelled by Ctrl+C or the quit key before it completed.";

    private const string TestSkippedMarkup = "[" + LiveDashboardLayout.WarningStyle + "]" + TestSkippedMessage + "[/]";

    private const string RunStoppedMarkup = "[" + LiveDashboardLayout.WarningStyle + "]" + RunStoppedMessage + "[/]";

    private readonly ILiveViewHost _liveViewHost;

    private readonly DiscoverTests _discoverTests;

    public TestFuznRunnerCore()

        : this(new ConsoleLiveViewHost())

    {

    }

    internal TestFuznRunnerCore(ILiveViewHost liveViewHost)

        : this(liveViewHost, new DiscoverTests())

    {

    }

    internal TestFuznRunnerCore(ILiveViewHost liveViewHost, DiscoverTests discoverTests)

    {

        if (liveViewHost == null)

            throw new ArgumentNullException(nameof(liveViewHost), "Live view host cannot be null.");

        if (discoverTests == null)

            throw new ArgumentNullException(nameof(discoverTests), "Test discovery cannot be null.");

        _liveViewHost = liveViewHost;

        _discoverTests = discoverTests;

    }

    public async Task<int> Run<TStartup>(Assembly testAssembly,
        string[] args, Func<ITestFrameworkAdapter> testFrameworkInstanceCreator)
        where TStartup : IStartup, new()
    {
        var parsedArgs = new ArgumentsParser().Parse(args);

        Console.OutputEncoding = Encoding.UTF8;

        if (parsedArgs.TryGetValue(LoadChildProtocol.RunArgument, out var runFilePath))
            return await RunLoadChild<TStartup>(runFilePath, args, _discoverTests.GetTests(testAssembly), testFrameworkInstanceCreator);

        if (parsedArgs.TryGetValue(LoadChildProtocol.ControllerArgument, out var controllerFilePath))
            return await RunController<TStartup>(controllerFilePath, args, _discoverTests.GetTests(testAssembly), testFrameworkInstanceCreator);

        var commandArgs = args.Length > 0 && args[0].Equals(Command, StringComparison.OrdinalIgnoreCase) ? args.Skip(1).ToArray() : args;

        if (IsHelpRequested(commandArgs))
            return WriteThroughAdapter(testFrameworkInstanceCreator, HelpLines.Select(MarkupParser.Escape), 0);

        var tests = _discoverTests.GetTests(testAssembly);
        var names = commandArgs.Where(arg => !arg.StartsWith('-')).ToList();

        if (names.Count is 1 or 2 && names[0].Equals(ListCommand, StringComparison.OrdinalIgnoreCase))
        {
            var text = names.Count == 2 ? names[1] : null;
            var listed = (text == null ? tests : Match(tests, text)).Select(t => t.Name).Order(StringComparer.Ordinal).ToList();
            if (!_liveViewHost.DetectCapabilities().SupportsLiveView)
                return WriteThroughAdapter(testFrameworkInstanceCreator, listed.Select(MarkupParser.Escape), 0);

            var count = listed.Count == 1 ? "1 test" : $"{listed.Count} tests";
            return WriteThroughAdapter(testFrameworkInstanceCreator, listed.Select(name => ListLineMarkup(name, text)).Append("[" + ListGroupColor + "]" + count + "[/]"), 0);
        }

        if (names.Count > 1)
            return WriteThroughAdapter(testFrameworkInstanceCreator, ["[" + BrandColors.FailStyle + "]" + MarkupParser.Escape(NoTestNameUsage) + "[/]"], 1);

        var matches = tests;
        if (names.Count == 1)
        {
            matches = tests.Where(t => t.Name == names[0]).ToList();
            if (matches.Count == 0)
                matches = tests.Where(t => t.Name.EndsWith("." + names[0], StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count != 1)
                matches = Match(tests, names[0]);
            if (matches.Count == 0)
                return WriteThroughAdapter(testFrameworkInstanceCreator, ["[" + BrandColors.FailStyle + "]" + MarkupParser.Escape($"No test matches '{names[0]}'. load list prints the full name of every test.") + "[/]"], 1);
        }

        var testInfo = names.Count == 1 && matches.Count == 1 ? matches[0] : null;
        if (testInfo == null && !_liveViewHost.DetectCapabilities().SupportsLiveView)
        {
            if (names.Count == 0)
                return WriteThroughAdapter(testFrameworkInstanceCreator, ["[" + BrandColors.FailStyle + "]" + MarkupParser.Escape(NoTestNameUsage) + "[/]"], 1);

            return WriteThroughAdapter(testFrameworkInstanceCreator,
                new[] { "[" + BrandColors.FailStyle + "]" + MarkupParser.Escape($"'{names[0]}' matches {matches.Count} tests. Use more of the name:") + "[/]" }
                    .Concat(matches.Select(t => "  " + MarkupParser.Escape(t.Name)).Order(StringComparer.Ordinal)), 1);
        }

        var environment = new EnvironmentWrapper();
        var settings = SettingsReader.Load(new ArgumentsParser().Parse(commandArgs), environment, new ConfigurationLoader(), environment.GetMachineName()).Reader;
        RunMode? mode;
        try
        {
            mode = settings.GetMode();
        }
        catch (InvalidOperationException ex)
        {
            return WriteThroughAdapter(testFrameworkInstanceCreator, ex.Message.Split(Environment.NewLine).Select(line => "[" + BrandColors.FailStyle + "]" + MarkupParser.Escape(line) + "[/]"), 1);
        }

        var pickMode = mode == null && _liveViewHost.DetectCapabilities().SupportsLiveView;
        if (mode == null)
        {
            mode = RunMode.Local;
            commandArgs = commandArgs.Append($"--{Settings.ModeOption}={mode.Name}").ToArray();
        }

        // The remote client runs no suite or class hooks: the workers run them.
        ClusterSessionInfo? cluster = null;
        if (mode.IsCluster)
            cluster = new ClusterSessionInfo { SkipSuiteHooks = true };

        var menuTests = matches.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
        return await RunWithAdapter(testFrameworkInstanceCreator, async adapter =>
        {
            var menu = new TestSelectionMenu(_liveViewHost);
            var selected = testInfo ?? await menu.SelectTest(menuTests, adapter.CancellationToken);
            if (selected == null)
                return;

            if (pickMode)
            {
                var picked = await menu.SelectMode(selected.Name, mode, adapter.CancellationToken);
                if (picked == null)
                    return;

                if (picked != mode)
                {
                    commandArgs = commandArgs.Where(arg => !arg.StartsWith($"--{Settings.ModeOption}=", StringComparison.OrdinalIgnoreCase))
                        .Append($"--{Settings.ModeOption}={picked.Name}").ToArray();
                    cluster = picked.IsCluster ? new ClusterSessionInfo { SkipSuiteHooks = true } : null;
                }
            }

            await new TestFuznTestRunner(_liveViewHost).RunTest<TStartup>(commandArgs, adapter, selected, cluster);
        });
    }

    // Started by a worker app: runs this worker's part of the load and reports through status.json.

    private async Task<int> RunLoadChild<TStartup>(string runFilePath, string[] args, List<DiscoveredTest> tests,

        Func<ITestFrameworkAdapter> testFrameworkInstanceCreator)

        where TStartup : IStartup, new()

    {

        using var coordinator = LoadChildCoordinator.FromRunFile(runFilePath, Console.In);

        coordinator.Start();

        var settings = coordinator.Settings;

        var cluster = new ClusterSessionInfo

        {

            Role = ClusterRole.LoadChild,

            RunId = settings.RunId,

            WorkerIndex = settings.WorkerIndex,

            WorkerCount = settings.WorkerCount,

            Seed = settings.Seed,

            LoadChild = coordinator

        };

        if (settings.OnceData != null)

        {

            foreach (var onceData in settings.OnceData)

                cluster.OnceData[onceData.Key] = onceData.Value.GetRawText();

        }

        Exception? failure = null;

        var exitCode = await RunWithAdapter(testFrameworkInstanceCreator, async adapter =>

        {

            try

            {

                var testInfo = FindTest(tests, settings.TestName);

                await new TestFuznTestRunner(_liveViewHost).RunTest<TStartup>(WithTargetEnvironment(args, settings.TargetEnvironment), adapter, testInfo, cluster);

            }

            catch (Exception ex)

            {

                failure = ex;

                throw;

            }

        });

        coordinator.Finish(failure);

        return exitCode;

    }

    // Started by a worker app: coordinates the load workers. The cluster package reads the rest of controller.json.

    private async Task<int> RunController<TStartup>(string controllerFilePath, string[] args, List<DiscoveredTest> tests,

        Func<ITestFrameworkAdapter> testFrameworkInstanceCreator)

        where TStartup : IStartup, new()

    {

        if (!File.Exists(controllerFilePath))

        {

            Console.WriteLine($"The controller file '{controllerFilePath}' does not exist.");

            return 1;

        }

        var settings = ClusterJson.Deserialize<ControllerLaunchSettings>(File.ReadAllText(controllerFilePath));

        var cluster = new ClusterSessionInfo

        {

            Role = ClusterRole.Controller,

            SkipSuiteHooks = true,

            RunId = settings.RunId,

            WorkerCount = Math.Max(1, settings.Workers)

        };

        return await RunWithAdapter(testFrameworkInstanceCreator, adapter =>

            new TestFuznTestRunner(_liveViewHost).RunTest<TStartup>(WithTargetEnvironment(args, settings.TargetEnvironment), adapter, FindTest(tests, settings.TestName), cluster));

    }

    private static DiscoveredTest FindTest(List<DiscoveredTest> tests, string testName)

    {

        var testInfo = tests.SingleOrDefault(t => t.Name == testName);

        if (testInfo == null)

            throw new InvalidOperationException($"Test '{testName}' was not found in the uploaded build.");

        return testInfo;

    }

    // The target environment belongs to the run, so it comes from the run's settings, not the worker machine.

    private static string[] WithTargetEnvironment(string[] args, string? targetEnvironment)

    {

        if (string.IsNullOrEmpty(targetEnvironment))

            return args;

        return args.Append("--" + Settings.TargetEnvironment.Option + "=" + targetEnvironment).ToArray();

    }

    private async Task<int> RunWithAdapter(Func<ITestFrameworkAdapter> testFrameworkInstanceCreator, Func<ITestFrameworkAdapter, Task> run)

    {

        var adapter = testFrameworkInstanceCreator();

        try

        {

            await run(adapter);

            return 0;

        }

        catch (Exception ex) when (IsScenarioRunModeIgnore(ex))

        {

            adapter.WriteMarkup(TestSkippedMarkup);

            return 0;

        }

        catch (Exception ex)

        {

            WriteRunFailure(ex);

            return 1;

        }

        finally

        {

            if (adapter is IDisposable disposable)

                disposable.Dispose();

        }

    }

    private void WriteRunFailure(Exception exception)

    {

        var capabilities = _liveViewHost.DetectCapabilities();

        var terminalWriter = _liveViewHost.CreateTerminalWriter();

        if (terminalWriter == null)

            throw new InvalidOperationException("The live view host returned no terminal writer.");

        if (IsRunCancellation(exception))

        {

            terminalWriter.Write(MarkupText.RenderTruncated(RunStoppedMarkup, int.MaxValue, capabilities.ColorMode).Text + Environment.NewLine);

            return;

        }

        ExceptionRenderer.Write(terminalWriter, exception, capabilities.ColorMode);

    }

    internal static bool IsRunCancellation(Exception exception)

    {

        if (exception == null)

            throw new ArgumentNullException(nameof(exception), "Exception cannot be null.");

        return exception.GetType() == typeof(OperationCanceledException)

            && ((OperationCanceledException)exception).CancellationToken.IsCancellationRequested;

    }

    // Everything else is the MSTest runner's, whatever flags it has.
    internal static bool IsTestFuznRunner(string[] args)
    {
        if (args == null)
            throw new ArgumentNullException(nameof(args), "Command-line arguments cannot be null.");

        if (args.Length > 0 && args[0].Equals(Command, StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var arg in args)
        {
            if (!arg.StartsWith("--"))
                continue;

            var name = arg.Substring(2).Split('=', 2)[0];
            if (name.Equals(LoadChildProtocol.RunArgument, StringComparison.OrdinalIgnoreCase)
                || name.Equals(LoadChildProtocol.ControllerArgument, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    internal static bool IsHelpRequested(string[] args)

    {

        return args.Any(arg => HelpArguments.Contains(arg, StringComparer.OrdinalIgnoreCase));

    }

    internal const string ListGroupColor = "#999999";

    internal static string ListLineMarkup(string name, string? text)
    {
        var methodStart = name.LastIndexOf('.') + 1;
        var matchStart = -1;
        var matchEnd = -1;
        if (!string.IsNullOrEmpty(text) && !text.Contains('*'))
        {
            matchStart = name.IndexOf(text, StringComparison.OrdinalIgnoreCase);
            if (matchStart >= 0)
                matchEnd = matchStart + text.Length;
        }

        var markup = new StringBuilder();
        var position = 0;
        while (position < name.Length)
        {
            var dim = position < methodStart;
            var underline = position >= matchStart && position < matchEnd;
            var end = position + 1;
            while (end < name.Length && end < methodStart == dim && (end >= matchStart && end < matchEnd) == underline)
                end++;

            var part = MarkupParser.Escape(name.Substring(position, end - position));
            var style = dim && underline ? ListGroupColor + " underline" : dim ? ListGroupColor : underline ? "underline" : "";
            markup.Append(style.Length == 0 ? part : "[" + style + "]" + part + "[/]");
            position = end;
        }

        return markup.ToString();
    }

    internal static List<DiscoveredTest> Match(IEnumerable<DiscoveredTest> tests, string text)
    {
        var pattern = text.Contains('*')
            ? "^" + string.Join(".*", text.Split('*').Select(Regex.Escape)) + "$"
            : Regex.Escape(text);
        return tests.Where(t => Regex.IsMatch(t.Name, pattern, RegexOptions.IgnoreCase)).ToList();
    }

    private static int WriteThroughAdapter(Func<ITestFrameworkAdapter> testFrameworkInstanceCreator, IEnumerable<string> markupLines, int exitCode)

    {

        var adapter = testFrameworkInstanceCreator();

        try

        {

            foreach (var line in markupLines)

                adapter.WriteMarkup(line);

            return exitCode;

        }

        finally

        {

            if (adapter is IDisposable disposable)

                disposable.Dispose();

        }

    }

    private static bool IsScenarioRunModeIgnore(Exception ex)

    {

        if (ex is ScenarioRunModeIgnoreException)

            return true;

        if (ex is TargetInvocationException invocationException && invocationException.InnerException is ScenarioRunModeIgnoreException)

            return true;

        return false;

    }

}
