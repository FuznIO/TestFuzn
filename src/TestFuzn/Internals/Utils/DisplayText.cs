namespace Fuzn.TestFuzn.Internals.Utils;

internal static class DisplayText
{
    // Cockpit's default for C# suites: the words only avoid name clashes in code, so the screen hides them.
    private static readonly string[] HiddenGroupWords = ["Tests", "Test"];

    // Same rule as Cockpit: names stay as in the code, and only the screen shows "_" as a space.
    public static string Readable(string? text)
    {
        if (text == null)
            return string.Empty;
        if (text.Contains(' ') || !text.Contains('_'))
            return text;
        return text.Replace('_', ' ');
    }

    public static string Group(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return string.Empty;

        var kept = name.Split('.', '+').Select(Cut).Where(level => level.Length > 0).ToList();
        if (kept.Count == 0)
            return Readable(name);
        return Readable(string.Join(".", kept));
    }

    private static string Cut(string level)
    {
        foreach (var word in HiddenGroupWords)
        {
            if (level.EndsWith(word, StringComparison.Ordinal))
                return level[..^word.Length].Trim();
        }
        return level;
    }
}
