using System.Text;

namespace ClassicMacIde.Core.Assets;

public enum CharsetMode
{
    /// <summary>One bit per pixel, 8 pixels wide.</summary>
    Hires,

    /// <summary>Two bits per pixel (four colours), 4 wide double-width pixels (Commodore multicolour characters).</summary>
    Multicolor,
}

/// <summary>Which platforms have an editable character set, and each one's character cell facts.</summary>
public static class CharsetPlatforms
{
    public static bool Supports(string platformId) => Platforms.PlatformFamily.Base(platformId) is "c64" or "c128" or "apple2" or "amiga" or "dos-x86" or "sorcerer";

    /// <summary>First character code and number of characters the platform's charset covers by default.</summary>
    public static (int First, int Count) DefaultRange(string platformId) => platformId switch
    {
        "apple2" => (0, 128),
        "amiga" => (32, 224),
        "dos-x86" => (0, 128),
        "sorcerer" => (192, 64), // the codes the monitor leaves to the program
        _ => (0, 256),
    };

    /// <summary>Visible pixel columns of a cell (the Apple II hi-res cell is 7 pixels wide).</summary>
    public static int CellWidth(string platformId) => platformId == "apple2" ? 7 : 8;

    public static bool SupportsMulticolor(string platformId) => Platforms.PlatformFamily.Base(platformId) is "c64" or "c128";
}

