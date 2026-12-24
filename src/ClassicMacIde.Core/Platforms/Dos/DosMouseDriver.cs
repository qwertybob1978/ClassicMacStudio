using System.Text;

namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>How a user-supplied DOS mouse driver is loaded.</summary>
public enum DosMouseDriverKind
{
    /// <summary>MOUSE.COM or MOUSE.EXE, started from AUTOEXEC.BAT (or the DOSBox-X autoexec).</summary>
    Program,

    /// <summary>MOUSE.SYS, loaded with a DEVICE= line in CONFIG.SYS (PCem guests only).</summary>
    Device,
}

/// <summary>
/// A DOS mouse driver the user supplies (for example the Microsoft Mouse driver 11.0, or the free CuteMouse/CTMouse).
/// It is never shipped, never copied into a project's sources and never put in an installer: the IDE only mounts it
/// from the configured folder (Tools &gt; Options &gt; "DOS mouse driver", or <c>CLASSICSTUDIO_DOS_MOUSE</c>) or copies it
/// into the git-ignored <c>build</c> folder of the project for a PCem floppy. Without a driver the programs still work:
/// DOSBox-X has a built-in INT 33h driver and every program falls back to the keyboard.
/// </summary>
public sealed record DosMouseDriver(string Folder, string FileName, DosMouseDriverKind Kind)
{
    public const string EnvironmentVariable = "CLASSICSTUDIO_DOS_MOUSE";

    public const string ToolId = "dos-mouse";

    private static readonly string[] Names = ["MOUSE.COM", "MOUSE.EXE", "CTMOUSE.EXE", "MOUSE.SYS"];

    public string FullPath => Path.Combine(Folder, FileName);

    /// <summary>The DOS command that loads the driver (empty for a device driver).</summary>
    public string LoadCommand(string drive) => Kind == DosMouseDriverKind.Program ? $"{drive}\\{FileName}" : string.Empty;

    /// <summary>The CONFIG.SYS line for a device driver (empty for a program).</summary>
    public string DeviceLine(string drive) => Kind == DosMouseDriverKind.Device ? $"DEVICE={drive}\\{FileName}" : string.Empty;

    /// <summary>Looks for a driver in <paramref name="folder"/> (a folder, or the driver file itself).</summary>
    public static DosMouseDriver? Find(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        if (File.Exists(folder))
        {
            var file = Path.GetFileName(folder);
            return Names.Contains(file, StringComparer.OrdinalIgnoreCase)
                ? new DosMouseDriver(Path.GetDirectoryName(folder)!, file, KindOf(file))
                : null;
        }

        if (!Directory.Exists(folder))
        {
            return null;
        }

        foreach (var name in Names)
        {
            var path = Directory.EnumerateFiles(folder).FirstOrDefault(candidate =>
                string.Equals(Path.GetFileName(candidate), name, StringComparison.OrdinalIgnoreCase));
            if (path is not null)
            {
                return new DosMouseDriver(folder, Path.GetFileName(path), KindOf(name));
            }
        }

        return null;
    }

    /// <summary>The configured driver (setting, <see cref="EnvironmentVariable"/>, then the git-ignored .local-tools/dos-mouse), or null.</summary>
    public static DosMouseDriver? Resolve(string? repositoryRoot = null, Func<string, string?>? environment = null)
    {
        var resolution = ToolDirectories.CreateResolver(repositoryRoot, environment).Resolve(ToolId);
        return resolution is { IsValid: true, Path: { } path } ? Find(path) : null;
    }

    private static DosMouseDriverKind KindOf(string file) =>
        file.EndsWith(".SYS", StringComparison.OrdinalIgnoreCase) ? DosMouseDriverKind.Device : DosMouseDriverKind.Program;

    /// <summary>
    /// A 1.44 MB FAT12 floppy image holding the driver and MOUSEGO.BAT, for a PCem guest (attach it as a floppy, or copy the
    /// files to the guest's disk). The image is written to the project's git-ignored build folder, never to the sources.
    /// </summary>
    public byte[] CreateFloppyImage() => Fat12Floppy.Create("MOUSE", new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
    {
        [FileName] = File.ReadAllBytes(FullPath),
        ["MOUSEGO.BAT"] = Encoding.ASCII.GetBytes((Kind == DosMouseDriverKind.Program ? $"@{FileName}\r\n" : "@ECHO Add the DEVICE line to CONFIG.SYS\r\n")),
    });

