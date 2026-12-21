using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>Turns editor bitmaps into the byte layouts the target machines expect.</summary>
public static class AssetExporters
{
    /// <summary>
    /// A C64 sprite: 24x21 hires (1 bit per pixel, color 0 is transparent) or 12x21 multicolor
    /// (2 bits per pixel). Returns the 64-byte sprite block (63 data bytes and one pad byte).
    /// </summary>
    public static byte[] ToCommodore64Sprite(IndexedBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var multicolor = bitmap.Width == 12;
        if (bitmap.Height != 21 || (bitmap.Width != 24 && !multicolor))
        {
            throw new ArgumentException("A C64 sprite is 24x21 (hires) or 12x21 (multicolor).", nameof(bitmap));
        }

        if (bitmap.ColorCount > (multicolor ? 4 : 2))
        {
            throw new ArgumentException("A C64 sprite has 2 colors (hires) or 4 (multicolor).", nameof(bitmap));
        }

        var block = new byte[64];
        for (var y = 0; y < 21; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var value = bitmap.Get(x, y);
                if (multicolor)
                {
                    var bit = (x * 2) % 8;
                    block[(y * 3) + (x * 2 / 8)] |= (byte)(value << (6 - bit));
                }
                else if (value != 0)
                {
                    block[(y * 3) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                }
            }
        }

        return block;
    }

    /// <summary>
    /// An Amiga hardware sprite: 16 pixels wide, 4 colors (two bitplanes), as the words the custom chips read:
    /// two control words, two data words per row, and two zero end words.
    /// </summary>
    public static ushort[] ToAmigaSprite(IndexedBitmap bitmap, int verticalStart, int horizontalStart)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.Width != 16 || bitmap.ColorCount > 4)
        {
            throw new ArgumentException("An Amiga sprite is 16 pixels wide with up to 4 colors.", nameof(bitmap));
        }

        var verticalStop = verticalStart + bitmap.Height;
        if (verticalStart is < 0 or > 511 || verticalStop > 511 || horizontalStart is < 0 or > 511)
        {
            throw new ArgumentOutOfRangeException(nameof(verticalStart), "Sprite position is outside the beam range.");
        }

        var words = new List<ushort>
        {
            (ushort)(((verticalStart & 0xFF) << 8) | ((horizontalStart >> 1) & 0xFF)),
            (ushort)(((verticalStop & 0xFF) << 8) |
                (((verticalStart >> 8) & 1) << 2) | (((verticalStop >> 8) & 1) << 1) | (horizontalStart & 1)),
        };
        for (var y = 0; y < bitmap.Height; y++)
        {
            ushort plane0 = 0, plane1 = 0;
            for (var x = 0; x < 16; x++)
            {
                var value = bitmap.Get(x, y);
                plane0 |= (ushort)((value & 1) << (15 - x));
                plane1 |= (ushort)(((value >> 1) & 1) << (15 - x));
            }

            words.Add(plane0);
            words.Add(plane1);
        }

        words.Add(0);
        words.Add(0);
        return [.. words];
    }

    /// <summary>
    /// Planar bitmap data (Amiga style): one plane after the other, each row padded to whole 16-bit words,
    /// most significant bit leftmost.
    /// </summary>
    public static byte[] ToPlanar(IndexedBitmap bitmap, int planes)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (planes is < 1 or > 8 || bitmap.ColorCount > (1 << planes))
        {
            throw new ArgumentException("The bitmap needs more colors than the planes can hold.", nameof(planes));
        }

        var rowBytes = (bitmap.Width + 15) / 16 * 2;
        var data = new byte[rowBytes * bitmap.Height * planes];
        for (var plane = 0; plane < planes; plane++)
        {
            for (var y = 0; y < bitmap.Height; y++)
            {
                for (var x = 0; x < bitmap.Width; x++)
                {
                    if (((bitmap.Get(x, y) >> plane) & 1) != 0)
                    {
                        data[(plane * rowBytes * bitmap.Height) + (y * rowBytes) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                    }
                }
            }
        }

        return data;
    }

    /// <summary>One byte per pixel (chunky), row after row.</summary>
    public static byte[] ToChunky(IndexedBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var data = new byte[bitmap.Width * bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                data[(y * bitmap.Width) + x] = bitmap.Get(x, y);
            }
        }

        return data;
    }

    /// <summary>Formats bytes as a C array definition.</summary>
    public static string ToCArray(string name, IReadOnlyList<byte> bytes, int perLine = 16)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (!ClassicMacCIdentifier.IsValid(name))
        {
            throw new ArgumentException($"'{name}' is not a C identifier.", nameof(name));
        }

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"const unsigned char {name}[{bytes.Count}] = {{");
        for (var index = 0; index < bytes.Count; index++)
        {
            if (index % perLine == 0)
            {
                text.Append("\n    ");
            }

            text.Append(CultureInfo.InvariantCulture, $"0x{bytes[index]:X2},");
            if (index % perLine != perLine - 1 && index != bytes.Count - 1)
            {
                text.Append(' ');
            }
        }

        text.Append("\n};\n");
        return text.ToString();
    }
}
