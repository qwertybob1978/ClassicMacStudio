using System.Text.Json;

namespace ClassicMacIde.Core.Assets;

/// <summary>
/// A small bitmap of palette indexes: the shared model of the sprite, tile and level-tile editors.
/// Mutable on purpose (an editor paints into it); copy with <see cref="Clone"/> for undo.
/// </summary>
public sealed class IndexedBitmap
{
    private readonly byte[] _pixels;

    public IndexedBitmap(int width, int height, int colorCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(colorCount, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(colorCount, 256);
        Width = width;
        Height = height;
        ColorCount = colorCount;
        _pixels = new byte[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    public int ColorCount { get; }

    public byte Get(int x, int y)
    {
        CheckBounds(x, y);
        return _pixels[(y * Width) + x];
    }

    public void Set(int x, int y, int color)
    {
        CheckBounds(x, y);
        if ((uint)color >= (uint)ColorCount)
        {
            throw new ArgumentOutOfRangeException(nameof(color), $"Color {color} is outside the palette of {ColorCount}.");
        }

        _pixels[(y * Width) + x] = (byte)color;
    }

    public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public void Fill(int color)
    {
        for (var index = 0; index < _pixels.Length; index++)
        {
            Set(index % Width, index / Width, color);
        }
    }

    /// <summary>Replaces the connected area of the same color around a point (4-neighbour flood fill).</summary>
    public int FloodFill(int x, int y, int color)
    {
        CheckBounds(x, y);
        var target = Get(x, y);
        if (target == color)
        {
            return 0;
        }

        var count = 0;
        var stack = new Stack<(int X, int Y)>();
        stack.Push((x, y));
        while (stack.Count > 0)
        {
            var (cx, cy) = stack.Pop();
            if (!Contains(cx, cy) || Get(cx, cy) != target)
            {
                continue;
            }

            Set(cx, cy, color);
            count++;
            stack.Push((cx + 1, cy));
            stack.Push((cx - 1, cy));
            stack.Push((cx, cy + 1));
            stack.Push((cx, cy - 1));
        }

        return count;
    }

    public IndexedBitmap Clone()
    {
        var copy = new IndexedBitmap(Width, Height, ColorCount);
        _pixels.CopyTo(copy._pixels, 0);
        return copy;
    }

    public IndexedBitmap FlipHorizontal()
    {
        var copy = new IndexedBitmap(Width, Height, ColorCount);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                copy._pixels[(y * Width) + x] = _pixels[(y * Width) + (Width - 1 - x)];
            }
        }

        return copy;
    }

    public string ToJson() => JsonSerializer.Serialize(new Document(Width, Height, ColorCount, Convert.ToBase64String(_pixels)));

    public static IndexedBitmap FromJson(string json)
    {
        var document = JsonSerializer.Deserialize<Document>(json) ?? throw new InvalidDataException("Empty bitmap.");
        var bitmap = new IndexedBitmap(document.Width, document.Height, document.ColorCount);
        var bytes = Convert.FromBase64String(document.Pixels);
        if (bytes.Length != bitmap._pixels.Length || bytes.Any(value => value >= document.ColorCount))
        {
            throw new InvalidDataException("Bitmap pixel data does not match its size or palette.");
        }

        bytes.CopyTo(bitmap._pixels, 0);
        return bitmap;
    }

    private void CheckBounds(int x, int y)
    {
        if (!Contains(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"Pixel ({x}, {y}) is outside {Width}x{Height}.");
        }
    }

    private sealed record Document(int Width, int Height, int ColorCount, string Pixels);
}
