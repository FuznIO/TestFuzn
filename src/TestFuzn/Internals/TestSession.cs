using Fuzn.TestFuzn.Contracts.Adapters;
using Fuzn.TestFuzn.Contracts.Reports;
using Fuzn.TestFuzn.Contracts.Sinks;
using Fuzn.TestFuzn.Internals.Cleanup;
using Fuzn.TestFuzn.Internals.Cluster;
using Fuzn.TestFuzn.Internals.Cockpit;
using Fuzn.TestFuzn.Internals.ConsoleOutput;
using Fuzn.TestFuzn.Internals.Execution;
using Fuzn.TestFuzn.Internals.Execution.Consumers;
using Fuzn.TestFuzn.Internals.Execution.Producers;
using Fuzn.TestFuzn.Internals.AppConfiguration;
using Fuzn.TestFuzn.Internals.Init;
using Fuzn.TestFuzn.Internals.InputData;
using Fuzn.TestFuzn.Internals.Logger;
using Fuzn.TestFuzn.Internals.Reports.EmbeddedResources;
using Fuzn.TestFuzn.Internals.Reports.Load;
using Fuzn.TestFuzn.Internals.Reports.Standard;
using Fuzn.TestFuzn.Internals.Results.Standard;
using Fuzn.TestFuzn.Internals.State;
using Microsoft.Extensions.DependencyInjection;

namespace Fuzn.TestFuzn.Internals;

internal class TestSession
{
    private const string MarkerFileName = ".testfuzn";
    private const int DefaultKeepLastNRuns = 10;

    private static readonly AsyncLocal<TestSession> _current = new();
    private static TestSession? _default;

    private IFileSystem? _fileSystem;
    private int _keepLastNRuns = DefaultKeepLastNRuns;

    internal static TestSession? Current
    {
        get => _current.Value ?? _default;
        set => _current.Value = value;
    }

    internal static TestSession? Default
    {
        get
        {
            return _default;
        }
        set
        {
            _default = value;
        }
    }

    internal bool IsInitializeGlobalExecuted { get; set; } = false;
    internal string TestsResultsDirectory { get; set; }
    internal TestFuznConfiguration Configuration { get; set; }
    internal bool LoadTestWasExecuted { get; set; } = false;
    internal ILogger Logger { get; set; }

    // The lines that belong to no test, e.g. from suite hooks. Each test keeps its own (TestRunner).
    internal LogCapture RunLog { get; } = new();

    // Where the full log is, for the first line of each short log.
    internal string FullLogLocation => $"{Path.Combine(TestsResultsDirectory, Logging.LoggerFactory.LogFileName)} on {NodeName}";
    internal string TestRunId { get; set; }
    internal DateTime TestRunStartTime { get; set; }
    internal DateTime TestRunEndTime { get; set; }
    internal TimeSpan SinkWriteFrequency { get; set; } = TimeSpan.FromSeconds(3);
    internal string NodeName { get; set; }
    internal StandardResultManager ResultManager { get; } = new();
    internal IStartup StartupInstance { get; set; }
    internal string Id { get; }
    internal System.Collections.Concurrent.ConcurrentDictionary<string, string> TestIds { get; } = new();

    internal IServiceProvider ServiceProvider { get; set; }

    internal ClusterSessionInfo Cluster { get; set; } = new();

    internal SettingsReader SettingValues { get; private set; }

    // --cockpit: the load test sends live data, and the report goes to Cockpit at the end.
    internal bool IsCockpitEnabled { get; private set; }

    // --cluster: the first load test runs on the workers.
    internal bool IsClusterEnabled { get; private set; }

    // The Cockpit settings, when --cockpit or --cluster is on.
    internal CockpitSettings? CockpitSettings { get; private set; }

    // Set with --cockpit, unless --cluster is on too.
    internal CockpitSink? LiveSink { get; private set; }

    private int _sentLoadTests;
    private int _livePageOpened;

    // --cockpit and --cluster send one load test per session.
    internal bool TryStartSentLoadTest() => Interlocked.Exchange(ref _sentLoadTests, 1) == 0;

    // The live page opens once per session, at the first load test.
    internal bool TryOpenLivePage() => Interlocked.Exchange(ref _livePageOpened, 1) == 0;

    internal TestSession(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }

    internal void EnsureInitialized(ITestFrameworkAdapter testFramework)
    {
        if (testFramework == null)
            throw new ArgumentNullException(nameof(testFramework), "Test framework adapter cannot be null.");

        if (!IsInitializeGlobalExecuted)
            testFramework.ThrowTestFuznIsNotInitializedException();
    }

    public async Task Init<TStartup>(
        ITestFrameworkAdapter testFramework,
        Dictionary<string, string>? args = null)
        where TStartup : IStartup, new()
    {
        var environmentWrapper = new EnvironmentWrapper();

        var fileSystem = new FileSystem();
        await Init<TStartup>(
            environmentWrapper,
            fileSystem,
            new ConfigurationLoader(),
            testFramework,
            args);
    }

