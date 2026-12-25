using System.Globalization;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The colours of a Sega game: <c>palette.cmspal</c> (Palette editor) holds what the 16 logical colours of the art look
/// like, 16 of 64 colours on the Master System and 16 of 4096 on the Game Gear. The build turns it into
/// <c>sega_palette.h</c>, which fills both palettes of the video processor. Colour 0 is clear in a sprite.
/// </summary>
public static class SegaArt
{
    public const string PaletteFile = "palette.cmspal";
    public const string HeaderFile = "sega_palette.h";

    /// <summary>black, white, red, cyan, purple, green, blue, yellow, orange, brown, pink, dark grey, grey, light green,
    /// light blue, light grey.</summary>
    private static readonly int[] MasterSystem =
    [
        0x000000, 0xFFFFFF, 0xAA0000, 0x55FFFF, 0xAA00AA, 0x00AA00, 0x0055AA, 0xFFFF55,
        0xFFAA00, 0xAA5500, 0xFF5555, 0x555555, 0xAAAAAA, 0x55FF55, 0x55AAFF, 0xAAAAFF,
    ];

    private static readonly int[] GameGear =
    [
        0x000000, 0xFFFFFF, 0x993322, 0x66DDEE, 0x8844AA, 0x44AA44, 0x3344BB, 0xEEEE66,
        0xDD8833, 0x775500, 0xEE7766, 0x444444, 0x777777, 0xAAFF99, 0x7788EE, 0xBBBBBB,
    ];

    /// <summary>The colours a new project starts with, as the console shows them.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> DefaultColors(string platformId)
    {
        var mode = PaletteCapabilities.For(platformId);
        return (platformId == Sega.GameGearId ? GameGear : MasterSystem)
            .Select(value => mode.Snap(new ClassicMacRgbColor((byte)(value >> 16), (byte)(value >> 8), (byte)value))).ToArray();
    }

    public static PaletteDocument DefaultPalette(string platformId) =>
        new(platformId, PaletteCapabilities.For(platformId).ModeId, DefaultColors(platformId));

    public static string Header(string platformId, PaletteDocument palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        if (palette.Colors.Count < 16)
        {
            throw new InvalidDataException($"{PaletteFile}: the games use 16 colours; the palette has {palette.Colors.Count}.");
        }

        var mode = PaletteCapabilities.For(platformId);
        var gameGear = platformId == Sega.GameGearId;
        var values = palette.Colors.Take(16).Select(color => gameGear
            ? "0x" + (mode.Quantize(color.Red) | (mode.Quantize(color.Green) << 4) | (mode.Quantize(color.Blue) << 8)).ToString("X3", CultureInfo.InvariantCulture)
            : "0x" + (mode.Quantize(color.Red) | (mode.Quantize(color.Green) << 2) | (mode.Quantize(color.Blue) << 4)).ToString("X2", CultureInfo.InvariantCulture));
        var type = gameGear ? "unsigned int" : "unsigned char";
        var layout = gameGear ? "0x0BGR, four bits each" : "00BBGGRR, two bits each";
        return LicenseHeader.Apply(HeaderFile, $$"""
            /* Made from {{PaletteFile}} by the build: edit the colours in the Palette editor, not here. {{layout}}. */
            #ifndef CMS_SEGA_PALETTE_H
            #define CMS_SEGA_PALETTE_H

            static const {{type}} sega_game_palette[16] = { {{string.Join(", ", values)}} };

            #endif

            """.ReplaceLineEndings("\n"));
    }
}
