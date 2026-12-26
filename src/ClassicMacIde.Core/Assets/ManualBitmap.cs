using System.Globalization;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Assets;

/// <summary>One 640 x 200 manual page of the C128's VDC: a bit per pixel and a colour byte per 8 x 8 cell.</summary>
public sealed class ManualBitmapPage
{
    public byte[] Bits { get; } = new byte[ManualBitmap.BitmapBytes];

    /// <summary>One byte per cell, as the VDC reads it: ink in the low nybble, paper in the high nybble (RGBI).</summary>
    public byte[] Attributes { get; } = new byte[ManualBitmap.AttributeBytes];

    /// <summary>The RGBI colour number at a pixel.</summary>
    public int Color(int x, int y)
    {
        var attribute = Attributes[(y / 8 * 80) + (x / 8)];
        return (Bits[(y * 80) + (x / 8)] & (0x80 >> (x % 8))) != 0 ? attribute & 15 : attribute >> 4;
    }
}

/// <summary>
/// The bitmap manual of the C128DCR (64 KB of VDC memory): the pages of a <see cref="ManualDocument"/> drawn at
/// 640 x 200 with a double size heading, the UNSCII font (public domain) and the pictures of a sprite dataset
/// (<c>assets/sprites/manual_art.cmsprites</c>, edited in the Sprites editor; the first frame of the sprite a page names).
/// </summary>
public static partial class ManualBitmap
{
    public const string PictureFileName = "manual_art" + SpriteDataset.FileExtension;

    public const int Width = 640;
    public const int Height = 200;
    public const int BitmapBytes = 16000;
    public const int AttributeBytes = 2000;
    public const int PageBytes = BitmapBytes + AttributeBytes;

    /// <summary>The pages that fit in the REU area the program reads them from.</summary>
    public const int MaxPages = 40;

    private const int HeadingColor = 13, BodyColor = 14, KeyColor = 7;

    /// <summary>The sixteen colours of the VDC (RGBI), by number.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> Palette { get; } =
    [
        (0, 0, 0), (85, 85, 85), (0, 0, 170), (85, 85, 255), (0, 170, 0), (85, 255, 85), (0, 170, 170), (85, 255, 255),
        (170, 0, 0), (255, 85, 85), (170, 0, 170), (255, 85, 255), (170, 85, 0), (255, 255, 85), (170, 170, 170),
        (255, 255, 255),
    ];

