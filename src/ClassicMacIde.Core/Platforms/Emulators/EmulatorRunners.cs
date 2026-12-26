namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>How to start an emulator for a project.</summary>
public sealed record EmulatorLaunch(
    string FileName,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory);

/// <summary>What to run: the built program, and the hardware profile it targets.</summary>
public sealed record EmulatorRunRequest(
    string ProjectDirectory,
    string ProgramPath,
    MacTargetProfile Profile,
    string? SystemDiskPath = null,
    string? SoundCardId = null,
    Dos.DosMouseDriver? MouseDriver = null,
    string? CartridgePath = null);

/// <summary>An emulator that can run programs built for one platform (T0 runner abstraction).</summary>
public interface IEmulatorRunner
{
    string Id { get; }

    string DisplayName { get; }

    string PlatformId { get; }

    /// <summary>The emulator executable, or null when it is not installed.</summary>
    string? Locate(string repositoryRoot, Func<string, string?>? environment = null);

    /// <summary>Whether this emulator can run the given hardware profile.</summary>
    bool Supports(MacTargetProfile profile);

    EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request);
}

/// <summary>DOSBox-X: runs the DOS 8088 builds (Hercules machine, slow 8086 core).</summary>
public sealed class DosboxXRunner : IEmulatorRunner
{
    public string Id => "dosbox-x";

    public string DisplayName => "DOSBox-X";

    public string PlatformId => "dos-x86";

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        foreach (var candidate in new[]
        {
            environment("DOSBOX_X"),
            Path.Combine(repositoryRoot, ".local-tools", "dosbox-x", "dosbox-x.exe"),
        })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public bool Supports(MacTargetProfile profile) =>
        (profile.PlatformId == PlatformId && profile.Architecture == MacArchitecture.Intel8088) ||
        profile.PlatformId == Dos.DosDesktopRetroPlatform.PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var configPath = Path.Combine(request.ProjectDirectory, "build", "dosbox-run.conf");
        Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        File.WriteAllText(configPath, CreateConfig(request.Profile, Path.GetFileName(request.ProgramPath), request.SoundCardId, request.MouseDriver ?? Dos.DosMouseDriver.Resolve(request.ProjectDirectory),
            Dos.DosCompilerOptions.Load(request.ProjectDirectory, Dos.PcemInstall.DisplayBackendFor(request.Profile))));
        return new EmulatorLaunch(
            executable,
            ["-nopromptfolder", "-conf", configPath, "-fastlaunch", "-exit"],
            request.ProjectDirectory);
    }

    /// <summary>The DOSBox-X configuration for a profile (machine type, slow XT-class CPU, program autostart).</summary>
    public static string CreateConfig(MacTargetProfile profile, string programName, string? soundCardId = null, Dos.DosMouseDriver? mouseDriver = null,
        Dos.DosCompilerOptions? compiler = null)
    {
        compiler ??= Dos.DosCompilerOptions.DefaultsFor(Dos.PcemInstall.DisplayBackendFor(profile));
        // DOSBox-X runs the V20's 80186 instructions as an 80186.
        var cpuType = compiler.Processor switch { Dos.DosProcessor.NecV20 => "80186", Dos.DosProcessor.Intel80286 => "286", _ => "8086" };
        // Mouse: DOSBox-X's built-in INT 33h driver is on by default. A user-supplied driver replaces it (mounted as D:,
        // serial mouse on COM1); without one nothing is added and programs use the built-in driver or the keyboard.
        var mouse = mouseDriver?.DosboxConfigLines() ?? [];
        var mouseStart = mouseDriver?.DosboxAutoexecLines() ?? [];
        var sound = Sound.SoundCardConfig.DosboxLines(soundCardId);
        var machine = profile.Id.Contains("cga", StringComparison.Ordinal) ? "cga" : "hercules";
        // A 32-bit program under a DOS extender: an SVGA 386 with memory above 1 MB.
        var extended = profile.Id == Dos.DosDesktopRetroPlatform.ProtectedProfileId;
        if (extended)
        {
            machine = "svga_s3";
            cpuType = "386";
        }
        string[] head =
        [
            "[sdl]",
            "fullscreen = false",
            "",
            "[dosbox]",
            $"machine = {machine}",
            .. extended ? new[] { "memsize = 8" } : ["memsize = 1", "memsizekb = 640"],
            "working directory option = noprompt",
            "startbanner = false",
            "",
            "[cpu]",
            "core = normal",
            $"cputype = {cpuType}",
            extended ? "cycles = 20000" : "cycles = 3000",
            "",
            "[dos]",
            extended ? "xms = true" : "xms = false",
            "ems = false",
            "umb = false",
            .. mouse.Contains("int33 = false") ? new[] { "int33 = false" } : [],
            "",
            .. mouse.SkipWhile(line => line != "[serial]"),
        ];
        string[] tail =
        [
            "[autoexec]",
            "mount c .",
            "set CSEMU=1",   // tells the programs they run in an emulator (mouse position workarounds, see dos_mouse.h)
            .. mouseStart,
            "c:",
            "cd BUILD",
            programName,
            "exit",
            "",
        ];
        return string.Join("\r\n", [.. head, .. sound, .. tail]);
    }
}

