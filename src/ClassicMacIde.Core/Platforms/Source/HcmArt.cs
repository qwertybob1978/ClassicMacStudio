using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>What <see cref="HcmArt.Convert"/> produces for one target.</summary>
internal sealed record HcmArtSet(SpriteDataset Sprites, string Header, string PlatformId, string ModeId);

/// <summary>
/// Converts the master pictures (128 x 72, 256 colours, derived from museum photographs by tools/HcmArt) to each target's
/// capability: a 256-colour VGA palette, 32 Amiga pens of 12 bits with error diffusion, the 16 fixed C64 colours under the
/// multicolour cell limit, or 1-bit ordered dither on the Mac and Apple II. The 8 interface colours (text, meter, frames)
/// keep their pen numbers in every palette so the engine can address them as RETRO_* constants.
/// </summary>
internal static class HcmArt
{
    /// <summary>The 16 logical colours (Pepto C64 palette) in RETRO_* order.</summary>
    internal static readonly ClassicMacRgbColor[] Logical = new[]
    {
        "#000000", "#FFFFFF", "#883932", "#67B6BD", "#8B3F96", "#55A049", "#40318D", "#BFCE72",
        "#8B5429", "#574200", "#B86962", "#505050", "#787878", "#94E089", "#7869C4", "#9F9F9F",
    }.Select(ClassicMacRgbColor.Parse).ToArray();

    /// <summary>Pen numbers the interface draws with: black, white, red, cyan, green, yellow, light blue, light grey.</summary>
    private static readonly int[] InterfacePens = [0, 1, 2, 3, 5, 7, 14, 15];

    private const int PlaceCount = 8;

    public static HcmArtSet Convert(SpriteDataset master, string backend, bool compact)
    {
        var count = compact ? PlaceCount : master.Sprites.Count;
        var sources = master.Sprites.Take(count).Select(sprite => ToRgb(master, sprite)).ToList();
        var backdrop = master.Palette[0];
        switch (backend)
        {
            case "retro_gfx_mac.c":
                return Mono(master, sources, 128, 72, "mac", "mac");
            case "retro_gfx_apple2.c":
                return Mono(master, sources, 64, 40, "apple2", "apple2");
            case "retro_gfx_c64.c":
                return C64(master, sources);
            case "retro_gfx_amiga.c":
                return Palette(master, sources, 32, true, "amiga", "amiga-ocs", backdrop);
            case "retro_gfx_dos.c":
                return Palette(master, sources, 256, false, "dos-x86", "vga", backdrop);
            default:
                return Palette(master, sources, 16, true, "generic", "generic", backdrop);
        }
    }

    private static RgbImage ToRgb(SpriteDataset master, DatasetSprite sprite)
    {
        var image = new RgbImage(sprite.Width, sprite.Height);
        for (var y = 0; y < sprite.Height; y++)
        for (var x = 0; x < sprite.Width; x++) image.Set(x, y, master.Palette[sprite.Frames[0].Get(x, y)]);
        return image;
    }

    private static HcmArtSet Palette(SpriteDataset master, List<RgbImage> sources, int size, bool dither, string platform, string mode, ClassicMacRgbColor backdrop)
    {
        var palette = new ClassicMacRgbColor[size];
        if (size == 16)
        {
            Array.Copy(Logical, palette, 16);
        }
        else
        {
            var free = PhotoArt.MedianCut(sources, size - InterfacePens.Length, null, backdrop);
            var next = 0;
            for (var i = 0; i < size; i++) palette[i] = InterfacePens.Contains(i) ? Logical[i] : free[Math.Min(next++, free.Count - 1)];
            if (size == 32) palette = [.. PhotoArt.SnapTo12Bit(palette)];
        }

        var pictures = new List<(string Name, int Width, int Height, byte[] Pixels)>();
        for (var i = 0; i < sources.Count; i++)
        {
            var image = sources[i];
            var pixels = PhotoArt.Remap(MaskBackdrop(image, backdrop), palette, dither && !IsBackdropFlat(image, backdrop), 0);
            // The backdrop is pen 0 (black) in every edition; a backdrop-coloured pixel never becomes anything else.
            for (var p = 0; p < pixels.Length; p++)
                if (image.Rgb[p * 3] == backdrop.Red && image.Rgb[p * 3 + 1] == backdrop.Green && image.Rgb[p * 3 + 2] == backdrop.Blue) pixels[p] = 0;
            pictures.Add((master.Sprites[i].Name, image.Width, image.Height, pixels));
        }

        return Build(master, pictures, palette, size > 16 ? 8 : 4, platform, mode);
    }

    private static bool IsBackdropFlat(RgbImage image, ClassicMacRgbColor backdrop) => false;

    private static RgbImage MaskBackdrop(RgbImage image, ClassicMacRgbColor backdrop)
    {
        var copy = new RgbImage(image.Width, image.Height, (byte[])image.Rgb.Clone());
        for (var p = 0; p < image.Width * image.Height; p++)
            if (image.Rgb[p * 3] == backdrop.Red && image.Rgb[p * 3 + 1] == backdrop.Green && image.Rgb[p * 3 + 2] == backdrop.Blue)
                copy.Set(p % image.Width, p / image.Width, new(0, 0, 0));
        return copy;
    }

