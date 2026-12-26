using System.Text;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Emulators;

namespace ClassicMacIde.Core.Platforms.Toolchains;

public sealed record FloppyMedium(string Name, string Extension, int Size, string FluxFormat, int Cylinders,
    int Heads = 2, int IecBlocks = 0, FloppyDriveType Drive = FloppyDriveType.ThreeAndHalfDd, int RawSize = 0)
{
    public bool SupportsXum1541 => IecBlocks > 0;

    /// <summary>
    /// The extension and size of what a flux writer is given. An image file with a header or a track container
    /// (<see cref="RawSize"/> set) is written from its bare sector data, as <c>.img</c>.
    /// </summary>
    public string FluxExtension => RawSize > 0 ? ".img" : Extension;

    public int FluxSize => RawSize > 0 ? RawSize : Size;

    public byte[] ToFlux(byte[] image) => RawSize == 0 ? image
        : Extension == ".atr" ? image[AtariDisk.HeaderSize..]
        : Extension == ".jv3" ? image[Trs80Disk.HeaderSize..]
        : Extension == ".imd" ? OsborneDisk.Sectors(image)
        : Plus3Disk.Sectors(image);
}

public sealed record ProjectDiskImage(FloppyMedium Medium, byte[] Data, string ProgramName)
{
    public CommodoreDiskLabel? DiskLabel { get; init; }

    public static readonly FloppyMedium Macintosh = new("Macintosh 800 KB", ".dsk", 819_200, "mac.800", 80);
    public static readonly FloppyMedium Macintosh400 = new("Macintosh 400 KB", ".dsk", 409_600, "mac.400", 80, 1);
    public static readonly FloppyMedium Macintosh1440 = new("Macintosh 1.44 MB (SuperDrive)", ".dsk", 1_474_560, "ibm.1440", 80,
        Drive: FloppyDriveType.ThreeAndHalfHd);
    public static readonly FloppyMedium Dos = new("DOS 1.44 MB FAT12", ".img", 1_474_560, "ibm.1440", 80, Drive: FloppyDriveType.ThreeAndHalfHd);
    public static readonly FloppyMedium Dos720 = new("DOS 720 KB FAT12", ".img", 737_280, "ibm.720", 80);
    public static readonly FloppyMedium Dos1200 = new("DOS 1.2 MB FAT12", ".img", 1_228_800, "ibm.1200", 80, Drive: FloppyDriveType.FiveAndQuarterHd);
    public static readonly FloppyMedium Dos360 = new("DOS 360 KB FAT12", ".img", 368_640, "ibm.360", 40, Drive: FloppyDriveType.FiveAndQuarterDd);
    public static readonly FloppyMedium Amiga = new("Amiga 880 KB DD", ".adf", 901_120, "amiga.amigados", 80);
    public static readonly FloppyMedium Commodore = new("Commodore 1541", ".d64", 174_848, "commodore.1541", 35, 1, 683, FloppyDriveType.FiveAndQuarterDd);
    public static readonly FloppyMedium Commodore1571 = new("Commodore 1571 (double-sided)", ".d71", 349_696, "commodore.1571", 35,
        IecBlocks: 1366, Drive: FloppyDriveType.FiveAndQuarterDd);
    public static readonly FloppyMedium Commodore1581 = new("Commodore 1581", ".d81", 819_200, "commodore.1581", 80, IecBlocks: 3200);
    public static readonly FloppyMedium Apple = new("Apple II 140 KB ProDOS", ".po", 143_360, "apple2.prodos.140", 35, 1,
        Drive: FloppyDriveType.FiveAndQuarterDd);
    public static readonly FloppyMedium Cpm = new("C128 CP/M 1581 data disk", ".d81", 819_200, "commodore.1581", 80, IecBlocks: 3200);