/// <summary>
/// PCem: cycle-accurate PC emulation for DOS targets. The profile picks the machine, graphics card and boot floppy; a
/// hand-made <c>pcem.cfg</c> in the project replaces the generated machine. The user's PCem install is only read
/// (see <see cref="Dos.PcemInstall"/>).
/// </summary>
public sealed class PcemRunner : IEmulatorRunner
{
    private readonly string? _home;
    private readonly Func<string, string?>? _environment;

    /// <param name="home">The folder PCem is run from (default <see cref="Dos.PcemInstall.DefaultHome"/>).</param>
    /// <param name="environment">Where the ROM and boot disk folders are looked up (default: the tool directory settings).</param>
    public PcemRunner(string? home = null, Func<string, string?>? environment = null)
    {
        _home = home;
        _environment = environment;
    }

    public string Id => "pcem";

    public string DisplayName => "PCem";

    public string PlatformId => "dos-x86";

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        foreach (var candidate in new[] { environment("PCEM") }.Concat(
            ToolDirectoryCatalog.PcemDefaultFolders(repositoryRoot).Select(folder => Path.Combine(folder, "PCem.exe"))))
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public bool Supports(MacTargetProfile profile) =>
        profile.PlatformId == PlatformId || profile.PlatformId == Dos.DosDesktopRetroPlatform.PlatformId;

    /// <summary>
    /// Writes a boot floppy with the program and a machine configuration into <c>build/pcem/</c> and starts PCem with it.
    /// Throws <see cref="InvalidOperationException"/> when the ROMs or a DOS boot disk are missing.
    /// </summary>
    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        // A user-supplied mouse driver is also prepared as a separate floppy in build/pcem-mouse, for guests the user set up.
        var mouse = request.MouseDriver ?? Dos.DosMouseDriver.Resolve(request.ProjectDirectory);
        mouse?.PrepareForPcem(request.ProjectDirectory);
        var handMade = Path.Combine(request.ProjectDirectory, "pcem.cfg");
        if (!File.Exists(executable))
        {
            // No install to inspect (nothing can be booted): only describe the card's machine.
            var described = handMade;
            if (!File.Exists(handMade) && Dos.PcemVideoCards.Find(request.Profile.GraphicsBackendId) is { } card)
            {
                described = Path.Combine(request.ProjectDirectory, "build", "pcem.cfg");
                Directory.CreateDirectory(Path.GetDirectoryName(described)!);
                File.WriteAllText(described, Dos.PcemVideoCards.CreateConfig(card) + string.Concat(Sound.SoundCardConfig.PcemLines(request.SoundCardId).Select(line => line + "\n")));
            }

            return new EmulatorLaunch(executable, File.Exists(described) ? ["--config", described] : [], Path.GetDirectoryName(executable)!);
        }

