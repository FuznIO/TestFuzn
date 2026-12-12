using System.Text;

namespace Fuzn.TestFuzn.Internals.Terminal;

internal static class LogoWidget
{
    public const int MinimumWidthForLogo = 80;

    public const int Margin = 2;

    public const int MarkWidth = 11;

    private const int ArtWidth = 76;

    private const int ArtPixelHeight = 12;

    private const int ShadowOffset = 1;

    public const int BannerWidth = Margin + ArtWidth + ShadowOffset;

    public const int BannerHeight = (ArtPixelHeight + ShadowOffset + 1) / 2;

    public const int CompactWidth = 10;

    public const int CompactHeight = 1;

    private const string Mark = "⬢";
    private const string Wordmark = "TestFuzn";

    private const char Empty = '.';
    private const char MarkPixel = 'M';
    private const char TextPixel = 'T';
    private const char ShadowPixel = 'S';

    private static readonly string[] Art =
    {
        "....###.......##########.....................#######........................",
        "..#######.....##########.....................#######........................",
        "###########.......##...................##....##.............................",
        "#####.#####.......##...................##....##.............................",
        "####...####.......##...#####...######.######.##......##...##.#######.######.",
        "###.....###.......##..#######.#######.######.######..##...##.#######.#######",
        "###.....###.......##..##...##.##.......##....######..##...##.....##..##...##",
        "####...####.......##..#######.######...##....##......##...##....##...##...##",
        "#####.#####.......##..#######..######..##....##......##...##...##....##...##",
        "###########.......##..##...........##..##....##......##...##..##.....##...##",
        "..#######.........##..#######.#######..#####.##......#######.#######.##...##",
        "....###...........##...######.######....####.##.......######.#######.##...##"
    };

    private static readonly char[,] Pixels = BuildPixels();

    public static LogoVariant SelectVariant(int availableWidth, int availableHeight)
    {
        if (availableWidth >= BannerWidth && availableHeight >= BannerHeight)
            return LogoVariant.Banner;

        if (availableWidth >= CompactWidth && availableHeight >= CompactHeight)
            return LogoVariant.Compact;

        return LogoVariant.None;
    }

    public static IReadOnlyList<RenderedLine> Render(int availableWidth, int availableHeight, ColorMode colorMode)
    {
        var variant = SelectVariant(availableWidth, availableHeight);
        if (variant == LogoVariant.Banner)
            return RenderBanner(colorMode);

        if (variant == LogoVariant.Compact)
            return new[] { RenderCompact(colorMode) };

        return Array.Empty<RenderedLine>();
    }

    internal static TerminalColor GradientAt(int column, int row)
    {
        var position = (((double)column / (MarkWidth - 1)) + ((double)row / ((ArtPixelHeight / 2) - 1))) / 2;
        var start = BrandColors.SymbolGreen;
        var end = BrandColors.SymbolTeal;
        return TerminalColor.FromRgb(
            InterpolateChannel(start.Red, end.Red, position),
            InterpolateChannel(start.Green, end.Green, position),
            InterpolateChannel(start.Blue, end.Blue, position));
    }

    private static char[,] BuildPixels()
    {
        var pixels = new char[BannerHeight * 2, BannerWidth];
        for (var y = 0; y < pixels.GetLength(0); y++)
            for (var x = 0; x < pixels.GetLength(1); x++)
                pixels[y, x] = Empty;

        for (var y = 0; y < ArtPixelHeight; y++)
            for (var x = 0; x < ArtWidth; x++)
                if (Art[y][x] == '#')
                    pixels[y, Margin + x] = x < MarkWidth ? MarkPixel : TextPixel;

        for (var y = 0; y < ArtPixelHeight; y++)
            for (var x = 0; x < ArtWidth; x++)
                if (Art[y][x] == '#' && pixels[y + ShadowOffset, Margin + x + ShadowOffset] == Empty)
                    pixels[y + ShadowOffset, Margin + x + ShadowOffset] = ShadowPixel;

        return pixels;
    }

    private static IReadOnlyList<RenderedLine> RenderBanner(ColorMode colorMode)
    {
        var lines = new RenderedLine[BannerHeight];
        for (var row = 0; row < BannerHeight; row++)
            lines[row] = new RenderedLine(RenderBannerRow(row, colorMode), BannerWidth);

        return lines;
    }