    /// <summary>The text to add to the guest: the AUTOEXEC.BAT line, or the CONFIG.SYS line.</summary>
    public string GuestInstructions(string drive) => Kind == DosMouseDriverKind.Program
        ? $"REM Mouse for ClassicStudio programs (INT 33h)\r\n{LoadCommand(drive)}\r\n"
        : $"REM CONFIG.SYS line for the mouse (INT 33h)\r\n{DeviceLine(drive)}\r\n";

    /// <summary>
    /// Writes <c>build/pcem-mouse/</c> in the project: the driver files, <c>mouse.img</c> and <c>AUTOEXEC.ADD</c> with the line for
    /// the guest's startup file. Returns the folder.
    /// </summary>
    public string PrepareForPcem(string projectDirectory, string drive = "B:")
    {
        var folder = Path.Combine(projectDirectory, "build", "pcem-mouse");
        Directory.CreateDirectory(folder);
        File.Copy(FullPath, Path.Combine(folder, FileName), overwrite: true);
        File.WriteAllBytes(Path.Combine(folder, "mouse.img"), CreateFloppyImage());
        File.WriteAllText(Path.Combine(folder, "AUTOEXEC.ADD"), GuestInstructions(drive), Encoding.ASCII);
        return folder;
    }

    /// <summary>The DOSBox-X lines that load a driver: its folder as drive D:, the built-in INT 33h driver off, a serial mouse on COM1.</summary>
    public IReadOnlyList<string> DosboxConfigLines() =>
        Kind == DosMouseDriverKind.Program
            ? ["[dos]", "int33 = false", "", "[serial]", "serial1 = serialmouse", ""]
            : [];

    /// <summary>The autoexec lines for DOSBox-X: mount the driver folder and start it.</summary>
    public IReadOnlyList<string> DosboxAutoexecLines() =>
        Kind == DosMouseDriverKind.Program ? [$"mount d \"{Folder}\"", LoadCommand("d:")] : [];
}

internal sealed record Fat12Geometry(int Sectors, int FatSectors, int RootEntries, int SectorsPerTrack,
    byte SectorsPerCluster, byte Media, int Heads = 2)
{
    /// <summary>MSX single sided 3.5 inch double density (80 tracks of 9 sectors).</summary>
    public static readonly Fat12Geometry Msx360 = new(720, 2, 112, 9, 2, 0xf8, 1);

    public static readonly Fat12Geometry K360 = new(720, 2, 112, 9, 2, 0xfd);
    public static readonly Fat12Geometry K720 = new(1440, 3, 112, 9, 2, 0xf9);
    public static readonly Fat12Geometry K1200 = new(2400, 7, 224, 15, 1, 0xf9);
    public static readonly Fat12Geometry K1440 = new(2880, 9, 224, 18, 1, 0xf0);
}

/// <summary>Writes a FAT12 data floppy with files in the root directory.</summary>
internal static class Fat12Floppy
{
    private const int SectorSize = 512;