        var environment = _environment ?? ToolDirectories.Environment;
        var install = new Dos.PcemInstall(executable, environment("PCEM_ROMS"));
        var folder = Path.Combine(request.ProjectDirectory, "build", "pcem");
        var config = handMade;
        Dos.PcemMachine? chosen = null;
        if (!File.Exists(handMade))
        {
            var machine = install.SelectMachine(request.Profile,
                Dos.DosCompilerOptions.Load(request.ProjectDirectory, Dos.PcemInstall.DisplayBackendFor(request.Profile)));
            chosen = machine;
            var source = FindBootDisk(install, request.SystemDiskPath, environment);
            if (!File.Exists(request.ProgramPath))
            {
                throw new InvalidOperationException($"Build the project first: {request.ProgramPath} does not exist.");
            }

            Directory.CreateDirectory(folder);
            var disk = Path.Combine(folder, "boot.img");
            var image = Dos.DosBootDisk.Create(source, machine.FloppyGeometry,
                Path.GetFileName(request.ProgramPath).ToUpperInvariant(), File.ReadAllBytes(request.ProgramPath), mouse,
                // The DOS tracker's songs, as far as the floppy holds them beside DOS; other programs' data files.
                Path.GetFileName(request.ProgramPath).Equals(Sound.DosTrackerProject.ProgramName, StringComparison.OrdinalIgnoreCase)
                    ? Sound.DosTrackerProject.SongFilesBeside(request.ProgramPath,
                        machine.FloppyGeometry.Sectors * 512L - new FileInfo(request.ProgramPath).Length - source.SystemFiles.Sum(f => (long)f.Data.Length) - source.CommandInterpreter.Length - 64 * 1024)
                        .ToDictionary(f => f.Name, f => f.Data)
                    : Path.GetFileName(request.ProgramPath).Equals(Sound.DosPanelsMusic.ProgramName, StringComparison.OrdinalIgnoreCase)
                    // MS-DOS Panels' songs, likewise.
                    ? Sound.DosPanelsMusic.SongFilesBeside(request.ProgramPath,
                        machine.FloppyGeometry.Sectors * 512L - new FileInfo(request.ProgramPath).Length - source.SystemFiles.Sum(f => (long)f.Data.Length) - source.CommandInterpreter.Length - 64 * 1024)
                        .ToDictionary(f => f.Name, f => f.Data)
                    : ExtenderBeside(request) ?? Source.RidgefallProject.DataFiles(request.ProgramPath));
            try
            {
                File.WriteAllBytes(disk, image);
            }
            catch (IOException error)
            {
                throw new InvalidOperationException($"Could not replace {disk}. Close the PCem window of the previous run first.", error);
            }

            config = Path.Combine(folder, $"classicstudio-{machine.Model}.cfg");
            File.WriteAllText(config, Dos.PcemInstall.CreateConfig(machine, request.Profile.GraphicsBackendId, disk, request.SoundCardId));
        }

        // PCem keeps file names in 256 byte buffers.
        if (config.Length > 250)
        {
            throw new InvalidOperationException("The project path is too long for PCem.");
        }

        var program = install.PrepareHome(_home ?? Dos.PcemInstall.DefaultHome);
        if (chosen is not null)
        {
            Dos.PcemInstall.SetCmosDisplay(Path.GetDirectoryName(program)!, chosen, request.Profile.GraphicsBackendId, config);
        }

