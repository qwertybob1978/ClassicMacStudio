using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The colours of the Lynx games: the 16 logical colours of the portable graphics layer as 16 of the console's 4096
/// colours. They live in the project's <c>palette.cmspal</c> (Palette editor); the build makes <c>lynx_palette.h</c>.
/// </summary>
public static class LynxArt
{
    public const string PaletteFile = "palette.cmspal";
    public const string HeaderFile = "lynx_palette.h";
    public const string ModeId = "lynx";

    /// <summary>The default colours in the order of retro_gfx.h.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> DefaultColors { get; } =
    [
        .. new[] { 0x000, 0xFFF, 0xC33, 0x6CC, 0x94B, 0x3A3, 0x34C, 0xEE4, 0xE83, 0x753, 0xE8A, 0x555, 0x888, 0x8E8, 0x78F, 0xBBB }
            .Select(rgb => new ClassicMacRgbColor((byte)((rgb >> 8) * 17), (byte)(((rgb >> 4) & 15) * 17), (byte)((rgb & 15) * 17))),
    ];

    public static PaletteDocument DefaultPalette() => new(Lynx.Id, ModeId, DefaultColors);

    /// <summary>The C header of the palette registers: green, then blue (high nibble) and red (low nibble).</summary>
    public static string Header(PaletteDocument palette)
    {
        if (palette.Colors.Count < 16)
        {
            throw new InvalidDataException($"{PaletteFile} needs the 16 colours of the games; it has {palette.Colors.Count}.");
        }

        var caps = PaletteCapabilities.For(Lynx.Id, ModeId);
        var colours = palette.Colors.Take(16).ToArray();
        var text = new StringBuilder("/* Made from palette.cmspal: edit that in the Palette editor. */\n");
        Append("lynx_game_green", colours.Select(c => caps.Quantize(c.Green)));
        Append("lynx_game_bluered", colours.Select(c => (caps.Quantize(c.Blue) << 4) | caps.Quantize(c.Red)));
        return text.ToString();

        void Append(string name, IEnumerable<int> values) =>
            text.Append($"static const unsigned char {name}[16] = {{{string.Join(", ", values.Select(v => $"0x{v:X2}"))}}};\n");
    }
}
