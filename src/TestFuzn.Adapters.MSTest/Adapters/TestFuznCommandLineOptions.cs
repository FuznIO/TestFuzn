using Fuzn.TestFuzn.Internals;
using Microsoft.Testing.Platform.CommandLine;
using Microsoft.Testing.Platform.Extensions;
using Microsoft.Testing.Platform.Extensions.CommandLine;

namespace Fuzn.TestFuzn.Adapters;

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
        var settings = Options
            .Select(setting => new CommandLineOption(
                setting.Option,
                $"TestFuzn setting. Also {setting.Variable}, or {setting.Key} in appsettings.",
                setting.IsSwitch ? ArgumentArity.ZeroOrOne : ArgumentArity.ExactlyOne,
                isHidden: false));
        var mode = new CommandLineOption(Settings.ModeOption, Settings.ModeUsage, ArgumentArity.ZeroOrOne, isHidden: true);
        return settings.Append(mode).ToArray();
    }

    public Task<ValidationResult> ValidateOptionArgumentsAsync(CommandLineOption commandOption, string[] arguments)
        => ValidationResult.ValidTask;

    public Task<ValidationResult> ValidateCommandLineOptionsAsync(ICommandLineOptions commandLineOptions)
    {
        if (commandLineOptions.IsOptionSet(Settings.ModeOption))
            return ValidationResult.InvalidTask(Settings.ModeUsage);

        return ValidationResult.ValidTask;
    }

    internal static Dictionary<string, string> Read(ICommandLineOptions commandLineOptions)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var setting in Options)
        {
            if (!commandLineOptions.TryGetOptionArgumentList(setting.Option, out var arguments))
                continue;

            if (arguments is { Length: > 0 })
                values[setting.Option] = arguments[0];
            else if (setting.IsSwitch)
                values[setting.Option] = "true";
        }
        return values;
    }
}
