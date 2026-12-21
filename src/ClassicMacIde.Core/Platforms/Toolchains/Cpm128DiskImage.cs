using System.Text;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// Reads and writes files on a Commodore 128 CP/M Plus 1571 disk image (<c>.d71</c>): a 1 KB boot area, then a
/// 128-entry directory (two 2 KB blocks) followed by 2 KB allocation blocks, all stored linearly. Used to put a
/// built <c>.com</c> program on a CP/M system disk the owner supplies.
/// </summary>
public sealed class Cpm128DiskImage
{
    private const int BootBytes = 0x400;
    private const int BlockBytes = 2048;
    private const int DirectoryEntries = 128;
    private const int EntryBytes = 32;
    private const int RecordBytes = 128;
    private readonly byte[] _image;

    public Cpm128DiskImage(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Length < BootBytes + (BlockBytes * 4))
        {
            throw new ArgumentException("The image is too small to be a C128 CP/M disk.", nameof(image));
        }

        _image = image;
    }

    public byte[] Bytes => _image;

    /// <summary>The CP/M 3 system disk the owner supplies in <c>.local-tools/cpm128</c>, or null.</summary>
    public static string? LocateSystemDisk(string repositoryRoot)
    {
        var folder = Path.Combine(repositoryRoot, ".local-tools", "cpm128");
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.d71").OrderBy(path => path, StringComparer.OrdinalIgnoreCase).FirstOrDefault()
            : null;
    }

    /// <summary>
    /// Copies the system disk to <paramref name="diskPath"/> and adds the program; type its name at the CP/M prompt.
    /// </summary>
    public static void PrepareProgramDisk(string systemDisk, string diskPath, string comFile, string programName)
    {
        var disk = new Cpm128DiskImage(File.ReadAllBytes(systemDisk));
        if (!disk.WriteFile(programName + ".COM", File.ReadAllBytes(comFile)))
        {
            throw new IOException("The CP/M disk has no room for the program.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(diskPath)!);
        File.WriteAllBytes(diskPath, disk.Bytes);
    }

    /// <summary>The number of 2 KB allocation blocks the image holds (the first two hold the directory).</summary>
    public int BlockCount => (_image.Length - BootBytes) / BlockBytes;

    /// <summary>Lists the user-0 files as 8.3 names.</summary>
    public IReadOnlyList<string> ListFiles() =>
        Entries()
            .Where(entry => _image[entry] == 0)
            .Select(entry => FormatName(entry))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    /// <summary>Reads a user-0 file (without the CP/M 128-byte padding trimmed).</summary>
    public byte[]? ReadFile(string name)
    {
        var (stem, extension) = SplitName(name);
        var extents = Entries()
            .Where(entry => _image[entry] == 0 && MatchesName(entry, stem, extension))
            .OrderBy(entry => _image[entry + 12])
            .ToArray();
        if (extents.Length == 0)
        {
            return null;
        }

        using var stream = new MemoryStream();
        foreach (var extent in extents)
        {
            // 2 KB blocks give two logical 16 KB extents per directory entry: an odd extent number adds 128 records.
            var records = ((_image[extent + 12] & 1) == 1 ? 128 : 0) + _image[extent + 15];
            var remaining = records * RecordBytes;
            for (var index = 16; index < 32 && remaining > 0 && _image[extent + index] != 0; index++)
            {
                var length = Math.Min(BlockBytes, remaining);
                stream.Write(_image, BlockOffset(_image[extent + index]), length);
                remaining -= length;
            }
        }

        return stream.ToArray();
    }

    /// <summary>Writes (or replaces) a user-0 file. Returns false when the disk has no room.</summary>
    public bool WriteFile(string name, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var (stem, extension) = SplitName(name);
        DeleteFile(name);
        var padded = new byte[(data.Length + RecordBytes - 1) / RecordBytes * RecordBytes];
        Array.Copy(data, padded, data.Length);
        for (var index = data.Length; index < padded.Length; index++)
        {
            padded[index] = 0x1A;
        }

        var blocksNeeded = (padded.Length + BlockBytes - 1) / BlockBytes;
        var free = FreeBlocks().Take(blocksNeeded).ToArray();
        var slots = FreeEntries().ToArray();
        var extentsNeeded = Math.Max(1, (blocksNeeded + 15) / 16);
        if (free.Length < blocksNeeded || slots.Length < extentsNeeded)
        {
            return false;
        }

        for (var block = 0; block < blocksNeeded; block++)
        {
            var length = Math.Min(BlockBytes, padded.Length - (block * BlockBytes));
            Array.Copy(padded, block * BlockBytes, _image, BlockOffset(free[block]), length);
        }

        for (var extent = 0; extent < extentsNeeded; extent++)
        {
            var slot = slots[extent];
            Array.Clear(_image, slot, EntryBytes);
            _image[slot] = 0;
            WriteName(slot, stem, extension);
            var firstBlock = extent * 16;
            var blocksHere = Math.Min(16, blocksNeeded - firstBlock);
            var recordsHere = Math.Min(256, (padded.Length / RecordBytes) - (firstBlock * (BlockBytes / RecordBytes)));
            _image[slot + 12] = (byte)((extent * 2) + (recordsHere > 128 ? 1 : 0));
            _image[slot + 15] = (byte)(recordsHere > 128 ? recordsHere - 128 : recordsHere);
            for (var index = 0; index < blocksHere; index++)
            {
                _image[slot + 16 + index] = (byte)free[firstBlock + index];
            }
        }

        return true;
    }

    /// <summary>Removes a user-0 file (its directory entries become free; the blocks are reused).</summary>
    public void DeleteFile(string name)
    {
        var (stem, extension) = SplitName(name);
        foreach (var entry in Entries().Where(entry => _image[entry] == 0 && MatchesName(entry, stem, extension)).ToArray())
        {
            _image[entry] = 0xE5;
        }
    }

    private IEnumerable<int> Entries()
    {
        for (var index = 0; index < DirectoryEntries; index++)
        {
            yield return BootBytes + (index * EntryBytes);
        }
    }

    private IEnumerable<int> FreeEntries() => Entries().Where(entry => _image[entry] == 0xE5);

    private IEnumerable<int> FreeBlocks()
    {
        var used = new HashSet<int> { 0, 1 };
        foreach (var entry in Entries().Where(entry => _image[entry] != 0xE5))
        {
            for (var index = 16; index < 32; index++)
            {
                if (_image[entry + index] != 0)
                {
                    used.Add(_image[entry + index]);
                }
            }
        }

        return Enumerable.Range(2, BlockCount - 2).Where(block => !used.Contains(block));
    }

    private static int BlockOffset(int block) => BootBytes + (block * BlockBytes);

    private static (string Stem, string Extension) SplitName(string name)
    {
        var upper = name.ToUpperInvariant();
        var dot = upper.LastIndexOf('.');
        var stem = dot < 0 ? upper : upper[..dot];
        var extension = dot < 0 ? string.Empty : upper[(dot + 1)..];
        if (stem.Length is 0 or > 8 || extension.Length > 3)
        {
            throw new ArgumentException($"'{name}' is not a CP/M 8.3 file name.", nameof(name));
        }

        return (stem, extension);
    }

    private void WriteName(int entry, string stem, string extension)
    {
        Encoding.ASCII.GetBytes(stem.PadRight(8)).CopyTo(_image, entry + 1);
        Encoding.ASCII.GetBytes(extension.PadRight(3)).CopyTo(_image, entry + 9);
    }

    private string NamePart(int start, int length)
    {
        var chars = new char[length];
        for (var index = 0; index < length; index++)
        {
            chars[index] = (char)(_image[start + index] & 0x7F); // the high bits are CP/M file attributes
        }

        return new string(chars).TrimEnd();
    }

    private bool MatchesName(int entry, string stem, string extension) =>
        NamePart(entry + 1, 8) == stem && NamePart(entry + 9, 3) == extension;

    private string FormatName(int entry)
    {
        var stem = NamePart(entry + 1, 8);
        var extension = NamePart(entry + 9, 3);
        return extension.Length == 0 ? stem : stem + "." + extension;
    }
}
