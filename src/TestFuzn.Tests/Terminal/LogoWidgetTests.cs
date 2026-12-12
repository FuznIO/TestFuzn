using Fuzn.TestFuzn.Internals.Terminal;

namespace Fuzn.TestFuzn.Tests.Terminal;

[TestClass]
[Tags("unit")]
public class LogoWidgetTests : Test
{
    private const string BannerFirstRow = "    ▄▄███▄▄     ██████████                     ███████                         ";
    private const string BannerSixthRow = "    ▀▀███▀▀         ██  ▀██████ ██████▀  ▀████ ██      ▀██████ ███████ ██   ██ ";

    [Test]
    public async Task Verify_logo_banner_golden_frames_per_color_mode()
    {
        await Scenario()
            .Step("Color mode None renders the plain art with a two column margin as a perfect 79 by 7 rectangle", context =>
            {
                var lines = LogoWidget.Render(LogoWidget.BannerWidth, LogoWidget.BannerHeight, ColorMode.None);

                Assert.HasCount(7, lines);
                Assert.AreEqual(BannerFirstRow, lines[0].Text);
                Assert.AreEqual(BannerSixthRow, lines[5].Text);
                Assert.AreEqual(new string(' ', 79), lines[6].Text);

                foreach (var line in lines)
                {
                    Assert.AreEqual(79, line.Width);
                    Assert.AreEqual(79, line.Text.Length);
                    Assert.DoesNotContain("\u001b", line.Text);
                }
            })
            .Step("TrueColor sweeps the mark from brand green to brand teal and draws a slate drop shadow under the mark and the wordmark", context =>
            {
                var lines = LogoWidget.Render(LogoWidget.BannerWidth, LogoWidget.BannerHeight, ColorMode.TrueColor);

                Assert.AreEqual(TerminalColor.FromRgb(0x3F, 0xE5, 0x83), LogoWidget.GradientAt(0, 0));
                Assert.AreEqual(TerminalColor.FromRgb(0x30, 0xC2, 0xC6), LogoWidget.GradientAt(LogoWidget.MarkWidth - 1, 5));

                var markStart = LogoWidget.GradientAt(0, 1);
                Assert.StartsWith("  " + AnsiCodes.ForegroundTrueColor(markStart.Red, markStart.Green, markStart.Blue) + "█", lines[1].Text);

                var shadow = AnsiCodes.ForegroundTrueColor(0x47, 0x55, 0x69);
                Assert.Contains(shadow + "▀", lines[6].Text);
                Assert.Contains(AnsiCodes.BackgroundTrueColor(0x47, 0x55, 0x69) + "▀", string.Concat(lines.Select(line => line.Text)));

                Assert.StartsWith(new string(' ', 7) + shadow + "▀▀▀" + AnsiCodes.Reset, lines[6].Text);

                foreach (var line in lines)
                {
                    Assert.AreEqual(LogoWidget.BannerWidth, line.Width);
                    Assert.AreEqual(LogoWidget.BannerWidth, StripAnsi(line.Text).Length);
                }
            })
            .Step("Colors16 uses cyan for the mark and dark gray for the shadow, with no true colors", context =>
            {
                var lines = LogoWidget.Render(LogoWidget.BannerWidth, LogoWidget.BannerHeight, ColorMode.Colors16);

                Assert.StartsWith("  " + AnsiCodes.Foreground(ConsoleColor.Cyan) + "█", lines[1].Text);
                Assert.Contains(AnsiCodes.Foreground(ConsoleColor.DarkGray) + "▀", lines[6].Text);

                foreach (var line in lines)
                {
                    Assert.DoesNotContain("38;2;", line.Text);
                    Assert.AreEqual(LogoWidget.BannerWidth, StripAnsi(line.Text).Length);
                }
            })
            .Step("Monochrome renders the plain banner bold without colors or shadow", context =>
            {
                var plainLines = LogoWidget.Render(LogoWidget.BannerWidth, LogoWidget.BannerHeight, ColorMode.None);
                var lines = LogoWidget.Render(LogoWidget.BannerWidth, LogoWidget.BannerHeight, ColorMode.Monochrome);

                Assert.HasCount(LogoWidget.BannerHeight, lines);
                for (var row = 0; row < lines.Count; row++)
                    Assert.AreEqual(AnsiCodes.Bold + plainLines[row].Text + AnsiCodes.Reset, lines[row].Text, $"Row mismatch at row {row}");
            });
    }

