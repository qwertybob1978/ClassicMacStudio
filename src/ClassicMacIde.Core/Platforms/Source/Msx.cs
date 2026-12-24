using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// MSX1 and MSX2: one platform with two machines, each as a cartridge (.rom) build and as an MSX-DOS program (.com on a
/// .dsk). Built with Z88DK (zsdcc); the programs talk to the VDP, PSG and keyboard matrix directly
/// (<c>retro_msx.h</c>), so they need no BASIC and run on the free C-BIOS.
/// </summary>
public static class Msx
{
    public const string Id = "msx";

    public const string Msx1Rom = "msx1";
    public const string Msx1Disk = "msx1-disk";
    public const string Msx2Rom = "msx2";
    public const string Msx2Disk = "msx2-disk";

    public const string TextTemplateId = "text-screen";

    /// <summary>True for a profile that builds an MSX2 (V9938) program.</summary>
    public static bool IsMsx2(string? profileId) => profileId is Msx2Rom or Msx2Disk;

    /// <summary>True for a profile that builds an MSX-DOS program for a floppy instead of a cartridge.</summary>
    public static bool IsDisk(string? profileId) => profileId is Msx1Disk or Msx2Disk;

    /// <summary>
    /// The largest program a plain (mapperless) cartridge holds: two 16 KB pages at $4000 and $8000. Larger games are
    /// offered for the MSX-DOS profiles only.
    /// </summary>
    public const int CartridgeLimit = 32 * 1024;

    public static SourceRetroPlatform Create()
    {
        var rom1 = Hardware(Msx1Rom, "MSX1 (cartridge)", "Zilog Z80A 3.58 MHz", 16, "TMS9918A 256 x 192, 15 colours",
            "Builds a 16/32 KB cartridge ROM; needs 16 KB RAM.");
        var disk1 = Hardware(Msx1Disk, "MSX1 (MSX-DOS disk)", "Zilog Z80A 3.58 MHz", 64, "TMS9918A 256 x 192, 15 colours",
            "Builds a .com program and a 720 KB .dsk; needs 64 KB RAM, a disk drive and your own MSX-DOS.");
        var rom2 = Hardware(Msx2Rom, "MSX2 (cartridge)", "Zilog Z80A 3.58 MHz", 64, "V9938 256 x 192, 16 colours from 512",
            "Builds a 16/32 KB cartridge ROM for the V9938.");
        var disk2 = Hardware(Msx2Disk, "MSX2 (MSX-DOS disk)", "Zilog Z80A 3.58 MHz", 128, "V9938 256 x 192, 16 colours from 512",
            "Builds a .com program and a 720 KB .dsk; needs your own MSX-DOS.");
        var version = new RetroPlatformVersion("msx", "MSX BIOS (C-BIOS or your machine's)", [rom1, disk1, rom2, disk2]);
        var meta = new DescribedRetroPlatform(
            Id, "MSX1 / MSX2",
            "Games and programs for MSX1 and MSX2 computers, built with Z88DK into a cartridge ROM or an MSX-DOS disk and run in openMSX.",
            [version],
            [
                new RetroProjectTemplate(TextTemplateId, "Text screen program", "A 40-column text program in C.", RetroSoftwareType.Desktop),
                new RetroProjectTemplate("portable-puzzle", "Switchboard puzzle", "A turn-based grid puzzle on the 40-column screen.", RetroSoftwareType.Game),
                PortableGameTemplate.Harbor,
                PortableGameTemplate.Watershed,
                PortableGameTemplate.Touchline,
                PortableGameTemplate.Depot,
                PortableGameTemplate.Hcm,
                .. PortableGameTemplate.TableGames,
            ],
            []);
        var profiles = version.Hardware.Select(hardware => new MacTargetProfile(
            hardware.Id, hardware.DisplayName, MacArchitecture.Z80, 256, 192, DisplayColorMode.Color, 4,
            TargetVerificationState.Candidate, graphicsBackendId: Id, isFullScreen: true) { PlatformId = Id }).ToArray();
        return new SourceRetroPlatform(meta, profiles, Main);
    }

