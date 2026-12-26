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
            File.WriteAllText(Path.Combine(folder, "hexcmos"),
                PatchCmos(File.ReadAllText(template), request.Profile.Id == AcornComputers.A440Vga));
        }

        var a440 = request.Profile.Id is AcornComputers.A440 or AcornComputers.A440Vga;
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
    /// no hard disc, optionally a VGA monitor, and the check byte that makes RISC OS accept it.
    /// </summary>
    public static string PatchCmos(string cmos, bool vgaMonitor = false)
    {
        var bytes = cmos.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => byte.Parse(line, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
        if (bytes.Length < 240) return cmos;
        bytes[0x10] |= 0x10;            // boot at start-up
        bytes[0x87] = 0x01;             // ADFS: one floppy drive, no hard discs
        if (vgaMonitor) bytes[0x85] = (byte)(bytes[0x85] & ~0x7C | 3 << 2);   // *Configure MonitorType 3 (VGA)
        var sum = 0;
        for (var i = 0; i < 239; i++) sum += bytes[i];
        bytes[239] = (byte)(sum + 1);
        return string.Concat(bytes.Select(value => value.ToString("x2", CultureInfo.InvariantCulture) + "\n"));
    }
}

/// <summary>
/// RPCEmu (GPL): Risc PC and A7000 emulation. It contains no ROM and no RISC OS disc: the user installs RISC OS 5
/// (ROM in <c>roms</c>, the HardDisc4 contents at the top of <c>hostfs</c>). The runner copies the application into
/// HostFS, adds a boot task that starts it, and sets the emulator's CMOS memory to start from HostFS. It writes only
/// the folder <c>hostfs/!Name</c>, the file <c>Tasks/ZCStudio</c> and <c>cmos.ram</c>.
/// </summary>
public sealed class RpcEmuRunner : IEmulatorRunner
{
    public const string BootTask = "ZCStudio,feb";

    public string Id => "rpcemu";

    public string DisplayName => "RPCEmu";

    public string PlatformId => AcornComputers.RiscPcId;

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var folder = Path.Combine(repositoryRoot, ".local-tools", "rpcemu");
        return new[]
        {
            environment("RPCEMU"),
            Path.Combine(folder, "RPCEmu-Recompiler.exe"),
            Path.Combine(folder, "RPCEmu-Interpreter.exe"),
        }.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var emulator = Path.GetDirectoryName(Path.GetFullPath(executable))!;
        var hostfs = Path.Combine(emulator, "hostfs");
        if (!Directory.Exists(Path.Combine(hostfs, "!Boot")))
        {
            throw new InvalidOperationException($"RPCEmu has no RISC OS disc: put the contents of HardDisc4 (with !Boot) in {hostfs}.");
        }

        var build = Path.GetDirectoryName(request.ProgramPath)!;
        var application = Directory.EnumerateDirectories(build, "!*").OrderByDescending(Directory.GetLastWriteTimeUtc).FirstOrDefault()
            ?? throw new InvalidOperationException("Build the project first: there is no application folder in build.");
        var name = Path.GetFileName(application);
        var target = Path.Combine(hostfs, name);
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(application))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
        }

        var tasks = Path.Combine(hostfs, "!Boot", "Choices", "Boot", "Tasks");
        Directory.CreateDirectory(tasks);
        File.WriteAllText(Path.Combine(tasks, BootTask), $"| Written by ClassicStudio\nRun HostFS::HostFS.$.{name}.!Run\n");
        var cmos = Path.Combine(emulator, "cmos.ram");
        if (File.Exists(cmos))
        {
            File.WriteAllBytes(cmos, BootFromHostFs(File.ReadAllBytes(cmos)));
        }

        return new EmulatorLaunch(executable, [], emulator);
    }

    /// <summary>
    /// The 256-byte CMOS file of RPCEmu with HostFS as the filing system, boot on, and a correct check byte. Operating
    /// system location n is at offset n + &amp;40 (below &amp;C0) of the file.
    /// </summary>
    public static byte[] BootFromHostFs(byte[] cmos)
    {
        if (cmos.Length != 256) return cmos;
        var result = (byte[])cmos.Clone();
        static int Offset(int location) => location < 0xC0 ? location + 0x40 : location - 0xB0;
        result[Offset(5)] = 153;            // HostFS
        result[Offset(0x10)] |= 0x10;       // boot at start-up
        var sum = 0;
        for (var location = 0; location < 239; location++) sum += result[Offset(location)];
        result[Offset(239)] = (byte)(sum + 1);
        return result;
    }
}