        return new EmulatorLaunch(program, ["--config", config], Path.GetDirectoryName(program)!);
    }

    /// <summary>The DOS extender a 32-bit build of MS-DOS Panels loads, which the build puts beside the program.</summary>
    private static Dictionary<string, byte[]>? ExtenderBeside(EmulatorRunRequest request)
    {
        var extender = Path.Combine(Path.GetDirectoryName(request.ProgramPath)!, "DOS32A.EXE");
        return request.Profile.Id == Dos.DosDesktopRetroPlatform.ProtectedProfileId && File.Exists(extender)
            ? new Dictionary<string, byte[]> { ["DOS32A.EXE"] = File.ReadAllBytes(extender) }
            : null;
    }

    private static Dos.DosBootSource FindBootDisk(Dos.PcemInstall install, string? chosen, Func<string, string?> environment)
    {
        var configured = chosen ?? environment(Dos.DosBootDisk.EnvironmentVariable);
        var folders = !string.IsNullOrWhiteSpace(configured)
            ? [configured]
            : new[]
            {
                ToolDirectories.CreateResolver().Resolve(Dos.DosBootDisk.ToolId).Path,
                Path.Combine(install.Home, "images"),
            };
        return folders.Where(path => !string.IsNullOrWhiteSpace(path)).Select(path => Dos.DosBootDisk.FindIn(path!)).FirstOrDefault(found => found is not null)
            ?? throw new InvalidOperationException(
                "PCem needs a bootable DOS floppy image you own (MS-DOS, PC DOS, FreeDOS or SvarDOS). Set Tools > Options > DOS boot disk.");
    }
}

/// <summary>All known runners.</summary>
public static class EmulatorRunners
{
    public static IReadOnlyList<IEmulatorRunner> All { get; } = [new DosboxXRunner(), new PcemRunner(), new ViceRunner("c64"), new ViceRunner(PlatformFamily.UltimateId), new ViceRunner("c128"), new AppleWinRunner(), new WinUaeRunner(),
        new ViceRunner(Source.ClassicComputers.Vic20Id), new AltirraRunner(), new FuseRunner(), new HatariRunner(), new ArcEmRunner(), new RpcEmuRunner(), new OpenMsxRunner(), new MesenRunner(), new MesenRunner(Source.Sega.SmsId), new MesenRunner(Source.Sega.GameGearId), new SameBoyRunner(), new RetroArchRunner(), new BlastEmRunner(),
        .. Source.RetroMachines.All.Select(machine => new MachineRunner(machine))];

    public static IEmulatorRunner? For(MacTargetProfile profile) => All.FirstOrDefault(runner => runner.Supports(profile));
}

/// <summary>VICE: Commodore 64 (x64sc), Commodore 128 (x128) and VIC-20 (xvic) emulation; programs start with autostart.</summary>
public sealed class ViceRunner : IEmulatorRunner
{
    private readonly string _platformId;

    public ViceRunner(string platformId = "c64")
    {
        _platformId = platformId;
    }

    public string Id => "vice";

    public string DisplayName => "VICE";

    public string PlatformId => _platformId;

    private string ExecutableName => _platformId switch
    {
        "c128" => "x128.exe",
        Source.ClassicComputers.Vic20Id => "xvic.exe",
        _ => "x64sc.exe",
    };

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var home = environment("VICE_HOME");
        var viceRoot = Path.Combine(repositoryRoot, ".local-tools", "vice");
        var candidates = new List<string?> { home is null ? null : Path.Combine(home, ExecutableName) };
        if (Directory.Exists(viceRoot))
        {
            candidates.AddRange(Directory.EnumerateDirectories(viceRoot).Select(dir => Path.Combine(dir, ExecutableName)));
        }

