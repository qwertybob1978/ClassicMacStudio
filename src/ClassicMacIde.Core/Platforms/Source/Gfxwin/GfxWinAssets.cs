using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Platforms.Source.Gfxwin;

/// <summary>The gfxwin runtime library shipped inside the IDE (single source: <c>platforms/c64/gfxwin</c>).</summary>
public static class GfxWinRuntime
{
    /// <summary>Runtime files copied into every gfxwin project (the generated <c>gfxwin_cfg.h</c> is written separately).</summary>
    public static IReadOnlyList<string> FileNames { get; } =
        ["gfxwin.h", "gfxwin.c", "gfxwin_hw.c", "gfxwin_font.h", "gfxwin_icons.h"];

    public static string Read(string fileName)
    {
        var assembly = typeof(GfxWinRuntime).Assembly;
        using var stream = assembly.GetManifestResourceStream("gfxwin/" + fileName) ??
            throw new FileNotFoundException($"The gfxwin runtime file '{fileName}' is not embedded.");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

/// <summary>
/// The bitmap font and icons of gfxwin, read from the same C headers the C64 runtime compiles, so the designer measures
/// and draws text exactly as the machine does.
/// </summary>
public static class GfxWinAssets
{
    public const int FirstGlyph = 32;
    public const int GlyphRows = 7;
    public const int IconCount = 4;
    public const int IconSize = 16;

    private static readonly Lazy<byte[][]> FontCache = new(() => ParseFont(GfxWinRuntime.Read("gfxwin_font.h")));
    private static readonly Lazy<string[][]> IconCache = new(() => ParseIcons(GfxWinRuntime.Read("gfxwin_icons.h")));

    /// <summary>The 95 glyphs (ASCII 32..126), five column bytes each, bit 0 = top row.</summary>
    public static IReadOnlyList<byte[]> Font => FontCache.Value;

    /// <summary>The icons as 16 rows of 16 characters ('X' = ink).</summary>
    public static IReadOnlyList<string[]> Icons => IconCache.Value;

    internal static byte[][] ParseFont(string header)
    {
        var glyphs = Regex.Matches(header, @"\{\s*0x([0-9A-Fa-f]{2})\s*,\s*0x([0-9A-Fa-f]{2})\s*,\s*0x([0-9A-Fa-f]{2})\s*,\s*0x([0-9A-Fa-f]{2})\s*,\s*0x([0-9A-Fa-f]{2})\s*\}")
            .Select(match => Enumerable.Range(1, 5).Select(group => Convert.ToByte(match.Groups[group].Value, 16)).ToArray())
            .ToArray();
        if (glyphs.Length != 95)
        {
            throw new InvalidDataException($"gfxwin_font.h holds {glyphs.Length} glyphs, expected 95.");
        }

        return glyphs;
    }

    internal static string[][] ParseIcons(string header)
    {
        var rows = Regex.Matches(header, "\"([.X]{16})\"").Select(match => match.Groups[1].Value).ToArray();
        if (rows.Length != IconCount * IconSize)
        {
            throw new InvalidDataException($"gfxwin_icons.h holds {rows.Length} icon rows, expected {IconCount * IconSize}.");
        }

        return Enumerable.Range(0, IconCount).Select(icon => rows.Skip(icon * IconSize).Take(IconSize).ToArray()).ToArray();
    }

    /// <summary>The first used column and the width in pixels of a glyph (blank columns are trimmed; a space is 3 wide).</summary>
    public static (int First, int Width) GlyphExtent(char character)
    {
        var glyph = Font[GlyphIndex(character)];
        var first = Array.FindIndex(glyph, column => column != 0);
        if (first < 0)
        {
            return (0, 3);
        }

        var last = Array.FindLastIndex(glyph, column => column != 0);
        return (first, last - first + 1);
    }

    public static int GlyphIndex(char character) =>
        character is >= (char)FirstGlyph and <= (char)126 ? character - FirstGlyph : '?' - FirstGlyph;

    /// <summary>Pixels a text needs (glyph widths plus one pixel between glyphs); equals <c>gw_text_width</c> in C.</summary>
    public static int TextWidth(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        return text.Sum(character => GlyphExtent(character).Width + 1) - 1;
    }
}