    public static byte[] Create(string label, IReadOnlyDictionary<string, byte[]> files, Fat12Geometry? format = null,
        byte[]? bootSector = null, IReadOnlySet<string>? systemFiles = null)
    {
        var geometry = format ?? Fat12Geometry.K1440;
        var clusterBytes = geometry.SectorsPerCluster * SectorSize;
        var fatBytes = geometry.FatSectors * SectorSize;
        var image = new byte[geometry.Sectors * SectorSize];
        // Boot sector with a valid BIOS parameter block.
        image[0] = 0xEB; image[1] = 0x3C; image[2] = 0x90;
        Encoding.ASCII.GetBytes("CLASSIC ").CopyTo(image, 3);
        BitConverter.GetBytes((ushort)SectorSize).CopyTo(image, 11);
        image[13] = geometry.SectorsPerCluster;
        BitConverter.GetBytes((ushort)1).CopyTo(image, 14); // reserved sectors
        image[16] = 2;                                   // FATs
        BitConverter.GetBytes((ushort)geometry.RootEntries).CopyTo(image, 17);
        BitConverter.GetBytes((ushort)geometry.Sectors).CopyTo(image, 19);
        image[21] = geometry.Media;
        BitConverter.GetBytes((ushort)geometry.FatSectors).CopyTo(image, 22);
        BitConverter.GetBytes((ushort)geometry.SectorsPerTrack).CopyTo(image, 24);
        BitConverter.GetBytes((ushort)geometry.Heads).CopyTo(image, 26);
        image[38] = 0x29;
        Encoding.ASCII.GetBytes(label.PadRight(11)[..11]).CopyTo(image, 43);
        Encoding.ASCII.GetBytes("FAT12   ").CopyTo(image, 54);
        image[62] = 0xcd; image[63] = 0x18;               // BIOS continues to the next boot device.
        image[64] = 0xeb; image[65] = 0xfe;               // If it returns, wait for reset.
        image[510] = 0x55; image[511] = 0xAA;
        if (bootSector is not null)
        {
            // Keep the DOS boot code of a user's boot disk; only the disk geometry (BPB) is rewritten.
            var bpb = image.AsSpan(11, 17).ToArray();
            bootSector.AsSpan(0, SectorSize).CopyTo(image);
            bpb.CopyTo(image, 11);
            image.AsSpan(28, 8).Clear(); // hidden sectors and 32-bit total
        }

        var fatOffset = SectorSize;
        var rootOffset = SectorSize + 2 * fatBytes;
        var dataOffset = rootOffset + geometry.RootEntries * 32;
        var fat = new byte[fatBytes];
        void SetFat(int cluster, int value)
        {
            var index = cluster * 3 / 2;
            if ((cluster & 1) == 0)
            {
                fat[index] = (byte)(value & 0xFF);
                fat[index + 1] = (byte)((fat[index + 1] & 0xF0) | ((value >> 8) & 0x0F));
            }
            else
            {
                fat[index] = (byte)((fat[index] & 0x0F) | ((value & 0x0F) << 4));
                fat[index + 1] = (byte)(value >> 4);
            }
        }

        SetFat(0, 0xf00 | geometry.Media);
        SetFat(1, 0xFFF);
        var cluster = 2;
        var entry = 0;
        foreach (var (name, content) in files)
        {
            var clusters = Math.Max(1, (content.Length + clusterBytes - 1) / clusterBytes);
            if ((cluster - 2 + clusters) * clusterBytes + dataOffset > image.Length || entry >= geometry.RootEntries)
            {
                throw new InvalidOperationException($"The files do not fit on a {image.Length / 1024} KB floppy.");
            }

            var dir = rootOffset + entry++ * 32;
            var dot = name.LastIndexOf('.');
            var stem = (dot < 0 ? name : name[..dot]).ToUpperInvariant();
            var extension = dot < 0 ? string.Empty : name[(dot + 1)..].ToUpperInvariant();
            if (stem.Length is 0 or > 8 || extension.Length > 3)
            {
                throw new ArgumentException($"'{name}' is not an 8.3 name.", nameof(files));
            }

            Encoding.ASCII.GetBytes(stem.PadRight(8) + extension.PadRight(3)).CopyTo(image, dir);
            image[dir + 11] = (byte)(systemFiles?.Contains(name) == true ? 0x27 : 0x20); // read-only, hidden, system
            BitConverter.GetBytes((ushort)0x5821).CopyTo(image, dir + 24); // a fixed date keeps the image reproducible
            BitConverter.GetBytes((ushort)cluster).CopyTo(image, dir + 26);
            BitConverter.GetBytes((uint)content.Length).CopyTo(image, dir + 28);
            content.CopyTo(image, dataOffset + (cluster - 2) * clusterBytes);
            for (var i = 0; i < clusters; i++)
            {
                SetFat(cluster + i, i == clusters - 1 ? 0xFFF : cluster + i + 1);
            }

            cluster += clusters;
        }

        fat.CopyTo(image, fatOffset);
        fat.CopyTo(image, fatOffset + fatBytes);
        return image;
    }
}
