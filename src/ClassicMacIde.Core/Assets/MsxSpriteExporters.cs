using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>
/// The Sprites and Tiles editor exports for MSX, in the VDP's own layout and within its limits. Colours are indices of
/// the TMS9918A palette (MSX1) or of the 16-colour screen 5 palette; index 0 is transparent in sprites.
/// </summary>
public static class MsxSpriteExporters
{
    /// <summary>
    /// A 16 x 16 pattern in VDP order: the left 8 x 16 column (16 bytes), then the right one. Every set pixel is a 1.
    /// </summary>
    public static byte[] Pattern16(IndexedBitmap bitmap)
    {
        Require(bitmap, 16, 16);
        var data = new byte[32];
        for (var y = 0; y < 16; y++)
        for (var x = 0; x < 16; x++)
        {
            if (bitmap.Get(x, y) != 0)
            {
                data[(x < 8 ? 0 : 16) + y] |= (byte)(0x80 >> (x & 7));
            }
        }

        return data;
    }

    /// <summary>An MSX1 (sprite mode 1) sprite has one colour; transparent pixels are index 0.</summary>
    public static (byte[] Pattern, byte Colour) Msx1Sprite(IndexedBitmap bitmap)
    {
        var colours = Enumerable.Range(0, 16 * 16).Select(i => bitmap.Get(i % 16, i / 16)).Where(c => c != 0).Distinct().ToArray();
        if (colours.Length > 1)
        {
            throw new ArgumentException("An MSX1 sprite has one colour. Use one colour, or two sprites on top of each other.");
        }

        return (Pattern16(bitmap), colours.Length == 0 ? (byte)0 : colours[0]);
    }

    /// <summary>An MSX2 (sprite mode 2) sprite has one colour per line.</summary>
    public static (byte[] Pattern, byte[] LineColours) Msx2Sprite(IndexedBitmap bitmap)
    {
        Require(bitmap, 16, 16);
        var lines = new byte[16];
        for (var y = 0; y < 16; y++)
        {
            var colours = Enumerable.Range(0, 16).Select(x => bitmap.Get(x, y)).Where(c => c != 0).Distinct().ToArray();
            if (colours.Length > 1)
            {
                throw new ArgumentException($"Line {y + 1} of an MSX2 sprite has one colour.");
            }

            lines[y] = colours.Length == 0 ? (byte)0 : colours[0];
        }

        return (Pattern16(bitmap), lines);
    }

    /// <summary>A screen 2 tile: eight pattern bytes and eight colour bytes, two colours per 8-pixel row.</summary>
    public static (byte[] Pattern, byte[] Colours) Screen2Tile(IndexedBitmap bitmap)
    {
        Require(bitmap, 8, 8);
        var pattern = new byte[8];
        var colours = new byte[8];
        for (var y = 0; y < 8; y++)
        {
            var row = Enumerable.Range(0, 8).Select(x => bitmap.Get(x, y)).Distinct().Order().ToArray();
            if (row.Length > 2)
            {
                throw new ArgumentException($"Row {y + 1} has {row.Length} colours; screen 2 allows two in each row of eight pixels.");
            }

            var background = row[0];
            var foreground = row[^1];
            for (var x = 0; x < 8; x++)
            {
                if (row.Length > 1 && bitmap.Get(x, y) == foreground)
                {
                    pattern[y] |= (byte)(0x80 >> x);
                }
            }

            colours[y] = (byte)(foreground << 4 | background);
        }

        return (pattern, colours);
    }

    /// <summary>A screen 5 tile: two pixels per byte, the left one in the high nibble, four bytes per row.</summary>
    public static byte[] Screen5Tile(IndexedBitmap bitmap)
    {
        Require(bitmap, 8, 8);
        var data = new byte[32];
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x += 2)
        {
            data[y * 4 + x / 2] = (byte)(bitmap.Get(x, y) << 4 | bitmap.Get(x + 1, y));
        }

        return data;
    }

    public static string SpriteC(string name, IndexedBitmap bitmap, bool msx2)
    {
        var text = new StringBuilder();
        if (msx2)
        {
            var (pattern, lines) = Msx2Sprite(bitmap);
            text.Append("/* MSX2 sprite 16x16, mode 2: pattern and one colour per line. */\n");
            Append(text, name + "_pattern", pattern);
            Append(text, name + "_colours", lines);
        }
        else
        {
            var (pattern, colour) = Msx1Sprite(bitmap);
            text.Append("/* MSX1 sprite 16x16, one colour. */\n");
            text.Append(CultureInfo.InvariantCulture, $"#define {name.ToUpperInvariant()}_COLOUR {colour}\n");
            Append(text, name + "_pattern", pattern);
        }

        return text.ToString();
    }

    /// <summary>A tile set as C arrays: patterns and colours for screen 2, or screen 5 bitmaps.</summary>
    public static string TilesC(string name, IReadOnlyList<IndexedBitmap> tiles, bool screen5)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"#define {name.ToUpperInvariant()}_COUNT {tiles.Count}\n");
        if (screen5)
        {
            Append(text, name + "_bitmaps", tiles.SelectMany(Screen5Tile).ToArray());
        }
        else
        {
            var converted = tiles.Select(Screen2Tile).ToArray();
            Append(text, name + "_patterns", converted.SelectMany(t => t.Pattern).ToArray());
            Append(text, name + "_colours", converted.SelectMany(t => t.Colours).ToArray());
        }

        return text.ToString();
    }

    private static void Append(StringBuilder text, string name, byte[] data) =>
        text.Append(AssetExporters.ToCArray(name, data, 8));

    private static void Require(IndexedBitmap bitmap, int width, int height)
    {
        if (bitmap.Width != width || bitmap.Height != height)
        {
            throw new ArgumentException($"This export needs a {width} x {height} image.");
        }
    }
}
