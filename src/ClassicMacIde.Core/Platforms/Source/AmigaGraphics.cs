using System.Globalization;

namespace ClassicMacIde.Core.Platforms.Source;

public enum AmigaChipset
{
    Ocs,
    Ecs,
    Aga,
}

public enum AmigaBus
{
    ZorroII,
    ZorroIII,
    Pci,
    DracoBus,
    AteoBus,
    GvpLocalBus,
    Isa,
    Uaegfx,
}

/// <summary>An Amiga model WinUAE can emulate with the owner's Cloanto ROMs.</summary>
public sealed record AmigaMachine(
    string Id,
    string Name,
    string Cpu,
    int ChipUnits,   // chip RAM in 512 KB units, as WinUAE chipmem_size expects
    AmigaChipset Chipset,
    string KickstartFile,
    string CpuModel,
    int Zorro3Megabytes = 0)
{
    /// <summary>Kickstart 2.0 and newer boot from a mounted folder; 1.3 needs a Workbench floppy.</summary>
    public bool BootsFromFolder => !KickstartFile.Contains("-130", StringComparison.Ordinal);
}

/// <summary>A display mode the custom chips produce without an RTG board.</summary>
public sealed record AmigaNativeMode(string Id, string Label, int Width, int Height, int Bits, AmigaChipset MinimumChipset);

/// <summary>An RTG (Picasso96/CyberGraphX) graphics board as listed by WinUAE: its config id, vendor and bus.</summary>
public sealed record AmigaRtgBoard(string ConfigId, string Name, string Vendor, AmigaBus Bus, string? Chip = null);

/// <summary>
/// Amiga graphics hardware: the native chipsets (OCS, ECS, AGA) of each machine, and every RTG board WinUAE emulates
/// (the board list comes from WinUAE's own table in the owner's Cloanto install).
/// </summary>
public static class AmigaGraphics
{
    public static IReadOnlyList<AmigaMachine> Machines { get; } =
    [
        new("a500", "Amiga 500", "Motorola 68000 7 MHz", 1, AmigaChipset.Ocs, "amiga-os-130.rom", "68000"),
        new("a500plus", "Amiga 500 Plus", "Motorola 68000 7 MHz", 2, AmigaChipset.Ecs, "amiga-os-204.rom", "68000"),
        new("a600", "Amiga 600", "Motorola 68000 7 MHz", 4, AmigaChipset.Ecs, "amiga-os-310-a600.rom", "68000"),
        new("a2000", "Amiga 2000", "Motorola 68000 7 MHz", 2, AmigaChipset.Ecs, "amiga-os-204.rom", "68000"),
        new("a1200", "Amiga 1200", "Motorola 68EC020 14 MHz", 4, AmigaChipset.Aga, "amiga-os-310-a1200.rom", "68020"),
        new("a3000", "Amiga 3000", "Motorola 68030 25 MHz", 4, AmigaChipset.Ecs, "amiga-os-310-a3000.rom", "68030", 16),
        new("a4000", "Amiga 4000", "Motorola 68040 25 MHz", 4, AmigaChipset.Aga, "amiga-os-310-a4000.rom", "68040", 16),
    ];

    public static IReadOnlyList<AmigaNativeMode> NativeModes { get; } =
    [
        new("lores", "Lores 32 colors", 320, 256, 5, AmigaChipset.Ocs),
        new("lores-ehb", "Extra Half-Brite 64 colors", 320, 256, 6, AmigaChipset.Ocs),
        new("lores-ham6", "HAM6 4096 colors", 320, 256, 12, AmigaChipset.Ocs),
        new("hires", "Hires 16 colors", 640, 256, 4, AmigaChipset.Ocs),
        new("lores-lace", "Lores interlaced 32 colors", 320, 512, 5, AmigaChipset.Ocs),
        new("hires-lace", "Hires interlaced 16 colors", 640, 512, 4, AmigaChipset.Ocs),
        new("superhires", "Super-Hires 4 colors", 1280, 256, 2, AmigaChipset.Ecs),
        new("productivity", "Productivity 640 x 480, 4 colors", 640, 480, 2, AmigaChipset.Ecs),
        new("lores-256", "Lores 256 colors", 320, 256, 8, AmigaChipset.Aga),
        new("lores-ham8", "HAM8 262144 colors", 320, 256, 18, AmigaChipset.Aga),
        new("hires-256", "Hires 256 colors", 640, 256, 8, AmigaChipset.Aga),
        new("hires-lace-256", "Hires interlaced 256 colors", 640, 512, 8, AmigaChipset.Aga),
        new("superhires-256", "Super-Hires 256 colors", 1280, 256, 8, AmigaChipset.Aga),
        new("productivity-256", "Productivity 640 x 480, 256 colors", 640, 480, 8, AmigaChipset.Aga),
    ];

