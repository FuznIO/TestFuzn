using Fuzn.TestFuzn.Internals.Cluster.Protocol;
using Fuzn.TestFuzn.Internals.Cockpit;

namespace Fuzn.TestFuzn.Internals.Cluster.Remote;

// Pool, workers and package path follow the settings order, so they can differ per environment.
internal class ClusterOptions
{
    public string Pool { get; set; } = "default";
    public int Workers { get; set; } = 1;
    public string? PackagePath { get; set; }
    public bool OpenBrowser { get; set; } = true;

    public static ClusterOptions Load(TestSession session)
    {
        var settings = session.SettingValues;
        var options = new ClusterOptions();

        var pool = settings.Get(Settings.ClusterPool);
        if (pool != null)
            options.Pool = pool;

        var workers = settings.Get(Settings.ClusterWorkers);
        if (workers != null)
        {
            if (!int.TryParse(workers, out var count) || count < 1)
                throw new InvalidOperationException($"The cluster workers setting must be a number of at least 1, it is '{workers}' ({CockpitSettings.WhereToSet(Settings.ClusterWorkers)}).");
            options.Workers = count;
        }

        options.PackagePath = settings.Get(Settings.ClusterPackagePath);

        options.OpenBrowser = settings.GetSwitch(Settings.CockpitOpenBrowser) ?? true;

        return options;
    }
}

// Where the remote client reaches Cockpit: the same URL and API key as the Cockpit sink. The key is a project
// API key from Cockpit; the run belongs to that project.
internal static class CockpitClientSettings
{
    private static readonly string Hint = $"Check the Cockpit url ({CockpitSettings.WhereToSet(Settings.CockpitUrl)}) and API key ({CockpitSettings.WhereToSet(Settings.CockpitApiKey)}).";

    public static CockpitConnection Connect(TestSession session)
    {
        var settings = CockpitSettings.Load(session.SettingValues);
        if (settings.Url == null || settings.ApiKey == null)
            throw new InvalidOperationException($"Cluster runs go through Cockpit, and this run has no Cockpit address or API key. {Hint} The API key is a project key from the project's settings in Cockpit.");
        if (!Uri.TryCreate(settings.Url, UriKind.Absolute, out _))
            throw new InvalidOperationException($"The Cockpit address '{settings.Url}' is not a URL. {Hint}");

        return new CockpitConnection(settings.Url, CockpitConnection.ApiKeyHeader, settings.ApiKey.Trim(), Hint);
    }
}
