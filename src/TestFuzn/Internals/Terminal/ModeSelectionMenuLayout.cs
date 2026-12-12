namespace Fuzn.TestFuzn.Internals.Terminal;

internal static class ModeSelectionMenuLayout
{
    private const string HighlightStyle = BrandColors.AccentStyle;
    private const string SecondaryStyle = "dim";
    private const string Pointer = "▸";

    private static readonly RenderedLine BlankLine = new RenderedLine(string.Empty, 0);

    private static readonly KeyHint[] FooterHints =
    {
        new KeyHint("↑↓", "move"),
        new KeyHint("enter", "run"),
        new KeyHint("esc", "quit")
    };

    public static IReadOnlyList<RenderedLine> Render(ModeSelectionMenuState state, string testName, int width, int height, ColorMode colorMode)
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state), "State cannot be null.");

        if (width < 1)
            return Array.Empty<RenderedLine>();

        var lines = new List<RenderedLine>
        {
            MarkupText.RenderTruncated("[bold]Select a mode[/]", width, colorMode),
            MarkupText.RenderTruncated("[" + SecondaryStyle + "]" + MarkupParser.Escape(testName) + "[/]", width, colorMode),
            BlankLine
        };

        var nameWidth = state.Modes.Max(mode => mode.Name.Length);
        for (var position = 0; position < state.Modes.Count; position++)
        {
            var name = MarkupParser.Escape(state.Modes[position].Name.PadRight(nameWidth));
            var description = MarkupParser.Escape(state.Modes[position].Description);
            var markup = position == state.Position
                ? "[" + HighlightStyle + "]" + Pointer + " " + name + "  " + description + "[/]"
                : "  " + name + "  [" + SecondaryStyle + "]" + description + "[/]";
            lines.Add(MarkupText.RenderTruncated(markup, width, colorMode));
        }

        if (height >= 1)
        {
            var contentHeight = height - 1;
            if (lines.Count > contentHeight)
                lines.RemoveRange(contentHeight, lines.Count - contentHeight);

            while (lines.Count < contentHeight)
                lines.Add(BlankLine);
        }

        lines.AddRange(KeyHintBarWidget.Render(FooterHints, width, colorMode));
        return lines;
    }
}