        return candidates.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate));
    }

    public bool Supports(MacTargetProfile profile)
    {
        if (profile.PlatformId == "c64" && Source.Petwin.C128Native.IsNative(profile.Id))
        {
            return _platformId == "c128";
        }

        return profile.PlatformId == _platformId || (_platformId == "c128" && profile.PlatformId == "cpm-z80");
    }

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        if (_platformId == Source.ClassicComputers.Vic20Id)
        {
            return new(executable, ["-default", "-memory", Source.ClassicComputers.ViceMemory(request.Profile.Id), "-autostart", request.ProgramPath], request.ProjectDirectory);
        }

        if (_platformId == "c128" && request.ProgramPath.EndsWith(".d71", StringComparison.OrdinalIgnoreCase))
        {
            // CP/M needs a true 1571 drive (fast serial): attach the disk, boot in 80 columns at normal speed.
            return new(executable, ["-default", .. Source.C128Graphics.OptionsForProfile(request.Profile.Id), "-8", request.ProgramPath, "-drive8type", "1571", "-drive8truedrive", "-keybuf", "boot\n"], request.ProjectDirectory);
        }

        if (_platformId == "c128" && request.ProgramPath.EndsWith(".d81", StringComparison.OrdinalIgnoreCase) && request.SystemDiskPath is { } system)
        {
            // CP/M system disk in drive A (1571), program data disk in drive B (1581): run it with B: and its name.
            return new(executable,
                ["-default", .. Source.C128Graphics.OptionsForProfile(request.Profile.Id), "-8", system, "-drive8type", "1571", "-drive8truedrive",
                    "-9", request.ProgramPath, "-drive9type", "1581", "-drive9truedrive", "-keybuf", "boot\n"],
                request.ProjectDirectory);
        }

        if (_platformId == "c128" && Source.Petwin.C128Native.IsNative(request.Profile.Id))
        {
            // A cartridge (the dual screen editions) is plugged in; a program is loaded and run.
            var start = request.ProgramPath.EndsWith(".crt", StringComparison.OrdinalIgnoreCase) ? "-cartcrt" : "-autostart";
            return new(executable, ["-default", .. Source.Petwin.C128Native.OptionsForProfile(request.Profile.Id), start, request.ProgramPath], request.ProjectDirectory);
        }

        var model = _platformId == "c64" ? Source.C64Graphics.VicModelForProfile(request.Profile.Id) : null;
        var sid = Sound.SoundCardConfig.ViceArguments(request.SoundCardId);
        if (_platformId == PlatformFamily.UltimateId)
        {
            return new(executable, ["-default", .. UltimateArguments(request.Profile.Id), .. sid, .. UltimateStart(request)], request.ProjectDirectory);
        }

        return model is null
            ? new(executable, ["-default", .. sid, "-autostart", request.ProgramPath], request.ProjectDirectory)
            : new(executable, ["-default", "-VICIImodel", model, .. sid, "-autostart", request.ProgramPath], request.ProjectDirectory);
    }

    /// <summary>
    /// The emulated Ultimate hardware: a 16 MB REU (the stock profile has none). VICE does not emulate the Ultimate's turbo
    /// registers ($D030/$D031), so the turbo calls are accepted and ignored: the program runs at 1 MHz (use warp to test speed).
    /// </summary>
    public static IReadOnlyList<string> UltimateArguments(string profileId) =>
        profileId == PlatformFamily.UltimateStock ? [] : ["-reu", "-reusize", "16384"];

    /// <summary>A built cartridge starts with <c>-cartcrt</c>; otherwise the PRG is autostarted.</summary>
    private static IReadOnlyList<string> UltimateStart(EmulatorRunRequest request) =>
        request.CartridgePath is { } cartridge && File.Exists(cartridge)
            ? ["-cartcrt", cartridge]
            : ["-autostart", request.ProgramPath];

    /// <summary>Arguments for an unattended run that saves a screenshot after <paramref name="cycles"/> and exits.</summary>
    public static IReadOnlyList<string> CreateHeadlessArguments(string programPath, string screenshotPath, long cycles = 30_000_000) =>
        ["-default", "-warp", "-limitcycles", cycles.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "-exitscreenshot", screenshotPath, "-autostart", programPath];
}

/// <summary>AppleWin: Apple //e emulation that boots a ProDOS disk image built with AppleCommander.</summary>
public sealed class AppleWinRunner : IEmulatorRunner
{
    public string Id => "applewin";

    public string DisplayName => "AppleWin";

