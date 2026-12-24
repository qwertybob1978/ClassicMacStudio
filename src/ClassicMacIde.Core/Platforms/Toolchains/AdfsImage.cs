using System.Buffers.Binary;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>One file or directory of an ADFS disc. A directory has children and no data.</summary>
public sealed record AdfsEntry(string Name, byte[]? Data = null, int FileType = 0xFFD, IReadOnlyList<AdfsEntry>? Children = null)
{
    public bool IsDirectory => Children is not null;
}

/// <summary>
/// Writes and reads ADFS "D" format floppy images (800 KB, 80 tracks x 2 sides x 5 sectors of 1024 bytes, old free space
/// map, new "Nick" directories): the format every Archimedes from RISC OS 2 on and every Risc PC reads, and that
/// Greaseweazle writes as <c>acorn.adfs.800</c>.
/// </summary>
public static class AdfsImage
{
    public const int Size = 819_200;

    private const int Sector = 1024;
    private const int DirectorySize = 2048;
    private const int RootAddress = 0x400;
    private const int MaxEntries = 77;
    private const int MaxName = 10;

    /// <summary>Builds an image. <paramref name="boot"/> is the *Opt 4 boot action (2 runs <c>!Boot</c>).</summary>
    public static byte[] Create(string discName, IReadOnlyList<AdfsEntry> root, int boot = 2, DateTime? stamp = null)
    {
        var image = new byte[Size];
        var next = RootAddress + DirectorySize;
        var centiseconds = (long)((stamp ?? DateTime.UtcNow) - new DateTime(1900, 1, 1)).TotalMilliseconds / 10;
        WriteDirectory(image, RootAddress, RootAddress, "$", root, ref next, centiseconds);
        WriteMap(image, discName, next, boot);
        return image;
    }

    private static void WriteDirectory(byte[] image, int address, int parent, string name, IReadOnlyList<AdfsEntry> entries, ref int next, long stamp)
    {
        if (entries.Count > MaxEntries)
        {
            throw new InvalidDataException($"An ADFS directory holds at most {MaxEntries} entries.");
        }

        var directory = image.AsSpan(address, DirectorySize);
        "Nick"u8.CopyTo(directory[1..]);
        var ordered = entries.OrderBy(entry => entry.Name.ToUpperInvariant(), StringComparer.Ordinal).ToArray();
        if (ordered.Select(entry => entry.Name.ToUpperInvariant()).Distinct().Count() != ordered.Length)
        {
            throw new InvalidDataException("ADFS names are not case sensitive; two entries have the same name.");
        }

        for (var i = 0; i < ordered.Length; i++)
        {
            var entry = ordered[i];
            CheckName(entry.Name);
            var length = entry.IsDirectory ? DirectorySize : entry.Data?.Length ?? 0;
            var start = next;
            next += Math.Max(1, (length + Sector - 1) / Sector) * Sector;
            if (next > Size)
            {
                throw new InvalidDataException("The files do not fit an 800 KB ADFS disc.");
            }

            var slot = directory.Slice(5 + i * 26, 26);
            Name(slot[..MaxName], entry.Name);
            var type = entry.IsDirectory ? 0xFFD : entry.FileType;
            BinaryPrimitives.WriteUInt32LittleEndian(slot[10..], 0xFFF00000u | (uint)(type << 8) | (uint)((stamp >> 32) & 0xFF));
            BinaryPrimitives.WriteUInt32LittleEndian(slot[14..], (uint)stamp);
            BinaryPrimitives.WriteUInt32LittleEndian(slot[18..], (uint)length);
            Address(slot[22..], start / 256);
            slot[25] = (byte)(entry.IsDirectory ? 0x0B : 0x03); // R, W (and D)
            if (entry.IsDirectory)
            {
                WriteDirectory(image, start, address, entry.Name, entry.Children!, ref next, stamp);
                directory = image.AsSpan(address, DirectorySize);
            }
            else
            {
                entry.Data?.CopyTo(image, start);
            }
        }

        Address(directory[0x7DA..], parent / 256);
        var title = Encoding.ASCII.GetBytes(name);
        title.CopyTo(directory[0x7DD..]);
        directory[0x7DD + title.Length] = 0x0D;
        Name(directory.Slice(0x7F0, MaxName), name);
        "Nick"u8.CopyTo(directory[0x7FB..]);
        directory[0x7FF] = DirectoryCheck(directory, ordered.Length);
    }