    internal async Task Init<TStartup>(
        IEnvironmentWrapper environmentWrapper,
        IFileSystem fileSystem,
        IConfigurationLoader configurationLoader,
        ITestFrameworkAdapter testFramework,
        Dictionary<string, string>? args = null)
        where TStartup : IStartup, new()
    {
        StartupInstance = new TStartup();
        TestRunStartTime = DateTime.UtcNow;
        if (Cluster.RunId != null)
            TestRunId = Cluster.RunId;
        else
            TestRunId = $"{DateTime.Now:yyyy-MM-dd_HH-mm}__{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        if (args != null)
            Cluster.Args = new Dictionary<string, string>(args, StringComparer.OrdinalIgnoreCase);

        NodeName = environmentWrapper.GetMachineName();
        var (settings, configRoot, targetEnvironment, executionEnvironment) =
            SettingsReader.Load(args, environmentWrapper, configurationLoader, NodeName);
        SettingValues = settings;

        // A worker's controller and load children run their part of a cluster run, whatever the machine's settings.
        if (Cluster.Role == ClusterRole.None)
        {
            IsClusterEnabled = settings.GetSwitch(Settings.ClusterEnabled) ?? false;
            IsCockpitEnabled = settings.GetSwitch(Settings.CockpitEnabled) ?? false;
        }
        Cluster.RunLoadTestsOnCluster = IsClusterEnabled;

        var tagsFilterInclude = SplitList(settings.Get(Settings.TagsFilterInclude));
        var tagsFilterExclude = SplitList(settings.Get(Settings.TagsFilterExclude));

        var testAssemblyName = StartupInstance.GetType().Assembly.GetName().Name;

        var customResultsDirectory = settings.Get(Settings.ResultsDirectory);
        TestsResultsDirectory = !string.IsNullOrWhiteSpace(customResultsDirectory)
            ? Path.Combine(customResultsDirectory, testAssemblyName, $"{TestRunId}")
            : Path.Combine(testFramework.TestResultsDirectory, "TestFuznResults", testAssemblyName, $"{TestRunId}");
        if (Id != "default")
            TestsResultsDirectory = TestsResultsDirectory + "_" + Id;

        fileSystem.CreateDirectory(TestsResultsDirectory);
        await fileSystem.WriteAllTextAsync(Path.Combine(TestsResultsDirectory, MarkerFileName), "");

        _fileSystem = fileSystem;
        var keepLastNRunsValue = settings.Get(Settings.KeepLastNRuns);
        if (keepLastNRunsValue != null && int.TryParse(keepLastNRunsValue, out var parsed) && parsed >= 0)
            _keepLastNRuns = parsed;

        Logger = Internals.Logging.LoggerFactory.CreateLogger(fileSystem, TestsResultsDirectory, RunLog);
        Logger.LogInformation("Logging initialized");

        var configurationManager = new AppConfigurationManager(configRoot);

        var services = new ServiceCollection();
        AddServices(services, fileSystem, Logger, configurationManager);

        var configuration = new TestFuznConfiguration(services);
        configuration.AppConfiguration = configurationManager;
        configuration.SuiteName = testAssemblyName;
        configuration.TargetEnvironment = targetEnvironment;
        configuration.ExecutionEnvironment = executionEnvironment;
        configuration.TagsFilterInclude = tagsFilterInclude;
        configuration.TagsFilterExclude = tagsFilterExclude;
        StartupInstance.Configure(configuration);

        if (IsCockpitEnabled || IsClusterEnabled)
        {
            var cockpit = Cockpit.CockpitSettings.Load(settings);
            cockpit.ThrowIfMissing(IsClusterEnabled ? "--cluster" : "--cockpit");
            CockpitSettings = cockpit;
            if (!IsClusterEnabled)
            {
                LiveSink = new CockpitSink(cockpit);
                configuration.AddSinkPlugin(LiveSink);
            }
        }

        Configuration = configuration;

        // Build the service provider after all plugins have registered their services
        ServiceProvider = configuration.BuildServiceProvider();

        if (Cluster.LoadChild != null)
            Cluster.LoadChild.ResultsDirectory = TestsResultsDirectory;

        if (!Cluster.SkipSuiteHooks && StartupInstance is IBeforeSuite initGlobalInstance)
        {
            var context = ContextFactory.CreateContext(this, ServiceProvider, testFramework, null, "Init");
            await initGlobalInstance.BeforeSuite(context);
        }

        if (Cluster.SinksEnabled)
        {
            foreach (var plugin in ServiceProvider.GetServices<ISinkPlugin>())
                await plugin.InitSuite();
        }

        if (!Cluster.SkipSuiteHooks)
        {
            foreach (var plugin in Configuration.ContextPlugins)
                await plugin.InitSuite();
        }

        await EmbeddedResourceHelper.WriteEmbeddedResourceToFile(fileSystem, "Fuzn.TestFuzn.Internals.Reports.EmbeddedResources.Styles.testfuzn.css",
                                        Path.Combine(TestsResultsDirectory, "Data/Assets/styles/testfuzn.css"));

        await EmbeddedResourceHelper.WriteEmbeddedResourceToFile(fileSystem, "Fuzn.TestFuzn.Internals.Reports.EmbeddedResources.Scripts.testfuzn-charts.js",
                                        Path.Combine(TestsResultsDirectory, "Data/Assets/scripts/testfuzn-charts.js"));

        foreach (var logo in new[] { "testfuzn-logo.png", "testfuzn-logo-dark.png" })
            await EmbeddedResourceHelper.WriteEmbeddedResourceToFile(fileSystem, $"Fuzn.TestFuzn.Internals.Reports.EmbeddedResources.Images.{logo}",
                                        Path.Combine(TestsResultsDirectory, $"Data/Assets/images/{logo}"));

        IsInitializeGlobalExecuted = true;
    }

