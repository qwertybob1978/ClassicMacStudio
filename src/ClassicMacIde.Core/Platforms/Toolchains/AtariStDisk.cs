using System.Security.Cryptography;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// Atari ST floppy images: the raw sector image (<c>.st</c>, 80 tracks, 2 sides, 9 sectors, 720 KB, FAT12) and the
/// compressed MSA image. A program that does not need the desktop goes into the <c>AUTO</c> folder, so TOS starts it
/// while booting from the disk; a GEM application goes into the root folder.
/// </summary>
public static class AtariStDisk
{
    public const int Tracks = 80, Sides = 2, SectorsPerTrack = 9, SectorSize = 512;
    public const int Size = Tracks * Sides * SectorsPerTrack * SectorSize;

    private const int FatSectors = 3, RootEntries = 112, SectorsPerCluster = 2;
    private const int RootOffset = SectorSize * (1 + 2 * FatSectors);
    private const int DataOffset = RootOffset + RootEntries * 32;
    private const int ClusterBytes = SectorsPerCluster * SectorSize;
    private const int Clusters = (Size - DataOffset) / ClusterBytes;

    /// <summary>A bootable-by-AUTO disk holding <paramref name="program"/> as <c>NAME.PRG</c>.</summary>
    public static byte[] Create(string programName, byte[] program, bool autoStart)
    {
        var name = programName.ToUpperInvariant();
        if (name.Length is 0 or > 8 || !name.All(char.IsAsciiLetterOrDigit))
        {
            throw new ArgumentException($"'{programName}' is not a TOS file name.", nameof(programName));
        }

        var image = new byte[Size];
        var fat = new byte[FatSectors * SectorSize];
        SetFat(fat, 0, 0xFF9);
        SetFat(fat, 1, 0xFFF);
        var next = 2;

        int Allocate(int bytes)
        {
            var count = Math.Max(1, (bytes + ClusterBytes - 1) / ClusterBytes);
            if (next - 2 + count > Clusters)
            {
                throw new InvalidDataException("The program does not fit on a 720 KB floppy.");
            }

            var first = next;
            for (var i = 0; i < count; i++)
            {
                SetFat(fat, next, i == count - 1 ? 0xFFF : next + 1);
                next++;
            }

            return first;
        }

        var programRoot = RootOffset;
        if (autoStart)
        {
            var folder = Allocate(ClusterBytes);
            Entry(image, RootOffset, "AUTO", "", 0x10, folder, 0);
            var start = DataOffset + (folder - 2) * ClusterBytes;
            Entry(image, start, ".", "", 0x10, folder, 0);
            Entry(image, start + 32, "..", "", 0x10, 0, 0);
            programRoot = start + 64;
        }

        var cluster = Allocate(program.Length);
        Entry(image, programRoot, name, "PRG", 0x20, cluster, program.Length);
        program.CopyTo(image, DataOffset + (cluster - 2) * ClusterBytes);
        fat.CopyTo(image, SectorSize);
        fat.CopyTo(image, SectorSize * (1 + FatSectors));
        BootSector(image, SHA256.HashData(program));
        return image;
    }

    private static void BootSector(byte[] image, byte[] hash)
    {
        // A BIOS parameter block, little endian. The boot sector is not executable: its checksum must not be 0x1234.
        image[0] = 0xEB; image[1] = 0x34; image[2] = 0x90;
        Encoding.ASCII.GetBytes("CSTUDI").CopyTo(image, 2);
        hash.AsSpan(0, 3).CopyTo(image.AsSpan(8));       // the disk serial number TOS uses to notice a media change
        Word(image, 11, SectorSize);
        image[13] = SectorsPerCluster;
        Word(image, 14, 1);
        image[16] = 2;
        Word(image, 17, RootEntries);
        Word(image, 19, Size / SectorSize);
        image[21] = 0xF9;
        Word(image, 22, FatSectors);
        Word(image, 24, SectorsPerTrack);
        Word(image, 26, Sides);
        if (Checksum(image) == 0x1234)
        {
            image[510] ^= 1;
        }
    }

    /// <summary>The 16-bit big-endian sum of the first sector, as TOS computes it to decide whether to run it.</summary>
    public static int Checksum(ReadOnlySpan<byte> image)
    {
        var sum = 0;
        for (var i = 0; i < SectorSize; i += 2)
        {
            sum = (sum + (image[i] << 8 | image[i + 1])) & 0xFFFF;
        }

        return sum;
    }

