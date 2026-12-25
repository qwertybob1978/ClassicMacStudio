using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>
/// Turns a <c>.cmsprites</c> dataset into Game Boy tiles and palettes within the hardware's limits. Sprites whose name
/// starts with <c>obj_</c> become hardware sprite tiles, the others background tiles; a picture larger than 8 x 8 is
/// split into tiles in row-major order. The palette entry <c>#FF00FF</c> is transparent.
/// <list type="bullet">
/// <item>Game Boy: every colour is shown as the nearest of four shades. A sprite can use three of them (white, light and
/// black, or white, dark and black).</item>
/// <item>Game Boy Color: a background tile has at most four colours and there are seven background palettes (the eighth
/// is the text's); a sprite tile has three colours and there are eight sprite palettes.</item>
/// </list>
/// </summary>
public static class GameBoyArtExporter
{
    /// <summary>The first background tile number of the art; 0..95 hold the font.</summary>
    public const int BackgroundBase = 96;

    public const int MaxBackgroundTiles = 160, MaxSpriteTiles = 128, BackgroundPalettes = 7, SpritePalettes = 8;

    public const string SpritePrefix = "obj_";

    private static readonly ClassicMacRgbColor[] Shades =
        [new(0xE0, 0xF8, 0xD0), new(0x88, 0xC0, 0x70), new(0x34, 0x68, 0x56), new(0x08, 0x18, 0x20)];

    /// <summary>The four greens of the original screen, then the transparent key: the palette of a new Game Boy dataset.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> DefaultPalette { get; } = [.. Shades, new ClassicMacRgbColor(255, 0, 255)];

    public sealed record Tile(string Name, byte[] Data);

    public sealed record Result(
        IReadOnlyList<(string Name, int Tile)> Ids,
        IReadOnlyList<byte> Background, IReadOnlyList<byte> Sprites,
        IReadOnlyList<byte> ColorBackground, IReadOnlyList<byte> ColorSprites,
        IReadOnlyList<byte> BackgroundPaletteOf, IReadOnlyList<byte> SpritePaletteOf, IReadOnlyList<byte> DmgSpritePaletteOf,
        IReadOnlyList<ushort> BackgroundColors, IReadOnlyList<ushort> SpriteColors);

    private static bool IsKey(ClassicMacRgbColor c) => c.Red == 255 && c.Green == 0 && c.Blue == 255;

    private static int Luminance(ClassicMacRgbColor c) => (c.Red * 299 + c.Green * 587 + c.Blue * 114) / 1000;

    private static int Shade(ClassicMacRgbColor c) =>
        Enumerable.Range(0, 4).MinBy(i => Math.Abs(Luminance(Shades[i]) - Luminance(c)));

    private static ushort Rgb555(ClassicMacRgbColor c) => (ushort)((c.Red >> 3) | ((c.Green >> 3) << 5) | ((c.Blue >> 3) << 10));

    /// <summary>The 16 bytes of an 8 x 8 tile: two bit planes per row, the leftmost pixel in bit 7.</summary>
    public static byte[] Encode(IReadOnlyList<int> pixels)
    {
        var data = new byte[16];
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
        {
            var value = pixels[y * 8 + x];
            if ((value & 1) != 0) data[y * 2] |= (byte)(0x80 >> x);
            if ((value & 2) != 0) data[y * 2 + 1] |= (byte)(0x80 >> x);
        }

        return data;
    }

