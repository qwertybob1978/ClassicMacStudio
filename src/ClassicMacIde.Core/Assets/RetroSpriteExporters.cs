using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>An Amiga blitter object: planar image data and, optionally, its mask.</summary>
/// <param name="Image">The bitplanes, either one plane after the other or interleaved row by row.</param>
/// <param name="Mask">A 1-bit mask (1 = sprite pixel, color 0 is transparent); interleaved images carry it once per plane in the same layout.</param>
/// <param name="RowBytes">Bytes in one plane row (a whole number of 16-bit words, plus one spare word when requested for shifting).</param>
public sealed record AmigaBob(byte[] Image, byte[]? Mask, int Width, int Height, int Planes, int RowBytes, bool Interleaved);

/// <summary>An Apple II Hi-Res sprite pre-shifted to the 7 pixel positions inside a byte.</summary>
/// <param name="Images">Seven arrays (shift 0 to 6) of <see cref="Height"/> rows of <see cref="BytesPerRow"/> bytes.</param>
/// <param name="Masks">Matching AND masks: 1 bits keep the background, 0 bits are covered by the sprite.</param>
public sealed record AppleShiftedSprite(byte[][] Images, byte[][] Masks, int BytesPerRow, int Height);

/// <summary>An Apple II Double Hi-Res sprite: the auxiliary-memory and main-memory bytes of each row.</summary>
public sealed record AppleDoubleHiResSprite(byte[] Aux, byte[] Main, int BytesPerRow, int Height);

/// <summary>Amiga and Apple II sprite layouts, built from the hardware documentation, plus C source emitters.</summary>
public static class RetroSpriteExporters
{
    // ---------- Amiga ----------

