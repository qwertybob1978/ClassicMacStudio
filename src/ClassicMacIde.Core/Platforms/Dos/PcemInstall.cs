using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>A PCem machine suitable for running a DOS program.</summary>
/// <param name="Model">PCem's internal machine name.</param>
/// <param name="CpuIndex">Index of the CPU in PCem's table for the machine (first manufacturer).</param>
/// <param name="MemoryKilobytes">Guest RAM.</param>
/// <param name="FloppyType">PCem drive type: 4 is 3.5" DD (720 KB), 5 is 3.5" HD (1.44 MB).</param>
/// <param name="Roms">Alternative sets of ROM files (relative to the roms folder); one complete set is enough.</param>
public sealed record PcemMachine(string Model, int CpuIndex, bool FloatingPoint, bool Recompiler, int MemoryKilobytes, int FloppyType,
    IReadOnlyList<IReadOnlyList<string>> Roms)
{
    /// <summary>The add-on coprocessor (PCem's name, such as 8087 or 287); null for none or a built-in one.</summary>
    public string? Coprocessor { get; init; }

    /// <summary>The IBM XT BIOS fails its diskette test (error 601) unless the second drive its switches expect exists.</summary>
    public bool SecondFloppy => FloppyType == 4;

    internal Fat12Geometry FloppyGeometry => FloppyType == 4 ? Fat12Geometry.K720 : Fat12Geometry.K1440;
}

/// <summary>
/// A PCem install and the ROM folders it may read. The install is only ever read: PCem writes its global settings, CMOS
/// images and log beside its executable, and BIOS flash contents into its ROM path, so ClassicStudio runs a copy of the
/// program from <see cref="PrepareHome"/> that points back at the install's ROMs. ROMs are never copied.
/// </summary>
public sealed class PcemInstall
{
    public PcemInstall(string executable, string? romDirectory = null)
    {
        Executable = Path.GetFullPath(executable);
        Home = Path.GetDirectoryName(Executable)!;
        var roms = string.IsNullOrWhiteSpace(romDirectory) ? Path.Combine(Home, "roms") : romDirectory;
        RomDirectory = Path.GetFullPath(roms);
    }

    public string Executable { get; }

    public string Home { get; }

    public string RomDirectory { get; }

    public bool HasRom(string relativePath) => File.Exists(Path.Combine(RomDirectory, relativePath));

    // 8088: XT class. The 1986 IBM XT BIOS and the generic XT read 720 KB floppies.
    private static readonly PcemMachine[] XtMachines =
    [
        new("ibmxt", 0, false, false, 640, 4, [["ibmxt/xt.rom"], ["ibmxt/5000027.u19", "ibmxt/1501512.u18"]]),
        new("genxt", 0, false, false, 640, 4, [["genxt/pcxt.rom"]]),
        new("dtk", 0, false, false, 640, 4, [["dtk/dtk_erso_2.42_2764.bin"]]),
    ];

    // PCem has no NEC V20, and its 8088 runs the V20's 80186 instructions as jumps and returns. An 8 MHz 286 stands in.
    private static readonly PcemMachine[] At286Machines =
    [
        new("ami286", 1, false, false, 2048, 5, [["ami286/amic206.bin"]]),   // 2 MB matches the factory CMOS image
    ];

    // AT class memory sizes match PCem's factory CMOS images, so the BIOS does not stop with a memory size mismatch.
    private static readonly PcemMachine[] At386Machines =
    [
        new("ami386dx", 3, false, false, 8192, 5, [["ami386dx/opt495sx.ami"]]),
        new("ami486", 10, true, true, 32768, 5, [["ami486/ami486.bin"]]),
    ];

    private static readonly PcemMachine[] PciMachines =
    [
        new("430vx", 7, true, true, 65536, 5, [["430vx/55xwuq0e.bin"]]),
        new("sis496", 10, true, true, 16384, 5, [["sis496/sis496-1.awa"]]),
    ];