    /// <summary>Converts a dataset; throws <see cref="InvalidDataException"/> naming the sprite that breaks a limit.</summary>
    public static Result Convert(SpriteDataset set)
    {
        var palette = set.Palette.Count == 0 ? DefaultPalette : set.Palette;
        var ids = new List<(string, int)>();
        var background = new List<(string Name, ClassicMacRgbColor?[] Pixels)>();
        var sprites = new List<(string Name, ClassicMacRgbColor?[] Pixels)>();
        foreach (var sprite in set.Sprites)
        {
            if (sprite.Width % 8 != 0 || sprite.Height % 8 != 0 || sprite.Frames.Count == 0)
                throw new InvalidDataException($"{sprite.Name}: Game Boy art is made of 8 x 8 tiles.");
            var isSprite = sprite.Name.StartsWith(SpritePrefix, StringComparison.Ordinal);
            var list = isSprite ? sprites : background;
            ids.Add((sprite.Name, isSprite ? list.Count : BackgroundBase + list.Count));
            var frame = sprite.Frames[0];
            for (var top = 0; top < sprite.Height; top += 8)
            for (var left = 0; left < sprite.Width; left += 8)
            {
                var pixels = new ClassicMacRgbColor?[64];
                for (var i = 0; i < 64; i++)
                {
                    var colour = palette[frame.Get(left + i % 8, top + i / 8)];
                    pixels[i] = IsKey(colour) ? null : colour;
                }

                list.Add((sprite.Name, pixels));
            }
        }

        if (background.Count > MaxBackgroundTiles)
            throw new InvalidDataException($"The art needs {background.Count} background tiles; the Game Boy project has room for {MaxBackgroundTiles}.");
        if (sprites.Count > MaxSpriteTiles)
            throw new InvalidDataException($"The art needs {sprites.Count} sprite tiles; the limit is {MaxSpriteTiles}.");

        // Game Boy shades.
        var dmgBackground = new List<byte>();
        foreach (var tile in background)
            dmgBackground.AddRange(Encode([.. tile.Pixels.Select(p => p is { } c ? Shade(c) : 0)]));
        var dmgSprites = new List<byte>();
        var dmgPaletteOf = new List<byte>();
        // A dataset of at most four colours is Game Boy art and is held to the sprite's three shades. Colour art built for
        // the monochrome machine is converted by brightness, and a sprite with both middle shades merges them.
        var mono = palette.Count(c => !IsKey(c)) <= 4;
        foreach (var tile in sprites)
        {
            var used = tile.Pixels.Where(p => p is not null).Select(p => Shade(p!.Value)).Distinct().ToArray();
            // OBP0 shows colours 1..3 as shades 0, 1, 3 and OBP1 as 0, 2, 3.
            if (mono && used.Contains(1) && used.Contains(2))
                throw new InvalidDataException($"{tile.Name}: a Game Boy sprite has three shades: white, black and either light or dark.");
            var dark = used.Contains(2) && !used.Contains(1);
            dmgPaletteOf.Add((byte)(dark ? 1 : 0));
            dmgSprites.AddRange(Encode([.. tile.Pixels.Select(p => p is { } c ? Shade(c) switch { 0 => 1, 3 => 3, _ => 2 } : 0)]));
        }

        // Game Boy Color palettes.
        var (colorBackground, backgroundPaletteOf, backgroundColors) = Paletted(background, 4, BackgroundPalettes, 0, "background");
        var (colorSprites, spritePaletteOf, spriteColors) = Paletted(sprites, 3, SpritePalettes, 1, "sprite");
        return new(ids, dmgBackground, dmgSprites, colorBackground, colorSprites, backgroundPaletteOf, spritePaletteOf, dmgPaletteOf,
            backgroundColors, spriteColors);
    }

    /// <summary>Groups the tiles into palettes of four entries (a sprite's entry 0 is transparent).</summary>
    private static (List<byte> Data, List<byte> PaletteOf, List<ushort> Colors) Paletted(
        List<(string Name, ClassicMacRgbColor?[] Pixels)> tiles, int colorsPerTile, int limit, int first, string kind)
    {
        var palettes = new List<List<ClassicMacRgbColor>>();
        var sets = tiles.Select(tile =>
        {
            // A transparent background pixel shows white.
            var colours = tile.Pixels.Where(p => p is not null || first == 0)
                .Select(p => p ?? new ClassicMacRgbColor(255, 255, 255)).Distinct().ToList();
            return colours.Count <= colorsPerTile ? colours
                : throw new InvalidDataException($"{tile.Name}: a Game Boy Color {kind} tile has at most {colorsPerTile} colours.");
        }).ToList();
        foreach (var colours in sets.OrderByDescending(s => s.Count))
        {
            if (palettes.Any(p => colours.All(p.Contains))) continue;
            var fit = palettes.FirstOrDefault(p => p.Union(colours).Count() <= colorsPerTile);
            if (fit is null) palettes.Add([.. colours]);
            else fit.AddRange(colours.Where(c => !fit.Contains(c)).ToArray());
        }

        if (palettes.Count > limit)
            throw new InvalidDataException($"The {kind} art needs {palettes.Count} palettes; the Game Boy Color has {limit}.");
        foreach (var palette in palettes) palette.Sort((a, b) => Luminance(b).CompareTo(Luminance(a)));
        var data = new List<byte>();
        var paletteOf = new List<byte>();
        for (var i = 0; i < tiles.Count; i++)
        {
            var index = palettes.FindIndex(p => sets[i].All(p.Contains));
            index = Math.Max(0, index);
            paletteOf.Add((byte)index);
            data.AddRange(Encode([.. tiles[i].Pixels.Select(p =>
                p is { } c ? first + palettes[index].IndexOf(c) : first == 0 ? Math.Max(0, palettes[index].IndexOf(new(255, 255, 255))) : 0)]));
        }

        var colors = new List<ushort>();
        foreach (var palette in palettes)
        {
            if (first == 1) colors.Add(0x7FFF);
            colors.AddRange(palette.Select(Rgb555));
            for (var i = palette.Count + first; i < 4; i++) colors.Add(0);
        }

        return (data, paletteOf, colors);
    }

