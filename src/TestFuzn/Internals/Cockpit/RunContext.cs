using System.Text.Json;

namespace Fuzn.TestFuzn.Internals.Cockpit;

// What the CI system says about the run, the same as Cockpit's own CLI (Cockpit.Cli/RunContext.cs) reads it, so a
// run sent by TestFuzn and one uploaded with `cockpit upload` get the same branch, commit and pull request.
internal sealed record RunContext
{
    public string? Provider { get; init; }
    public string? Branch { get; init; }
    public string? Commit { get; init; }
    public string? BuildNumber { get; init; }
    public string? BuildUrl { get; init; }
    public string? PullRequest { get; init; }
    public string? PullRequestTarget { get; init; }
    public string? PullRequestUrl { get; init; }
    public string? PullRequestTitle { get; init; }

    public static RunContext FromCi(Func<string, string?> variables)
    {
        if (variables == null)
            throw new ArgumentNullException(nameof(variables), "Variables cannot be null.");

        string? Env(string name)
        {
            var value = variables(name);
            if (value == null || value.Trim().Length == 0)
                return null;
            return value.Trim();
        }

        if (Env("GITHUB_ACTIONS") == "true")
            return GitHub(Env);
        if (string.Equals(Env("TF_BUILD"), "true", StringComparison.OrdinalIgnoreCase))
            return Azure(Env);
        if (Env("GITLAB_CI") == "true")
            return GitLab(Env);
        if (Env("JENKINS_URL") != null || Env("JENKINS_HOME") != null)
            return Jenkins(Env);

        return new RunContext();
    }

    private static RunContext GitHub(Func<string, string?> env)
    {
        var server = env("GITHUB_SERVER_URL");
        var repository = env("GITHUB_REPOSITORY");
        var runId = env("GITHUB_RUN_ID");
        string? buildUrl = null;
        if (server != null && repository != null && runId != null)
            buildUrl = $"{server.TrimEnd('/')}/{repository}/actions/runs/{runId}";

        var context = new RunContext
        {
            Provider = "GitHub Actions",
            Branch = First(env("GITHUB_HEAD_REF"), env("GITHUB_REF_NAME")),
            Commit = env("GITHUB_SHA"),
            BuildNumber = env("GITHUB_RUN_NUMBER"),
            BuildUrl = buildUrl
        };

        var pullRequest = GitHubPullRequest(env("GITHUB_EVENT_NAME"), env("GITHUB_EVENT_PATH"));
        if (pullRequest == null)
            return context;

        var pullRequestUrl = pullRequest.Url;
        if (pullRequestUrl == null && pullRequest.Number != null && server != null && repository != null)
            pullRequestUrl = $"{server.TrimEnd('/')}/{repository}/pull/{pullRequest.Number}";

        return context with
        {
            // On a pull request GITHUB_SHA is the merge commit GitHub makes; the head is the commit that was pushed.
            Commit = First(pullRequest.HeadSha, context.Commit),
            PullRequest = pullRequest.Number,
            PullRequestTarget = First(pullRequest.Target, env("GITHUB_BASE_REF")),
            PullRequestUrl = WebAddress(pullRequestUrl),
            PullRequestTitle = pullRequest.Title
        };
    }

    private static RunContext Azure(Func<string, string?> env)
    {
        var collection = First(env("SYSTEM_COLLECTIONURI"), env("SYSTEM_TEAMFOUNDATIONCOLLECTIONURI"));
        var project = env("SYSTEM_TEAMPROJECT");
        var buildId = env("BUILD_BUILDID");
        string? buildUrl = null;
        if (collection != null && project != null && buildId != null)
            buildUrl = $"{collection.TrimEnd('/')}/{Uri.EscapeDataString(project)}/_build/results?buildId={buildId}";

        var provider = env("BUILD_REPOSITORY_PROVIDER");
        var onGitHub = string.Equals(provider, "GitHub", StringComparison.OrdinalIgnoreCase);
        string? pullRequest = null;
        if (string.Equals(env("BUILD_REASON"), "PullRequest", StringComparison.OrdinalIgnoreCase))
        {
            pullRequest = onGitHub
                ? First(env("SYSTEM_PULLREQUEST_PULLREQUESTNUMBER"), env("SYSTEM_PULLREQUEST_PULLREQUESTID"))
                : env("SYSTEM_PULLREQUEST_PULLREQUESTID");
        }

        string? pullRequestUrl = null;
        string? target = null;
        if (pullRequest != null)
        {
            var repositoryUrl = WebAddress(env("BUILD_REPOSITORY_URI"));
            if (repositoryUrl != null && onGitHub)
                pullRequestUrl = $"{repositoryUrl}/pull/{pullRequest}";
            else if (repositoryUrl != null && string.Equals(provider, "TfsGit", StringComparison.OrdinalIgnoreCase))
                pullRequestUrl = $"{repositoryUrl}/pullrequest/{pullRequest}";
            target = WithoutPrefix(env("SYSTEM_PULLREQUEST_TARGETBRANCH"), "refs/heads/");
        }

        return new RunContext
        {
            Provider = "Azure Pipelines",
            Branch = WithoutPrefix(First(env("SYSTEM_PULLREQUEST_SOURCEBRANCH"), env("BUILD_SOURCEBRANCH")), "refs/heads/"),
            Commit = First(env("SYSTEM_PULLREQUEST_SOURCECOMMITID"), env("BUILD_SOURCEVERSION")),
            BuildNumber = env("BUILD_BUILDNUMBER"),
            BuildUrl = buildUrl,
            PullRequest = pullRequest,
            PullRequestTarget = target,
            PullRequestUrl = pullRequestUrl
        };
    }

