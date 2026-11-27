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
                CollectionAssert.Contains(names, "cockpit");
                CollectionAssert.Contains(names, "cluster");
                CollectionAssert.Contains(names, "cockpit-suite");
                CollectionAssert.DoesNotContain(names, "results-directory");
                Assert.AreEqual(Settings.All.Length - 1, names.Count);
            })
            .Step("A switch takes no value or one; any other setting takes exactly one", context =>
            {
                var options = new TestFuznCommandLineOptions().GetCommandLineOptions().ToDictionary(option => option.Name);

                Assert.AreEqual(ArgumentArity.ZeroOrOne, options["cockpit"].Arity);
                Assert.AreEqual(ArgumentArity.ZeroOrOne, options["cluster"].Arity);
                Assert.AreEqual(ArgumentArity.ZeroOrOne, options["cockpit-open-browser"].Arity);
                Assert.AreEqual(ArgumentArity.ExactlyOne, options["target-environment"].Arity);
            })
            .Step("Read passes the given flags on by name, and a bare switch is on", context =>
            {
                var flags = TestFuznCommandLineOptions.Read(new FakeCommandLineOptions(("target-environment", "staging"), ("cockpit", null), ("cluster", "false")));

                Assert.AreEqual(3, flags.Count);
                Assert.AreEqual("staging", flags["target-environment"]);
                Assert.AreEqual("true", flags["cockpit"]);
                Assert.AreEqual("false", flags["cluster"]);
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
