namespace Fuzn.TestFuzn.Internals.Cockpit;

internal class CockpitSettings
{
    public string? Url { get; init; }
    public string? ApiKey { get; init; }
    public string? Suite { get; init; }
    public string? Branch { get; init; }
    public string? Commit { get; init; }
    public string? BuildNumber { get; init; }
    public string? BuildUrl { get; init; }
    public string? PullRequest { get; init; }
    public string? PullRequestTarget { get; init; }
    public string? PullRequestUrl { get; init; }
    public string? PullRequestTitle { get; init; }

    public static CockpitSettings Load(SettingsReader settings)
    {
        return Load(settings, Variable);
    }

    public static CockpitSettings Load(SettingsReader settings, Func<string, string?> variables)
    {
        if (settings == null)
            throw new ArgumentNullException(nameof(settings), "Settings cannot be null.");

        var url = settings.Get(Settings.CockpitUrl);
        if (url != null)
            url = url.TrimEnd('/');

        var ci = RunContext.FromCi(variables);
        var branch = ci.Branch;
        if (branch == null)
            branch = LocalGit.Branch;
        var commit = ci.Commit;
        if (commit == null)
            commit = LocalGit.Commit;

        return new CockpitSettings
        {
            Url = url,
            ApiKey = settings.Get(Settings.CockpitApiKey),
            Suite = settings.Get(Settings.CockpitSuite),
            Branch = branch,
            Commit = commit,
            BuildNumber = ci.BuildNumber,
            BuildUrl = ci.BuildUrl,
            PullRequest = ci.PullRequest,
            PullRequestTarget = ci.PullRequestTarget,
            PullRequestUrl = ci.PullRequestUrl,
            PullRequestTitle = ci.PullRequestTitle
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
        if (missing.Count == 0)
            return;

        throw new InvalidOperationException($"{sender} sends to Cockpit, and these settings are missing:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    public static string WhereToSet(Setting setting)
    {
        return Settings.WhereToSet(setting);
    }

    private static string? Variable(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