    public static readonly FloppyMedium Bbc = new("BBC Micro 100 KB DFS", ".ssd", DfsDisk.Size, "acorn.dfs.ss", 40, 1,
        Drive: FloppyDriveType.FiveAndQuarterDd);
    /// <summary>A JV3 image; the flux writer gets its sectors (40 tracks of 18 x 256 bytes, numbered from 0).</summary>
    public static readonly FloppyMedium Trs80 = new("TRS-80 Model 4 180 KB (bootable)", ".jv3", Trs80Disk.ImageSize, "zx.opus.ss40", 40, 1,
        Drive: FloppyDriveType.FiveAndQuarterDd, RawSize: Trs80Disk.RawSize);
    public static readonly FloppyMedium AtariSt = new("Atari ST 720 KB DS/DD", ".st", AtariStDisk.Size, "atarist.720", 80);
    /// <summary>The compressed image of the same disk, for emulators and tools that read MSA; its size varies.</summary>
    public static readonly FloppyMedium AtariStMsa = new("Atari ST MSA image (720 KB disk)", ".msa", AtariStDisk.Size, "atarist.720", 80);
    public static readonly FloppyMedium Msx720 = new("MSX 720 KB (double sided)", ".dsk", 737_280, "msx.2dd", 80);
    public static readonly FloppyMedium Msx360 = new("MSX 360 KB (single sided)", ".dsk", 368_640, "msx.1dd", 80, 1);
    public static readonly FloppyMedium Atari = new("Atari 90 KB single density (bootable)", ".atr", AtariDisk.ImageSize, "atari.90", 40, 1,
        Drive: FloppyDriveType.FiveAndQuarterDd, RawSize: AtariDisk.ImageSize - AtariDisk.HeaderSize);
    public static readonly FloppyMedium SpectrumPlus3 = new("ZX Spectrum +3 180 KB", ".dsk", Plus3Disk.ImageSize, "zx.3dos.ss40", 40, 1,
        RawSize: Plus3Disk.RawSize);

    public static readonly FloppyMedium Acorn = new("Acorn ADFS D 800 KB (bootable)", ".adf", AdfsImage.Size, "acorn.adfs.800", 80);

    public static readonly FloppyMedium Osborne = new("Osborne 1 single density (92 KB CP/M)", ".imd",
        OsborneDisk.ImageSize(false), "occ1.sd", 40, 1, Drive: FloppyDriveType.FiveAndQuarterDd, RawSize: OsborneDisk.SingleDensitySize);
    public static readonly FloppyMedium OsborneDoubleDensity = new("Osborne 1 double density (185 KB CP/M)", ".imd",
        OsborneDisk.ImageSize(true), "occ1.dd", 40, 1, Drive: FloppyDriveType.FiveAndQuarterDd, RawSize: OsborneDisk.DoubleDensitySize);

    public static FloppyMedium? ForPlatform(string platformId) => platformId switch
    {
        "mac" => Macintosh,
        "dos-x86" or "dos-desktop" => Dos,
        "amiga" or "amiga-desktop" => Amiga,
        "c64" or "c64u" or "vic20" or "pet" or "plus4" => Commodore,
        "apple2" => Apple,
        "cpm-z80" => Cpm,
        "osborne1" => Osborne,
        "bbc" => Bbc,
        "trs80" => Trs80,
        "atari-st" => AtariSt,
        "msx" => Msx720,
        "atari8" => Atari,
        "zx-spectrum" => SpectrumPlus3,
        "archimedes" or "riscpc" => Acorn,
        _ => null,
    };

    public static IReadOnlyList<FloppyMedium> ChoicesForPlatform(string platformId) => platformId switch
    {
        "dos-x86" or "dos-desktop" => [Dos, Dos720, Dos1200, Dos360],
        "mac" => [Macintosh, Macintosh400, Macintosh1440],
        "atari-st" => [AtariSt, AtariStMsa],
        "c64" or "c64u" => [Commodore, Commodore1571, Commodore1581],
        "msx" => [Msx720, Msx360],
        "osborne1" => [Osborne, OsborneDoubleDensity],
        _ => ForPlatform(platformId) is { } medium ? [medium] : [],
    };