    private static void Word(byte[] image, int offset, int value)
    {
        image[offset] = (byte)value;
        image[offset + 1] = (byte)(value >> 8);
    }

    private static void SetFat(byte[] fat, int cluster, int value)
    {
        var index = cluster * 3 / 2;
        if ((cluster & 1) == 0)
        {
            fat[index] = (byte)value;
            fat[index + 1] = (byte)((fat[index + 1] & 0xF0) | ((value >> 8) & 0x0F));
        }
        else
        {
            fat[index] = (byte)((fat[index] & 0x0F) | ((value & 0x0F) << 4));
            fat[index + 1] = (byte)(value >> 4);
        }
    }

    private static void Entry(byte[] image, int offset, string name, string extension, byte attributes, int cluster, int length)
    {
        Encoding.ASCII.GetBytes(name.PadRight(8) + extension.PadRight(3)).CopyTo(image, offset);
        image[offset + 11] = attributes;
        Word(image, offset + 24, 0x5821);                 // a fixed date keeps the image reproducible
        Word(image, offset + 26, cluster);
        BitConverter.GetBytes((uint)length).CopyTo(image, offset + 28);
    }

    /// <summary>Packs a raw sector image into an MSA image (run-length encoded per track, tracks stored raw when that is shorter).</summary>
    public static byte[] ToMsa(byte[] image)
    {
        if (image.Length != Size)
        {
            throw new ArgumentException("MSA packing expects a 720 KB sector image.", nameof(image));
        }

        var output = new List<byte> { 0x0E, 0x0F };
        BigWord(output, SectorsPerTrack);
        BigWord(output, Sides - 1);
        BigWord(output, 0);
        BigWord(output, Tracks - 1);
        const int trackBytes = SectorsPerTrack * SectorSize;
        for (var offset = 0; offset < image.Length; offset += trackBytes)
        {
            var packed = Pack(image.AsSpan(offset, trackBytes));
            var raw = packed.Count >= trackBytes;
            BigWord(output, raw ? trackBytes : packed.Count);
            if (raw)
            {
                output.AddRange(image.AsSpan(offset, trackBytes));
            }
            else
            {
                output.AddRange(packed);
            }
        }

        return [.. output];
    }

    /// <summary>Unpacks an MSA image back to sectors (used to check an export).</summary>
    public static byte[] FromMsa(byte[] msa)
    {
        int Read(int at) => msa[at] << 8 | msa[at + 1];
        if (msa.Length < 10 || Read(0) != 0x0E0F)
        {
            throw new InvalidDataException("This is not an MSA image.");
        }

        var sectors = Read(2);
        var sides = Read(4) + 1;
        var first = Read(6);
        var last = Read(8);
        var trackBytes = sectors * SectorSize;
        var output = new List<byte>(trackBytes * sides * (last - first + 1));
        var at = 10;
        for (var track = 0; track < sides * (last - first + 1); track++)
        {
            var length = Read(at);
            at += 2;
            var end = at + length;
            var before = output.Count;
            if (length == trackBytes)
            {
                output.AddRange(msa.AsSpan(at, length));
            }
            else
            {
                while (at < end)
                {
                    var value = msa[at++];
                    if (value != 0xE5)
                    {
                        output.Add(value);
                        continue;
                    }

                    var repeated = msa[at];
                    for (var count = Read(at + 1); count > 0; count--) output.Add(repeated);
                    at += 3;
                }
            }

            at = end;
            if (output.Count - before != trackBytes)
            {
                throw new InvalidDataException("An MSA track has the wrong length.");
            }
        }

        return [.. output];
    }

    private static List<byte> Pack(ReadOnlySpan<byte> track)
    {
        var output = new List<byte>(track.Length);
        for (var i = 0; i < track.Length;)
        {
            var value = track[i];
            var run = 1;
            while (i + run < track.Length && track[i + run] == value) run++;
            if (run > 4 || value == 0xE5)
            {
                output.Add(0xE5);
                output.Add(value);
                BigWord(output, run);
            }
            else
            {
                for (var n = 0; n < run; n++) output.Add(value);
            }

            i += run;
        }

        return output;
    }

    private static void BigWord(List<byte> output, int value)
    {
        output.Add((byte)(value >> 8));
        output.Add((byte)value);
    }
}
