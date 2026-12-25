using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>
/// The Sprites and Tiles editor exports for the NES: pattern table (CHR) tiles of 8 x 8 pixels with two bit planes. A tile
/// shows the background (index 0) and at most three other colours; which of the sixteen logical colours each of the three
/// is comes out beside the pattern, so the program can pick the palette.
/// </summary>
public static class NesSpriteExporters
{
    /// <summary>
    /// The 16 bytes of the 8 x 8 tile at <paramref name="left"/>, <paramref name="top"/> (low plane, then high plane) and
    /// the logical colours that pixel values 1..3 stand for (0 where a value is not used).
    /// </summary>
    public static (byte[] Pattern, byte[] Colours) Tile(IndexedBitmap bitmap, int left = 0, int top = 0)
    {
        var used = (from y in Enumerable.Range(top, 8)
                    from x in Enumerable.Range(left, 8)
                    let colour = bitmap.Get(x, y)
                    where colour != 0
                    select colour).Distinct().Order().ToList();
        if (used.Count > 3)
        {
            throw new ArgumentException($"A NES tile has the background and three colours; the tile at {left},{top} uses {used.Count}.");
        }

        var pattern = new byte[16];
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
        {
            var colour = bitmap.Get(left + x, top + y);
            var value = colour == 0 ? 0 : used.IndexOf(colour) + 1;
            if ((value & 1) != 0) pattern[y] |= (byte)(0x80 >> x);
            if ((value & 2) != 0) pattern[8 + y] |= (byte)(0x80 >> x);
        }

        return (pattern, [.. Enumerable.Range(0, 3).Select(i => i < used.Count ? used[i] : (byte)0)]);
    }

    /// <summary>
    /// C source for a list of pictures whose sides are multiples of eight: their tiles row by row as
    /// <c>name_chr</c> and three logical colours per tile as <c>name_colours</c>.
    /// </summary>
    public static string TilesC(string name, IReadOnlyList<IndexedBitmap> bitmaps)
    {
        var patterns = new List<byte>();
        var colours = new List<byte>();
        foreach (var bitmap in bitmaps)
        {
            if (bitmap.Width % 8 != 0 || bitmap.Height % 8 != 0)
            {
                throw new ArgumentException("NES pictures are made of 8 x 8 tiles.");
            }

            for (var top = 0; top < bitmap.Height; top += 8)
            for (var left = 0; left < bitmap.Width; left += 8)
            {
                var tile = Tile(bitmap, left, top);
                patterns.AddRange(tile.Pattern);
                colours.AddRange(tile.Colours);
            }
        }

        var text = new StringBuilder();
        text.Append(AssetExporters.ToCArray(name + "_chr", [.. patterns], 16));
        text.Append(AssetExporters.ToCArray(name + "_colours", [.. colours], 3));
        return text.ToString();
    }
}