    [Test]
    public async Task Verify_logo_compact_golden_frames_per_color_mode()
    {
        await Scenario()
            .Step("TrueColor colors the hexagon in brand green with the wordmark bold", context =>
            {
                var line = Assert.ContainsSingle(LogoWidget.Render(LogoWidget.CompactWidth, LogoWidget.CompactHeight, ColorMode.TrueColor));

                Assert.AreEqual(AnsiCodes.ForegroundTrueColor(0x3F, 0xE5, 0x83) + "⬢" + AnsiCodes.Reset + " " + AnsiCodes.Bold + "TestFuzn" + AnsiCodes.Reset, line.Text);
                Assert.AreEqual(LogoWidget.CompactWidth, line.Width);
            })
            .Step("Colors16 colors the hexagon cyan with the wordmark bold", context =>
            {
                var line = Assert.ContainsSingle(LogoWidget.Render(LogoWidget.CompactWidth, LogoWidget.CompactHeight, ColorMode.Colors16));

                Assert.AreEqual(AnsiCodes.Foreground(ConsoleColor.Cyan) + "⬢" + AnsiCodes.Reset + " " + AnsiCodes.Bold + "TestFuzn" + AnsiCodes.Reset, line.Text);
                Assert.AreEqual(LogoWidget.CompactWidth, line.Width);
            })
            .Step("Monochrome keeps the bold wordmark but drops the hexagon's color", context =>
            {
                var line = Assert.ContainsSingle(LogoWidget.Render(LogoWidget.CompactWidth, LogoWidget.CompactHeight, ColorMode.Monochrome));

                Assert.AreEqual("⬢ " + AnsiCodes.Bold + "TestFuzn" + AnsiCodes.Reset, line.Text);
                Assert.AreEqual(LogoWidget.CompactWidth, line.Width);
            })
            .Step("Color mode None renders plain text with the hexagon one column wide", context =>
            {
                var line = Assert.ContainsSingle(LogoWidget.Render(LogoWidget.CompactWidth, LogoWidget.CompactHeight, ColorMode.None));

                Assert.AreEqual("⬢ TestFuzn", line.Text);
                Assert.DoesNotContain("\u001b", line.Text);

                Assert.AreEqual(10, line.Width);
                Assert.AreEqual(10, line.Text.Length);
            });
    }

    [Test]
    public async Task Verify_logo_variant_selection_boundaries()
    {
        await Scenario()
            .Step("The banner needs exactly 79 by 7 and one short in either dimension falls back to compact", context =>
            {
                Assert.AreEqual(LogoVariant.Banner, LogoWidget.SelectVariant(79, 7));
                Assert.AreEqual(LogoVariant.Banner, LogoWidget.SelectVariant(200, 50));
                Assert.AreEqual(LogoVariant.Compact, LogoWidget.SelectVariant(78, 7));
                Assert.AreEqual(LogoVariant.Compact, LogoWidget.SelectVariant(79, 6));
            })
            .Step("The compact wordmark needs exactly 10 by 1 and one short selects none", context =>
            {
                Assert.AreEqual(LogoVariant.Compact, LogoWidget.SelectVariant(10, 1));
                Assert.AreEqual(LogoVariant.None, LogoWidget.SelectVariant(9, 1));
                Assert.AreEqual(LogoVariant.None, LogoWidget.SelectVariant(10, 0));
                Assert.AreEqual(LogoVariant.None, LogoWidget.SelectVariant(0, 0));
                Assert.AreEqual(LogoVariant.None, LogoWidget.SelectVariant(-1, -1));
            })
            .Step("Render agrees with the selected variant at the boundaries", context =>
            {
                Assert.HasCount(LogoWidget.BannerHeight, LogoWidget.Render(79, 7, ColorMode.None));

                Assert.AreEqual("⬢ TestFuzn", Assert.ContainsSingle(LogoWidget.Render(78, 7, ColorMode.None)).Text);
                Assert.AreEqual("⬢ TestFuzn", Assert.ContainsSingle(LogoWidget.Render(79, 6, ColorMode.None)).Text);

                Assert.IsEmpty(LogoWidget.Render(9, 1, ColorMode.None));
                Assert.IsEmpty(LogoWidget.Render(10, 0, ColorMode.None));
            });
    }

    private static string StripAnsi(string text)
    {
        return System.Text.RegularExpressions.Regex.Replace(text, "\u001b\\[[0-9;]*m", string.Empty);
    }
}
