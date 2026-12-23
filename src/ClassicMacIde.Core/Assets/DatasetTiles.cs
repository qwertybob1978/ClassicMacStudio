namespace ClassicMacIde.Core.Assets;

public sealed record TileProperties(string Name, bool Solid = false, bool Hazard = false, bool Animated = false, string Group = "");

/// <summary>Tiles share the first frame and palette of entries in a sprite dataset.</summary>
public static class DatasetTiles
{
    public static DatasetSprite[] Items(SpriteDataset data)
    {
        var framed = data.Sprites.Where(sprite => sprite.Frames.Count != 0).ToArray();
        var first = framed.FirstOrDefault(sprite => sprite.Tile is not null) ??
            framed.FirstOrDefault(sprite => sprite.Width == 8 && sprite.Height == 8) ?? framed.FirstOrDefault();
        if (first is null) return [];
        return framed.Where(sprite => sprite.Width == first.Width && sprite.Height == first.Height &&
            sprite.ColorCount == first.ColorCount && (sprite.Tile is not null ||
                (!sprite.ColorMode.EndsWith("+key", StringComparison.Ordinal) ||
                 !AssetExporters.ToChunky(sprite.Frames[0]).Contains((byte)(sprite.ColorCount - 1))))).ToArray();
    }

    public static DatasetSprite Add(SpriteDataset data, IndexedBitmap bitmap)
    {
        var id = 1;
        while (data.Sprites.Any(sprite => sprite.Name == $"tile_{id}")) id++;
        var name = $"tile_{id}";
        var tile = new DatasetSprite(name, bitmap.Width, bitmap.Height, $"indexed-{bitmap.ColorCount}", bitmap.ColorCount)
        {
            Tile = new TileProperties(name),
        };
        tile.Frames.Add(bitmap.Clone());
        data.Sprites.Add(tile);
        return tile;
    }

    public static int[] Move(SpriteDataset data, int from, int to) => Move(data, [from], to);

    public static int[] Move(SpriteDataset data, IReadOnlyCollection<int> indexes, int to)
    {
        var before = Items(data);
        var selected = indexes.Distinct().Order().Select(i => before[i]).ToArray();
        if (selected.Length == 0 || selected.Contains(before[to])) return Enumerable.Range(0, before.Length).ToArray();
        var after = before.Except(selected).ToList();
        var slot = indexes.Count == 1 ? to : after.IndexOf(before[to]);
        after.InsertRange(slot, selected);
        return Reorder(data, before, after);
    }

    public static int[] Swap(SpriteDataset data, int first, int second)
    {
        var before = Items(data);
        var after = before.ToArray();
        (after[first], after[second]) = (after[second], after[first]);
        return Reorder(data, before, after);
    }

    private static int[] Reorder(SpriteDataset data, DatasetSprite[] before, IReadOnlyList<DatasetSprite> after)
    {
        var slots = before.Select(tile => data.Sprites.IndexOf(tile)).ToArray();
        for (var index = 0; index < slots.Length; index++) data.Sprites[slots[index]] = after[index];
        var reordered = after.ToArray();
        return before.Select(tile => Array.IndexOf(reordered, tile)).ToArray();
    }

    public static int[] Remove(SpriteDataset data, int index, int replacement) => Remove(data, [index], replacement);

    public static int[] Remove(SpriteDataset data, IReadOnlyCollection<int> indexes, int replacement)
    {
        var before = Items(data);
        if (indexes.Contains(replacement)) throw new ArgumentException("Choose another tile as the replacement.");
        var removed = indexes.Select(i => before[i]).ToHashSet();
        var target = before[replacement];
        var after = before.Where(tile => !removed.Contains(tile)).ToArray();
        foreach (var tile in after) tile.Tile ??= new TileProperties(tile.Name);
        data.Sprites.RemoveAll(removed.Contains);
        return before.Select(tile => Array.IndexOf(after, removed.Contains(tile) ? target : tile)).ToArray();
    }

    public static int NativeBytes(TileSet tiles, string platform, bool monochrome = false)
    {
        var width = tiles.TileWidth;
        var height = tiles.TileHeight;
        var bits = (int)Math.Ceiling(Math.Log2(tiles.ColorCount));
        var stride = platform switch
        {
            "apple2" => (width + 6) / 7,
            "mac" when monochrome => (width + 7) / 8,
            "c64" or "c128" => (width * Math.Min(bits, 2) + 7) / 8,
            "amiga" => (width + 15) / 16 * 2 * Math.Min(bits, 5),
            _ => width,
        };
        return tiles.Count * stride * height;
    }
}

public static class TileAlignment
{
    public static bool Matches(IndexedBitmap first, IndexedBitmap second, bool horizontal,
        Func<byte, int, int, bool>? dither = null, int x = 0, int y = 0, int? nextX = null, int? nextY = null)
    {
        if (first.Width != second.Width || first.Height != second.Height) return false;
        var length = horizontal ? first.Height : first.Width;
        for (var index = 0; index < length; index++)
        {
            var ax = horizontal ? first.Width - 1 : index;
            var ay = horizontal ? index : first.Height - 1;
            var bx = horizontal ? 0 : index;
            var by = horizontal ? index : 0;
            var a = first.Get(ax, ay);
            var b = second.Get(bx, by);
            if (dither is null ? a != b :
                dither(a, x + ax, y + ay) != dither(b, (nextX ?? x + (horizontal ? first.Width : 0)) + bx,
                    (nextY ?? y + (horizontal ? 0 : first.Height)) + by)) return false;
        }
        return true;
    }
}


/// <summary>Logical colour preview for the portable monochrome Macintosh graphics mode.</summary>
public static class MacTileDither
{
    private static readonly byte[] Thresholds = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
    private static readonly byte[] Brightness = [0, 16, 5, 10, 6, 8, 4, 12, 6, 4, 8, 5, 8, 12, 8, 10];

    public static bool IsWhite(byte color, int x, int y) =>
        color < Brightness.Length && Brightness[color] > Thresholds[(y & 3) * 4 + (x & 3)];
}
