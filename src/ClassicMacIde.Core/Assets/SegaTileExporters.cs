using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>
/// The Sprites and Tiles editor exports for the Master System and Game Gear: 8 x 8 tiles of 4 bits per pixel, as the video
/// processor stores them (for every line one byte of each of the four bit planes). A pixel is its palette entry; entry 0
/// is clear in a sprite.
/// </summary>
public static class SegaTileExporters
{
    /// <summary>The 32 bytes of the tile at <paramref name="left"/>, <paramref name="top"/>.</summary>
    public static byte[] Tile(IndexedBitmap bitmap, int left = 0, int top = 0)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var pattern = new byte[32];
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
        {
            int colour = bitmap.Get(left + x, top + y);
            if (colour > 15)
            {
                throw new ArgumentException($"A Sega tile uses palette entries 0 to 15; {left + x},{top + y} is {colour}.");
            }

            for (var plane = 0; plane < 4; plane++)
                if ((colour & (1 << plane)) != 0) pattern[(4 * y) + plane] |= (byte)(0x80 >> x);
        }

        return pattern;
    }

    /// <summary>C source for pictures whose sides are multiples of eight: their tiles row by row as <c>name_tiles</c>.</summary>
    public static string TilesC(string name, IReadOnlyList<IndexedBitmap> bitmaps)
    {
        ArgumentNullException.ThrowIfNull(bitmaps);
        var patterns = new List<byte>();
        foreach (var bitmap in bitmaps)
        {
            if (bitmap.Width % 8 != 0 || bitmap.Height % 8 != 0)
            {
                throw new ArgumentException("Sega pictures are made of 8 x 8 tiles.");
            }

            for (var top = 0; top < bitmap.Height; top += 8)
            for (var left = 0; left < bitmap.Width; left += 8)
                patterns.AddRange(Tile(bitmap, left, top));
        }

        return new StringBuilder(AssetExporters.ToCArray(name + "_tiles", [.. patterns], 32)).ToString();
    }
}
