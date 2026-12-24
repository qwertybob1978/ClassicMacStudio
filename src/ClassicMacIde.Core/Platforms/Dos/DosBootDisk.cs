using System.Text;

namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>The DOS found on a boot floppy, in the order preferred for running programs.</summary>
public enum DosBootKind
{
    /// <summary>MS-DOS up to 6.x (<c>IO.SYS</c>, <c>MSDOS.SYS</c>).</summary>
    MsDos,

    /// <summary>FreeDOS or SvarDOS (<c>KERNEL.SYS</c>).</summary>
    FreeDos,

    /// <summary>PC DOS (<c>IBMBIO.COM</c>, <c>IBMDOS.COM</c>).</summary>
    PcDos,

    /// <summary>The DOS inside Windows 9x: needs a 386 and more memory.</summary>
    Windows9x,
}

/// <summary>A bootable DOS floppy the user owns: its boot sector and system files. The source is only read.</summary>
public sealed record DosBootSource(
    string Path,
    DosBootKind Kind,
    byte[] BootSector,
    IReadOnlyList<(string Name, byte[] Data)> SystemFiles,
    byte[] CommandInterpreter);

/// <summary>
/// Builds the boot floppy PCem starts a program from: the boot sector, DOS kernel and <c>COMMAND.COM</c> of a boot disk the
/// user supplies, plus the program and a generated <c>AUTOEXEC.BAT</c>. No DOS file is shipped with ClassicStudio.
/// </summary>
public static class DosBootDisk
{
    public const string ToolId = "dos-boot";
    public const string EnvironmentVariable = "CLASSICSTUDIO_DOS_BOOT";

    private static readonly string[] ImageExtensions = [".img", ".ima", ".vfd"];

