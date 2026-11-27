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
    // The first word that picks this runner: MyTests.exe testfuzn <test name>.
    internal const string Command = "testfuzn";
    internal const string ListCommand = "list";

    internal const string NoTestNameUsage = "testfuzn runs one test: testfuzn <full test name>. testfuzn list prints the names.";

    internal static readonly string[] HelpArguments = ["--help", "-h", "-?"];

    internal static readonly string[] HelpLines =
    [
        "TestFuzn runner: runs one test, with live output in the terminal.",
        "",
        "Usage:",
        "  <test exe> testfuzn <test name> [options]",
        "  <test exe> testfuzn list",
        "  dotnet run --project <test project> -- testfuzn <test name> [options]",
        "",
        "  <test name>                     The test's full name, e.g. MyTests.Checkout.Peak.",
        "  list                            Print the full name of every test.",
        "",
        "Options:",
        "  --cockpit                       Send live data and, at the end, the report to Cockpit.",
        "  --cluster                       Run the load test on the workers, through Cockpit.",
        "  --target-environment=<name>     The system under test, e.g. dev, staging.",
        "  --execution-environment=<name>  Where the tests run, e.g. local, ci.",
        "  --tags-filter-include=<a,b>     Run only tests with all of these tags.",
        "  --tags-filter-exclude=<a,b>     Skip tests with any of these tags.",
        "  --results-directory=<path>      Where result folders go.",
        "  --keep-last-n-runs=<n>          How many old result folders to keep.",
        "  --cockpit-url=<url>             Cockpit's address.",
        "  --cockpit-api-key=<key>         A project API key from Cockpit.",
        "  --cockpit-suite=<name>          The Cockpit suite that gets the results.",
        "  --cockpit-source=<name>         The source in that suite, e.g. local or nightly.",
        "  --cockpit-open-browser=<bool>   Open the live page in the browser. Default true, never in CI.",
        "  --cluster-pool=<name>           The worker pool.",
        "  --cluster-workers=<n>           How many workers run the load.",
        "  --cluster-package-path=<path>   A published build to send to the workers.",
        "  --help, -h, -?                  Show this help.",
        "",
        "Every option is also a variable and an appsettings key, e.g. --cockpit-url is",
        "TESTFUZN_COCKPIT_URL and TestFuzn:Cockpit:Url; --cockpit is TESTFUZN_COCKPIT_ENABLED and",
        "TestFuzn:Cockpit:Enabled. A flag wins, then a variable, then appsettings",
        "(appsettings.node-<machine>.json wins over the other files). Values take '=': --cluster-pool=<name>.",
        "",
        "Without testfuzn, the MSTest runner runs the tests: dotnet test, Test Explorer, or <test exe>.",
        "They take the same options; dotnet test --help lists them."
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

        if (names.Count == 1 && names[0].Equals(ListCommand, StringComparison.OrdinalIgnoreCase))
            return WriteThroughAdapter(testFrameworkInstanceCreator, tests.Select(t => t.Name).Order(StringComparer.Ordinal).Select(MarkupParser.Escape), 0);

        if (names.Count != 1)
            return WriteThroughAdapter(testFrameworkInstanceCreator, ["[red]" + MarkupParser.Escape(NoTestNameUsage) + "[/]"], 1);

        var testInfo = tests.SingleOrDefault(t => t.Name == names[0]);
        if (testInfo == null)
            return WriteThroughAdapter(testFrameworkInstanceCreator, ["[red]" + MarkupParser.Escape($"Test '{names[0]}' not found. testfuzn list prints the full name of every test.") + "[/]"], 1);

        var environment = new EnvironmentWrapper();
        var settings = SettingsReader.Load(new ArgumentsParser().Parse(commandArgs), environment, new ConfigurationLoader(), environment.GetMachineName()).Reader;
        bool isCluster;
        try
        {
            isCluster = settings.GetSwitch(Settings.ClusterEnabled) ?? false;
        }
        catch (InvalidOperationException ex)
        {
            return WriteThroughAdapter(testFrameworkInstanceCreator, ["[red]" + MarkupParser.Escape(ex.Message) + "[/]"], 1);
        }

        // The remote client runs no suite or class hooks: the workers run them.
        ClusterSessionInfo? cluster = null;
        if (isCluster)
            cluster = new ClusterSessionInfo { SkipSuiteHooks = true };

        return await RunWithAdapter(testFrameworkInstanceCreator, adapter => new TestFuznTestRunner(_liveViewHost).RunTest<TStartup>(commandArgs, adapter, testInfo, cluster));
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

        return args.Append("--" + Settings.TargetEnvironment.Flag + "=" + targetEnvironment).ToArray();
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

    // The first word testfuzn picks this runner. A worker starts the exe with --cluster-run or --cluster-controller.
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