    public static IReadOnlyList<AmigaRtgBoard> RtgBoards { get; } =
    [
        new("A2410", "A2410 (TIGA)", "Commodore", AmigaBus.ZorroII),
        new("Spectrum28/24_Z2", "Spectrum 28/24", "Great Valley Products", AmigaBus.ZorroII, "Cirrus Logic GD5426"),
        new("Spectrum28/24_Z3", "Spectrum 28/24", "Great Valley Products", AmigaBus.ZorroIII, "Cirrus Logic GD5426"),
        new("Piccolo_Z2", "Piccolo", "Ingenieurbüro Helfrich", AmigaBus.ZorroII, "Cirrus Logic GD5426"),
        new("Piccolo_Z3", "Piccolo", "Ingenieurbüro Helfrich", AmigaBus.ZorroIII, "Cirrus Logic GD5426"),
        new("PiccoloSD64_Z2", "Piccolo SD64", "Ingenieurbüro Helfrich", AmigaBus.ZorroII, "Cirrus Logic GD5434"),
        new("PiccoloSD64_Z3", "Piccolo SD64", "Ingenieurbüro Helfrich", AmigaBus.ZorroIII, "Cirrus Logic GD5434"),
        new("CV64_Z3", "CyberVision 64", "Phase 5", AmigaBus.ZorroIII, "S3 Trio64"),
        new("CV643D_Z2", "CyberVision 64/3D", "Phase 5", AmigaBus.ZorroII, "S3 ViRGE"),
        new("CV643D_Z3", "CyberVision 64/3D", "Phase 5", AmigaBus.ZorroIII, "S3 ViRGE"),
        new("PERMEDIA2_PCI", "BlizzardVision/CyberVision PPC", "3DLabs", AmigaBus.Pci, "3Dlabs Permedia 2"),
        new("PicassoII", "Picasso II", "Village Tronic", AmigaBus.ZorroII, "Cirrus Logic GD5426"),
        new("PicassoII+", "Picasso II+", "Village Tronic", AmigaBus.ZorroII, "Cirrus Logic GD5426"),
        new("PicassoIV_Z2", "Picasso IV", "Village Tronic", AmigaBus.ZorroII, "Cirrus Logic GD5446"),
        new("PicassoIV_Z3", "Picasso IV", "Village Tronic", AmigaBus.ZorroIII, "Cirrus Logic GD5446"),
        new("Retina_Z2", "Retina", "MacroSystem", AmigaBus.ZorroII),
        new("Retina_Z3", "Retina", "MacroSystem", AmigaBus.ZorroIII),
        new("Altais", "Altais", "MacroSystem", AmigaBus.DracoBus),
        new("MerlinZ2", "Merlin", "X-Pert Computer Services", AmigaBus.ZorroII),
        new("MerlinZ3", "Merlin", "X-Pert Computer Services", AmigaBus.ZorroIII),
        new("GraffityZ2", "Graffity", "Ingenieurbüro Helfrich", AmigaBus.ZorroII),
        new("GraffityZ3", "Graffity", "Ingenieurbüro Helfrich", AmigaBus.ZorroIII),
        new("EGS_110_24", "EGS 110/24", "GVP", AmigaBus.GvpLocalBus),
        new("Visiona", "Visiona", "ArMax", AmigaBus.ZorroII),
        new("RainbowII", "Rainbow II", "Ariadne", AmigaBus.ZorroII),
        new("RainbowIII", "Rainbow III", "Ariadne", AmigaBus.ZorroIII),
        new("Domino", "Domino", "Village Tronic", AmigaBus.ZorroII),
        new("Pixel64", "Pixel64", "Ateo Concepts", AmigaBus.AteoBus),
        new("OmnibusET4000", "oMniBus ET4000AX", "ACS", AmigaBus.ZorroII, "Tseng ET4000AX"),
        new("OmnibusET4000W32", "oMniBus ET4000W32", "ACS", AmigaBus.ZorroII, "Tseng ET4000/W32"),
        new("Harlequin_PAL", "Harlequin (frame buffer)", "ACS", AmigaBus.ZorroII),
        new("V3_3000", "Voodoo 3 3000", "3dfx", AmigaBus.Pci, "3dfx Voodoo 3"),
        new("S3VIRGE_PCI", "S3 ViRGE", "S3", AmigaBus.Pci, "S3 ViRGE"),
        new("S3TRIO64_PCI", "S3 Trio64", "S3", AmigaBus.Pci, "S3 Trio64"),
        new("Matrox_Millennium", "Matrox Millennium", "Matrox", AmigaBus.Pci),
        new("Matrox_Millennium_II", "Matrox Millennium II", "Matrox", AmigaBus.Pci),
        new("Matrox_Mystique", "Matrox Mystique", "Matrox", AmigaBus.Pci),
        new("Matrox_Mystique220", "Matrox Mystique 220", "Matrox", AmigaBus.Pci),
        new("ZorroII", "UAE graphics (uaegfx)", "WinUAE", AmigaBus.Uaegfx),
        new("ZorroIII", "UAE graphics (uaegfx, Zorro III)", "WinUAE", AmigaBus.Uaegfx),
    ];

