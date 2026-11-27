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
                        ["TestFuzn:Cockpit:Suite"] = "Checkout API",
                        ["TestFuzn:Cockpit:Source"] = "local"
                    })
                    .Build();
                var environment = new FakeEnvironment(("TESTFUZN_COCKPIT_SOURCE", "nightly"), ("TESTFUZN_COCKPIT_SUITE", "From variable"));
                var args = new ArgumentsParser().Parse(["--cockpit-suite=From flag", "--cockpit-api-key=flag-key"]);

                var settings = CockpitSettings.Load(new SettingsReader(args, environment, configRoot));

                Assert.AreEqual("http://from-file", settings.Url);
                Assert.AreEqual("flag-key", settings.ApiKey);
                Assert.AreEqual("From flag", settings.Suite);
                Assert.AreEqual("nightly", settings.Source);
            })
            .Step("With nothing set, the values are empty", context =>
            {
                var settings = CockpitSettings.Load(new SettingsReader(null, new FakeEnvironment(), null));

                Assert.IsNull(settings.Url);
                Assert.IsNull(settings.Suite);
                Assert.IsNull(settings.Source);
            });
    }

    [Test]
    public async Task Verify_cockpit_lists_every_missing_setting_in_one_message()
    {
        await Scenario()
            .Step("--cockpit without key, suite and source names all three and where to set them", context =>
            {
                var settings = new CockpitSettings { Url = "http://localhost:5170" };

                var error = Assert.ThrowsExactly<InvalidOperationException>(() => settings.ThrowIfMissing("--cockpit"));
                Assert.StartsWith("--cockpit sends to Cockpit", error.Message);
                Assert.DoesNotContain("- Url:", error.Message);
                Assert.Contains("--cockpit-api-key, TESTFUZN_COCKPIT_API_KEY, or TestFuzn:Cockpit:ApiKey", error.Message);
                Assert.Contains("--cockpit-suite, TESTFUZN_COCKPIT_SUITE, or TestFuzn:Cockpit:Suite", error.Message);
                Assert.Contains("--cockpit-source, TESTFUZN_COCKPIT_SOURCE, or TestFuzn:Cockpit:Source", error.Message);
            })
            .Step("Complete settings pass", context =>
            {
                var settings = new CockpitSettings { Url = "http://localhost:5170", ApiKey = "key", Suite = "Checkout", Source = "local" };

                settings.ThrowIfMissing("--cluster");
            });
    }

    [Test]
    public async Task Verify_cockpit_and_cluster_are_switches()
    {
        await Scenario()
            .Step("A bare --cockpit is on, =false is off, any other value shows the usage", context =>
            {
                var parser = new ArgumentsParser();

                Assert.IsTrue(Reader(parser.Parse(["--cockpit"])).GetSwitch(Settings.CockpitEnabled));
                Assert.IsFalse(Reader(parser.Parse(["--cockpit=false"])).GetSwitch(Settings.CockpitEnabled));
                Assert.IsTrue(Reader(parser.Parse(["--cluster=TRUE"])).GetSwitch(Settings.ClusterEnabled));
                Assert.IsNull(Reader(parser.Parse([])).GetSwitch(Settings.CockpitEnabled));

                var error = Assert.ThrowsExactly<InvalidOperationException>(() => Reader(parser.Parse(["--cockpit=yes"])).GetSwitch(Settings.CockpitEnabled));
                Assert.Contains("--cockpit takes true or false, it is 'yes'", error.Message);
            })
            .Step("TestFuzn:Cockpit:Enabled and TestFuzn:Cluster:Enabled in appsettings turn them on like any other setting", context =>
            {
                var configRoot = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["TestFuzn:Cockpit:Enabled"] = "true",
                        ["TestFuzn:Cluster:Enabled"] = "false"
                    })
                    .Build();
                var reader = new SettingsReader(null, new FakeEnvironment(), configRoot);

                Assert.IsTrue(reader.GetSwitch(Settings.CockpitEnabled));
                Assert.IsFalse(reader.GetSwitch(Settings.ClusterEnabled));
            })
            .Step("The open browser switch is a Cockpit setting and is on by default", context =>
            {
                Assert.IsTrue(CockpitSettings.Load(Reader(new ArgumentsParser().Parse([]))).OpenBrowser);
                Assert.IsFalse(CockpitSettings.Load(Reader(new ArgumentsParser().Parse(["--cockpit-open-browser=false"]))).OpenBrowser);
            });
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