    public static string? FindBuild(string projectFile, string platformId)
    {
        var root = Path.GetDirectoryName(Path.GetFullPath(projectFile))!;
        var output = Path.Combine(root, "build");
        var name = SourceBuildPlan.ProgramNameFor(Path.GetFileNameWithoutExtension(projectFile)).ToLowerInvariant();
        var program = platformId switch
        {
            "mac" => Path.Combine(output, "DesignerForm.dsk"),
            "dos-desktop" => Path.Combine(output, "DWM.EXE"),
            "dos-x86" => File.Exists(Path.Combine(output, Source.RidgefallProject.ProgramName))
                ? Path.Combine(output, Source.RidgefallProject.ProgramName)
                : File.Exists(Path.Combine(output, Sound.DosTrackerProject.ProgramName))
                ? Path.Combine(output, Sound.DosTrackerProject.ProgramName)
                : Path.Combine(output, "FRTOSGUI.EXE"),
            "amiga" => Path.Combine(output, name),
            "amiga-desktop" => Path.Combine(output, name + ".adf"),
            "c64" or "c64u" or "vic20" or "pet" or "plus4" => Path.Combine(output, name + ".prg"),
            "apple2" => Path.Combine(output, name + ".po"),
            "bbc" => Path.Combine(output, name + ".bin"),
            // The build writes the complete bootable disk.
            "trs80" => Path.Combine(output, name + ".jv3"),
            "cpm-z80" or "msx" or "osborne1" => Path.Combine(output, name + ".com"),
            "atari-st" => Path.Combine(output, Source.AtariSt.ProgramName(Path.GetFileNameWithoutExtension(projectFile)).ToLowerInvariant() + ".prg"),
            "atari8" => Path.Combine(output, name + ".xex"),
            "zx-spectrum" => Path.Combine(output, name + ".tap"),
            // The build writes the complete disc image with the application and its !Boot.
            "archimedes" or "riscpc" => Path.Combine(output, name + ".adf"),
            _ => null,
        };
        if (File.Exists(program))
        {
            return program;
        }

        var legacyMac = Path.Combine(root, ".build", "DesignerForm.dsk");
        return platformId == "mac" && File.Exists(legacyMac) ? legacyMac : null;
    }

    /// <summary>The program with its data files, and for the DOS tracker as many of its song files as the disk has room for.</summary>
    private static Dictionary<string, byte[]> DosFiles(string compiledPath, byte[] program, int size)
    {
        var compiled = Path.GetFileName(compiledPath);
        var tracker = compiled.Equals(Sound.DosTrackerProject.ProgramName, StringComparison.OrdinalIgnoreCase);
        var panels = compiled.Equals(Sound.DosPanelsMusic.ProgramName, StringComparison.OrdinalIgnoreCase);
        var files = new Dictionary<string, byte[]>(Source.RidgefallProject.DataFiles(compiledPath))
        {
            [tracker ? Sound.DosTrackerProject.ProgramName
                : compiled.Equals(Source.RidgefallProject.ProgramName, StringComparison.OrdinalIgnoreCase) ? Source.RidgefallProject.ProgramName
                : panels ? Sound.DosPanelsMusic.ProgramName
                : "FRTOSGUI.EXE"] = program,
        };
        if (tracker)
        {
            foreach (var (name, data) in Sound.DosTrackerProject.SongFilesBeside(compiledPath, size - program.Length - 48 * 1024)) { files[name] = data; }
        }

        // The DOS extender of a 32-bit (386) build of MS-DOS Panels.
        var extender = Path.Combine(Path.GetDirectoryName(compiledPath)!, "DOS32A.EXE");
        if (panels && File.Exists(extender)) files["DOS32A.EXE"] = File.ReadAllBytes(extender);
        foreach (var (name, data) in Sound.DosPanelsMusic.SongFilesBeside(compiledPath, size - program.Length - 48 * 1024)) { files[name] = data; }

        return files;
    }

    /// <summary>The program and its startup script, and for the MOD tracker as many of its modules as fit.</summary>
    private static Dictionary<string, byte[]> AmigaFiles(string compiledPath, byte[] program, int size)
    {
        var files = new Dictionary<string, byte[]>
        {
            ["Program"] = program,
            ["s/Startup-Sequence"] = Encoding.ASCII.GetBytes(AmigaBootMedia.StartupSequence("Program", "SYS")),
        };
        foreach (var (path, data) in Sound.ModTrackerProject.SongModulesBeside(compiledPath, size - program.Length - 64 * 1024)) { files[path] = data; }
        return files;
    }

