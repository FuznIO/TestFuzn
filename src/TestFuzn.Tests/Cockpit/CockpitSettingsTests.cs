using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.Cockpit;
using Microsoft.Extensions.Configuration;

namespace Fuzn.TestFuzn.Tests.Cockpit;

[TestClass]
[Tags("unit")]
public class CockpitSettingsTests : Test
{
    [Test]
    public async Task Verify_cockpit_values_come_from_a_flag_a_variable_or_appsettings()
    {
        await Scenario()
            .Step("A flag wins over the variable, the variable over appsettings, and appsettings fills the rest", context =>
            {
                var configRoot = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["TestFuzn:Cockpit:Url"] = "http://from-file/",
                        ["TestFuzn:Cockpit:ApiKey"] = "file-key",
                        ["TestFuzn:Cockpit:Suite"] = "Checkout API"
                    })
                    .Build();
                var environment = new FakeEnvironment(("TESTFUZN_COCKPIT_SUITE", "From variable"));
                var args = new ArgumentsParser().Parse(["--cockpit-suite=From flag", "--cockpit-api-key=flag-key"]);

                var settings = CockpitSettings.Load(new SettingsReader(args, environment, configRoot));

                Assert.AreEqual("http://from-file", settings.Url);
                Assert.AreEqual("flag-key", settings.ApiKey);
                Assert.AreEqual("From flag", settings.Suite);
            })
            .Step("With nothing set, the values are empty", context =>
            {
                var settings = CockpitSettings.Load(new SettingsReader(null, new FakeEnvironment(), null));

                Assert.IsNull(settings.Url);
                Assert.IsNull(settings.Suite);
            });
    }

    [Test]
    public async Task Verify_cockpit_lists_every_missing_setting_in_one_message()
    {
        await Scenario()
            .Step("--cockpit without key and suite names both and where to set them", context =>
            {
                var settings = new CockpitSettings { Url = "http://localhost:5170" };

                var error = Assert.ThrowsExactly<InvalidOperationException>(() => settings.ThrowIfMissing("--cockpit"));
                Assert.StartsWith("--cockpit sends to Cockpit", error.Message);
                Assert.DoesNotContain("- Url:", error.Message);
                Assert.Contains("--cockpit-api-key, TESTFUZN_COCKPIT_API_KEY, or TestFuzn:Cockpit:ApiKey", error.Message);
                Assert.Contains("--cockpit-suite, TESTFUZN_COCKPIT_SUITE, or TestFuzn:Cockpit:Suite", error.Message);
                Assert.DoesNotContain("Source", error.Message);
            })
            .Step("Url, key and suite are enough: the source is optional", context =>
            {
                var settings = new CockpitSettings { Url = "http://localhost:5170", ApiKey = "key", Suite = "Checkout" };

                settings.ThrowIfMissing("--cluster");
            });
    }

    [Test]
    public async Task Verify_cockpit_sends_the_branch_commit_and_pull_request_of_the_CI_build()
    {
        await Scenario()
            .Step("A GitHub pull request build sends the head branch and commit and the pull request, not the merge ref", context =>
            {
                var eventFile = Path.GetTempFileName();
                try
                {
                    File.WriteAllText(eventFile, """
                        { "pull_request": { "number": 42, "title": "Fix the cart total", "html_url": "https://github.com/acme/shop/pull/42",
                          "base": { "ref": "main" }, "head": { "sha": "abc123" } } }
                        """);
                    var variables = Variables(new()
                    {
                        ["GITHUB_ACTIONS"] = "true", ["GITHUB_EVENT_NAME"] = "pull_request", ["GITHUB_EVENT_PATH"] = eventFile,
                        ["GITHUB_HEAD_REF"] = "feature/cart", ["GITHUB_REF_NAME"] = "42/merge", ["GITHUB_SHA"] = "merge999",
                        ["GITHUB_RUN_NUMBER"] = "7", ["GITHUB_SERVER_URL"] = "https://github.com", ["GITHUB_REPOSITORY"] = "acme/shop",
                        ["GITHUB_RUN_ID"] = "1001"
                    });

                    var settings = CockpitSettings.Load(new SettingsReader(null, new FakeEnvironment(), null), variables);

                    Assert.AreEqual("feature/cart", settings.Branch);
                    Assert.AreEqual("abc123", settings.Commit);
                    Assert.AreEqual("7", settings.BuildNumber);
                    Assert.AreEqual("https://github.com/acme/shop/actions/runs/1001", settings.BuildUrl);
                    Assert.AreEqual("42", settings.PullRequest);
                    Assert.AreEqual("main", settings.PullRequestTarget);
                    Assert.AreEqual("https://github.com/acme/shop/pull/42", settings.PullRequestUrl);
                    Assert.AreEqual("Fix the cart total", settings.PullRequestTitle);
                }
                finally
                {
                    File.Delete(eventFile);
                }
            })
            .Step("Azure Pipelines sends the whole source branch, not only its last part", context =>
            {
                var variables = Variables(new()
                {
                    ["TF_BUILD"] = "True", ["BUILD_SOURCEBRANCH"] = "refs/heads/feature/cart", ["BUILD_SOURCEBRANCHNAME"] = "cart",
                    ["BUILD_SOURCEVERSION"] = "def456", ["BUILD_BUILDNUMBER"] = "20261206.1"
                });

                var settings = CockpitSettings.Load(new SettingsReader(null, new FakeEnvironment(), null), variables);

                Assert.AreEqual("feature/cart", settings.Branch);
                Assert.AreEqual("def456", settings.Commit);
                Assert.AreEqual("20261206.1", settings.BuildNumber);
                Assert.IsNull(settings.PullRequest);
            });
    }

    [Test]
    public async Task Verify_the_mode_of_a_load_run_comes_only_from_the_command_line()
    {
        await Scenario()
            .Step("Each mode says where the load runs, if the run is added to Test runs and if the terminal waits", context =>
            {
                var parser = new ArgumentsParser();

                Assert.IsNull(Reader(parser.Parse([])).GetMode());
                Assert.AreSame(RunMode.Local, Reader(parser.Parse(["--mode=local"])).GetMode());
                Assert.AreSame(RunMode.ClusterSaveDetach, Reader(parser.Parse(["--mode=Cluster-Save-Detach"])).GetMode());

                CollectionAssert.AreEqual(
                    new[] { "local", "local-cockpit", "local-cockpit-save", "cluster", "cluster-save", "cluster-detach", "cluster-save-detach" },
                    RunMode.All.Select(mode => mode.Name).ToList());
                foreach (var mode in RunMode.All)
                {
                    Assert.AreEqual(mode.Name.StartsWith("local-cockpit"), mode.IsCockpit, mode.Name);
                    Assert.AreEqual(mode.Name.StartsWith("cluster"), mode.IsCluster, mode.Name);
                    Assert.AreEqual(mode.Name.Contains("-save"), mode.IsSave, mode.Name);
                    Assert.AreEqual(mode.Name.EndsWith("-detach"), mode.IsDetach, mode.Name);
                    Assert.AreEqual(mode != RunMode.Local, mode.UsesCockpit, mode.Name);
                }
            })
            .Step("A wrong mode, also a bare --mode, shows every mode", context =>
            {
                var parser = new ArgumentsParser();

                foreach (var args in new[] { new[] { "--mode=live" }, new[] { "--mode" } })
                {
                    var error = Assert.ThrowsExactly<InvalidOperationException>(() => Reader(parser.Parse(args)).GetMode());
                    foreach (var mode in RunMode.All)
                        Assert.Contains(mode.Name, error.Message);
                }
            })
            .Step("No appsettings key and no variable sets the mode", context =>
            {
                var configRoot = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["TestFuzn:Mode"] = "cluster",
                        ["TestFuzn:Cockpit:Mode"] = "cluster",
                        ["TestFuzn:Cockpit:Enabled"] = "true",
                        ["TestFuzn:Cluster:Enabled"] = "true"
                    })
                    .Build();
                var environment = new FakeEnvironment(("TESTFUZN_MODE", "cluster"), ("TESTFUZN_COCKPIT_ENABLED", "true"), ("TESTFUZN_CLUSTER_ENABLED", "true"));
                var reader = new SettingsReader(null, environment, configRoot);

                Assert.IsNull(reader.GetMode());
                CollectionAssert.DoesNotContain(Settings.All.Select(setting => setting.Option).ToList(), Settings.ModeOption);
            })
            .Step("SendResults is a setting: an option, a variable or an appsettings key turns it on", context =>
            {
                var configRoot = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?> { ["TestFuzn:Cockpit:SendResults"] = "true" })
                    .Build();

                Assert.IsTrue(new SettingsReader(null, new FakeEnvironment(), configRoot).GetSwitch(Settings.CockpitSendResults));
                Assert.IsTrue(new SettingsReader(null, new FakeEnvironment(("TESTFUZN_COCKPIT_SEND_RESULTS", "true")), null).GetSwitch(Settings.CockpitSendResults));
                Assert.IsTrue(Reader(new ArgumentsParser().Parse(["--cockpit-send-results"])).GetSwitch(Settings.CockpitSendResults));
                Assert.IsNull(Reader(new ArgumentsParser().Parse([])).GetSwitch(Settings.CockpitSendResults));
            });
    }

    private static Func<string, string?> Variables(Dictionary<string, string> values)
    {
        return name => values.GetValueOrDefault(name);
    }

    private static SettingsReader Reader(Dictionary<string, string> args)
    {
        return new SettingsReader(args, new FakeEnvironment(), null);
    }

    internal sealed class FakeEnvironment : IEnvironmentWrapper
    {
        private readonly Dictionary<string, string> _variables;

        public FakeEnvironment(params (string Name, string Value)[] variables)
        {
            _variables = variables.ToDictionary(v => v.Name, v => v.Value);
        }

        public string? GetEnvironmentVariable(string key)
        {
            return _variables.TryGetValue(key, out var value) ? value : null;
        }

        public string GetMachineName()
        {
            return "test-machine";
        }
    }
}
