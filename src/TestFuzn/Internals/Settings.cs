using Microsoft.Extensions.Configuration;

namespace Fuzn.TestFuzn.Internals;

// A switch (IsSwitch) is on with the bare flag (--cockpit) or true, off with false.
internal sealed record Setting(string Flag, string Variable, string Key, bool IsSwitch = false);

// Every TestFuzn setting, with its flag (--name=value), variable and appsettings key.
internal static class Settings
{
    public static readonly Setting TargetEnvironment = new("target-environment", "TESTFUZN_TARGET_ENVIRONMENT", "TestFuzn:TargetEnvironment");
    public static readonly Setting ExecutionEnvironment = new("execution-environment", "TESTFUZN_EXECUTION_ENVIRONMENT", "TestFuzn:ExecutionEnvironment");
    public static readonly Setting TagsFilterInclude = new("tags-filter-include", "TESTFUZN_TAGS_FILTER_INCLUDE", "TestFuzn:TagsFilterInclude");
    public static readonly Setting TagsFilterExclude = new("tags-filter-exclude", "TESTFUZN_TAGS_FILTER_EXCLUDE", "TestFuzn:TagsFilterExclude");
    public static readonly Setting ResultsDirectory = new("results-directory", "TESTFUZN_RESULTS_DIRECTORY", "TestFuzn:ResultsDirectory");
    public static readonly Setting KeepLastNRuns = new("keep-last-n-runs", "TESTFUZN_KEEP_LAST_N_RUNS", "TestFuzn:KeepLastNRuns");
    public static readonly Setting CockpitEnabled = new("cockpit", "TESTFUZN_COCKPIT_ENABLED", "TestFuzn:Cockpit:Enabled", IsSwitch: true);
    public static readonly Setting CockpitUrl = new("cockpit-url", "TESTFUZN_COCKPIT_URL", "TestFuzn:Cockpit:Url");
    public static readonly Setting CockpitApiKey = new("cockpit-api-key", "TESTFUZN_COCKPIT_API_KEY", "TestFuzn:Cockpit:ApiKey");
    public static readonly Setting CockpitSuite = new("cockpit-suite", "TESTFUZN_COCKPIT_SUITE", "TestFuzn:Cockpit:Suite");
    public static readonly Setting CockpitSource = new("cockpit-source", "TESTFUZN_COCKPIT_SOURCE", "TestFuzn:Cockpit:Source");
    public static readonly Setting CockpitOpenBrowser = new("cockpit-open-browser", "TESTFUZN_COCKPIT_OPEN_BROWSER", "TestFuzn:Cockpit:OpenBrowser", IsSwitch: true);
    public static readonly Setting ClusterEnabled = new("cluster", "TESTFUZN_CLUSTER_ENABLED", "TestFuzn:Cluster:Enabled", IsSwitch: true);
    public static readonly Setting ClusterPool = new("cluster-pool", "TESTFUZN_CLUSTER_POOL", "TestFuzn:Cluster:Pool");
    public static readonly Setting ClusterWorkers = new("cluster-workers", "TESTFUZN_CLUSTER_WORKERS", "TestFuzn:Cluster:Workers");
    public static readonly Setting ClusterPackagePath = new("cluster-package-path", "TESTFUZN_CLUSTER_PACKAGE_PATH", "TestFuzn:Cluster:PackagePath");

    public static readonly Setting[] All =
    [
        TargetEnvironment, ExecutionEnvironment, TagsFilterInclude, TagsFilterExclude, ResultsDirectory, KeepLastNRuns,
        CockpitEnabled, CockpitUrl, CockpitApiKey, CockpitSuite, CockpitSource, CockpitOpenBrowser,
        ClusterEnabled, ClusterPool, ClusterWorkers, ClusterPackagePath
    ];

    public static string WhereToSet(Setting setting)
    {
        return $"--{setting.Flag}, {setting.Variable}, or {setting.Key} in appsettings";
    }
}

// A flag wins, then a variable, then appsettings. The node file loads last, so it wins over the other files.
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
        if (_args != null && _args.TryGetValue(setting.Flag, out var flag) && !string.IsNullOrWhiteSpace(flag))
            return flag.Trim();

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

    // A switch: null when not set anywhere; the bare flag reads as true.
    public bool? GetSwitch(Setting setting)
    {
        var value = Get(setting);
        if (value == null)
            return null;
        if (bool.TryParse(value, out var on))
            return on;

        throw new InvalidOperationException($"--{setting.Flag} takes true or false, it is '{value}' ({Settings.WhereToSet(setting)}).");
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
