using Fuzn.TestFuzn.Internals.Asserts;

namespace Fuzn.TestFuzn.Internals.Terminal;

internal static class AssertsLayout
{
    internal const string Header = "Asserts";

    internal const string NoAsserts = "This test declares no asserts. It passes whatever the numbers are.";

    private const string Indent = "  ";

    public static List<string?> SummaryLines(IReadOnlyList<LoadAssertResult> asserts)
    {
        if (asserts == null || asserts.Count == 0)
            return new List<string?> { "[" + LiveDashboardLayout.SecondaryStyle + "]" + NoAsserts + "[/]" };

        return Lines(asserts);
    }

    public static List<string?> Lines(IReadOnlyList<LoadAssertResult> asserts)
    {
        var lines = new List<string?>();
        if (asserts == null || asserts.Count == 0)
            return lines;

        var nameWidth = asserts.Max(assert => assert.Name.Length);
        var limitWidth = asserts.Max(assert => assert.Limit.Length);
        var valueWidth = asserts.Max(assert => ValueText(assert).Length);

        foreach (var phase in asserts.Select(assert => assert.Phase).Distinct())
        {
            lines.Add("[" + LiveDashboardLayout.SecondaryStyle + "]" + LoadAssertResult.PhaseText(phase) + "[/]");
            foreach (var assert in asserts.Where(assert => assert.Phase == phase))
            {
                var text = Indent + assert.Name.PadRight(nameWidth) + Indent + assert.Limit.PadRight(limitWidth) + Indent
                    + ValueText(assert).PadRight(valueWidth) + Indent + assert.OutcomeText();
                var escaped = MarkupParser.Escape(MarkupText.SanitizeControlCharacters(text));
                if (assert.IsFailed)
                    lines.Add("[" + LiveDashboardLayout.FailedStyle + "]" + escaped + "[/]");
                else if (assert.IsPassed)
                    lines.Add(escaped);
                else
                    lines.Add("[" + LiveDashboardLayout.SecondaryStyle + "]" + escaped + "[/]");
            }
        }

        return lines;
    }

    private static string ValueText(LoadAssertResult assert)
    {
        if (assert.ValueText == null)
            return "-";
        return assert.ValueText;
    }
}