    private static RunContext GitLab(Func<string, string?> env)
    {
        var mergeRequest = env("CI_MERGE_REQUEST_IID");
        string? mergeRequestUrl = null;
        var projectUrl = WebAddress(env("CI_MERGE_REQUEST_PROJECT_URL"));
        if (mergeRequest != null && projectUrl != null)
            mergeRequestUrl = $"{projectUrl}/-/merge_requests/{mergeRequest}";

        return new RunContext
        {
            Provider = "GitLab CI",
            Branch = First(env("CI_MERGE_REQUEST_SOURCE_BRANCH_NAME"), env("CI_COMMIT_REF_NAME")),
            Commit = env("CI_COMMIT_SHA"),
            BuildNumber = First(env("CI_PIPELINE_IID"), env("CI_PIPELINE_ID")),
            BuildUrl = env("CI_JOB_URL"),
            PullRequest = mergeRequest,
            PullRequestTarget = mergeRequest == null ? null : env("CI_MERGE_REQUEST_TARGET_BRANCH_NAME"),
            PullRequestUrl = mergeRequestUrl,
            PullRequestTitle = mergeRequest == null ? null : env("CI_MERGE_REQUEST_TITLE")
        };
    }

    private static RunContext Jenkins(Func<string, string?> env)
    {
        var change = env("CHANGE_ID");
        return new RunContext
        {
            Provider = "Jenkins",
            Branch = First(env("CHANGE_BRANCH"), env("BRANCH_NAME"), env("GIT_LOCAL_BRANCH"),
                WithoutPrefix(WithoutPrefix(env("GIT_BRANCH"), "refs/remotes/"), "origin/")),
            Commit = env("GIT_COMMIT"),
            BuildNumber = env("BUILD_NUMBER"),
            BuildUrl = env("BUILD_URL"),
            PullRequest = change,
            PullRequestTarget = change == null ? null : env("CHANGE_TARGET"),
            PullRequestUrl = change == null ? null : WebAddress(env("CHANGE_URL")),
            PullRequestTitle = change == null ? null : env("CHANGE_TITLE")
        };
    }

    private static string? First(params string?[] values)
    {
        foreach (var value in values)
        {
            if (value != null)
                return value;
        }

        return null;
    }

    private static string? WithoutPrefix(string? value, string prefix)
    {
        if (value == null || !value.StartsWith(prefix, StringComparison.Ordinal))
            return value;
        return value[prefix.Length..];
    }

    // Without user name, query and .git, so a repository address becomes the page people open.
    public static string? WebAddress(string? value)
    {
        if (value == null || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
            return null;

        var address = new UriBuilder(uri) { UserName = "", Password = "", Query = "", Fragment = "" }.Uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        if (address.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            return address[..^4];
        return address;
    }

    private sealed record GitHubPullRequestInfo(string? Number, string? Target, string? Url, string? HeadSha, string? Title);

    private static GitHubPullRequestInfo? GitHubPullRequest(string? eventName, string? eventPath)
    {
        if (eventName == null || !eventName.StartsWith("pull_request", StringComparison.Ordinal) || eventPath == null || !File.Exists(eventPath))
            return null;

        try
        {
            using var stream = File.OpenRead(eventPath);
            using var payload = JsonDocument.Parse(stream);
            if (!payload.RootElement.TryGetProperty("pull_request", out var pullRequest) || pullRequest.ValueKind != JsonValueKind.Object)
                return null;

            string? number = null;
            if (pullRequest.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number)
                number = n.GetRawText();

            return new GitHubPullRequestInfo(
                number,
                Text(pullRequest, "base", "ref"),
                Text(pullRequest, "html_url"),
                Text(pullRequest, "head", "sha"),
                Text(pullRequest, "title"));
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, params string[] path)
    {
        foreach (var name in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
                return null;
        }

        if (element.ValueKind != JsonValueKind.String)
            return null;
        var value = element.GetString();
        if (string.IsNullOrEmpty(value))
            return null;
        return value;
    }
}
