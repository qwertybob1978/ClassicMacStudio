using System.Text;
using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

/// <summary>What one part of a split screen shows.</summary>
public enum SplitMode
{
    /// <summary>40 columns of text with a colour per character.</summary>
    Text,

    /// <summary>320 x 200 bitmap, two colours per 8 x 8 cell.</summary>
    Hires,

    /// <summary>160 x 200 bitmap (double-wide pixels), the background and three colours per 8 x 8 cell.</summary>
    Multicolor,
}

/// <summary>One part of the split screen: its mode and its border and background colours (C64 colour numbers).</summary>
public sealed class SplitPart
{
    public SplitMode Mode { get; set; }
    public int Border { get; set; }
    public int Background { get; set; }
}

/// <summary>
/// A raster split screen for the Commodore 64 and 128 (<c>.cmsplit</c>, JSON), edited in the Split screen editor: the text row
/// where the screen is cut, the mode of each part, the painted pixels (a colour number per pixel) and the text with a
/// colour per character. Both parts keep their pixels and their text, so changing a mode loses nothing. The build turns
/// it into <c>split_screen.h</c>, which the splitscreen C library's caller copies to the screen.
/// </summary>
public sealed class SplitScreenDocument
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmsplit";
    public const int Columns = 40, Rows = 25, Width = 320, Height = 200;

    private const string Hex = "0123456789abcdef";

    public int Version { get; set; } = CurrentVersion;

    /// <summary>The first text row (1 to 24) of the lower part.</summary>
    public int SplitRow { get; set; } = 17;

    public SplitPart Top { get; set; } = new() { Mode = SplitMode.Hires };

    public SplitPart Bottom { get; set; } = new() { Mode = SplitMode.Text, Border = 6, Background = 6 };

    /// <summary>200 lines of 320 colour numbers, one hex digit each. A multicolour pixel is the pair starting at an even column.</summary>
    public string[] Pixels { get; set; } = Enumerable.Repeat(new string('0', Width), Height).ToArray();

    /// <summary>25 lines of 40 characters (printable ASCII).</summary>
    public string[] Text { get; set; } = Enumerable.Repeat(new string(' ', Columns), Rows).ToArray();

    /// <summary>25 lines of 40 colour numbers, one hex digit each: the colour of every character.</summary>
    public string[] TextColors { get; set; } = Enumerable.Repeat(new string('1', Columns), Rows).ToArray();

    public SplitPart PartAt(int row) => row < SplitRow ? Top : Bottom;

    public int Pixel(int x, int y) => Hex.IndexOf(char.ToLowerInvariant(Pixels[y][x]));

    public int TextColor(int column, int row) => Hex.IndexOf(char.ToLowerInvariant(TextColors[row][column]));

    /// <summary>
    /// Paints one pixel the way the machine can show it: a cell of a hi-res part holds two colours and a cell of a
    /// multicolour part the background and three others; a colour beyond that takes the place of the least used one in the
    /// cell. In a multicolour part the whole double-wide pixel is painted.
    /// </summary>
    public void Paint(int x, int y, int color)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height || color is < 0 or > 15) return;
        var part = PartAt(y / 8);
        if (part.Mode == SplitMode.Text) return;
        var width = part.Mode == SplitMode.Multicolor ? 2 : 1;
        x -= x % width;
        var line = Pixels[y].ToCharArray();
        for (var i = 0; i < width; i++) line[x + i] = Hex[color];
        Pixels[y] = new string(line);
        Restrict(x / 8, y / 8, color);
    }

    /// <summary>Puts a character with its colour into a text part.</summary>
    public void Type(int column, int row, char character, int color)
    {
        if (column < 0 || row < 0 || column >= Columns || row >= Rows || color is < 0 or > 15) return;
        var text = Text[row].ToCharArray();
        text[column] = character is >= ' ' and <= '~' ? character : ' ';
        Text[row] = new string(text);
        var colors = TextColors[row].ToCharArray();
        colors[column] = Hex[color];
        TextColors[row] = new string(colors);
    }

    /// <summary>The colours of a bitmap cell, the most used first (the part's background always first in multicolour).</summary>
    private List<int> CellColors(int column, int row, int keep = -1)
    {
        var part = PartAt(row);
        var count = new int[16];
        for (var y = row * 8; y < row * 8 + 8; y++)
        for (var x = column * 8; x < column * 8 + 8; x++) count[Math.Max(0, Pixel(x, y))]++;
        var limit = part.Mode == SplitMode.Multicolor ? 4 : 2;
        var order = Enumerable.Range(0, 16).Where(c => count[c] > 0)
            .OrderByDescending(c => c == keep).ThenByDescending(c => count[c]).ThenBy(c => c).ToList();
        if (part.Mode == SplitMode.Multicolor)
        {
            order.Remove(part.Background);
            order.Insert(0, part.Background);
        }

        return order.Take(limit).ToList();
    }

    private void Restrict(int column, int row, int keep)
    {
        var colors = CellColors(column, row, keep);
        for (var y = row * 8; y < row * 8 + 8; y++)
        {
            var line = Pixels[y].ToCharArray();
            for (var x = column * 8; x < column * 8 + 8; x++)
                if (!colors.Contains(Hex.IndexOf(char.ToLowerInvariant(line[x])))) line[x] = Hex[colors[0]];
            Pixels[y] = new string(line);
        }
    }

    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (SplitRow is < 1 or > Rows - 1) problems.Add("The split row must be between 1 and 24.");
        if (Top.Border is < 0 or > 15 || Bottom.Border is < 0 or > 15 || Top.Background is < 0 or > 15 || Bottom.Background is < 0 or > 15)
            problems.Add("Border and background are colour numbers from 0 to 15.");
        bool Lines(string[]? lines, int count, int length, Func<char, bool> valid) =>
            lines is not null && lines.Length == count && lines.All(line => line is not null && line.Length == length && line.All(valid));
        if (!Lines(Pixels, Height, Width, char.IsAsciiHexDigit)) problems.Add("The picture must have 200 lines of 320 colour digits.");
        if (!Lines(Text, Rows, Columns, c => c is >= ' ' and <= '~')) problems.Add("The text must have 25 lines of 40 printable characters.");
        if (!Lines(TextColors, Rows, Columns, char.IsAsciiHexDigit)) problems.Add("The text colours must have 25 lines of 40 colour digits.");
        return problems;
    }

    public string ToJson() => JsonSerializer.Serialize(this, GameAssetJson.Options);

    public static SplitScreenDocument FromJson(string json)
    {
        SplitScreenDocument? document;
        try { document = JsonSerializer.Deserialize<SplitScreenDocument>(json, GameAssetJson.Options); }
        catch (JsonException error) { throw new InvalidDataException("The split screen file is not valid: " + error.Message, error); }
        if (document is null || document.Top is null || document.Bottom is null) throw new InvalidDataException("The split screen file is empty.");
        if (document.Version > CurrentVersion) throw new InvalidDataException("The split screen file is from a newer version.");
        var problems = document.Validate();
        return problems.Count == 0 ? document : throw new InvalidDataException(string.Join(" ", problems));
    }

    /// <summary>The character code of the lower case character set (the set the text parts use).</summary>
    public static byte ScreenCode(char c) => c switch
    {
        >= 'a' and <= 'z' => (byte)(c - 'a' + 1),
        >= 'A' and <= 'Z' => (byte)c,
        '@' => 0,
        '[' => 27,
        ']' => 29,
        >= ' ' and <= '?' => (byte)c,
        '_' => 100,
        _ => 32,
    };

    /// <summary>The 1000 byte screen matrix, the 1000 byte colour RAM and the 8000 byte bitmap of the whole screen.</summary>
    public (byte[] Matrix, byte[] Color, byte[] Bitmap) Encode()
    {
        var matrix = new byte[Columns * Rows];
        var color = new byte[Columns * Rows];
        var bitmap = new byte[Columns * Rows * 8];
        for (var row = 0; row < Rows; row++)
        {
            var part = PartAt(row);
            for (var column = 0; column < Columns; column++)
            {
                var cell = row * Columns + column;
                if (part.Mode == SplitMode.Text)
                {
                    matrix[cell] = ScreenCode(Text[row][column]);
                    color[cell] = (byte)TextColor(column, row);
                    continue;
                }

                var colors = CellColors(column, row);
                while (colors.Count < 4) colors.Add(colors[0]);
                if (part.Mode == SplitMode.Hires)
                {
                    // Bit 0 shows the low nybble (paper), bit 1 the high nybble (ink).
                    var paper = colors[0];
                    var ink = colors[1];
                    matrix[cell] = (byte)(ink << 4 | paper);
                    for (var line = 0; line < 8; line++)
                    for (var bit = 0; bit < 8; bit++)
                        if (Pixel(column * 8 + bit, row * 8 + line) == ink && ink != paper) bitmap[cell * 8 + line] |= (byte)(0x80 >> bit);
                }
                else
                {
                    matrix[cell] = (byte)(colors[1] << 4 | colors[2]);
                    color[cell] = (byte)colors[3];
                    for (var line = 0; line < 8; line++)
                    for (var pair = 0; pair < 4; pair++)
                    {
                        var index = Math.Max(0, colors.IndexOf(Pixel(column * 8 + pair * 2, row * 8 + line)));
                        bitmap[cell * 8 + line] |= (byte)(index << (6 - pair * 2));
                    }
                }
            }
        }

        return (matrix, color, bitmap);
    }

    /// <summary>The C header of the screen: the split row, both parts and the data (the bitmap only of the rows that need it).</summary>
    public string ToHeader()
    {
        var problems = Validate();
        if (problems.Count != 0) throw new InvalidDataException(string.Join(" ", problems));
        var (matrix, color, bitmap) = Encode();
        var text = new StringBuilder("/* Generated from the split screen asset: edit it in the Split screen editor, not here. */\n");
        text.Append("#ifndef SPLIT_SCREEN_H\n#define SPLIT_SCREEN_H\n#include \"splitscreen.h\"\n");
        text.Append($"#define SPLIT_ROW {SplitRow}\n");
        foreach (var (name, part) in new[] { ("TOP", Top), ("BOTTOM", Bottom) })
        {
            var mode = part.Mode switch { SplitMode.Text => "SPLIT_TEXT", SplitMode.Hires => "SPLIT_HIRES", _ => "SPLIT_MULTI" };
            text.Append($"#define SPLIT_{name}_MODE {mode}\n#define SPLIT_{name}_BITMAP {(part.Mode == SplitMode.Text ? 0 : 1)}\n");
            text.Append($"#define SPLIT_{name}_BORDER {part.Border}\n#define SPLIT_{name}_BACKGROUND {part.Background}\n");
        }

        text.Append(GameAssetJson.Bytes("split_matrix", matrix));
        text.Append(GameAssetJson.Bytes("split_color", color));
        var cut = SplitRow * Columns * 8;
        if (Top.Mode != SplitMode.Text) text.Append(GameAssetJson.Bytes("split_bitmap_top", bitmap[..cut]));
        if (Bottom.Mode != SplitMode.Text) text.Append(GameAssetJson.Bytes("split_bitmap_bottom", bitmap[cut..]));
        return text.Append("#endif\n").ToString();
    }
}