    private static RetroHardwareSpec Hardware(string id, string name, string cpu, int ram, string video, string notes) =>
        new(id, name, cpu, ram, video, new GraphicsProfile(256, 192, 4, PaletteModel.Fixed, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
            CanBuildAndRun: true, Notes: notes + " Runs in openMSX.");

    /// <summary>
    /// The build of an MSX profile: a cartridge ROM, or an MSX-DOS .com plus a bootable-by-AUTOEXEC .dsk. Returns the
    /// program path; the emulator gets the cartridge, or the disk image of a disk profile.
    /// </summary>
    internal static string PlanBuild(
        string profileId, string name, IReadOnlyList<string> sources, string projectDirectory, string repositoryRoot,
        Func<string, string?>? environment, bool graphics, List<ToolCommand> steps, List<string> missing,
        List<Action> post, ref string? runPath, ref string? runner)
    {
        var baseName = Path.Combine(projectDirectory, "build", name.ToLowerInvariant());
        var disk = IsDisk(profileId);
        var program = baseName + (disk ? ".com" : ".rom");
        if (Z88dkToolchain.Locate(repositoryRoot, environment) is not { } z88dk)
        {
            missing.Add("Z88DK (extract it to .local-tools/z88dk or set Z88DK_HOME)");
            return program;
        }

        // appmake names the cartridge image after the output file: name.bin gives name.rom.
        var output = disk ? program : baseName + ".bin";
        var compile = z88dk.CreateBuild("msx", sources, output, projectDirectory, graphics);
        List<string> arguments =
        [
            compile.Arguments[0], disk ? "-subtype=msxdos" : "-subtype=rom", "-compiler=sdcc",
            // z88dk's stdio.h pulls in its graphics library, whose macros (draw, plot) clash with game code.
            "-D__GFX_H__",
            .. IsMsx2(profileId) ? new[] { "-DRETRO_MSX2=1" } : [],
            // zsdcc fails with an internal error in its constant propagation on the text edition of Touchline
            // Football; without common subexpression elimination it compiles. Text programs have ROM space to spare.
            .. graphics ? Array.Empty<string>() : ["-Cs--nogcse"],
            .. compile.Arguments.Skip(1),
            .. disk ? Array.Empty<string>() : ["-create-app"],
        ];
        steps.Add(compile with { Arguments = arguments });

        var settings = environment ?? ToolDirectories.Environment;
        if (disk)
        {
            var image = baseName + ".dsk";
            var systemFolder = settings(MsxDisk.SystemFilesVariable);
            post.Add(() => File.WriteAllBytes(image,
                MsxDisk.Create(name, File.ReadAllBytes(program), systemFiles: MsxDisk.ReadSystemFiles(systemFolder))));
            runPath = image;
            // C-BIOS has no disk ROM: a disk program needs an openMSX machine with the owner's firmware.
            if (string.IsNullOrWhiteSpace(settings("OPENMSX_MACHINE")))
            {
                runner = null;
            }
        }

        return program;
    }

    /// <summary>The hardware headers of the text-mode applications (spreadsheet, word processor).</summary>
    internal static Dictionary<string, string> TerminalHeaders() =>
        PortableGameTemplate.Resources("retro_msx.h", "retro_msx_text.h", "retro_msx_keys.h", "retro_hgr_font.h");

    public static string Main(string templateId, string projectName)
    {
        var title = new string(projectName.ToUpperInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-').ToArray());
        if (title.Length > 36)
        {
            title = title[..36];
        }

        return $$"""
            /* {{title}} - a text screen program for MSX1 and MSX2 (Z88DK). */
            #include "retro_game.h"

            int main(void)
            {
                retro_open("{{title}}");
                retro_text(2, 2, "HELLO FROM");
                retro_text(2, 3, "{{title}}");
                retro_text(2, 5, "PRESS A KEY");
                while (!retro_poll_key()) retro_wait_frame();
                retro_text(2, 7, "GOODBYE");
                for (;;) retro_wait_frame();
                return 0;
            }
            """;
    }
}