    private static void WriteMap(byte[] image, string discName, int used, int boot)
    {
        var map = image.AsSpan(0, 0x200);
        var free = Size - used;
        if (free > 0)
        {
            Address(map, used / 256);
            Address(map[0x100..], free / 256);
            map[0x1FE] = 3;
        }

        Address(map[0xFC..], Size / 256);
        var name = new string((discName + "          ").Where(c => c is >= ' ' and < (char)127).Take(10).ToArray()).PadRight(10);
        for (var i = 0; i < 5; i++)
        {
            map[0xF7 + i] = (byte)name[i * 2];
            map[0x1F6 + i] = (byte)name[i * 2 + 1];
        }

        BinaryPrimitives.WriteUInt16LittleEndian(map[0x1FB..], (ushort)name.Sum(c => c * 257));
        map[0x1FD] = (byte)boot;
        map[0xFF] = MapCheck(map[..0x100]);
        map[0x1FF] = MapCheck(map[0x100..]);
    }

    /// <summary>The old map checksum of one 256-byte map sector.</summary>
    public static byte MapCheck(ReadOnlySpan<byte> sector)
    {
        var sum = 255;
        for (var i = 254; i >= 0; i--)
        {
            if (sum > 255)
            {
                sum = (sum + 1) & 255;
            }

            sum += sector[i];
        }

        return (byte)sum;
    }

    /// <summary>The check byte of a new format directory with <paramref name="entries"/> used entries.</summary>
    public static byte DirectoryCheck(ReadOnlySpan<byte> directory, int entries)
    {
        static uint Rotate(uint value) => value >> 13 | value << 19;
        var last = 5 + entries * 26;
        uint check = 0;
        var i = 0;
        for (; i < (last & ~3); i += 4)
        {
            check = BinaryPrimitives.ReadUInt32LittleEndian(directory[i..]) ^ Rotate(check);
        }

        for (; i < last; i++)
        {
            check = directory[i] ^ Rotate(check);
        }

        for (i = 0x7D8; i < 0x7FC; i += 4)
        {
            check = BinaryPrimitives.ReadUInt32LittleEndian(directory[i..]) ^ Rotate(check);
        }

        return (byte)(check ^ check >> 8 ^ check >> 16 ^ check >> 24);
    }

    /// <summary>Reads the files of an image written by <see cref="Create"/> (for tests and checks).</summary>
    public static IReadOnlyList<AdfsEntry> Read(byte[] image, int address = RootAddress)
    {
        var entries = new List<AdfsEntry>();
        for (var at = address + 5; at < address + 5 + MaxEntries * 26 && image[at] != 0; at += 26)
        {
            var name = new string(image.Skip(at).Take(MaxName).TakeWhile(b => b >= 32).Select(b => (char)b).ToArray());
            var type = (int)(BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at + 10)) >> 8 & 0xFFF);
            var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at + 18));
            var start = (image[at + 22] | image[at + 23] << 8 | image[at + 24] << 16) * 256;
            entries.Add((image[at + 25] & 8) != 0
                ? new AdfsEntry(name, Children: Read(image, start))
                : new AdfsEntry(name, image.AsSpan(start, length).ToArray(), type));
        }

        return entries;
    }

    private static void CheckName(string name)
    {
        if (name.Length is 0 or > MaxName || name.Any(c => c is <= ' ' or >= (char)127 or '.' or ':' or '*' or '#' or '$' or '&' or '@' or '^' or '%' or '\\' or '"' or '|'))
        {
            throw new InvalidDataException($"'{name}' is not an ADFS file name (1 to {MaxName} characters).");
        }
    }

    private static void Name(Span<byte> slot, string name)
    {
        for (var i = 0; i < name.Length; i++)
        {
            slot[i] = (byte)name[i];
        }

        if (name.Length < slot.Length)
        {
            slot[name.Length] = 0x0D;
        }
    }

    private static void Address(Span<byte> at, int value)
    {
        at[0] = (byte)value;
        at[1] = (byte)(value >> 8);
        at[2] = (byte)(value >> 16);
    }
}