    /// <summary>
    /// A pair of attached Amiga hardware sprites (16 colors: color 0 transparent, 1 to 15 from the palette at COLOR17).
    /// The even sprite carries bitplanes 0 and 1, the odd sprite planes 2 and 3 and has the ATTACH bit (bit 7) set in
    /// its SPRxCTL word. Each stream is: SPRxPOS, SPRxCTL, two data words per row (plane A then B), two zero words.
    /// </summary>
    public static (ushort[] Even, ushort[] Odd) ToAmigaAttachedSprites(IndexedBitmap bitmap, int verticalStart, int horizontalStart)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.Width != 16 || bitmap.ColorCount > 16)
        {
            throw new ArgumentException("An attached Amiga sprite is 16 pixels wide with up to 16 colors.", nameof(bitmap));
        }

        return (AmigaSpriteStream(bitmap, 0, attach: false, verticalStart, horizontalStart),
            AmigaSpriteStream(bitmap, 2, attach: true, verticalStart, horizontalStart));
    }

    private static ushort[] AmigaSpriteStream(IndexedBitmap bitmap, int firstPlane, bool attach, int verticalStart, int horizontalStart)
    {
        var verticalStop = verticalStart + bitmap.Height;
        if (verticalStart is < 0 or > 511 || verticalStop > 511 || horizontalStart is < 0 or > 511)
        {
            throw new ArgumentOutOfRangeException(nameof(verticalStart), "Sprite position is outside the beam range.");
        }

        var words = new List<ushort>
        {
            // SPRxPOS: VSTART[7:0] in the high byte, HSTART[8:1] in the low byte.
            (ushort)(((verticalStart & 0xFF) << 8) | ((horizontalStart >> 1) & 0xFF)),
            // SPRxCTL: VSTOP[7:0], ATTACH (bit 7), VSTART[8] (bit 2), VSTOP[8] (bit 1), HSTART[0] (bit 0).
            (ushort)(((verticalStop & 0xFF) << 8) | (attach ? 0x80 : 0) |
                (((verticalStart >> 8) & 1) << 2) | (((verticalStop >> 8) & 1) << 1) | (horizontalStart & 1)),
        };
        for (var y = 0; y < bitmap.Height; y++)
        {
            ushort a = 0, b = 0;
            for (var x = 0; x < 16; x++)
            {
                var value = bitmap.Get(x, y);
                a |= (ushort)(((value >> firstPlane) & 1) << (15 - x));
                b |= (ushort)(((value >> (firstPlane + 1)) & 1) << (15 - x));
            }

            words.Add(a);
            words.Add(b);
        }

        words.Add(0);
        words.Add(0);
        return [.. words];
    }

    /// <summary>
    /// An Amiga blitter object (BOB). Rows are whole 16-bit words; <paramref name="shiftWord"/> appends one zero word
    /// per row so the blitter can shift the object horizontally. Color 0 is transparent in the mask.
    /// </summary>
    public static AmigaBob ToAmigaBob(IndexedBitmap bitmap, int planes, bool interleaved, bool withMask, bool shiftWord = false)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (planes is < 1 or > 8 || bitmap.ColorCount > (1 << planes))
        {
            throw new ArgumentException("The bitmap needs more colors than the planes can hold.", nameof(planes));
        }

        var rowBytes = (((bitmap.Width + 15) / 16) + (shiftWord ? 1 : 0)) * 2;
        var image = new byte[rowBytes * bitmap.Height * planes];
        var mask = withMask ? new byte[interleaved ? image.Length : rowBytes * bitmap.Height] : null;
        for (var plane = 0; plane < planes; plane++)
        {
            for (var y = 0; y < bitmap.Height; y++)
            {
                var rowStart = interleaved
                    ? (y * rowBytes * planes) + (plane * rowBytes)
                    : (plane * rowBytes * bitmap.Height) + (y * rowBytes);
                for (var x = 0; x < bitmap.Width; x++)
                {
                    var value = bitmap.Get(x, y);
                    var bit = (byte)(0x80 >> (x % 8));
                    if (((value >> plane) & 1) != 0)
                    {
                        image[rowStart + (x / 8)] |= bit;
                    }

                    if (mask is not null && value != 0 && (interleaved || plane == 0))
                    {
                        mask[interleaved ? rowStart + (x / 8) : (y * rowBytes) + (x / 8)] |= bit;
                    }
                }
            }
        }

        return new AmigaBob(image, mask, bitmap.Width, bitmap.Height, planes, rowBytes, interleaved);
    }

    // ---------- Apple II ----------

    /// <summary>
    /// An Applesoft shape table of monochrome shapes (color 0 is not drawn). Layout: shape count, 0, one 16-bit
    /// little-endian offset per shape (from the start of the table), then each shape as plot vectors, three to a byte
    /// (bits 0-2, 3-5, 6-7; bit 2 of a section plots before moving, bits 0-1 give the move 00 up, 01 right, 10 down,
    /// 11 left; the third section cannot plot), ending with a zero byte. Shapes start at their top-left pixel and are
    /// drawn row by row with right, down and left moves only, so no zero section is ever a real move.
    /// </summary>
    public static byte[] ToAppleHiResShapeTable(IReadOnlyList<IndexedBitmap> shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        if (shapes.Count is < 1 or > 255)
        {
            throw new ArgumentException("A shape table holds 1 to 255 shapes.", nameof(shapes));
        }

        var bodies = shapes.Select(EncodeShape).ToArray();
        var table = new List<byte> { (byte)shapes.Count, 0 };
        var offset = 2 + (2 * shapes.Count);
        foreach (var body in bodies)
        {
            table.Add((byte)offset);
            table.Add((byte)(offset >> 8));
            offset += body.Length;
        }

        foreach (var body in bodies)
        {
            table.AddRange(body);
        }

        return [.. table];
    }

    private static byte[] EncodeShape(IndexedBitmap bitmap)
    {
        if (bitmap.ColorCount > 2)
        {
            throw new ArgumentException("A Hi-Res shape is monochrome (2 colors).");
        }

        const int Right = 0b001, Down = 0b010, Left = 0b011, PlotRight = 0b101;
        var vectors = new List<int>();
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                vectors.Add(bitmap.Get(x, y) != 0 ? PlotRight : Right);
            }

            vectors.Add(Down);
            vectors.AddRange(Enumerable.Repeat(Left, bitmap.Width));
        }

        // Drop trailing moves that draw nothing.
        while (vectors.Count > 0 && (vectors[^1] & 0b100) == 0)
        {
            vectors.RemoveAt(vectors.Count - 1);
        }

        var bytes = new List<byte>();
        var index = 0;
        while (index < vectors.Count)
        {
            var value = vectors[index++];
            if (index < vectors.Count)
            {
                value |= vectors[index++] << 3;
            }

            // The third section has two bits and cannot plot: use it only for a plain move, else leave it empty.
            if (index < vectors.Count && (vectors[index] & 0b100) == 0)
            {
                value |= vectors[index++] << 6;
            }

            bytes.Add((byte)value);
        }

        bytes.Add(0);
        return [.. bytes];
    }

    /// <summary>
    /// Hi-Res sprite pre-shifted by 0 to 6 pixels, so a program draws with a plain AND mask then OR image. A row byte
    /// holds 7 pixels (bit 0 leftmost). Bytes touched by the sprite get <paramref name="paletteBit"/> as bit 7 in the
    /// image and 0 in the mask; untouched bytes leave the background (mask 0x7F|0x80 = 0xFF, image 0).
    /// </summary>
    public static AppleShiftedSprite ToAppleHiResShifted(IndexedBitmap bitmap, bool paletteBit = false)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.ColorCount > 2)
        {
            throw new ArgumentException("A Hi-Res sprite is monochrome (2 colors).", nameof(bitmap));
        }

        var stride = (bitmap.Width + 6 + 6) / 7;
        var images = new byte[7][];
        var masks = new byte[7][];
        for (var shift = 0; shift < 7; shift++)
        {
            var image = new byte[stride * bitmap.Height];
            var mask = new byte[stride * bitmap.Height];
            Array.Fill(mask, (byte)0xFF);
            for (var y = 0; y < bitmap.Height; y++)
            {
                for (var x = 0; x < bitmap.Width; x++)
                {
                    if (bitmap.Get(x, y) == 0)
                    {
                        continue;
                    }

                    var column = x + shift;
                    var at = (y * stride) + (column / 7);
                    image[at] |= (byte)(1 << (column % 7));
                    mask[at] &= (byte)~(1 << (column % 7));
                }

                for (var b = 0; b < stride; b++)
                {
                    var at = (y * stride) + b;
                    if (image[at] != 0)
                    {
                        mask[at] &= 0x7F;
                        if (paletteBit)
                        {
                            image[at] |= 0x80;
                        }
                    }
                }
            }

            images[shift] = image;
            masks[shift] = mask;
        }

        return new AppleShiftedSprite(images, masks, stride, bitmap.Height);
    }

    /// <summary>
    /// A Double Hi-Res sprite of 16 colors. Each pixel is 4 dots wide (color bit 0 is the leftmost dot). Dots 0-6 of a
    /// row are bit 0-6 of the first byte in auxiliary memory, dots 7-13 the first byte of main memory, then the
    /// second auxiliary byte and so on. Rows are padded to whole aux/main pairs.
    /// </summary>
    public static AppleDoubleHiResSprite ToAppleDoubleHiRes(IndexedBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.ColorCount > 16)
        {
            throw new ArgumentException("A Double Hi-Res sprite has up to 16 colors.", nameof(bitmap));
        }

        var sequence = ((4 * bitmap.Width) + 6) / 7;
        var stride = (sequence + 1) / 2;
        var aux = new byte[stride * bitmap.Height];
        var main = new byte[stride * bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var color = bitmap.Get(x, y);
                for (var dot = 0; dot < 4; dot++)
                {
                    if (((color >> dot) & 1) == 0)
                    {
                        continue;
                    }

                    var position = (4 * x) + dot;
                    var byteIndex = position / 7;
                    var target = byteIndex % 2 == 0 ? aux : main;
                    target[(y * stride) + (byteIndex / 2)] |= (byte)(1 << (position % 7));
                }
            }
        }

        return new AppleDoubleHiResSprite(aux, main, stride, bitmap.Height);
    }

    // ---------- C source ----------

    /// <summary>C source for hardware sprite stream(s); <paramref name="storage"/> is e.g. "__chip" or empty.</summary>
    /// <summary>
    /// One byte per pixel, the logical colour index 0..15 (255 = transparent), as the portable game art tables
    /// (<c>retro_art.h</c>) and <c>retro_gfx_define_tile</c> use them. Used for the Mac and DOS game tile formats.
    /// </summary>
    public static string GameArtC(string name, IndexedBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.Width % 8 != 0 || bitmap.Height % 8 != 0)
        {
            throw new ArgumentException("Game art is made of 8 x 8 tiles; the width and height must be multiples of 8.", nameof(bitmap));
        }

        return AssetExporters.ToCArray(name, AssetExporters.ToChunky(bitmap), bitmap.Width);
    }

    /// <summary>1-bit rows for the ST's monochrome screen: most significant bit leftmost, 1 = black, one byte per 8 pixels.</summary>
    public static string AtariStMonoC(string name, IndexedBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var stride = (bitmap.Width + 7) / 8;
        var rows = new byte[stride * bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
            if (bitmap.Get(x, y) != 0) rows[y * stride + x / 8] |= (byte)(0x80 >> (x % 8));
        return AssetExporters.ToCArray(name, rows, stride);
    }

    public static string AmigaSpriteC(string name, IndexedBitmap bitmap, int verticalStart, int horizontalStart, bool attached, string storage = "")
    {
        if (!attached)
        {
            return Header(name, $"Amiga hardware sprite, 16x{bitmap.Height}, 4 colors") +
                WordArray(name, AssetExporters.ToAmigaSprite(bitmap, verticalStart, horizontalStart), storage);
        }

        var (even, odd) = ToAmigaAttachedSprites(bitmap, verticalStart, horizontalStart);
        return Header(name, $"Amiga attached sprite pair, 16x{bitmap.Height}, 16 colors") +
            WordArray(name + "_even", even, storage) + WordArray(name + "_odd", odd, storage);
    }

    public static string AmigaBobC(string name, IndexedBitmap bitmap, int planes, bool interleaved, bool withMask, string storage = "", bool shiftWord = false)
    {
        var bob = ToAmigaBob(bitmap, planes, interleaved, withMask, shiftWord);
        var text = new StringBuilder(Header(name, $"Amiga BOB {bob.Width}x{bob.Height}, {planes} planes, {(interleaved ? "interleaved" : "non-interleaved")}"));
        var macro = Macro(name);
        text.Append(CultureInfo.InvariantCulture, $"#define {macro}_ROW_BYTES {bob.RowBytes}\n#define {macro}_PLANES {planes}\n");
        text.Append(ByteArray(name, bob.Image, bob.RowBytes, storage));
        if (bob.Mask is not null)
        {
            text.Append(ByteArray(name + "_mask", bob.Mask, bob.RowBytes, storage));
        }

        return text.ToString();
    }

    public static string AppleHiResShapeTableC(string name, IReadOnlyList<IndexedBitmap> shapes) =>
        Header(name, $"Applesoft shape table, {shapes.Count} shape(s)") +
        AssetExporters.ToCArray(name, ToAppleHiResShapeTable(shapes), 8);

    public static string AppleHiResShiftedC(string name, IndexedBitmap bitmap, bool paletteBit = false)
    {
        var sprite = ToAppleHiResShifted(bitmap, paletteBit);
        var macro = Macro(name);
        return Header(name, "Apple II Hi-Res sprite pre-shifted 0..6 pixels (draw: screen = (screen & mask) | image)") +
            $"#define {macro}_BYTES_PER_ROW {sprite.BytesPerRow}\n#define {macro}_HEIGHT {sprite.Height}\n" +
            AssetExporters.ToCArray(name + "_image", [.. sprite.Images.SelectMany(i => i)], sprite.BytesPerRow) +
            AssetExporters.ToCArray(name + "_mask", [.. sprite.Masks.SelectMany(m => m)], sprite.BytesPerRow);
    }

    public static string AppleDoubleHiResC(string name, IndexedBitmap bitmap)
    {
        var sprite = ToAppleDoubleHiRes(bitmap);
        var macro = Macro(name);
        return Header(name, "Apple II Double Hi-Res sprite (aux and main memory bytes)") +
            $"#define {macro}_BYTES_PER_ROW {sprite.BytesPerRow}\n#define {macro}_HEIGHT {sprite.Height}\n" +
            AssetExporters.ToCArray(name + "_aux", sprite.Aux, sprite.BytesPerRow) +
            AssetExporters.ToCArray(name + "_main", sprite.Main, sprite.BytesPerRow);
    }

    private static string Macro(string name) => name.ToUpperInvariant();

    private static string Header(string name, string description)
    {
        if (!ClassicMacCIdentifier.IsValid(name))
        {
            throw new ArgumentException($"'{name}' is not a C identifier.", nameof(name));
        }

        return $"/* {name}: {description} */\n";
    }

    private static string ByteArray(string name, byte[] bytes, int perLine, string storage) =>
        Qualify(AssetExporters.ToCArray(name, bytes, perLine), storage);

    private static string WordArray(string name, ushort[] words, string storage)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"const unsigned short {name}[{words.Length}] = {{");
        for (var index = 0; index < words.Length; index++)
        {
            text.Append(index % 4 == 0 ? "\n    " : " ");
            text.Append(CultureInfo.InvariantCulture, $"0x{words[index]:X4},");
        }

        text.Append("\n};\n");
        return Qualify(text.ToString(), storage);
    }

    private static string Qualify(string source, string storage) =>
        string.IsNullOrWhiteSpace(storage) ? source : storage + " " + source;
}
