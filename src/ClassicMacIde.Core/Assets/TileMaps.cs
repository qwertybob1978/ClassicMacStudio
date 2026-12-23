using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

/// <summary>A set of equally sized tiles (characters) that a tile map or level refers to by index.</summary>
public sealed class TileSet
{
    private readonly List<IndexedBitmap> _tiles = [];

    public TileSet(int tileWidth, int tileHeight, int colorCount, int tileCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tileWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(tileHeight, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(tileCount, 1);
        TileWidth = tileWidth;
        TileHeight = tileHeight;
        ColorCount = colorCount;
        for (var index = 0; index < tileCount; index++)
        {
            _tiles.Add(new IndexedBitmap(tileWidth, tileHeight, colorCount));
        }
    }

    public int TileWidth { get; }

    public int TileHeight { get; }

    public int ColorCount { get; }

    public int Count => _tiles.Count;

    public IndexedBitmap this[int index] => _tiles[index];

    public int Add()
    {
        _tiles.Add(new IndexedBitmap(TileWidth, TileHeight, ColorCount));
        return _tiles.Count - 1;
    }

    public TileSet(IEnumerable<IndexedBitmap> tiles)
    {
        _tiles.AddRange(tiles);
        if (_tiles.Count == 0) throw new ArgumentException("A tile set needs a tile.", nameof(tiles));
        TileWidth = _tiles[0].Width;
        TileHeight = _tiles[0].Height;
        ColorCount = _tiles[0].ColorCount;
        if (_tiles.Any(tile => tile.Width != TileWidth || tile.Height != TileHeight || tile.ColorCount != ColorCount))
            throw new ArgumentException("Tiles must have a common size and colour count.", nameof(tiles));
    }

    public string ToJson() => JsonSerializer.Serialize(new Document(TileWidth, TileHeight, ColorCount, _tiles.Select(tile => tile.ToJson()).ToArray()));

    public static TileSet FromJson(string json)
    {
        var document = JsonSerializer.Deserialize<Document>(json) ?? throw new InvalidDataException("Empty tile set.");
        if (document.Tiles is null)
        {
            throw new InvalidDataException("Missing tile set data.");
        }

        var set = new TileSet(document.TileWidth, document.TileHeight, document.ColorCount, Math.Max(1, document.Tiles.Length));
        set._tiles.Clear();
        foreach (var tile in document.Tiles)
        {
            var bitmap = IndexedBitmap.FromJson(tile);
            if (bitmap.Width != document.TileWidth || bitmap.Height != document.TileHeight || bitmap.ColorCount != document.ColorCount)
            {
                throw new InvalidDataException("A tile does not match the tile set size.");
            }

            set._tiles.Add(bitmap);
        }

        if (set._tiles.Count == 0)
        {
            set._tiles.Add(new IndexedBitmap(document.TileWidth, document.TileHeight, document.ColorCount));
        }

        return set;
    }

    private sealed record Document(int TileWidth, int TileHeight, int ColorCount, string[] Tiles);
}

/// <summary>A grid of tile indexes: a text screen, a map or a (scrolling) level.</summary>
public sealed class TileMap
{
    private readonly ushort[] _cells;

    public TileMap(int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        Columns = columns;
        Rows = rows;
        _cells = new ushort[columns * rows];
    }

    public int Columns { get; }

    public int Rows { get; }

    public ushort Get(int column, int row)
    {
        Check(column, row);
        return _cells[(row * Columns) + column];
    }

    public void Set(int column, int row, int tile)
    {
        Check(column, row);
        ArgumentOutOfRangeException.ThrowIfNegative(tile);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tile, ushort.MaxValue);
        _cells[(row * Columns) + column] = (ushort)tile;
    }

    public void Fill(int tile)
    {
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                Set(column, row, tile);
            }
        }
    }

    /// <summary>Flood fills the connected area of the same tile (4-neighbourhood); returns the cells changed.</summary>
    public int FloodFill(int column, int row, int tile)
    {
        Check(column, row);
        var target = Get(column, row);
        if (target == tile)
        {
            return 0;
        }

        var count = 0;
        var stack = new Stack<(int, int)>();
        stack.Push((column, row));
        while (stack.Count > 0)
        {
            var (x, y) = stack.Pop();
            if (x < 0 || y < 0 || x >= Columns || y >= Rows || Get(x, y) != target)
            {
                continue;
            }

            Set(x, y, tile);
            count++;
            stack.Push((x + 1, y));
            stack.Push((x - 1, y));
            stack.Push((x, y + 1));
            stack.Push((x, y - 1));
        }

        return count;
    }

    /// <summary>The highest tile index used, so exporters can size the character set.</summary>
    public int MaxTile() => _cells.Length == 0 ? 0 : _cells.Max();

    /// <summary>
    /// A window of this map as a new map (a screen of a scrolling level); cells outside the map are tile 0.
    /// </summary>
    public TileMap Window(int firstColumn, int firstRow, int columns, int rows)
    {
        var window = new TileMap(columns, rows);
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var x = firstColumn + column;
                var y = firstRow + row;
                if (x >= 0 && y >= 0 && x < Columns && y < Rows)
                {
                    window._cells[(row * columns) + column] = Get(x, y);
                }
            }
        }

        return window;
    }

    public string ToJson() => JsonSerializer.Serialize(new Document(Columns, Rows, Convert.ToBase64String(ToBytes16())));

    public static TileMap FromJson(string json)
    {
        var document = JsonSerializer.Deserialize<Document>(json) ?? throw new InvalidDataException("Empty tile map.");
        var map = new TileMap(document.Columns, document.Rows);
        var bytes = Convert.FromBase64String(document.Cells);
        if (bytes.Length != map._cells.Length * 2)
        {
            throw new InvalidDataException("Tile map data does not match its size.");
        }

        for (var index = 0; index < map._cells.Length; index++)
        {
            map._cells[index] = (ushort)(bytes[index * 2] | (bytes[(index * 2) + 1] << 8));
        }

        return map;
    }

    /// <summary>Row-major tile indexes as little-endian 16-bit values.</summary>
    public byte[] ToBytes16()
    {
        var bytes = new byte[_cells.Length * 2];
        for (var index = 0; index < _cells.Length; index++)
        {
            bytes[index * 2] = (byte)(_cells[index] & 0xFF);
            bytes[(index * 2) + 1] = (byte)(_cells[index] >> 8);
        }

        return bytes;
    }

    private void Check(int column, int row)
    {
        if (column < 0 || row < 0 || column >= Columns || row >= Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(column), $"Cell ({column}, {row}) is outside {Columns}x{Rows}.");
        }
    }

    private sealed record Document(int Columns, int Rows, string Cells);
}

