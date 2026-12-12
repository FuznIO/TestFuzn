using System.Diagnostics.CodeAnalysis;
using Fuzn.TestFuzn.Adapters;
using Fuzn.TestFuzn.Internals;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace Fuzn.TestFuzn.Tests.Runner;

[TestClass]
[Tags("unit")]
public class TestFuznCommandLineOptionsTests : Test
{
    [Test]
    public async Task Verify_dotnet_test_gets_every_TestFuzn_flag_except_results_directory()
    {
        await Scenario()
            .Step("The registered options are all settings without --results-directory, which is MSTest's own", context =>
            {
                var options = new TestFuznCommandLineOptions().GetCommandLineOptions().ToList();
                var names = options.Select(option => option.Name).ToList();

                CollectionAssert.Contains(names, "target-environment");
                CollectionAssert.Contains(names, "mode");
                CollectionAssert.DoesNotContain(names, "cockpit");
                CollectionAssert.DoesNotContain(names, "cluster");
                CollectionAssert.Contains(names, "cockpit-suite");
                CollectionAssert.Contains(names, "cockpit-send-results");
                CollectionAssert.DoesNotContain(names, "results-directory");
                Assert.AreEqual(Settings.All.Length, names.Count);
            })
            .Step("A switch takes no value or one; any other setting takes exactly one", context =>
            {
                var options = new TestFuznCommandLineOptions().GetCommandLineOptions().ToDictionary(option => option.Name);

                Assert.AreEqual(ArgumentArity.ZeroOrOne, options["mode"].Arity);
                Assert.AreEqual(ArgumentArity.ZeroOrOne, options["cockpit-send-results"].Arity);
                Assert.AreEqual(ArgumentArity.ExactlyOne, options["target-environment"].Arity);
            })
            .Step("Read passes the given options on by name, and a bare switch is on", context =>
            {
                var values = TestFuznCommandLineOptions.Read(new FakeCommandLineOptions(("target-environment", "staging"), ("cockpit-send-results", null)));

                Assert.AreEqual(2, values.Count);
                Assert.AreEqual("staging", values["target-environment"]);
                Assert.AreEqual("true", values["cockpit-send-results"]);
            })
            .Step("--mode stops an MSTest run with the usage, and Read never passes it on", async context =>
            {
                foreach (var value in new[] { "cluster", null })
                {
                    var given = new FakeCommandLineOptions(("mode", value));

                    var result = await new TestFuznCommandLineOptions().ValidateCommandLineOptionsAsync(given);

                    Assert.IsFalse(result.IsValid);
                    Assert.AreEqual(Settings.ModeUsage, result.ErrorMessage);
                    Assert.AreEqual(0, TestFuznCommandLineOptions.Read(given).Count);
                }

                var valid = await new TestFuznCommandLineOptions().ValidateCommandLineOptionsAsync(new FakeCommandLineOptions(("target-environment", "staging")));
                Assert.IsTrue(valid.IsValid);
            });
    }

    private sealed class FakeCommandLineOptions : ICommandLineOptions
    {
        private readonly Dictionary<string, string?> _values;

        public FakeCommandLineOptions(params (string Name, string? Value)[] values)
        {
            _values = values.ToDictionary(value => value.Name, value => value.Value);
        }

        public bool IsOptionSet(string optionName) => _values.ContainsKey(optionName);

        public bool TryGetOptionArgumentList(string optionName, [NotNullWhen(true)] out string[]? arguments)
        {
            if (_values.TryGetValue(optionName, out var value))
            {
                arguments = value == null ? [] : [value];
                return true;
            }
            arguments = null;
            return false;
        }
    }
}