    public static AmigaMachine? FindMachine(string id) => Machines.FirstOrDefault(machine => machine.Id == id);

    /// <summary>The machine a profile runs on: the hand-made A500/A1200 profiles, native profiles by id, RTG on an A4000.</summary>
    public static AmigaMachine MachineForProfile(string profileId)
    {
        if (profileId.Contains("1200", StringComparison.Ordinal))
        {
            return FindMachine("a1200")!;
        }

        if (profileId == "amiga-500")
        {
            return FindMachine("a500")!;
        }

        if (profileId.StartsWith("amiga-rtg-", StringComparison.Ordinal))
        {
            return FindMachine("a4000")!;
        }

        return Machines.Where(machine => profileId.StartsWith("amiga-" + machine.Id + "-", StringComparison.Ordinal))
            .OrderByDescending(machine => machine.Id.Length).FirstOrDefault() ?? FindMachine("a500")!;
    }

    public static AmigaRtgBoard? RtgBoardForProfile(string profileId) =>
        profileId.StartsWith("amiga-rtg-", StringComparison.Ordinal)
            ? RtgBoards.OrderByDescending(board => board.ConfigId.Length)
                .FirstOrDefault(board => profileId.StartsWith("amiga-rtg-" + ProfileKey(board) + "-", StringComparison.Ordinal))
            : null;

    public static string ProfileKey(AmigaRtgBoard board) =>
        new string(board.ConfigId.Replace("+", "plus", StringComparison.Ordinal).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());

    /// <summary>Modes a board typically offers; the exact set depends on the board's memory.</summary>
    public static IReadOnlyList<(int Width, int Height, int Bits)> RtgModes(AmigaRtgBoard board)
    {
        var modes = new List<(int, int, int)> { (640, 480, 8), (800, 600, 8), (1024, 768, 8), (640, 480, 16), (800, 600, 16) };
        if (board.Bus is AmigaBus.ZorroIII or AmigaBus.DracoBus or AmigaBus.GvpLocalBus)
        {
            modes.AddRange([(1024, 768, 16), (1280, 1024, 8), (1280, 1024, 16), (1024, 768, 24)]);
        }

        if (board.Bus is AmigaBus.Pci or AmigaBus.Uaegfx)
        {
            modes.AddRange([(1024, 768, 16), (1280, 1024, 16), (640, 480, 32), (1024, 768, 32), (1600, 1200, 16)]);
        }

        return modes;
    }

    /// <summary>The WinUAE <c>chipset</c> value for a chipset.</summary>
    public static string ChipsetKey(AmigaChipset chipset) => chipset switch
    {
        AmigaChipset.Ocs => "ocs",
        AmigaChipset.Ecs => "ecs",
        _ => "aga",
    };

