using Microsoft.Extensions.Configuration;

namespace Fuzn.TestFuzn.Internals;

internal sealed record Setting(string Option, string Variable, string Key, bool IsSwitch = false);

internal static class Settings
{
    public static readonly Setting TargetEnvironment = new("target-environment", "TESTFUZN_TARGET_ENVIRONMENT", "TestFuzn:TargetEnvironment");
    public static readonly Setting ExecutionEnvironment = new("execution-environment", "TESTFUZN_EXECUTION_ENVIRONMENT", "TestFuzn:ExecutionEnvironment");
    public static readonly Setting TagsFilterInclude = new("tags-filter-include", "TESTFUZN_TAGS_FILTER_INCLUDE", "TestFuzn:TagsFilterInclude");
    public static readonly Setting TagsFilterExclude = new("tags-filter-exclude", "TESTFUZN_TAGS_FILTER_EXCLUDE", "TestFuzn:TagsFilterExclude");
    public static readonly Setting ResultsDirectory = new("results-directory", "TESTFUZN_RESULTS_DIRECTORY", "TestFuzn:ResultsDirectory");
    public static readonly Setting KeepLastNRuns = new("keep-last-n-runs", "TESTFUZN_KEEP_LAST_N_RUNS", "TestFuzn:KeepLastNRuns");
    public static readonly Setting CockpitUrl = new("cockpit-url", "TESTFUZN_COCKPIT_URL", "TestFuzn:Cockpit:Url");
    public static readonly Setting CockpitApiKey = new("cockpit-api-key", "TESTFUZN_COCKPIT_API_KEY", "TestFuzn:Cockpit:ApiKey");
    public static readonly Setting CockpitSuite = new("cockpit-suite", "TESTFUZN_COCKPIT_SUITE", "TestFuzn:Cockpit:Suite");
    public static readonly Setting CockpitSendResults = new("cockpit-send-results", "TESTFUZN_COCKPIT_SEND_RESULTS", "TestFuzn:Cockpit:SendResults", IsSwitch: true);
    public static readonly Setting ClusterPool = new("cluster-pool", "TESTFUZN_CLUSTER_POOL", "TestFuzn:Cluster:Pool");
    public static readonly Setting ClusterWorkers = new("cluster-workers", "TESTFUZN_CLUSTER_WORKERS", "TestFuzn:Cluster:Workers");
    public static readonly Setting ClusterPackagePath = new("cluster-package-path", "TESTFUZN_CLUSTER_PACKAGE_PATH", "TestFuzn:Cluster:PackagePath");

    public static readonly Setting[] All =
    [
        TargetEnvironment, ExecutionEnvironment, TagsFilterInclude, TagsFilterExclude, ResultsDirectory, KeepLastNRuns,
        CockpitUrl, CockpitApiKey, CockpitSuite, CockpitSendResults,
        ClusterPool, ClusterWorkers, ClusterPackagePath
    ];

    public const string ModeOption = "mode";

    public const string ModeUsage = "--mode is for a load run. It runs one load test: load <test name> --mode=<mode>.";

    public static string WhereToSet(Setting setting)
    {
        return $"--{setting.Option}, {setting.Variable}, or {setting.Key} in appsettings";
    }
}

internal sealed class SettingsReader
{
    private readonly Dictionary<string, string>? _args;
    private readonly IEnvironmentWrapper _environment;
    private readonly IConfiguration? _configuration;

    public SettingsReader(Dictionary<string, string>? args, IEnvironmentWrapper environment, IConfiguration? configuration)
    {
        if (environment == null)
            throw new ArgumentNullException(nameof(environment), "Environment cannot be null.");

        _args = args;
        _environment = environment;
        _configuration = configuration;
    }

    public string? Get(Setting setting)
    {
        if (_args != null && _args.TryGetValue(setting.Option, out var option) && !string.IsNullOrWhiteSpace(option))
            return option.Trim();

        var variable = _environment.GetEnvironmentVariable(setting.Variable);
        if (!string.IsNullOrWhiteSpace(variable))
            return variable.Trim();

        if (_configuration == null)
            return null;

        var value = _configuration[setting.Key];
        if (!string.IsNullOrWhiteSpace(value))
            return value.Trim();

        // A JSON array, e.g. "TagsFilterInclude": ["smoke", "api"], reads as "smoke,api".
        var items = _configuration.GetSection(setting.Key).GetChildren()
            .Select(child => child.Value)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToList();
        if (items.Count == 0)
            return null;

        return string.Join(",", items);
    }

    public bool? GetSwitch(Setting setting)
    {
        var value = Get(setting);
        if (value == null)
            return null;
        if (bool.TryParse(value, out var on))
            return on;

        throw new InvalidOperationException($"--{setting.Option} takes true or false, it is '{value}' ({Settings.WhereToSet(setting)}).");
    }

    public RunMode? GetMode()
    {
        if (_args == null || !_args.TryGetValue(Settings.ModeOption, out var value))
            return null;

        return RunMode.Parse(value);
    }

    // The two environments pick which appsettings files load, so they come only from appsettings.json and the
    // node file. Then the whole chain loads.
    public static (SettingsReader Reader, IConfigurationRoot Configuration, string TargetEnvironment, string ExecutionEnvironment) Load(
        Dictionary<string, string>? args, IEnvironmentWrapper environment, AppConfiguration.IConfigurationLoader configurationLoader, string nodeName)
    {
        if (configurationLoader == null)
            throw new ArgumentNullException(nameof(configurationLoader), "Configuration loader cannot be null.");

        var early = new SettingsReader(args, environment, configurationLoader.LoadBaseAndNode(nodeName));
        var targetEnvironment = early.Get(Settings.TargetEnvironment);
        if (targetEnvironment == null)
            targetEnvironment = "";
        var executionEnvironment = early.Get(Settings.ExecutionEnvironment);
        if (executionEnvironment == null)
            executionEnvironment = "";

        var configuration = configurationLoader.LoadConfigRoot(executionEnvironment, targetEnvironment, nodeName);
        return (new SettingsReader(args, environment, configuration), configuration, targetEnvironment, executionEnvironment);
    }
}
