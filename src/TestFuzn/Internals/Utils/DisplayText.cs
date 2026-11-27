namespace Fuzn.TestFuzn.Internals.Utils;

internal static class DisplayText
{
    // Same rule as Cockpit: names stay as in the code, and only the screen shows "_" as a space.
    public static string Readable(string? text)
    {
        if (text == null)
            return string.Empty;
        if (text.Contains(' ') || !text.Contains('_'))
            return text;
        return text.Replace('_', ' ');
    }
}
