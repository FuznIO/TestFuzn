namespace Fuzn.TestFuzn.Internals.Terminal;

internal static class BrandColors
{
    public static readonly TerminalColor SymbolGreen = TerminalColor.FromRgb(0x3F, 0xE5, 0x83);

    public static readonly TerminalColor SymbolTeal = TerminalColor.FromRgb(0x30, 0xC2, 0xC6);

    public static readonly TerminalColor Shadow = TerminalColor.FromRgb(0x47, 0x55, 0x69);

    public const string InfoStyle = "#3b82f6";

    public const string AccentStyle = "bold " + InfoStyle;

    public const string PassStyle = "#16a32e";

    public const string FailStyle = "#dc2626";

    public const string WarningStyle = "#f57c00";

    public static readonly ConsoleColor Colors16Symbol = ConsoleColor.Cyan;

    public static readonly ConsoleColor Colors16Shadow = ConsoleColor.DarkGray;
}
