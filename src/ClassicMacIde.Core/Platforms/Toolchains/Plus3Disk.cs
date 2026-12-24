using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// A ZX Spectrum +3 disk (<c>.dsk</c> container; +3DOS, 40 tracks, one side, 9 sectors of 512 bytes) holding the program
/// of a Z88DK tape file. A BASIC file called <c>DISK</c> loads and starts it, so the +3 menu item <i>Loader</i> runs it.
/// </summary>
public static class Plus3Disk
{
    private const int Tracks = 40;
    private const int SectorsPerTrack = 9;
    private const int SectorSize = 512;
    private const int TrackBytes = SectorsPerTrack * SectorSize;
    private const int TrackRecord = 256 + TrackBytes;
    private const int BlockSize = 1024;
    private const int ReservedTracks = 1;
    private const int DirectoryBlocks = 2;
    private const int Blocks = (Tracks - ReservedTracks) * TrackBytes / BlockSize;

    /// <summary>Bytes of sector data on the disk (what is written to a floppy).</summary>
    public const int RawSize = Tracks * TrackBytes;

    /// <summary>Size of the <c>.dsk</c> file.</summary>
    public const int ImageSize = 256 + Tracks * TrackRecord;

    /// <summary>A code block of a tape: where it loads and its bytes.</summary>
    public sealed record CodeBlock(string Name, int Address, byte[] Data);

