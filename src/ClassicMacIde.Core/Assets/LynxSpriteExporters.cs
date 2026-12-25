using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>
/// The Sprites and Tiles editor exports for the Atari Lynx: literal four-bit Suzy sprite data. Index 0 is clear; the
/// other indexes are the sixteen logical colours of the games, stored as the pens the games' graphics layer gives them.
/// </summary>
public static class LynxSpriteExporters
{
    /// <summary>Logical colour to pen, as in retro_gfx_lynx.c: the purple slot shares pink's pen, because pen 4 is black.</summary>
    private static readonly byte[] Pens = [0, 1, 2, 3, 10, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    /// <summary>
    /// The sprite data of one picture for an SCB with <c>BPP_4 | TYPE_NORMAL</c>, <c>LITERAL</c> and the identity pen
    /// palette: every line is its length, the pixels two to a byte and a pad byte (Suzy drops the last bits of a literal
    /// line); a zero ends the sprite.
    /// </summary>
    public static byte[] Data(IndexedBitmap bitmap)
    {
        if (bitmap.Width % 2 != 0 || bitmap.Width > 504)
        {
            throw new ArgumentException("A Lynx picture has an even width of at most 504 pixels.");
        }

        var data = new List<byte>();
        for (var y = 0; y < bitmap.Height; y++)
        {
            data.Add((byte)(bitmap.Width / 2 + 2));
            for (var x = 0; x < bitmap.Width; x += 2)
            {
                data.Add((byte)((Pens[bitmap.Get(x, y) & 15] << 4) | Pens[bitmap.Get(x + 1, y) & 15]));
            }

            data.Add(0);
        }

        data.Add(0);
        return [.. data];
    }

    /// <summary>
    /// C source for a list of pictures of one size: <c>name_data</c> holds their sprite data one after the other,
    /// <c>NAME_BYTES</c> apart.
    /// </summary>
    public static string SpritesC(string name, IReadOnlyList<IndexedBitmap> bitmaps)
    {
        if (bitmaps.Count == 0 || bitmaps.Any(b => b.Width != bitmaps[0].Width || b.Height != bitmaps[0].Height))
        {
            throw new ArgumentException("The pictures of one Lynx array have the same size.");
        }

        var data = bitmaps.Select(Data).ToArray();
        var upper = name.ToUpperInvariant();
        var text = new StringBuilder();
        text.Append("/* Suzy literal sprite data, BPP_4 | TYPE_NORMAL; pen 0 is clear. */\n");
        text.Append($"#define {upper}_WIDTH {bitmaps[0].Width}\n#define {upper}_HEIGHT {bitmaps[0].Height}\n#define {upper}_BYTES {data[0].Length}\n");
        text.Append(AssetExporters.ToCArray(name + "_data", [.. data.SelectMany(d => d)], bitmaps[0].Width / 2 + 2));
        return text.ToString();
    }
}