    // Cards with a video BIOS of their own. Cards not listed need none (CGA, Hercules, MDA text uses mda.rom).
    private static readonly Dictionary<string, string[]> CardRoms = new(StringComparer.Ordinal)
    {
        ["mda"] = ["mda.rom"], ["hercules"] = ["mda.rom"], ["incolor"] = ["mda.rom"], ["cga"] = ["mda.rom"],
        ["ega"] = ["ibm_6277356_ega_card_u44_27128.bin"], ["egawonder800"] = ["ATI EGA Wonder 800+ N1.00.BIN"],
        ["vga"] = ["ibm_vga.bin"], ["ati18800"] = ["vgaedge16.vbi"], ["ati28800"] = ["bios.bin"],
        ["ati28800k"] = ["atikorvga.bin", "ati_ksc5601.rom"], ["mach64gx"] = ["mach64gx/bios.bin"], ["mach64vt2"] = ["atimach64vt2pci.bin"],
        ["avga2"] = ["avga2vram.vbi"], ["cl_gd5428"] = ["Machspeed_VGA_GUI_2100_VLB.vbi"], ["ibm1mbsvga"] = ["SVGA141.ROM"],
        ["cl_gd5429"] = ["5429.vbi"], ["cl_gd5430"] = ["gd5430/pci.bin"], ["cl_gd5434"] = ["gd5434.bin"],
        ["et4000ax"] = ["et4000.bin"], ["tgkorvga"] = ["tgkorvga.bin", "tg_ksc5601.rom"], ["kasan16"] = ["et4000_kasan16.bin", "kasan_ksc5601.rom"],
        ["stealth32"] = ["et4000w32.bin"], ["genius"] = ["8x12.bin"], ["mystique"] = ["MYSTIQUE.VBI"],
        ["oti037"] = ["oti037/bios.bin"], ["oti067"] = ["oti067/bios.bin"], ["olivetti_go481"] = ["oli_go481_lo.bin", "oli_go481_hi.bin"],
        ["bahamas64"] = ["bahamas64.bin"], ["n9_9fx"] = ["s3_764.bin"], ["px_trio32"] = ["86c732p.bin"], ["px_trio64"] = ["86c764x1.bin"],
        ["stealth3d_2000"] = ["s3virge.bin"], ["virge375"] = ["86c375_1.bin"],
        ["tgui9400cxi"] = ["9400CXI.vbi"], ["tgui9440"] = ["9440.vbi"], ["tvga8900d"] = ["trident.bin"], ["tvga9000b"] = ["tvga9000b/BIOS.BIN"],
        ["banshee"] = ["pci_sg.rom"], ["cl_banshee"] = ["blasterpci.rom"],
        ["v3_2000"] = ["voodoo3_2000/2k11sd.rom"], ["v3_3000"] = ["voodoo3_3000/3k12sd.rom"],
    };

    /// <summary>The <c>FREERTOSX86_DISPLAY</c> backend of <c>build.bat</c> that draws a profile's screen.</summary>
    public static string DisplayBackendFor(MacTargetProfile profile) =>
        (profile.ScreenWidth, profile.ScreenHeight, profile.ColorDepthBits, profile.GraphicsBackendId) switch
        {
            (640, 200, 1, _) => "cga640",
            (320, 200, 2, _) => "cga320",
            (320, 200, 8, _) or (_, _, _, "vga") => "vga",
            _ => "hercules",
        };

    /// <summary>The video BIOS files a card lacks in this install (empty when it can be emulated).</summary>
    public IReadOnlyList<string> MissingCardRoms(string cardId) =>
        CardRoms.TryGetValue(cardId, out var files) ? [.. files.Where(file => !HasRom(file))] : [];