    public string PlatformId => "apple2";

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        foreach (var candidate in new[]
        {
            environment("APPLEWIN"),
            Path.Combine(repositoryRoot, ".local-tools", "applewin", "AppleWin.exe"),
        })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    /// <summary>Runs the disk image given as <see cref="EmulatorRunRequest.ProgramPath"/> in drive 1.</summary>
    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var model = Source.AppleGraphics.MachineForProfile(request.Profile.Id).CommandLineModel;
        List<string> arguments = model is null ? [] : ["-model", model];
        arguments.AddRange(["-d1", request.ProgramPath, "-no-printscreen-dlg"]);
        return new(executable, arguments, request.ProjectDirectory);
    }
}

/// <summary>
/// WinUAE from the owner's Cloanto Amiga Forever installation. ROMs, Workbench disks and hard files are read from the
/// Amiga Forever files folder in place and are never copied into the repository.
/// </summary>
public sealed class WinUaeRunner : IEmulatorRunner
{
    public const string DefaultFilesFolder = @"C:\Users\Public\Documents\Amiga Files";

    public string Id => "winuae";

    public string DisplayName => "WinUAE (Cloanto Amiga Forever)";

    public string PlatformId => "amiga";

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        foreach (var candidate in new[]
        {
            environment("WINUAE"),
            @"C:\Program Files (x86)\Cloanto\Amiga Forever\WinUAE\WinUAE64.exe",
            @"C:\Program Files (x86)\Cloanto\Amiga Forever\WinUAE\WinUAE.exe",
        })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>The Amiga Forever shared files folder (ROMs, ADFs, hard files), or null when it is missing.</summary>
    public static string? LocateFilesFolder(Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        foreach (var candidate in new[] { environment("AMIGA_FOREVER_FILES"), DefaultFilesFolder })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(Path.Combine(candidate, "Shared")))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>The System folder of the owner's Amiga Forever Workbench (C, Libs, ...), or null when it is missing.</summary>
    public static string? SystemLibraries(string amigaFilesFolder)
    {
        var system = Path.Combine(amigaFilesFolder, "Shared", "dir", "System");
        return Directory.Exists(Path.Combine(system, "Libs")) && Directory.Exists(Path.Combine(system, "C")) ? system : null;
    }

    public bool Supports(MacTargetProfile profile) =>
        profile.PlatformId == PlatformId || profile.PlatformId == AmigaPanelsPlatform.PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var files = LocateFilesFolder() ?? DefaultFilesFolder;
        var configPath = Path.Combine(request.ProjectDirectory, "build", "winuae-run.uae");
        Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        var programFolder = Path.GetDirectoryName(request.ProgramPath) ?? request.ProjectDirectory;
        var programName = Path.GetFileName(request.ProgramPath);
        var playsMusic = File.Exists(Path.Combine(request.ProjectDirectory, "src", "game_sound.h")) ||
            Sound.ModTrackerProject.IsSoundProject(Path.Combine(request.ProjectDirectory, "src"));
        var machine = Source.AmigaGraphics.MachineForProfile(request.Profile.Id);
        if (request.Profile.PlatformId == AmigaPanelsPlatform.PlatformId)
        {
            // Amiga Panels boots its own floppy (the build wrote it) on every machine: no folder, no Workbench.
            var lines = CreateConfig(request.Profile.Id, files, programFolder).Split("\r\n")
                .Where(line => !line.StartsWith("filesystem2=", StringComparison.Ordinal) && line.Length > 0)
                .Append($"floppy0={request.ProgramPath}");
            File.WriteAllText(configPath, string.Join("\r\n", lines) + "\r\n");
            return new EmulatorLaunch(executable, [$"-config={configPath}"], request.ProjectDirectory);
        }

