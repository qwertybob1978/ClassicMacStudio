namespace ClassicMacIde.Core.Assets;

/// <summary>
/// The Sprites and Tiles editor exports for the Mega Drive: VDP patterns of 8 x 8 pixels with four bits per pixel (the left
/// pixel in the high nibble). A picture of several tiles is written column by column, the order a hardware sprite reads.
/// </summary>
public static class MegaDriveArtExporter
{
    /// <summary>The 32 bytes of the pattern at <paramref name="left"/>, <paramref name="top"/>.</summary>
    public static byte[] Tile(IndexedBitmap bitmap, int left = 0, int top = 0)
    {
        var pattern = new byte[32];
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
        {
            var colour = bitmap.Get(left + x, top + y);
            if (colour > 15) throw new ArgumentException($"A Mega Drive pattern has the colours 0 to 15, not {colour}.");
            pattern[y * 4 + x / 2] |= (byte)(x % 2 == 0 ? colour << 4 : colour);
        }

        return pattern;
    }

    /// <summary>C source <c>name_patterns</c> for a list of pictures whose sides are multiples of eight.</summary>
    public static string TilesC(string name, IReadOnlyList<IndexedBitmap> bitmaps)
    {
        var patterns = new List<byte>();
        foreach (var bitmap in bitmaps)
        {
            if (bitmap.Width % 8 != 0 || bitmap.Height % 8 != 0)
            {
                throw new ArgumentException("Mega Drive pictures are made of 8 x 8 tiles.");
            }

            for (var left = 0; left < bitmap.Width; left += 8)
            for (var top = 0; top < bitmap.Height; top += 8)
            {
                patterns.AddRange(Tile(bitmap, left, top));
            }
        }

        return AssetExporters.ToCArray(name + "_patterns", [.. patterns], 16);
    }
}