    /// <summary>The machines that can carry a profile's CPU and graphics card, best first, whether or not their ROMs exist.</summary>
    public static IReadOnlyList<PcemMachine> CandidatesFor(MacTargetProfile profile, DosCompilerOptions? compiler = null)
    {
        compiler ??= DosCompilerOptions.DefaultsFor(DisplayBackendFor(profile));
        var card = PcemVideoCards.Find(profile.GraphicsBackendId);
        if (card?.Bus == PcemBus.Bus)
        {
            return PciMachines;
        }

        if (profile.Architecture != MacArchitecture.Intel8088)
        {
            return [.. At386Machines, .. PciMachines];
        }

        var needsUnit = compiler.Coprocessor is DosCoprocessor.Intel8087 or DosCoprocessor.Intel80287 or DosCoprocessor.Intel80387;
        return compiler.Processor == DosProcessor.Intel8088
            ? [.. XtMachines.Select(machine => machine with { Coprocessor = needsUnit ? "8087" : null })]
            : [.. At286Machines.Select(machine => machine with { Coprocessor = compiler.Coprocessor == DosCoprocessor.None ? null : "287" })];
    }

    /// <summary>The machine this install can run for a profile; throws <see cref="InvalidOperationException"/> naming what is missing.</summary>
    public PcemMachine SelectMachine(MacTargetProfile profile, DosCompilerOptions? compiler = null)
    {
        var missingCard = MissingCardRoms(profile.GraphicsBackendId);
        if (missingCard.Count > 0)
        {
            throw new InvalidOperationException(
                $"PCem cannot emulate the {profile.GraphicsBackendId} graphics card: {RomDirectory} lacks {string.Join(", ", missingCard)}.");
        }

        var candidates = CandidatesFor(profile, compiler);
        return candidates.FirstOrDefault(machine => machine.Roms.Any(set => set.All(HasRom)))
            ?? throw new InvalidOperationException(
                $"PCem has no machine ROM for this profile: {RomDirectory} needs one of {string.Join("; ", candidates.Select(machine => string.Join(" + ", machine.Roms[0])))}.");
    }