/// <summary>
/// An 8x8 character set: eight bytes per glyph with the leftmost pixel in the top bit. Stored as versioned JSON
/// (.cmchars); exports adapt the bit order to each platform (Apple II hi-res puts the leftmost pixel in bit 0).
/// </summary>
public sealed class CharsetDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmchars";
    public const int GlyphBytes = 8;

    public int Version { get; set; } = CurrentVersion;

    public string Name { get; set; } = "font1";

    public string Platform { get; set; } = "c64";

    public CharsetMode Mode { get; set; }

    /// <summary>The character code of the first glyph.</summary>
    public int First { get; set; }

    public int Count { get; set; } = 256;

    /// <summary>Count * 8 bytes (stored as base64 in the file).</summary>
    public byte[] Data { get; set; } = new byte[256 * GlyphBytes];

    public static CharsetDocument ForPlatform(string platformId, string name = "font1")
    {
        if (!CharsetPlatforms.Supports(platformId))
        {
            throw new ArgumentException($"The charset editor does not support '{platformId}'.", nameof(platformId));
        }

        var (first, count) = CharsetPlatforms.DefaultRange(platformId);
        return new CharsetDocument { Name = name, Platform = platformId, First = first, Count = count, Data = new byte[count * GlyphBytes] };
    }

    public int PixelWidth => Mode == CharsetMode.Multicolor ? 4 : CharsetPlatforms.CellWidth(Platform);

    /// <summary>The value (0 or 1, or 0-3 in multicolour) of one pixel.</summary>
    public int GetPixel(int glyph, int x, int y)
    {
        var row = Data[(glyph * GlyphBytes) + y];
        return Mode == CharsetMode.Multicolor ? (row >> (6 - (x * 2))) & 3 : (row >> (7 - x)) & 1;
    }

    public void SetPixel(int glyph, int x, int y, int value)
    {
        CheckGlyph(glyph);
        if (x < 0 || x >= PixelWidth || y < 0 || y >= 8) throw new ArgumentOutOfRangeException(nameof(x));
        var index = (glyph * GlyphBytes) + y;
        if (Mode == CharsetMode.Multicolor)
        {
            var shift = 6 - (x * 2);
            Data[index] = (byte)((Data[index] & ~(3 << shift)) | ((value & 3) << shift));
        }
        else
        {
            var shift = 7 - x;
            Data[index] = (byte)((Data[index] & ~(1 << shift)) | ((value & 1) << shift));
        }
    }

    public void Clear(int glyph) => Fill(glyph, _ => 0);

    public void Invert(int glyph) => Fill(glyph, row => (byte)~row);

    public void FlipHorizontal(int glyph)
    {
        CheckGlyph(glyph);
        for (var y = 0; y < 8; y++)
        {
            var width = PixelWidth;
            var pixels = Enumerable.Range(0, width).Select(x => GetPixel(glyph, x, y)).ToArray();
            for (var x = 0; x < width; x++) SetPixel(glyph, x, y, pixels[width - 1 - x]);
        }
    }

    public void FlipVertical(int glyph)
    {
        CheckGlyph(glyph);
        var offset = glyph * GlyphBytes;
        Array.Reverse(Data, offset, GlyphBytes);
    }

    /// <summary>Rolls the glyph one pixel, wrapping around the edge.</summary>
    public void Roll(int glyph, int dx, int dy)
    {
        CheckGlyph(glyph);
        var width = PixelWidth;
        var copy = new int[width, 8];
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < width; x++) copy[(x + dx + width) % width, (y + dy + 8) % 8] = GetPixel(glyph, x, y);
        }

        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < width; x++) SetPixel(glyph, x, y, copy[x, y]);
        }
    }

    public byte[] GetGlyph(int glyph)
    {
        CheckGlyph(glyph);
        return Data.AsSpan(glyph * GlyphBytes, GlyphBytes).ToArray();
    }

    public void SetGlyph(int glyph, byte[] bytes)
    {
        CheckGlyph(glyph);
        if (bytes.Length != GlyphBytes) throw new ArgumentException("A glyph is eight bytes.", nameof(bytes));
        bytes.CopyTo(Data, glyph * GlyphBytes);
    }

    private void Fill(int glyph, Func<byte, byte> change)
    {
        CheckGlyph(glyph);
        for (var y = 0; y < 8; y++) Data[(glyph * GlyphBytes) + y] = change(Data[(glyph * GlyphBytes) + y]);
    }

    private void CheckGlyph(int glyph)
    {
        if (glyph < 0 || glyph >= Count) throw new ArgumentOutOfRangeException(nameof(glyph));
    }

    public string ToJson() => System.Text.Json.JsonSerializer.Serialize(this, GameAssetJson.Options);

    public static CharsetDocument FromJson(string json)
    {
        var document = GameAssetJson.Read<CharsetDocument>(json, "charset", d => d.Version, CurrentVersion);
        if (document.Data.Length != document.Count * GlyphBytes)
        {
            throw new InvalidDataException("The charset data does not match its character count.");
        }

        return document;
    }

    public static CharsetDocument Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!GameAssetJson.IsIdentifier(Name)) errors.Add("The charset name must be a C identifier.");
        if (!CharsetPlatforms.Supports(Platform)) errors.Add($"The charset editor does not support '{Platform}'.");
        if (Count < 1 || Count > 256 || First < 0 || First + Count > 256) errors.Add("The character range must lie within 0-255.");
        if (Data.Length != Count * GlyphBytes) errors.Add("The charset data does not match its character count.");
        if (Mode == CharsetMode.Multicolor && !CharsetPlatforms.SupportsMulticolor(Platform)) errors.Add("Multicolour characters exist only on the Commodore platforms.");
        return errors;
    }

    /// <summary>The bytes as the platform's hardware or font loader expects them.</summary>
    public byte[] ToBinary()
    {
        var problems = Validate();
        if (problems.Count > 0) throw new InvalidOperationException(problems[0]);
        if (Platform != "apple2") return (byte[])Data.Clone();

        // Apple II hi-res shapes: pixel 0 is bit 0 and bit 7 only selects the colour group, so we keep it clear.
        var output = new byte[Data.Length];
        for (var i = 0; i < Data.Length; i++)
        {
            var row = Data[i] >> 1;
            var reversed = 0;
            for (var bit = 0; bit < 7; bit++) reversed |= ((row >> (6 - bit)) & 1) << bit;
            output[i] = (byte)reversed;
        }

        return output;
    }

    public string ToC()
    {
        var bytes = ToBinary();
        var name = Name;
        var prefix = GameAssetJson.Upper(name);
        var text = new StringBuilder();
        text.AppendLine($"/* {Platform}: {Mode} character set '{name}', codes {First}-{First + Count - 1} (generated by the Charset editor) */");
        text.AppendLine($"#define {prefix}_FIRST {First}");
        text.AppendLine($"#define {prefix}_COUNT {Count}");
        text.AppendLine($"#define {prefix}_MULTICOLOR {(Mode == CharsetMode.Multicolor ? 1 : 0)}");
        text.AppendLine(Platform switch
        {
            "apple2" => "/* eight bytes per glyph, seven pixels each, leftmost pixel in bit 0 (Apple II hi-res shape order) */",
            "amiga" => "/* eight bytes per glyph, leftmost pixel in bit 7 (one bitplane font strip) */",
            "dos-x86" => "/* eight bytes per glyph, leftmost pixel in bit 7 (Hercules graphics) */",
            "sorcerer" => "/* eight bytes per glyph, leftmost pixel in bit 7; copied to the character RAM from FC00h */",
            _ => "/* eight bytes per glyph, leftmost pixel in bit 7; load at the VIC-II character base (a multiple of 2048) */",
        });
        text.Append(GameAssetJson.Bytes(name + "_glyphs", bytes, GlyphBytes));
        return text.ToString();
    }

    /// <summary>A starter set: walls, floors, doors, water and shading in the first sixteen codes.</summary>
    public static CharsetDocument Sample(string platformId)
    {
        var document = ForPlatform(platformId, "tiles");
        string[][] glyphs =
        [
            ["########", "#.#.#.#.", "########", ".#.#.#.#", "########", "#.#.#.#.", "########", ".#.#.#.#"],
            ["........", "........", "...#....", "........", "........", "......#.", "........", "........"],
            ["..####..", ".#....#.", "#......#", "#..##..#", "#..##..#", "#......#", ".#....#.", "..####.."],
            ["##..##..", "##..##..", "..##..##", "..##..##", "##..##..", "##..##..", "..##..##", "..##..##"],
            ["..####..", ".######.", "########", "########", "########", "########", ".######.", "..####.."],
            ["#.#.#.#.", ".#.#.#.#", "#.#.#.#.", ".#.#.#.#", "#.#.#.#.", ".#.#.#.#", "#.#.#.#.", ".#.#.#.#"],
        ];
        for (var g = 0; g < glyphs.Length; g++)
        {
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < document.PixelWidth; x++) document.SetPixel(g, x, y, glyphs[g][y][x] == '#' ? 1 : 0);
            }
        }

        return document;
    }
}
