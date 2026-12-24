using System.Text;
using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>
/// MSX floppy images: FAT12, 80 tracks of nine 512-byte sectors (720 KB double sided or 360 KB single sided), with an
/// MSX boot sector. The disk holds the program and an AUTOEXEC.BAT that starts it under MSX-DOS. MSX-DOS itself
/// (MSXDOS.SYS, COMMAND.COM) is not redistributable and is copied only from a folder the owner names.
/// </summary>
public static class MsxDisk
{
    /// <summary>Environment variable naming a folder with the owner's MSXDOS.SYS and COMMAND.COM.</summary>
    public const string SystemFilesVariable = "MSXDOS_FILES";

    private static readonly string[] SystemFiles = ["MSXDOS.SYS", "COMMAND.COM"];

    /// <summary>The owner's MSX-DOS system files, when both are present in the configured folder.</summary>
    public static IReadOnlyList<(string Name, byte[] Data)> ReadSystemFiles(string? folder) =>
        !string.IsNullOrWhiteSpace(folder) && SystemFiles.All(name => File.Exists(Path.Combine(folder, name)))
            ? [.. SystemFiles.Select(name => (name, File.ReadAllBytes(Path.Combine(folder, name))))]
            : [];

    public static byte[] Create(string programName, byte[] program, bool doubleSided = true,
        IReadOnlyList<(string Name, byte[] Data)>? systemFiles = null)
    {
        var stem = new string(programName.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).Take(8).ToArray());
        if (stem.Length == 0)
        {
            stem = "PROGRAM";
        }

        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, data) in systemFiles ?? [])
        {
            files[name] = data;
        }

        files[stem + ".COM"] = program;
        files["AUTOEXEC.BAT"] = Encoding.ASCII.GetBytes(stem + "\r\n");

        var image = Fat12Floppy.Create("CLASSICSTUD", files, doubleSided ? Fat12Geometry.K720 : Fat12Geometry.Msx360);

        // MSX boot sector: the disk ROM loads it to $C000 and calls $C01E. A data disk just returns (RET), so Disk
        // BASIC or MSX-DOS starts; the PC boot code of the FAT writer must not be there.
        image[0] = 0xEB;
        image[1] = 0xFE;
        image[2] = 0x90;
        Array.Clear(image, 0x1E, 512 - 0x1E);
        image[0x1E] = 0xC9;
        return image;
    }
}