    private static string Constant(string name) => "ART_" + new string(name.ToUpperInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray());

    private static string Bytes<T>(IEnumerable<T> values) where T : IFormattable =>
        string.Join(",\n    ", values.Chunk(16).Select(line => string.Join(", ", line.Select(v => "0x" + v.ToString("X2", CultureInfo.InvariantCulture)))));

    private static string Words(IEnumerable<ushort> values) =>
        string.Join(",\n    ", values.Chunk(4).Select(line => string.Join(", ", line.Select(v => "0x" + v.ToString("X4", CultureInfo.InvariantCulture)))));

    /// <summary>The <c>gb_art.h</c> and <c>gb_art.c</c> of a dataset. The data goes into a switched ROM bank (autobank).</summary>
    public static (string Header, string Source) Export(SpriteDataset set)
    {
        var art = Convert(set);
        var header = new StringBuilder("/* gb_art.h - generated by ClassicStudio from the sprite document. Do not edit: change it in the Sprites editor. */\n");
        header.Append("#ifndef CMS_GB_ART_H\n#define CMS_GB_ART_H\n\n#include <gb/gb.h>\n#include <gb/cgb.h>\n\n");
        header.Append($"#define GB_ART_BG_BASE {BackgroundBase}\n#define GB_ART_BG_COUNT {art.Background.Count / 16}\n");
        header.Append($"#define GB_ART_OBJ_COUNT {art.Sprites.Count / 16}\n");
        header.Append($"#define GB_ART_BG_PALETTES {Math.Max(1, art.BackgroundColors.Count / 4)}\n");
        header.Append($"#define GB_ART_OBJ_PALETTES {Math.Max(1, art.SpriteColors.Count / 4)}\n\n");
        foreach (var (name, tile) in art.Ids) header.Append($"#define {Constant(name)} {tile}\n");
        header.Append("\nBANKREF_EXTERN(gb_art)\n");

        var source = new StringBuilder("/* gb_art.c - generated by ClassicStudio from the sprite document. Do not edit: change it in the Sprites editor. */\n");
        source.Append("#pragma bank 255\n#include \"gb_art.h\"\n\nBANKREF(gb_art)\n");
        void Array(string name, string type, string values)
        {
            source.Append($"\nconst {type} {name}[] = {{\n    {values}\n}};\n");
            header.Append($"extern const {type} {name}[];\n");
        }

        void Pair(string name, IReadOnlyList<byte> mono, IReadOnlyList<byte> color)
        {
            source.Append($"\nconst unsigned char {name}[] = {{\n#ifdef GB_COLOR\n    {Bytes(color)}\n#else\n    {Bytes(mono)}\n#endif\n}};\n");
            header.Append($"extern const unsigned char {name}[];\n");
        }

        if (art.Background.Count > 0)
        {
            Pair("gb_art_bg", art.Background, art.ColorBackground);
            Array("gb_art_bg_palette_of", "unsigned char", Bytes(art.BackgroundPaletteOf));
            Array("gb_art_bg_colors", "palette_color_t", Words(art.BackgroundColors));
        }

        if (art.Sprites.Count > 0)
        {
            Pair("gb_art_obj", art.Sprites, art.ColorSprites);
            Array("gb_art_obj_dmg_palette_of", "unsigned char", Bytes(art.DmgSpritePaletteOf));
            Array("gb_art_obj_palette_of", "unsigned char", Bytes(art.SpritePaletteOf));
            Array("gb_art_obj_colors", "palette_color_t", Words(art.SpriteColors));
        }

        header.Append("\n#endif\n");
        return (header.ToString(), source.ToString());
    }

    /// <summary>The Sprites and Tiles editor export: the tiles of one picture in Game Boy shades.</summary>
    public static string TilesC(string name, IReadOnlyList<IndexedBitmap> bitmaps)
    {
        var bytes = new List<byte>();
        foreach (var bitmap in bitmaps)
        {
            if (bitmap.Width % 8 != 0 || bitmap.Height % 8 != 0) throw new ArgumentException("A Game Boy picture is made of 8 x 8 tiles.");
            for (var top = 0; top < bitmap.Height; top += 8)
            for (var left = 0; left < bitmap.Width; left += 8)
                bytes.AddRange(Encode([.. Enumerable.Range(0, 64).Select(i => Math.Min(3, (int)bitmap.Get(left + i % 8, top + i / 8)))]));
        }

        return $"/* {name}: {bytes.Count / 16} Game Boy tiles (2 bits per pixel). */\n#define {name.ToUpperInvariant()}_TILES {bytes.Count / 16}\n" +
               $"const unsigned char {name}[] = {{\n    {Bytes(bytes)}\n}};\n";
    }
}