    private static HcmArtSet C64(SpriteDataset master, List<RgbImage> sources)
    {
        var pictures = new List<(string Name, int Width, int Height, byte[] Pixels)>();
        for (var i = 0; i < sources.Count; i++)
        {
            // 64 x 40 logical pixels = 32 x 40 multicolour pixels, doubled across; cell limit: black plus three colours per 4 x 8.
            var masked = MaskBackdrop(sources[i], master.Palette[0]);
            var half = PhotoArt.ToC64Multicolour(PhotoArt.Resize(masked, 32, 40), Logical);
            var pixels = new byte[64 * 40];
            for (var y = 0; y < 40; y++)
            for (var x = 0; x < 64; x++) pixels[y * 64 + x] = half[y * 32 + x / 2];
            pictures.Add((master.Sprites[i].Name, 64, 40, pixels));
        }

        return Build(master, pictures, Logical, 4, "c64", "c64");
    }

    private static HcmArtSet Mono(SpriteDataset master, List<RgbImage> sources, int width, int height, string platform, string mode)
    {
        var pictures = new List<(string Name, int Width, int Height, byte[] Pixels)>();
        var palette = new[] { new ClassicMacRgbColor(0, 0, 0), new ClassicMacRgbColor(255, 255, 255) };
        for (var i = 0; i < sources.Count; i++)
        {
            var scaled = width == sources[i].Width ? sources[i] : PhotoArt.Resize(sources[i], width, height);
            var masked = MaskBackdrop(scaled, master.Palette[0]);
            pictures.Add((master.Sprites[i].Name, width, height, PhotoArt.ToMono(masked)));
        }

        return Build(master, pictures, palette, 1, platform, mode);
    }

    private static HcmArtSet Build(SpriteDataset master, List<(string Name, int Width, int Height, byte[] Pixels)> pictures, IReadOnlyList<ClassicMacRgbColor> palette, int bits, string platform, string mode)
    {
        var dataset = new SpriteDataset { PlatformId = platform };
        dataset.Palette.AddRange(palette);
        foreach (var (name, width, height, pixels) in pictures)
        {
            var sprite = new DatasetSprite(name, width, height, $"indexed-{palette.Count}", palette.Count);
            var frame = sprite.AddFrame();
            for (var i = 0; i < pixels.Length; i++) frame.Set(i % width, i / width, pixels[i]);
            dataset.Sprites.Add(sprite);
        }

        var text = new StringBuilder("/* HCM pictures in 8x8 tile order, converted from the master art by HcmArt. */\n");
        text.AppendLine("#ifdef __WATCOMC__\n#define HCM_ART_STORAGE __far\n#else\n#define HCM_ART_STORAGE\n#endif");
        text.AppendLine($"#define HCM_ART_BITS {bits}");
        text.AppendLine("#define HCM_PICTURE_TITLE 7\n#define HCM_PICTURE_MACHINE 8\n#define HCM_PICTURE_MEDIA 17");
        foreach (var (name, width, height, pixels) in pictures)
        {
            var packed = new List<byte>();
            for (var ty = 0; ty < height; ty += 8)
            for (var tx = 0; tx < width; tx += 8)
            for (var row = 0; row < 8; row++)
            {
                if (bits == 1)
                {
                    var value = 0;
                    for (var col = 0; col < 8; col++) value = value << 1 | pixels[(ty + row) * width + tx + col];
                    packed.Add((byte)value);
                }
                else if (bits == 4)
                {
                    for (var col = 0; col < 8; col += 2) packed.Add((byte)(pixels[(ty + row) * width + tx + col] << 4 | pixels[(ty + row) * width + tx + col + 1]));
                }
                else
                {
                    for (var col = 0; col < 8; col++) packed.Add(pixels[(ty + row) * width + tx + col]);
                }
            }

            text.Append("static ").Append(AssetExporters.ToCArray("hcm_art_" + name, packed)
                .Replace("const unsigned char ", "const unsigned char HCM_ART_STORAGE ", StringComparison.Ordinal));
        }

        text.AppendLine("static const struct { unsigned char width, height; const unsigned char HCM_ART_STORAGE *tiles; } hcm_pictures[] = {");
        for (var i = 0; i < master.Sprites.Count; i++)
        {
            var found = pictures.FirstOrDefault(p => p.Name == master.Sprites[i].Name);
            text.AppendLine(found.Name is null ? "    { 0, 0, 0 }," : $"    {{ {found.Width / 8}, {found.Height / 8}, hcm_art_{found.Name} }},");
        }

        return new(dataset, text.AppendLine("};").ToString(), platform, mode);
    }

    /// <summary>For every palette entry the nearest of the 16 logical colours (the pens a CGA, EGA or Hercules screen can show).</summary>
    internal static byte[] NearestLogical(IReadOnlyList<ClassicMacRgbColor> palette) =>
        [.. palette.Select((color, i) => (byte)(i < 16 && InterfacePens.Contains(i) ? i : PhotoArt.Nearest(Logical, color.Red, color.Green, color.Blue)))];

    /// <summary>Terminal pictures: one shaded text block per master picture (38 x 12 beside the text on wide screens, 38 x 8 below it on 40 columns).</summary>
    internal static string AsciiHeader(SpriteDataset master, bool wide)
    {
        var columns = 38;
        var rows = wide ? 12 : 8;
        var text = new StringBuilder("/* HCM pictures as shaded text, converted from the master art by HcmArt. */\n");
        text.AppendLine($"#define HCM_ASCII_ROWS {rows}\n#define HCM_PICTURE_TITLE 7\n#define HCM_PICTURE_MACHINE 8\n#define HCM_PICTURE_MEDIA 17");
        text.AppendLine($"static const char *const hcm_ascii[][{rows}] = {{");
        foreach (var sprite in master.Sprites)
        {
            var lines = PhotoArt.ToAscii(MaskBackdrop(ToRgb(master, sprite), master.Palette[0]), columns, rows);
            text.AppendLine("    { " + string.Join(", ", lines.Select(line => Data.DataTableExporters.Quote(line))) + " },");
        }

        return text.AppendLine("};").ToString();
    }
}