    public static ProjectDiskImage Create(string platformId, string compiledPath, FloppyMedium? format = null,
        CommodoreDiskLabel? diskLabel = null)
    {
        var medium = format ?? ForPlatform(platformId);
        if (medium is null || !ChoicesForPlatform(platformId).Contains(medium))
        {
            throw new ArgumentException($"The requested floppy format is unavailable for {platformId}.", nameof(format));
        }
        if (new FileInfo(compiledPath).Length > medium.Size)
        {
            throw new InvalidDataException($"The compiled output is too large for {medium.Name} ({medium.Size} bytes).");
        }
        var data = File.ReadAllBytes(compiledPath);
        if (data.Length == 0)
        {
            throw new InvalidDataException("The compiled file is empty.");
        }

        var name = SourceBuildPlan.ProgramNameFor(Path.GetFileNameWithoutExtension(compiledPath)).ToUpperInvariant();
        var label = platformId is "c64" or "c64u" or "vic20" or "pet" or "plus4" ? diskLabel ?? CommodoreDiskLabel.DefaultFor(name) : null;
        var image = platformId switch
        {
            "dos-x86" or "dos-desktop" => Fat12Floppy.Create("CLASSICSTUD", DosFiles(compiledPath, data, medium.Size),
                medium == Dos360 ? Fat12Geometry.K360 :
                medium == Dos720 ? Fat12Geometry.K720 :
                medium == Dos1200 ? Fat12Geometry.K1200 : Fat12Geometry.K1440),
            "amiga-desktop" => data,           // the build already wrote the bootable floppy
            "amiga" => AmigaBootMedia.CreateBootDisk("ClassicStudio", AmigaFiles(compiledPath, data, medium.Size)),
            "c64" or "c64u" or "vic20" or "pet" or "plus4" => CommodoreFloppy.Create(medium, label!, name, data),
            "bbc" => DfsDisk.CreateBootDisk(name, data, Source.BbcRuntime.LoadAddress),
            "atari8" => AtariDisk.Create(data),
            "zx-spectrum" => Plus3Disk.Create(data),
            "cpm-z80" => Cpm1581DataDisk.Build([(name[..Math.Min(name.Length, 8)] + ".COM", data)]),
            "atari-st" => AtariStDisk.Create(name.Length > 8 ? name[..8] : name, data, autoStart: !IsGemProgram(compiledPath)),
            "osborne1" => Toolchains.OsborneDisk.Create(name, data, medium == OsborneDoubleDensity,
                OsborneDisk.ReadSystemTracks(ToolDirectories.Environment(OsborneDisk.SystemDiskVariable), medium == OsborneDoubleDensity)),
            "msx" => MsxDisk.Create(name, data, medium != Msx360,
                MsxDisk.ReadSystemFiles(ToolDirectories.Environment(MsxDisk.SystemFilesVariable))),
            _ => data,
        };
        if (medium == AtariStMsa)
        {
            return new ProjectDiskImage(medium, AtariStDisk.ToMsa(image), name);
        }

        if (image.Length != medium.Size ||
            platformId == "mac" && !image.AsSpan(1024, 2).SequenceEqual("BD"u8) ||
            medium == Apple && (image[1028] >> 4 != 0xf || (image[1028] & 0xf) == 0))
        {
            throw new InvalidDataException($"The build is not a {medium.Name} disk image ({medium.Size} bytes).");
        }

        return new ProjectDiskImage(medium, image, name) { DiskLabel = label };
    }

    public static async Task<ProjectDiskImage> CreateFromBuildAsync(string platformId, string compiledPath,
        FloppyMedium medium, CommodoreDiskLabel? diskLabel = null, CancellationToken token = default)
    {
        if (platformId != "mac" || medium == Macintosh)
            return Create(platformId, compiledPath, medium, diskLabel);
        token.ThrowIfCancellationRequested();
        if (medium == Macintosh400)
        {
            var original = Create(platformId, compiledPath, Macintosh);
            return new ProjectDiskImage(medium, HfsImageDeployer.CompactFloppy(original.Data, medium.Size), original.ProgramName);
        }
        if (medium != Macintosh1440)
            throw new ArgumentException("Select a Macintosh floppy format.", nameof(medium));

        var binary = Path.ChangeExtension(Path.GetFullPath(compiledPath), ".bin");
        if (!File.Exists(binary))
            throw new FileNotFoundException("Build the Macintosh application to create its MacBinary file before changing the disk size.", binary);
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(binary)!, ".floppy-" + Guid.NewGuid().ToString("N")));
        try
        {
            var path = Path.Combine(folder.FullName, "Application.dsk");
            await HfsImageDeployer.CreateApplicationImageAsync(path, binary, medium.Size / 1024, token);
            return Create(platformId, path, medium);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>A GEM application (its project calls <c>appl_init</c>) must start from the desktop, not from the AUTO folder.</summary>
    private static bool IsGemProgram(string compiledPath)
    {
        var sources = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(compiledPath)))!, "src");
        return Directory.Exists(sources) && Directory.EnumerateFiles(sources, "*.c")
            .Any(path => File.ReadAllText(path).Contains("appl_init", StringComparison.Ordinal));
    }

    public void Save(string path)
    {
        var target = Path.GetFullPath(path);
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, Data);
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
