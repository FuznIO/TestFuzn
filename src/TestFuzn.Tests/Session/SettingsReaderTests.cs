using Fuzn.TestFuzn.Internals;
using Fuzn.TestFuzn.Internals.AppConfiguration;
using Microsoft.Extensions.Configuration;
using FakeEnvironment = Fuzn.TestFuzn.Tests.Cockpit.CockpitSettingsTests.FakeEnvironment;

namespace Fuzn.TestFuzn.Tests.Session;

[TestClass]
[Tags("unit")]
public class SettingsReaderTests : Test
{
    [Test]
    public async Task Verify_a_flag_wins_then_a_variable_then_the_node_file_then_appsettings()
    {
        await Scenario()
            .Step("Each source wins over the ones after it", context =>
            {
                var directory = WriteFiles(
                    ("appsettings.json", """{ "TestFuzn": { "KeepLastNRuns": "1", "ResultsDirectory": "base", "TagsFilterInclude": "base", "Cockpit": { "Suite": "base" } } }"""),
                    ("appsettings.node-box.json", """{ "TestFuzn": { "KeepLastNRuns": "2", "ResultsDirectory": "node", "TagsFilterInclude": "node" } }"""));
                try
                {
                    var environment = new FakeEnvironment(("TESTFUZN_KEEP_LAST_N_RUNS", "3"), ("TESTFUZN_RESULTS_DIRECTORY", "variable"));
                    var args = new ArgumentsParser().Parse(["--keep-last-n-runs=4"]);

                    var settings = SettingsReader.Load(args, environment, new DirectoryLoader(directory), "box").Reader;

                    Assert.AreEqual("4", settings.Get(Settings.KeepLastNRuns));
                    Assert.AreEqual("variable", settings.Get(Settings.ResultsDirectory));
                    Assert.AreEqual("node", settings.Get(Settings.TagsFilterInclude));
                    Assert.AreEqual("base", settings.Get(Settings.CockpitSuite));
                    Assert.IsNull(settings.Get(Settings.CockpitSource));
                }
                finally
                {
                    Directory.Delete(directory, true);
                }
            })
            .Step("An empty flag or variable does not hide appsettings, and a JSON array reads as a list", context =>
            {
                var configRoot = new ConfigurationBuilder()
                    .AddJsonStream(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("""{ "TestFuzn": { "TargetEnvironment": "dev", "TagsFilterExclude": ["slow", "flaky"] } }""")))
                    .Build();
                var environment = new FakeEnvironment(("TESTFUZN_TARGET_ENVIRONMENT", " "));

                var settings = new SettingsReader(new ArgumentsParser().Parse(["--target-environment="]), environment, configRoot);

                Assert.AreEqual("dev", settings.Get(Settings.TargetEnvironment));
                Assert.AreEqual("slow,flaky", settings.Get(Settings.TagsFilterExclude));
            });
    }

    [Test]
    public async Task Verify_the_environments_come_early_from_appsettings_and_the_node_file()
    {
        await Scenario()
            .Step("The node file's target environment wins and picks the target file; an environment file cannot name one", context =>
            {
                var directory = WriteFiles(
                    ("appsettings.json", """{ "TestFuzn": { "TargetEnvironment": "dev", "ExecutionEnvironment": "local" }, "From": "base" }"""),
                    ("appsettings.node-box.json", """{ "TestFuzn": { "TargetEnvironment": "staging" } }"""),
                    ("appsettings.target-staging.json", """{ "TestFuzn": { "TargetEnvironment": "prod", "ExecutionEnvironment": "ci" }, "From": "staging" }"""),
                    ("appsettings.target-dev.json", """{ "From": "dev" }"""));
                try
                {
                    var (settings, configuration, targetEnvironment, executionEnvironment) =
                        SettingsReader.Load(null, new FakeEnvironment(), new DirectoryLoader(directory), "box");

                    Assert.AreEqual("staging", targetEnvironment);
                    Assert.AreEqual("local", executionEnvironment);
                    Assert.AreEqual("staging", configuration["From"]);
                    Assert.AreEqual("staging", settings.Get(Settings.TargetEnvironment));
                }
                finally
                {
                    Directory.Delete(directory, true);
                }
            })
            .Step("A flag picks the environment over the files", context =>
            {
                var directory = WriteFiles(
                    ("appsettings.json", """{ "TestFuzn": { "TargetEnvironment": "dev" } }"""),
                    ("appsettings.target-test.json", """{ "From": "test" }"""));
                try
                {
                    var args = new ArgumentsParser().Parse(["--target-environment=test"]);

                    var (_, configuration, targetEnvironment, _) = SettingsReader.Load(args, new FakeEnvironment(), new DirectoryLoader(directory), "box");

                    Assert.AreEqual("test", targetEnvironment);
                    Assert.AreEqual("test", configuration["From"]);
                }
                finally
                {
                    Directory.Delete(directory, true);
                }
            });
    }

    private static string WriteFiles(params (string Name, string Content)[] files)
    {
        var directory = Path.Combine(Path.GetTempPath(), "testfuzn-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        foreach (var file in files)
            File.WriteAllText(Path.Combine(directory, file.Name), file.Content);
        return directory;
    }

    private sealed class DirectoryLoader : IConfigurationLoader
    {
        private readonly string _directory;

        public DirectoryLoader(string directory)
        {
            _directory = directory;
        }

        public IConfigurationRoot LoadConfigRoot(string executionEnvironment, string targetEnvironment, string nodeName)
        {
            return new ConfigurationLoader().LoadConfigRoot(_directory, executionEnvironment, targetEnvironment, nodeName);
        }

        public IConfigurationRoot LoadBaseAndNode(string nodeName)
        {
            return new ConfigurationLoader().LoadConfigRoot(_directory, "", "", nodeName);
        }
    }
}