    private static string RenderBannerRow(int row, ColorMode colorMode)
    {
        if (colorMode == ColorMode.None || colorMode == ColorMode.Monochrome)
        {
            var plain = new StringBuilder(BannerWidth);
            for (var column = 0; column < BannerWidth; column++)
                plain.Append(Glyph(IsSolid(Pixels[row * 2, column]), IsSolid(Pixels[(row * 2) + 1, column])));

            if (colorMode == ColorMode.Monochrome)
                return AnsiCodes.Bold + plain + AnsiCodes.Reset;

            return plain.ToString();
        }

        var builder = new StringBuilder(BannerWidth * 20);
        var currentStyle = string.Empty;
        for (var column = 0; column < BannerWidth; column++)
        {
            var top = Pixels[row * 2, column];
            var bottom = Pixels[(row * 2) + 1, column];
            var (glyph, style) = StyleCell(top, bottom, column, row, colorMode);
            if (style != currentStyle)
            {
                if (currentStyle.Length > 0)
                    builder.Append(AnsiCodes.Reset);
                builder.Append(style);
                currentStyle = style;
            }

            builder.Append(glyph);
        }

        if (currentStyle.Length > 0)
            builder.Append(AnsiCodes.Reset);

        return builder.ToString();
    }

    private static bool IsSolid(char pixel)
    {
        return pixel == MarkPixel || pixel == TextPixel;
    }

    private static char Glyph(bool top, bool bottom)
    {
        if (top && bottom)
            return '█';
        if (top)
            return '▀';
        if (bottom)
            return '▄';
        return ' ';
    }

    private static (char Glyph, string Style) StyleCell(char top, char bottom, int column, int row, ColorMode colorMode)
    {
        if (top == Empty && bottom == Empty)
            return (' ', string.Empty);

        if (top == bottom || top == Empty || bottom == Empty)
        {
            var pixel = top == Empty ? bottom : top;
            return (Glyph(top != Empty, bottom != Empty), ForegroundFor(pixel, column, row, colorMode));
        }

        var solidOnTop = top != ShadowPixel;
        var solid = solidOnTop ? top : bottom;
        return (solidOnTop ? '▀' : '▄', ForegroundFor(solid, column, row, colorMode) + ShadowBackground(colorMode));
    }

    private static string ForegroundFor(char pixel, int column, int row, ColorMode colorMode)
    {
        if (pixel == TextPixel)
            return string.Empty;

        if (pixel == ShadowPixel)
        {
            if (colorMode == ColorMode.Colors16)
                return AnsiCodes.Foreground(BrandColors.Colors16Shadow);
            return AnsiCodes.ForegroundTrueColor(BrandColors.Shadow.Red, BrandColors.Shadow.Green, BrandColors.Shadow.Blue);
        }

        if (colorMode == ColorMode.Colors16)
            return AnsiCodes.Foreground(BrandColors.Colors16Symbol);

        var color = GradientAt(column - Margin, row);
        return AnsiCodes.ForegroundTrueColor(color.Red, color.Green, color.Blue);
    }

    private static string ShadowBackground(ColorMode colorMode)
    {
        if (colorMode == ColorMode.Colors16)
            return AnsiCodes.Background(BrandColors.Colors16Shadow);
        return AnsiCodes.BackgroundTrueColor(BrandColors.Shadow.Red, BrandColors.Shadow.Green, BrandColors.Shadow.Blue);
    }

    private static byte InterpolateChannel(byte start, byte end, double position)
    {
        return (byte)Math.Round(start + ((end - start) * position), MidpointRounding.AwayFromZero);
    }

    private static RenderedLine RenderCompact(ColorMode colorMode)
    {
        switch (colorMode)
        {
            case ColorMode.None:
                return new RenderedLine(Mark + " " + Wordmark, CompactWidth);
            case ColorMode.Monochrome:
                return new RenderedLine(Mark + " " + AnsiCodes.Bold + Wordmark + AnsiCodes.Reset, CompactWidth);
            case ColorMode.Colors16:
                return new RenderedLine(AnsiCodes.Foreground(BrandColors.Colors16Symbol) + Mark + AnsiCodes.Reset + " " + AnsiCodes.Bold + Wordmark + AnsiCodes.Reset, CompactWidth);
            case ColorMode.TrueColor:
                return new RenderedLine(
                    AnsiCodes.ForegroundTrueColor(BrandColors.SymbolGreen.Red, BrandColors.SymbolGreen.Green, BrandColors.SymbolGreen.Blue) + Mark + AnsiCodes.Reset
                        + " " + AnsiCodes.Bold + Wordmark + AnsiCodes.Reset,
                    CompactWidth);
            default:
                throw new ArgumentOutOfRangeException(nameof(colorMode), colorMode, "Unknown color mode.");
        }
    }
}
