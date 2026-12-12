using Fuzn.TestFuzn.Internals.Cockpit;

namespace Fuzn.TestFuzn.Tests.Cockpit;

[TestClass]
[Tags("unit")]
public class RunContextTests : Test
{
    private static Func<string, string?> Env(Dictionary<string, string> values) => name => values.GetValueOrDefault(name);

    [Test]
    public async Task Verify_a_GitHub_pull_request_build_names_the_pull_request()
    {
        await Scenario()
            .Step("The number, target and link come from the event file, and the commit is the pull request head", context =>
            {
                var eventFile = Path.GetTempFileName();
                try
                {
                    File.WriteAllText(eventFile, """
                        { "pull_request": { "number": 42, "title": "Fix the cart total", "html_url": "https://github.com/acme/shop/pull/42",
                          "base": { "ref": "main" }, "head": { "sha": "abc123" } } }
                        """);
                    var run = RunContext.FromCi(Env(new()
                    {
                        ["GITHUB_ACTIONS"] = "true", ["GITHUB_EVENT_NAME"] = "pull_request", ["GITHUB_EVENT_PATH"] = eventFile,
                        ["GITHUB_HEAD_REF"] = "feature/cart", ["GITHUB_SHA"] = "merge999",
                        ["GITHUB_SERVER_URL"] = "https://github.com", ["GITHUB_REPOSITORY"] = "acme/shop"
                    }));
                    Assert.AreEqual("feature/cart", run.Branch);
                    Assert.AreEqual("abc123", run.Commit);
                    Assert.AreEqual("42", run.PullRequest);
                    Assert.AreEqual("main", run.PullRequestTarget);
                    Assert.AreEqual("https://github.com/acme/shop/pull/42", run.PullRequestUrl);
                    Assert.AreEqual("Fix the cart total", run.PullRequestTitle);
                }
                finally { File.Delete(eventFile); }
            })
            .Step("A push build has no pull request", context =>
            {
                var push = RunContext.FromCi(Env(new()
                {
                    ["GITHUB_ACTIONS"] = "true", ["GITHUB_EVENT_NAME"] = "push", ["GITHUB_REF_NAME"] = "main", ["GITHUB_SHA"] = "abc"
                }));
                Assert.IsNull(push.PullRequest);
                Assert.IsNull(push.PullRequestTarget);
                Assert.IsNull(push.PullRequestUrl);
            });
    }

    [Test]
    public async Task Verify_Azure_Pipelines_builds_the_link_for_each_repository_type()
    {
        await Scenario()
            .Step("Azure Repos uses the pull request id and drops the user name from the repository address", context =>
            {
                var run = RunContext.FromCi(Env(new()
                {
                    ["TF_BUILD"] = "True", ["BUILD_REASON"] = "PullRequest", ["BUILD_REPOSITORY_PROVIDER"] = "TfsGit",
                    ["BUILD_REPOSITORY_URI"] = "https://acme@dev.azure.com/acme/Shop/_git/shop",
                    ["SYSTEM_PULLREQUEST_PULLREQUESTID"] = "17", ["SYSTEM_PULLREQUEST_TARGETBRANCH"] = "refs/heads/main",
                    ["SYSTEM_PULLREQUEST_SOURCEBRANCH"] = "refs/heads/feature/cart"
                }));
                Assert.AreEqual("17", run.PullRequest);
                Assert.AreEqual("main", run.PullRequestTarget);
                Assert.AreEqual("https://dev.azure.com/acme/Shop/_git/shop/pullrequest/17", run.PullRequestUrl);
                Assert.AreEqual("feature/cart", run.Branch);
            })
            .Step("A GitHub repository uses the pull request number and drops .git", context =>
            {
                var run = RunContext.FromCi(Env(new()
                {
                    ["TF_BUILD"] = "True", ["BUILD_REASON"] = "PullRequest", ["BUILD_REPOSITORY_PROVIDER"] = "GitHub",
                    ["BUILD_REPOSITORY_URI"] = "https://github.com/acme/shop.git",
                    ["SYSTEM_PULLREQUEST_PULLREQUESTID"] = "987654", ["SYSTEM_PULLREQUEST_PULLREQUESTNUMBER"] = "42",
                    ["SYSTEM_PULLREQUEST_TARGETBRANCH"] = "main"
                }));
                Assert.AreEqual("42", run.PullRequest);
                Assert.AreEqual("https://github.com/acme/shop/pull/42", run.PullRequestUrl);
            })
            .Step("A build that is not for a pull request has none", context =>
            {
                var run = RunContext.FromCi(Env(new()
                {
                    ["TF_BUILD"] = "True", ["BUILD_REASON"] = "IndividualCI", ["SYSTEM_PULLREQUEST_PULLREQUESTID"] = "17"
                }));
                Assert.IsNull(run.PullRequest);
                Assert.IsNull(run.PullRequestUrl);
            });
    }

    [Test]
    public async Task Verify_GitLab_and_Jenkins_name_the_pull_request()
    {
        await Scenario()
            .Step("GitLab builds the merge request link from the project address", context =>
            {
                var run = RunContext.FromCi(Env(new()
                {
                    ["GITLAB_CI"] = "true", ["CI_MERGE_REQUEST_IID"] = "5", ["CI_MERGE_REQUEST_TARGET_BRANCH_NAME"] = "main",
                    ["CI_MERGE_REQUEST_PROJECT_URL"] = "https://gitlab.com/acme/shop", ["CI_MERGE_REQUEST_SOURCE_BRANCH_NAME"] = "feature/cart",
                    ["CI_MERGE_REQUEST_TITLE"] = "Fix the cart total"
                }));
                Assert.AreEqual("5", run.PullRequest);
                Assert.AreEqual("main", run.PullRequestTarget);
                Assert.AreEqual("https://gitlab.com/acme/shop/-/merge_requests/5", run.PullRequestUrl);
                Assert.AreEqual("Fix the cart total", run.PullRequestTitle);
            })
            .Step("A GitLab branch pipeline has no merge request", context =>
            {
                var run = RunContext.FromCi(Env(new() { ["GITLAB_CI"] = "true", ["CI_COMMIT_REF_NAME"] = "feature/cart" }));
                Assert.IsNull(run.PullRequest);
            })
            .Step("Jenkins gives the link as it is", context =>
            {
                var run = RunContext.FromCi(Env(new()
                {
                    ["JENKINS_URL"] = "https://ci.acme.test/", ["CHANGE_ID"] = "8", ["CHANGE_TARGET"] = "main",
                    ["CHANGE_URL"] = "https://github.com/acme/shop/pull/8", ["CHANGE_BRANCH"] = "feature/cart",
                    ["CHANGE_TITLE"] = "Fix the cart total"
                }));
                Assert.AreEqual("8", run.PullRequest);
                Assert.AreEqual("main", run.PullRequestTarget);
                Assert.AreEqual("https://github.com/acme/shop/pull/8", run.PullRequestUrl);
                Assert.AreEqual("Fix the cart total", run.PullRequestTitle);
            });
    }
}