/// <summary>Turns tile sets and maps into the data layouts the retro machines read.</summary>
public static class TileExporters
{
    /// <summary>
    /// A C64 character set: 8x8 hires (1 bit per pixel, 8 bytes per character) or 4x8 multicolor
    /// (2 bits per pixel, pixel pairs wide). 8 bytes per tile either way.
    /// </summary>
    public static byte[] ToCommodore64Charset(TileSet tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        var multicolor = tiles.TileWidth == 4;
        if (tiles.TileHeight != 8 || (tiles.TileWidth != 8 && !multicolor) || tiles.ColorCount > (multicolor ? 4 : 2) || tiles.Count > 256)
        {
            throw new ArgumentException("A C64 character set has up to 256 tiles of 8x8 (2 colors) or 4x8 multicolor (4 colors).", nameof(tiles));
        }

        var data = new byte[tiles.Count * 8];
        for (var tile = 0; tile < tiles.Count; tile++)
        {
            for (var y = 0; y < 8; y++)
            {
                var row = 0;
                for (var x = 0; x < tiles.TileWidth; x++)
                {
                    var value = tiles[tile].Get(x, y);
                    row |= multicolor ? value << (6 - (x * 2)) : (value != 0 ? 0x80 >> x : 0);
                }

                data[(tile * 8) + y] = (byte)row;
            }
        }

        return data;
    }

    /// <summary>
    /// Apple II Hi-Res shapes: 7 pixels per byte (bit 0 leftmost, bit 7 left clear for the color group),
    /// one byte per row per 7-pixel cell, rows of one tile after each other.
    /// </summary>
    public static byte[] ToAppleHiResShapes(TileSet tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (tiles.TileWidth != 7 || tiles.ColorCount > 2)
        {
            throw new ArgumentException("Apple II Hi-Res tiles are 7 pixels wide with 2 colors.", nameof(tiles));
        }

        var data = new byte[tiles.Count * tiles.TileHeight];
        for (var tile = 0; tile < tiles.Count; tile++)
        {
            for (var y = 0; y < tiles.TileHeight; y++)
            {
                var row = 0;
                for (var x = 0; x < 7; x++)
                {
                    row |= tiles[tile].Get(x, y) != 0 ? 1 << x : 0;
                }

                data[(tile * tiles.TileHeight) + y] = (byte)row;
            }
        }

        return data;
    }

    /// <summary>Amiga tiles as interleaved bitplanes (one row of each plane after another), width padded to 16 bits.</summary>
    public static byte[] ToAmigaInterleavedTiles(TileSet tiles, int planes)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (planes is < 1 or > 6 || tiles.ColorCount > (1 << planes))
        {
            throw new ArgumentException("The tile colors need more bitplanes.", nameof(planes));
        }

        var rowBytes = (tiles.TileWidth + 15) / 16 * 2;
        var tileBytes = rowBytes * tiles.TileHeight * planes;
        var data = new byte[tiles.Count * tileBytes];
        for (var tile = 0; tile < tiles.Count; tile++)
        {
            for (var y = 0; y < tiles.TileHeight; y++)
            {
                for (var plane = 0; plane < planes; plane++)
                {
                    for (var x = 0; x < tiles.TileWidth; x++)
                    {
                        if (((tiles[tile].Get(x, y) >> plane) & 1) != 0)
                        {
                            data[(tile * tileBytes) + (((y * planes) + plane) * rowBytes) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                        }
                    }
                }
            }
        }

        return data;
    }

    /// <summary>One byte per cell (tile indexes up to 255), row-major: C64/Apple screen RAM or a level screen.</summary>
    public static byte[] ToScreenBytes(TileMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.MaxTile() > 255)
        {
            throw new ArgumentException("Tile indexes above 255 do not fit in one byte.", nameof(map));
        }

        var data = new byte[map.Columns * map.Rows];
        for (var row = 0; row < map.Rows; row++)
        {
            for (var column = 0; column < map.Columns; column++)
            {
                data[(row * map.Columns) + column] = (byte)map.Get(column, row);
            }
        }

        return data;
    }

    /// <summary>
    /// A scrolling level stored column by column (the order a side scroller copies a new column in), one byte per cell.
    /// </summary>
    public static byte[] ToColumnMajorBytes(TileMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.MaxTile() > 255)
        {
            throw new ArgumentException("Tile indexes above 255 do not fit in one byte.", nameof(map));
        }

        var data = new byte[map.Columns * map.Rows];
        for (var column = 0; column < map.Columns; column++)
        {
            for (var row = 0; row < map.Rows; row++)
            {
                data[(column * map.Rows) + row] = (byte)map.Get(column, row);
            }
        }

        return data;
    }
}
