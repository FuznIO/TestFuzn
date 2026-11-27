using Fuzn.TestFuzn.Internals;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace Fuzn.TestFuzn.Adapters;

/// <summary>
/// Registers TestFuzn's flags with the Testing Platform, so <c>dotnet test --target-environment=staging</c> works
/// and <c>dotnet test --help</c> lists them. <c>--results-directory</c> is the platform's own option, so it is not
/// registered here.
/// </summary>
internal sealed class TestFuznCommandLineOptions : ICommandLineOptionsProvider
{
    internal static readonly Setting[] Options = Settings.All.Where(setting => setting != Settings.ResultsDirectory).ToArray();

    public string Uid => "Fuzn.TestFuzn.CommandLine";
    public string Version => typeof(TestFuznCommandLineOptions).Assembly.GetName().Version?.ToString() ?? "1.0.0";
    public string DisplayName => "TestFuzn";
    public string Description => "TestFuzn settings.";

    public Task<bool> IsEnabledAsync() => Task.FromResult(true);

    public IReadOnlyCollection<CommandLineOption> GetCommandLineOptions()
    {
        return Options
            .Select(setting => new CommandLineOption(
                setting.Flag,
                $"TestFuzn setting. Also {setting.Variable}, or {setting.Key} in appsettings.",
                setting.IsSwitch ? ArgumentArity.ZeroOrOne : ArgumentArity.ExactlyOne,
                isHidden: false))
            .ToArray();
    }

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments)
        => ValidationResult.ValidTask;

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions)
        => ValidationResult.ValidTask;

    /// <summary>
    /// The TestFuzn flags given on the command line, keyed by flag name, as the TestFuzn runner passes them.
    /// </summary>
    internal static Dictionary<string, string> Read(ICommandLineOptions commandLineOptions)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var setting in Options)
        {
            if (!commandLineOptions.TryGetOptionArgumentList(setting.Flag, out var arguments))
                continue;

            // A bare switch, e.g. --cockpit, is on.
            if (arguments is { Length: > 0 })
                values[setting.Flag] = arguments[0];
            else if (setting.IsSwitch)
                values[setting.Flag] = "true";
        }
        return values;
    }
}