    /// <summary>The boot disk image preferred in <paramref name="directory"/> (and its direct subfolders), or null.</summary>
    public static DosBootSource? FindIn(string directory)
    {
        if (File.Exists(directory))
        {
            return Read(directory);
        }

        if (!Directory.Exists(directory))
        {
            return null;
        }

        var named = System.IO.Path.Combine(directory, "BOOT.IMG");
        if (File.Exists(named) && Read(named) is { } chosen)
        {
            return chosen;
        }

        return new[] { directory }
            .Concat(Directory.EnumerateDirectories(directory))
            .SelectMany(folder => Directory.EnumerateFiles(folder))
            .Where(file => ImageExtensions.Contains(System.IO.Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .Select(Read)
            .OfType<DosBootSource>()
            .OrderBy(source => source.Kind)
            .FirstOrDefault();
    }

    /// <summary>Reads a FAT12 floppy image; null when it is not a bootable DOS disk.</summary>
    public static DosBootSource? Read(string path)
    {
        try
        {
            var length = new FileInfo(path).Length;
            if (length is < 163_840 or > 2_949_120)
            {
                return null;
            }

            return Parse(path, File.ReadAllBytes(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static DosBootSource? Parse(string path, byte[] image)
    {
        if (image.Length < 512 || image[510] != 0x55 || image[511] != 0xAA || Word(image, 11) != 512)
        {
            return null;
        }

        int sectorsPerCluster = image[13], reserved = Word(image, 14), fats = image[16];
        int rootEntries = Word(image, 17), fatSectors = Word(image, 22);
        if (sectorsPerCluster == 0 || reserved == 0 || fats == 0 || rootEntries == 0 || fatSectors == 0)
        {
            return null;
        }

        var rootOffset = (reserved + fats * fatSectors) * 512;
        var dataOffset = rootOffset + (rootEntries * 32 + 511) / 512 * 512;
        if (dataOffset >= image.Length)
        {
            return null;
        }

        var files = new Dictionary<string, (int Cluster, int Size)>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < rootEntries; index++)
        {
            var entry = rootOffset + index * 32;
            if (image[entry] == 0)
            {
                break;
            }

            if (image[entry] == 0xE5 || (image[entry + 11] & 0x18) != 0)
            {
                continue;
            }

            var stem = Encoding.ASCII.GetString(image, entry, 8).TrimEnd();
            var extension = Encoding.ASCII.GetString(image, entry + 8, 3).TrimEnd();
            files[extension.Length == 0 ? stem : stem + "." + extension] = (Word(image, entry + 26), BitConverter.ToInt32(image, entry + 28));
        }

        byte[]? ReadFile(string name)
        {
            if (!files.TryGetValue(name, out var file) || file.Size <= 0 || file.Size > image.Length)
            {
                return null;
            }

            var data = new byte[file.Size];
            var cluster = file.Cluster;
            var clusterBytes = sectorsPerCluster * 512;
            for (var done = 0; done < data.Length; done += clusterBytes)
            {
                var from = dataOffset + (long)(cluster - 2) * clusterBytes;
                if (cluster < 2 || cluster >= 0xFF8 || from + Math.Min(clusterBytes, data.Length - done) > image.Length)
                {
                    return null;
                }

                Array.Copy(image, (int)from, data, done, Math.Min(clusterBytes, data.Length - done));
                var fat = Word(image, reserved * 512 + cluster * 3 / 2);
                cluster = (cluster & 1) == 0 ? fat & 0xFFF : fat >> 4;
            }

            return data;
        }

        var command = ReadFile("COMMAND.COM");
        if (command is null)
        {
            return null;
        }

        foreach (var (kind, names) in new[]
        {
            (DosBootKind.MsDos, new[] { "IO.SYS", "MSDOS.SYS" }),
            (DosBootKind.PcDos, ["IBMBIO.COM", "IBMDOS.COM"]),
            (DosBootKind.FreeDos, ["KERNEL.SYS"]),
        })
        {
            var system = names.Select(name => (Name: name, Data: ReadFile(name))).ToList();
            if (system.All(file => file.Data is not null))
            {
                var found = kind == DosBootKind.MsDos && system[0].Data!.Length > 100_000 ? DosBootKind.Windows9x : kind;
                return new DosBootSource(path, found, image[..512], [.. system.Select(file => (file.Name, file.Data!))], command);
            }
        }

        return null;
    }

    private static int Word(byte[] data, int offset) => data[offset] | data[offset + 1] << 8;

    /// <summary>
    /// A boot floppy that starts <paramref name="programName"/>. A 360 KB or 720 KB disk suits an XT, whose BIOS cannot read
    /// 1.44 MB disks. The mouse driver, when given, is added and loaded before the program.
    /// </summary>
    internal static byte[] Create(DosBootSource source, Fat12Geometry geometry, string programName, byte[] program, DosMouseDriver? mouse = null,
        IReadOnlyDictionary<string, byte[]>? dataFiles = null)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var system = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, data) in source.SystemFiles)
        {
            files.Add(name, data);
            system.Add(name);
        }

        files.Add("COMMAND.COM", source.CommandInterpreter);
        var config = "FILES=20\r\nBUFFERS=10\r\n";
        var autoexec = "@ECHO OFF\r\n";
        if (mouse is not null)
        {
            files[mouse.FileName.ToUpperInvariant()] = File.ReadAllBytes(mouse.FullPath);
            if (mouse.Kind == DosMouseDriverKind.Program)
            {
                autoexec += mouse.LoadCommand("A:") + "\r\n";
            }
            else
            {
                config += mouse.DeviceLine("A:") + "\r\n";
            }
        }

        files["CONFIG.SYS"] = Encoding.ASCII.GetBytes(config);
        files["AUTOEXEC.BAT"] = Encoding.ASCII.GetBytes(autoexec + programName + "\r\n");
        files[programName] = program;
        foreach (var (name, data) in dataFiles ?? new Dictionary<string, byte[]>()) { files[name] = data; }
        return Fat12Floppy.Create("CLASSICBOOT", files, geometry, source.BootSector, system);
    }
}