    /// <summary>Target profiles for every machine and native mode, and every RTG board and mode (hand-made profiles are skipped).</summary>
    public static IReadOnlyList<MacTargetProfile> CreateTargetProfiles()
    {
        var profiles = new List<MacTargetProfile>();
        foreach (var machine in Machines)
        {
            foreach (var mode in NativeModes.Where(mode => mode.MinimumChipset <= machine.Chipset))
            {
                if ((machine.Id == "a500" && mode.Id == "lores") || (machine.Id == "a1200" && mode.Id == "lores-256"))
                {
                    continue;   // covered by the hand-made amiga-500 and amiga-1200 profiles
                }

                profiles.Add(new MacTargetProfile(
                    $"amiga-{machine.Id}-{mode.Id}",
                    $"{machine.Name} ({machine.Chipset.ToString().ToUpperInvariant()}) — {mode.Width} × {mode.Height}, {mode.Label}",
                    MacArchitecture.M68k, mode.Width, mode.Height, DisplayColorMode.Color, mode.Bits,
                    TargetVerificationState.Candidate, graphicsBackendId: "amiga", isFullScreen: true)
                { PlatformId = "amiga" });
            }
        }

        foreach (var board in RtgBoards)
        {
            foreach (var (width, height, bits) in RtgModes(board))
            {
                profiles.Add(new MacTargetProfile(
                    string.Create(CultureInfo.InvariantCulture, $"amiga-rtg-{ProfileKey(board)}-{width}x{height}x{bits}"),
                    $"{board.Vendor} {board.Name} ({BusName(board.Bus)}) RTG — {width} × {height}, {bits}-bit",
                    MacArchitecture.M68k, width, height, DisplayColorMode.Color, bits,
                    TargetVerificationState.Candidate, graphicsBackendId: "amiga", isFullScreen: true,
                    buildSupported: false)
                { PlatformId = "amiga" });
            }
        }

        return profiles;
    }

    public static string BusName(AmigaBus bus) => bus switch
    {
        AmigaBus.ZorroII => "Zorro II",
        AmigaBus.ZorroIII => "Zorro III",
        AmigaBus.Pci => "PCI",
        AmigaBus.DracoBus => "DraCo bus",
        AmigaBus.AteoBus => "Ateo bus",
        AmigaBus.GvpLocalBus => "GVP local bus",
        AmigaBus.Isa => "ISA",
        _ => "UAE",
    };

    /// <summary>Wizard versions: one per machine (native chipset modes) and one per RTG bus.</summary>
    public static IReadOnlyList<RetroPlatformVersion> CreateVersions(IReadOnlyList<MacTargetProfile> profiles)
    {
        RetroHardwareSpec Spec(MacTargetProfile profile, string cpu, int memoryKilobytes, bool native) => new(
            profile.Id,
            profile.DisplayName,
            cpu,
            memoryKilobytes,
            $"{profile.ScreenWidth}x{profile.ScreenHeight}, {profile.ColorDepthBits}-bit",
            new GraphicsProfile(
                profile.ScreenWidth, profile.ScreenHeight, profile.ColorDepthBits,
                profile.ColorDepthBits >= 16 && !native ? PaletteModel.Rgb : PaletteModel.Clut,
                HardwareSprites: native,
                TileWidth: native ? 16 : null,
                TileHeight: native ? 16 : null),
            CanBuildAndRun: profile.BuildSupported,
            Notes: profile.BuildSupported
                ? "Builds with amiga-gcc in WSL and runs in WinUAE (Cloanto Amiga Forever ROMs)."
                : "RTG needs Picasso96 or CyberGraphX in the guest system; design and code only until then.");

        var versions = new List<RetroPlatformVersion>();
        foreach (var machine in Machines)
        {
            var hardware = profiles.Where(profile => profile.Id.StartsWith("amiga-" + machine.Id + "-", StringComparison.Ordinal)).ToArray();
            if (hardware.Length > 0)
            {
                versions.Add(new RetroPlatformVersion(
                    "amiga-" + machine.Id,
                    $"{machine.Name} native graphics ({machine.Chipset.ToString().ToUpperInvariant()})",
                    hardware.Select(profile => Spec(profile, machine.Cpu, machine.ChipUnits * 512, true)).ToArray()));
            }
        }

        foreach (var group in RtgBoards.GroupBy(board => board.Bus))
        {
            var keys = group.Select(board => "amiga-rtg-" + ProfileKey(board) + "-").ToArray();
            versions.Add(new RetroPlatformVersion(
                "amiga-rtg-" + group.Key.ToString().ToLowerInvariant(),
                "RTG graphics boards: " + BusName(group.Key),
                profiles.Where(profile => keys.Any(key => profile.Id.StartsWith(key, StringComparison.Ordinal)))
                    .Select(profile => Spec(profile, "Motorola 68040 25 MHz", 4096, false)).ToArray()));
        }

        return versions;
    }
}