    private static readonly Lazy<byte[]> Font = new(() =>
    {
        using var stream = typeof(ManualBitmap).Assembly.GetManifestResourceStream("ClassicMacIde.Games.retro_hgr_font.h")
            ?? throw new InvalidOperationException("Missing font resource.");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd();
        var bytes = FontByte().Matches(text[text.IndexOf('{', StringComparison.Ordinal)..])
            .Take(95 * 8).Select(match => byte.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
        return bytes.Length == 95 * 8 ? bytes : throw new InvalidDataException("The font is incomplete.");
    });

    [GeneratedRegex("0x([0-9a-fA-F]{2})")]
    private static partial Regex FontByte();

    private static DatasetSprite? Find(SpriteDataset? art, string name) =>
        art?.Sprites.FirstOrDefault(sprite => string.Equals(sprite.Name, name, StringComparison.OrdinalIgnoreCase) && sprite.Frames.Count > 0);

    /// <summary>What a user should fix before the bitmap manual can be built; empty when all is well.</summary>
    public static IReadOnlyList<string> Validate(ManualDocument manual, SpriteDataset? art)
    {
        var problems = manual.Validate(80).ToList();
        foreach (var name in manual.PictureNames)
        {
            if (Find(art, name) is not { } sprite) problems.Add($"There is no picture '{name}' in {PictureFileName}.");
            else if (sprite.Width > Width || sprite.Height > ManualDocument.BodyLines * 8)
                problems.Add($"Picture '{name}' is larger than {Width} x {ManualDocument.BodyLines * 8}.");
        }

        if (problems.Count == 0 && Layout(manual, art).Count > MaxPages) problems.Add($"The bitmap manual has more than {MaxPages} pages.");
        return problems;
    }

    private static IReadOnlyList<ManualPage> Layout(ManualDocument manual, SpriteDataset? art) =>
        manual.Layout(80, name => ((Find(art, name)?.Height ?? 8) + 7) / 8);

    public static IReadOnlyList<ManualBitmapPage> Render(ManualDocument manual, SpriteDataset? art)
    {
        var pages = new List<ManualBitmapPage>();
        foreach (var source in Layout(manual, art))
        {
            var page = new ManualBitmapPage();
            Array.Fill(page.Attributes, (byte)BodyColor);
            for (var row = 0; row < source.Lines.Count; row++)
            {
                var line = source.Lines[row];
                if (line.Length > 1 && line[0] == ManualDocument.PictureMark) continue;
                if (line.Length > 1 && line[1] == ManualDocument.PictureMark)
                {
                    if (line.Length > 2 && Find(art, line[2..]) is { } sprite) Picture(page, art!, sprite, row);
                    continue;
                }

                if (row == 0) Heading(page, line);
                else Text(page, row, 0, line, row == ManualDocument.Rows - 1 ? KeyColor : BodyColor, 1);
            }

            // A rule above the key line.
            for (var x = 8; x < Width - 8; x++) Set(page, x, ((ManualDocument.Rows - 2) * 8) + 4, KeyColor);
            pages.Add(page);
        }

        return pages;
    }

    /// <summary>The heading is twice as large, on the first two rows; the page number stays small at the right.</summary>
    private static void Heading(ManualBitmapPage page, string line)
    {
        var number = line.LastIndexOf("page ", StringComparison.Ordinal);
        if (number < 0) number = line.Length;
        var title = line[..number].Trim();
        Text(page, 0, 1, title.Length > 34 ? title[..34] : title, HeadingColor, 2);
        Text(page, 0, 79 - (line.Length - number), line[number..], HeadingColor, 1);
    }

    private static void Text(ManualBitmapPage page, int row, int column, string text, int color, int scale)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is <= ' ' or > '~') continue;
            var left = (column * 8) + (i * 8 * scale);
            if (left + (8 * scale) > Width) break;
            var glyph = (c - ' ') * 8;
            for (var y = 0; y < 8 * scale; y++)
            for (var x = 0; x < 8 * scale; x++)
            {
                // The font keeps the leftmost pixel in bit 0.
                if ((Font.Value[glyph + (y / scale)] & (1 << (x / scale))) != 0) Set(page, left + x, (row * 8) + y, color);
            }
        }
    }

    private static void Set(ManualBitmapPage page, int x, int y, int color)
    {
        page.Bits[(y * 80) + (x / 8)] |= (byte)(0x80 >> (x % 8));
        page.Attributes[(y / 8 * 80) + (x / 8)] = (byte)color;
    }

    /// <summary>Centres a picture; each cell takes the colour most of its pixels have. Palette index 0 is the paper.</summary>
    private static void Picture(ManualBitmapPage page, SpriteDataset art, DatasetSprite sprite, int row)
    {
        var frame = sprite.Frames[0];
        var left = (Width - sprite.Width) / 2 / 8 * 8;
        var colors = art.Palette.Select(Nearest).ToArray();
        var counts = new Dictionary<int, int[]>();
        for (var y = 0; y < sprite.Height && (row * 8) + y < Height; y++)
        for (var x = 0; x < sprite.Width; x++)
        {
            var index = frame.Get(x, y);
            if (index == 0 || index >= colors.Length || colors[index] == 0) continue;
            var py = (row * 8) + y;
            page.Bits[(py * 80) + ((left + x) / 8)] |= (byte)(0x80 >> ((left + x) % 8));
            var cell = (py / 8 * 80) + ((left + x) / 8);
            if (!counts.TryGetValue(cell, out var count)) counts[cell] = count = new int[16];
            count[colors[index]]++;
        }

        foreach (var (cell, count) in counts) page.Attributes[cell] = (byte)Array.IndexOf(count, count.Max());
    }

    private static int Nearest(ClassicMacRgbColor color) => Enumerable.Range(0, 16).MinBy(i =>
    {
        var (r, g, b) = Palette[i];
        return ((color.Red - r) * (color.Red - r)) + ((color.Green - g) * (color.Green - g)) + ((color.Blue - b) * (color.Blue - b));
    });

    /// <summary>The data the cartridge loader puts into the REU: "MANB", the page count, and the pages from offset 256.</summary>
    public static byte[] Export(ManualDocument manual, SpriteDataset? art)
    {
        var problems = Validate(manual, art);
        if (problems.Count != 0) throw new InvalidDataException(string.Join(" ", problems));
        var pages = Render(manual, art);
        var data = new byte[256 + (pages.Count * PageBytes)];
        "MANB"u8.CopyTo(data);
        data[4] = (byte)pages.Count;
        for (var i = 0; i < pages.Count; i++)
        {
            pages[i].Bits.CopyTo(data, 256 + (i * PageBytes));
            pages[i].Attributes.CopyTo(data, 256 + (i * PageBytes) + BitmapBytes);
        }

        return data;
    }
}