    private static List<string> SplitList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return [];

        return value.Split(',').Select(item => item.Trim()).Where(item => item.Length > 0).ToList();
    }

    private void AddServices(ServiceCollection services,
        IFileSystem fileSystem,
        ILogger logger,
        AppConfigurationManager configurationManager)
    {
        services.AddSingleton(this);
        services.AddSingleton<IFileSystem>(fileSystem);
        services.AddSingleton<ILogger>(logger);
        services.AddSingleton(new FileManager(fileSystem));
        services.AddSingleton(configurationManager);
        services.AddScoped<TestRunner>();
        services.AddScoped<TestExecutionState>();
        services.AddScoped<ConsoleWriter>();
        services.AddScoped<ConsoleManager>();
        services.AddScoped<InitManager>();
        services.AddScoped<InputDataFeeder>();
        services.AddScoped<ProducerManager>();
        services.AddScoped<ExecuteScenarioMessageHandler>();
        services.AddScoped<ConsumerManager>();
        services.AddScoped<ExecutionManager>();
        services.AddScoped<CleanupManager>();
        services.AddScoped<StandardReportManager>();
        services.AddScoped<LoadReportManager>();
        services.AddSingleton<IStandardReport, StandardXmlReportWriter>();
        services.AddSingleton<IStandardReport, StandardHtmlReportWriter>();
        services.AddScoped<ILoadReport, LoadHtmlReportWriter>();
        services.AddScoped<ILoadReport, LoadXmlReportWriter>();
    }

    public async Task Cleanup(ITestFrameworkAdapter testFramework)
    {
        if (StartupInstance == null)
            throw new InvalidOperationException("TestFuznIntegration has not been initialized. Please call TestFuznIntegration.InitSuite() before running tests.");

        if (!Cluster.SkipSuiteHooks && StartupInstance is IAfterSuite cleanupGlobalInstance)
        {
            await cleanupGlobalInstance.AfterSuite(ContextFactory.CreateContext(this, ServiceProvider, testFramework, null, "Cleanup"));
        }

        TestRunEndTime = DateTime.UtcNow;

        if (!IsInitializeGlobalExecuted)
            return;

        if (Cluster.ReportsEnabled)
        {
            NotRunTests.AddAsSkipped(ResultManager, StartupInstance.GetType().Assembly, Id);
            var standardReportManager = ServiceProvider.GetRequiredService<StandardReportManager>();
            await standardReportManager.WriteStandardReports(ResultManager);
        }

        if (!Cluster.SkipSuiteHooks)
        {
            foreach (var plugin in Configuration.ContextPlugins)
                await plugin.CleanupSuite();
        }

        if (Cluster.SinksEnabled)
        {
            foreach (var plugin in ServiceProvider.GetServices<ISinkPlugin>())
                await plugin.CleanupSuite();
        }

        if (Cluster.Role == ClusterRole.Controller)
            await Configuration.ClusterRuntime.AfterControllerSession(this);

        try
        {
            // With --cluster the controller sends the load test's report, so the session sends nothing.
            if (IsCockpitEnabled && !IsClusterEnabled && CockpitSettings != null)
                await Cockpit.ReportUploader.Upload(this, CockpitSettings, testFramework);
        }
        finally
        {
            CleanupOldRuns();
        }
    }

    private void CleanupOldRuns()
    {
        if (_fileSystem == null || _keepLastNRuns <= 0)
            return;

        var parentDirectory = Path.GetDirectoryName(TestsResultsDirectory);
        if (parentDirectory == null || !_fileSystem.DirectoryExists(parentDirectory))
            return;

        try
        {
            var runDirectories = _fileSystem.GetDirectories(parentDirectory)
                .Where(dir => _fileSystem.FileExists(Path.Combine(dir, MarkerFileName)))
                .OrderByDescending(dir => _fileSystem.GetDirectoryCreationTimeUtc(dir))
                .ToList();

            foreach (var dir in runDirectories.Skip(_keepLastNRuns))
            {
                try
                {
                    _fileSystem.DeleteDirectory(dir);
                    Logger?.LogInformation($"Cleaned up old test run: {Path.GetFileName(dir)}");
                }
                catch (Exception ex)
                {
                    Logger?.LogWarning($"Failed to clean up old test run '{Path.GetFileName(dir)}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Logger?.LogWarning($"Failed to enumerate test runs for cleanup: {ex.Message}");
        }
    }
}