    /// <summary>The PCem machine configuration that boots <paramref name="bootDisk"/> with the profile's graphics card.</summary>
    public static string CreateConfig(PcemMachine machine, string cardId, string bootDisk, string? soundCardId = null)
    {
        var text = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"""
            model = {machine.Model}
            cpu_manufacturer = 0
            cpu = {machine.CpuIndex}
            fpu = {machine.Coprocessor ?? (machine.FloatingPoint ? "builtin" : "none")}
            cpu_use_dynarec = {(machine.Recompiler ? 1 : 0)}
            cpu_waitstates = 0
            gfxcard = {cardId}
            video_speed = -1
            mem_size = {machine.MemoryKilobytes}
            disc_a = {bootDisk}
            disc_b =
            drive_a_type = {machine.FloppyType}
            drive_b_type = {(machine.SecondFloppy ? machine.FloppyType : 0)}
            hdd_controller = none
            cdrom_drive = 0
            mouse_type = 0
            enable_sync = 1

            """));
        var sound = Sound.SoundCardConfig.PcemLines(soundCardId);
        foreach (var line in sound.Count > 0 ? sound : ["sndcard = none"])
        {
            text.AppendLine(line);
        }

        return text.ToString();
    }

    /// <summary>
    /// The factory CMOS images declare a hard disk, and the BIOS stops at "HDD controller failure" without one. Clears the
    /// hard disk types of an AT CMOS image and updates its checksum; anything else is returned unchanged.
    /// </summary>
    internal static byte[] WithoutHardDisk(byte[] cmos)
    {
        if (!HasValidChecksum(cmos))
        {
            return cmos;
        }

        var copy = (byte[])cmos.Clone();
        copy[0x12] = 0;
        return WithChecksum(copy);
    }

    /// <summary>
    /// The 286's factory CMOS image declares an EGA/VGA display, and its BIOS stops at "CMOS display type mismatch" with
    /// another card. Sets the display type in the home folder's images (the default and the one the guest saved for
    /// <paramref name="configPath"/>); other machines are left alone.
    /// </summary>
    public static void SetCmosDisplay(string home, PcemMachine machine, string cardId, string configPath)
    {
        if (machine.Model != "ami286")
        {
            return;
        }

        var nvr = Path.Combine(home, "nvr");
        foreach (var file in new[]
        {
            Path.Combine(nvr, "default", machine.Model + ".nvr"),
            Path.Combine(nvr, $"{Path.GetFileNameWithoutExtension(configPath)}.{machine.Model}.nvr"),
        })
        {
            if (File.Exists(file))
            {
                File.WriteAllBytes(file, WithDisplayType(File.ReadAllBytes(file), cardId));
            }
        }
    }

    /// <summary>Bits 4 and 5 of the equipment byte (14h): 0 EGA/VGA, 2 CGA, 3 monochrome. Updates the checksum.</summary>
    internal static byte[] WithDisplayType(byte[] cmos, string cardId)
    {
        if (!HasValidChecksum(cmos))
        {
            return cmos;
        }

        var type = cardId is "hercules" or "incolor" or "mda" ? 3 : cardId == "cga" ? 2 : 0;
        var copy = (byte[])cmos.Clone();
        copy[0x14] = (byte)((copy[0x14] & ~0x30) | type << 4);
        return WithChecksum(copy);
    }

    private static int Checksum(byte[] cmos) => cmos.Skip(0x10).Take(0x1E).Sum(value => value);

    private static bool HasValidChecksum(byte[] cmos) =>
        cmos.Length is 64 or 128 or 256 && Checksum(cmos) == (cmos[0x2E] << 8 | cmos[0x2F]);

    private static byte[] WithChecksum(byte[] cmos)
    {
        var sum = Checksum(cmos);
        cmos[0x2E] = (byte)(sum >> 8);
        cmos[0x2F] = (byte)sum;
        return cmos;
    }

    /// <summary>The folder ClassicStudio runs PCem from by default.</summary>
    public static string DefaultHome =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClassicStudio", "pcem-home");

    /// <summary>
    /// Copies the PCem program (never its ROMs or configurations) into <paramref name="home"/> and writes the global settings
    /// that point it at this install's ROMs. Returns the executable to start.
    /// </summary>
    public string PrepareHome(string home)
    {
        home = Path.GetFullPath(home);
        if (string.Equals(home, Home, StringComparison.OrdinalIgnoreCase))
        {
            return Executable;
        }

        Directory.CreateDirectory(home);
        foreach (var file in Directory.EnumerateFiles(Home, "*.dll").Prepend(Executable))
        {
            var target = new FileInfo(Path.Combine(home, Path.GetFileName(file)));
            var source = new FileInfo(file);
            if (!target.Exists || target.Length != source.Length || target.LastWriteTimeUtc != source.LastWriteTimeUtc)
            {
                File.Copy(file, target.FullName, overwrite: true);
            }
        }

        // Factory CMOS contents, so AT class machines do not stop to ask for setup. A copy already changed by the guest is kept.
        var defaults = Path.Combine(Home, "nvr", "default");
        var nvr = Directory.CreateDirectory(Path.Combine(home, "nvr", "default")).FullName;
        if (Directory.Exists(defaults))
        {
            foreach (var file in Directory.EnumerateFiles(defaults))
            {
                var target = Path.Combine(nvr, Path.GetFileName(file));
                if (!File.Exists(target))
                {
                    File.WriteAllBytes(target, WithoutHardDisk(File.ReadAllBytes(file)));
                }
            }
        }

        // PCem writes BIOS flash contents (flash.bin) into the ROM path when it starts or closes some boards. It writes to the
        // first path that has the board's folder, so empty folders listed first keep the install's ROM folder unchanged.
        var overlay = Directory.CreateDirectory(Path.Combine(home, "roms")).FullName;
        if (Directory.Exists(RomDirectory))
        {
            foreach (var board in Directory.EnumerateDirectories(RomDirectory))
            {
                Directory.CreateDirectory(Path.Combine(overlay, Path.GetFileName(board)));
            }
        }

        File.WriteAllText(Path.Combine(home, "pcem.cfg"), string.Join('\n',
            "[Paths]",
            $"roms_paths = {overlay}{Path.DirectorySeparatorChar};{RomDirectory}{Path.DirectorySeparatorChar}",
            "",
            "[wxWidgets]",
            "show_machine_on_start = 0",
            "confirm_on_reset_machine = 0",
            "confirm_on_stop_emulation = 0",
            ""));
        return Path.Combine(home, Path.GetFileName(Executable));
    }
}
