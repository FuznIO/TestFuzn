namespace Fuzn.TestFuzn.Internals.Cockpit;

internal class CockpitSettings
{
    public string? Url { get; init; }
    public string? ApiKey { get; init; }
    public string? Suite { get; init; }
    public string? Source { get; init; }
    public string? Branch { get; init; }
    public string? Commit { get; init; }
    public string? BuildNumber { get; init; }
    public string? BuildUrl { get; init; }
    public bool OpenBrowser { get; init; } = true;

    // Url, key, suite and source follow the settings order (flag, variable, appsettings). They only say where to
    // send; --cockpit or --cluster decides whether to send. Cockpit refuses a suite or source it does not have, so a typo cannot
    // start a new suite. Branch, commit and build number come from what common CI systems set (GitHub Actions,
    // Azure Pipelines, GitLab), branch and commit then from local git.
    public static CockpitSettings Load(SettingsReader settings)
    {
        if (settings == null)
            throw new ArgumentNullException(nameof(settings), "Settings cannot be null.");

        var url = settings.Get(Settings.CockpitUrl);
        if (url != null)
            url = url.TrimEnd('/');

        var branch = FirstVariable("GITHUB_REF_NAME", "BUILD_SOURCEBRANCHNAME", "CI_COMMIT_REF_NAME");
        if (branch == null)
            branch = LocalGit.Branch;
        var commit = FirstVariable("GITHUB_SHA", "BUILD_SOURCEVERSION", "CI_COMMIT_SHA");
        if (commit == null)
            commit = LocalGit.Commit;

        return new CockpitSettings
        {
            Url = url,
            ApiKey = settings.Get(Settings.CockpitApiKey),
            Suite = settings.Get(Settings.CockpitSuite),
            Source = settings.Get(Settings.CockpitSource),
            Branch = branch,
            Commit = commit,
            BuildNumber = FirstVariable("GITHUB_RUN_NUMBER", "BUILD_BUILDNUMBER", "CI_PIPELINE_ID"),
            BuildUrl = CiBuildUrl(),
            OpenBrowser = settings.GetSwitch(Settings.CockpitOpenBrowser) ?? true
        };
    }

    // One message with every missing value and where to set it, so the user fixes them all at once.
    public void ThrowIfMissing(string sender)
    {
        var missing = new List<string>();
        if (Url == null)
            missing.Add("- Url: " + WhereToSet(Settings.CockpitUrl) + ".");
        if (ApiKey == null)
            missing.Add("- API key: " + WhereToSet(Settings.CockpitApiKey) + ". A project key from the project's settings in Cockpit.");
        if (Suite == null)
            missing.Add("- Suite: " + WhereToSet(Settings.CockpitSuite) + ". The suite must exist in Cockpit.");
        if (Source == null)
            missing.Add("- Source: " + WhereToSet(Settings.CockpitSource) + ", e.g. local or nightly. The source must exist in the suite.");
        if (missing.Count == 0)
            return;

        throw new InvalidOperationException($"{sender} sends to Cockpit, and these settings are missing:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    // The log is never uploaded (it can be gigabytes); without an explicit link, Cockpit links to the CI build page.
    private static string? CiBuildUrl()
    {
        var gitHubServer = Variable("GITHUB_SERVER_URL");
        var gitHubRepository = Variable("GITHUB_REPOSITORY");
        var gitHubRunId = Variable("GITHUB_RUN_ID");
        if (gitHubServer != null && gitHubRepository != null && gitHubRunId != null)
            return $"{gitHubServer.TrimEnd('/')}/{gitHubRepository}/actions/runs/{gitHubRunId}";

        var azureCollection = Variable("SYSTEM_COLLECTIONURI");
        var azureProject = Variable("SYSTEM_TEAMPROJECT");
        var azureBuildId = Variable("BUILD_BUILDID");
        if (azureCollection != null && azureProject != null && azureBuildId != null)
            return $"{azureCollection.TrimEnd('/')}/{Uri.EscapeDataString(azureProject)}/_build/results?buildId={azureBuildId}";

        return Variable("CI_JOB_URL");
    }

    public static string WhereToSet(Setting setting)
    {
        return Settings.WhereToSet(setting);
    }

    private static string? FirstVariable(params string[] names)
    {
        foreach (var name in names)
        {
            var value = Variable(name);
            if (value != null)
                return value;
        }

        return null;
    }

    private static string? Variable(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
