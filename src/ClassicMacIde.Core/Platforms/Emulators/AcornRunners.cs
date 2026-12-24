using System.Globalization;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// ArcEm (GPL): Acorn Archimedes emulation. It contains no ROM: the user installs one (the free ArcLibre ROM or their
/// own RISC OS 3). The disc image of the build is inserted in drive 0 and the machine boots from it. ArcEm reads its
/// settings from the current directory, so each project gets its own copy in <c>build/arcem</c>.
/// </summary>
public sealed class ArcEmRunner : IEmulatorRunner
{
    public const string RomVariable = "ARCHIMEDES_ROM";

    public string Id => "arcem";

    public string DisplayName => "ArcEm";

    public string PlatformId => AcornComputers.ArchimedesId;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        return new[] { environment("ARCEM"), Path.Combine(repositoryRoot, ".local-tools", "arcem", "ArcEm.exe") }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    /// <summary>The ROM image: the setting (a file or a folder), else <c>.local-tools/arclibre</c>.</summary>
    public static string? LocateRom(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        foreach (var candidate in new[] { environment(RomVariable), Path.Combine(repositoryRoot, ".local-tools", "arclibre") })
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            if (File.Exists(candidate)) return candidate;
            if (Directory.Exists(candidate) && Directory.EnumerateFiles(candidate, "*.rom").Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault() is { } rom)
            {
                return rom;
            }
        }

        return null;
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var emulator = Path.GetDirectoryName(Path.GetFullPath(executable))!;
        var rom = LocateRom(RepositoryRootOf(emulator))
            ?? throw new InvalidOperationException("No Archimedes ROM: set ARCHIMEDES_ROM (Tool directories: Archimedes ROM image) to the ArcLibre ROM or your RISC OS 3 ROM.");
        var folder = Path.Combine(request.ProjectDirectory, "build", "arcem");
        Directory.CreateDirectory(Path.Combine(folder, "hostfs"));
        File.Copy(request.ProgramPath, Path.Combine(folder, "FloppyImage0"), overwrite: true);
        var template = Path.Combine(emulator, "hexcmos");
        if (File.Exists(template))
        {
            File.WriteAllText(Path.Combine(folder, "hexcmos"), PatchCmos(File.ReadAllText(template)));
        }

        var a440 = request.Profile.Id == AcornComputers.A440;
        return new EmulatorLaunch(executable,
            ["--processor", a440 ? "ARM3" : "ARM2", "--memory", a440 ? "4M" : "2M", "--rom", rom,
                "--extnromdir", Path.Combine(emulator, "extnrom"), "--hostfsdir", Path.Combine(folder, "hostfs")],
            folder);
    }

    private static string RepositoryRootOf(string emulatorFolder)
    {
        // An installed copy lives in <repository>/.local-tools/arcem.
        var tools = Path.GetDirectoryName(emulatorFolder);
        return tools is not null && Path.GetFileName(tools) == ".local-tools" ? Path.GetDirectoryName(tools)! : emulatorFolder;
    }

    /// <summary>
    /// The emulator's CMOS memory (one hexadecimal byte per line) set up to boot the floppy: boot on, one floppy drive,
    /// no hard disc, and the check byte that makes RISC OS accept it.
    /// </summary>
    public static string PatchCmos(string cmos)
    {
        var bytes = cmos.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => byte.Parse(line, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
        if (bytes.Length < 240) return cmos;
        bytes[0x10] |= 0x10;            // boot at start-up
        bytes[0x87] = 0x01;             // ADFS: one floppy drive, no hard discs
        var sum = 0;
        for (var i = 0; i < 239; i++) sum += bytes[i];
        bytes[239] = (byte)(sum + 1);
        return string.Concat(bytes.Select(value => value.ToString("x2", CultureInfo.InvariantCulture) + "\n"));
    }
}