    public static byte[] Create(byte[] tape)
    {
        var blocks = ReadCodeBlocks(tape);
        var raw = new byte[RawSize];
        raw.AsSpan().Fill(0xE5);

        // The disk specification in the first sector; the fiddle byte stays 0, so the disk is not a boot sector disk.
        byte[] specification = [0, 0, Tracks, SectorsPerTrack, 2, ReservedTracks, 3, DirectoryBlocks, 0x2A, 0x52, 0, 0, 0, 0, 0, 0];
        raw.AsSpan(0, SectorSize).Clear();
        specification.CopyTo(raw, 0);

        var nextBlock = DirectoryBlocks;
        var nextEntry = 0;

        void Add(string name, byte type, byte[] content, int parameter1, int parameter2)
        {
            var file = new byte[128 + content.Length];
            "PLUS3DOS\u001a"u8.CopyTo(file);
            file[9] = 1;
            BitConverter.TryWriteBytes(file.AsSpan(11), file.Length);
            file[15] = type;
            BitConverter.TryWriteBytes(file.AsSpan(16), (ushort)content.Length);
            BitConverter.TryWriteBytes(file.AsSpan(18), (ushort)parameter1);
            BitConverter.TryWriteBytes(file.AsSpan(20), (ushort)parameter2);
            file[127] = (byte)file.AsSpan(0, 127).ToArray().Sum(b => b);
            content.CopyTo(file, 128);

            var records = (file.Length + 127) / 128;
            var used = (file.Length + BlockSize - 1) / BlockSize;
            var extents = (used + 15) / 16;
            if (nextBlock + used > Blocks || nextEntry + extents > DirectoryBlocks * BlockSize / 32)
            {
                throw new InvalidDataException("The program does not fit on a 180 KB +3 disk.");
            }

            var directory = raw.AsSpan(ReservedTracks * TrackBytes);
            for (var extent = 0; extent < extents; extent++)
            {
                var entry = directory.Slice(nextEntry++ * 32, 32);
                entry.Clear();
                Encoding.ASCII.GetBytes(name.PadRight(8) + "   ", entry[1..]);
                entry[12] = (byte)extent;
                entry[15] = (byte)Math.Min(128, records - extent * 128);
                for (var index = 0; index < 16 && extent * 16 + index < used; index++)
                {
                    entry[16 + index] = (byte)(nextBlock + extent * 16 + index);
                }
            }

            file.CopyTo(raw, ReservedTracks * TrackBytes + nextBlock * BlockSize);
            nextBlock += used;
        }

        // 10 CLEAR VAL "n": LOAD "name" CODE ...: RANDOMIZE USR VAL "start"
        var program = new List<byte>();
        void Token(byte token) => program.Add(token);
        void Quoted(string text) => program.AddRange(Encoding.ASCII.GetBytes("\"" + text + "\""));
        void Value(int number)
        {
            Token(0xB0);    // VAL, so that no hidden binary number is needed
            Quoted(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        Token(0xFD);        // CLEAR
        Value(blocks.Min(b => b.Address) - 1);
        for (var index = 0; index < blocks.Count; index++)
        {
            Token((byte)':');
            Token(0xEF);    // LOAD
            Quoted("CODE" + index);
            Token(0xAF);    // CODE
        }

        Token((byte)':');
        Token(0xF9);        // RANDOMIZE
        Token(0xC0);        // USR
        Value(blocks[0].Address);
        Token(0x0D);
        byte[] line = [0, 10, (byte)program.Count, (byte)(program.Count >> 8), .. program];

        Add("DISK", 0, line, 10, line.Length);
        for (var index = 0; index < blocks.Count; index++)
        {
            Add("CODE" + index, 3, blocks[index].Data, blocks[index].Address, 0x8000);
        }

        return Contain(raw);
    }

    /// <summary>The CODE blocks of a <c>.tap</c> file, in tape order.</summary>
    public static IReadOnlyList<CodeBlock> ReadCodeBlocks(byte[] tape)
    {
        ArgumentNullException.ThrowIfNull(tape);
        var invalid = new InvalidDataException("The compiled file is not a Spectrum tape with a code block.");
        var blocks = new List<CodeBlock>();
        (string Name, int Address, int Length)? header = null;
        for (var position = 0; position < tape.Length;)
        {
            if (position + 2 > tape.Length)
            {
                throw invalid;
            }

            var length = tape[position] | tape[position + 1] << 8;
            position += 2;
            if (length < 2 || position + length > tape.Length)
            {
                throw invalid;
            }

            var block = tape.AsSpan(position, length);
            position += length;
            if (block[0] == 0 && length == 19 && block[1] == 3)
            {
                header = (Encoding.ASCII.GetString(block.Slice(2, 10)).TrimEnd(), block[14] | block[15] << 8, block[12] | block[13] << 8);
            }
            else
            {
                if (block[0] == 0xFF && header is { } code && code.Length == length - 2)
                {
                    blocks.Add(new CodeBlock(code.Name, code.Address, block[1..^1].ToArray()));
                }

                header = null;
            }
        }

        return blocks.Count > 0 ? blocks : throw invalid;
    }

    /// <summary>The sector data of a <c>.dsk</c> file made by <see cref="Create"/>, in the order it is written to a disk.</summary>
    public static byte[] Sectors(byte[] image)
    {
        if (image.Length != ImageSize)
        {
            throw new InvalidDataException("This is not a 180 KB +3 disk image.");
        }

        var raw = new byte[RawSize];
        for (var track = 0; track < Tracks; track++)
        {
            image.AsSpan(256 + track * TrackRecord + 256, TrackBytes).CopyTo(raw.AsSpan(track * TrackBytes));
        }

        return raw;
    }

    private static byte[] Contain(byte[] raw)
    {
        var image = new byte[ImageSize];
        "MV - CPCEMU Disk-File\r\nDisk-Info\r\n"u8.CopyTo(image);
        "ClassicStudio"u8.CopyTo(image.AsSpan(34));
        image[48] = Tracks;
        image[49] = 1;
        BitConverter.TryWriteBytes(image.AsSpan(50), (ushort)TrackRecord);
        for (var track = 0; track < Tracks; track++)
        {
            var record = image.AsSpan(256 + track * TrackRecord, TrackRecord);
            "Track-Info\r\n"u8.CopyTo(record);
            record[16] = (byte)track;
            record[20] = 2;     // 512-byte sectors
            record[21] = SectorsPerTrack;
            record[22] = 0x4E;
            record[23] = 0xE5;
            for (var sector = 0; sector < SectorsPerTrack; sector++)
            {
                var information = record.Slice(24 + sector * 8, 8);
                information[0] = (byte)track;
                information[2] = (byte)(sector + 1);
                information[3] = 2;
            }

            raw.AsSpan(track * TrackBytes, TrackBytes).CopyTo(record[256..]);
        }

        return image;
    }
}