        var bootDisk = Path.Combine(programFolder, "amiga-run-boot.adf");
        File.WriteAllText(configPath, CreateConfig(request.Profile.Id, files, programFolder, machine.BootsFromFolder ? null : bootDisk, playsMusic));
        // DH2: is mounted by CreateConfig on every machine that boots from a folder (Kickstart 2.0+); the startup script must use exactly the same rule, or a
        // 68000 machine waits on a "Please insert volume DH2" requester.
        var startup = (machine.BootsFromFolder && SystemLibraries(files) is not null ? "DH2:C/Assign LIBS: DH2:Libs ADD\n" : "") + AmigaBootMedia.StartupSequence(programName);
        Directory.CreateDirectory(Path.Combine(programFolder, "s"));
        File.WriteAllText(Path.Combine(programFolder, "s", "Startup-Sequence"), startup);
        File.WriteAllBytes(Path.Combine(programFolder, programName + ".info"), AmigaBootMedia.CreateToolIcon());
        if (!machine.BootsFromFolder)
        {
            // Kickstart 1.3 cannot boot from a mounted folder: boot our own small floppy, whose startup script runs DH1:<program>.
            File.WriteAllBytes(bootDisk, AmigaBootMedia.CreateBootDisk("Project", new Dictionary<string, byte[]>
            {
                ["s/Startup-Sequence"] = System.Text.Encoding.Latin1.GetBytes(startup),
            }));
        }

        return new EmulatorLaunch(executable, [$"-config={configPath}"], request.ProjectDirectory);
    }

    /// <summary>
    /// The WinUAE configuration: an A1200 (AGA, Kickstart 3.1) that boots straight from the program folder, or an A500
    /// (OCS, Kickstart 1.3, booting a generated floppy). The folder holding the built program is mounted as DH1: (volume
    /// "Project"); <see cref="CreateLaunch"/> writes <c>s/Startup-Sequence</c> there so the A1200 runs the program.
    /// </summary>
    public static string CreateConfig(string profileId, string amigaFilesFolder, string programFolder, string? bootDisk = null, bool playsMusic = false)
    {
        var shared = Path.Combine(amigaFilesFolder, "Shared");
        var machine = Source.AmigaGraphics.MachineForProfile(profileId);
        var aga = machine.Chipset == Source.AmigaChipset.Aga;
        var bigCpu = machine.CpuModel != "68000";
        var lines = new List<string>
        {
            "config_description=ClassicStudio Amiga run",
            "use_gui=no",
            "quickstart=0",
            "gfx_framerate=1",
            playsMusic ? "sound_output=normal" : "sound_output=interrupts",
            $"kickstart_rom_file={Path.Combine(shared, "rom", machine.KickstartFile)}",
            $"cpu_model={machine.CpuModel}",
            "cpu_24bit_addressing=" + (bigCpu ? "false" : "true"),
            $"chipset={Source.AmigaGraphics.ChipsetKey(machine.Chipset)}",
            $"chipmem_size={machine.ChipUnits}",
            bigCpu ? "fastmem_size=0" : "bogomem_size=2",
            $"filesystem2=rw,DH1:Project:{programFolder},0",
        };
        if (machine.BootsFromFolder && SystemLibraries(amigaFilesFolder) is { } libraries)
        {
            // The owner's Workbench folder, read in place (never copied): programs using the IEEE math libraries need its Libs.
            lines.Add($"filesystem2=ro,DH2:Workbench:{libraries},-128");
        }

        if (machine.Id == "a3000")
        {
            lines.Add("chipset_compatible=A3000");   // the A3000 ROM needs the A3000 motherboard (Ramsey/Super Buster) or it halts
        }

        if (machine.Zorro3Megabytes > 0)
        {
            lines.Add($"z3mem_size={machine.Zorro3Megabytes}");
        }

        if (Source.AmigaGraphics.RtgBoardForProfile(profileId) is { } board)
        {
            lines.Add($"gfxcard_type={board.ConfigId}");
            lines.Add("gfxcard_size=" + (board.Bus == Source.AmigaBus.ZorroII ? "4" : "16"));
        }

        if (!machine.BootsFromFolder && bootDisk is not null)
        {
            lines.Add($"floppy0={bootDisk}");
        }

        return string.Join("\r\n", lines) + "\r\n";
    }
}
