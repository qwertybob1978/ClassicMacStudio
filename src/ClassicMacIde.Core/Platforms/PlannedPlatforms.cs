namespace ClassicMacIde.Core.Platforms;

/// <summary>
/// A platform module that describes a machine for the wizard and the asset editors but has no
/// build, run or visual designer yet (Commodore Amiga, C64, Apple II). Selecting one creates no project
/// until its toolchain module lands; the descriptors already drive the editors' graphics profiles.
/// </summary>
public sealed class DescribedRetroPlatform : IRetroPlatform
{
    private readonly IReadOnlyList<RetroProjectTemplate> _templates;

    public DescribedRetroPlatform(
        string id,
        string displayName,
        string description,
        IReadOnlyList<RetroPlatformVersion> versions,
        IReadOnlyList<RetroProjectTemplate> templates,
        IReadOnlyList<string> supportedEditors,
        string? kernelLayer = null)
    {
        Id = id;
        DisplayName = displayName;
        Description = description;
        Versions = versions;
        _templates = templates;
        SupportedEditors = supportedEditors;
        KernelLayer = kernelLayer;
    }

    public string Id { get; }

    public string DisplayName { get; }

    public string Description { get; }

    public string? KernelLayer { get; }

    public IReadOnlyList<RetroPlatformVersion> Versions { get; }

    public IReadOnlyList<string> SupportedEditors { get; }

    public IReadOnlyList<RetroSoftwareType> GetSoftwareTypes(RetroHardwareSpec hardware) =>
        _templates.Select(template => template.SoftwareType).Distinct().ToArray();

    public IReadOnlyList<RetroProjectTemplate> GetTemplates(
        RetroPlatformVersion version, RetroHardwareSpec hardware, RetroSoftwareType softwareType) =>
        [.. _templates.Where(template => template.SoftwareType == softwareType &&
            (template.Id != "sprite-game" || !Source.Petwin.C128Native.IsNative(hardware.Id))),
         .. softwareType == RetroSoftwareType.Game
            ? new[] { Source.PortableGameTemplate.CryptDelve, Source.PortableGameTemplate.PongDuel }
                .Concat(Source.WorkshopGameAssets.TextTemplates)
                .Concat(Source.PortableGameTemplate.GraphicsTemplatesFor(Id, hardware.Id)) : []];

    /// <summary>Commodore Amiga: OCS/ECS A500 and AGA A1200 under AmigaOS (Cloanto's Amiga Forever licence for ROMs).</summary>
    public static DescribedRetroPlatform CreateAmiga() => new(
        "amiga",
        "Commodore Amiga",
        "Intuition applications and Copper/Blitter games for the A500 and A1200. ROMs and Workbench " +
        "come from your own Cloanto Amiga Forever licence; nothing is bundled.",
        [
            new RetroPlatformVersion("os-1.3", "AmigaOS 1.3", [
                new RetroHardwareSpec(
                    "amiga-500", "Amiga 500 (OCS)", "Motorola 68000 7 MHz", 512,
                    "OCS 320x256, 32 colors, 8 hardware sprites",
                    new GraphicsProfile(320, 256, 5, PaletteModel.Clut, HardwareSprites: true, TileWidth: 16, TileHeight: 16),
                    CanBuildAndRun: true,
                    Notes: "Builds with amiga-gcc in WSL and runs in WinUAE (Cloanto Amiga Forever ROMs)."),
            ]),
            new RetroPlatformVersion("os-3.1", "AmigaOS 3.1", [
                new RetroHardwareSpec(
                    "amiga-1200", "Amiga 1200 (AGA)", "Motorola 68EC020 14 MHz", 2048,
                    "AGA 320x256 up to 256 colors from 24-bit RGB, 8 hardware sprites",
                    new GraphicsProfile(320, 256, 8, PaletteModel.Clut, HardwareSprites: true, TileWidth: 16, TileHeight: 16),
                    CanBuildAndRun: true,
                    Notes: "Builds with amiga-gcc in WSL and runs in WinUAE (Cloanto Amiga Forever ROMs)."),
            ]),
            new RetroPlatformVersion("workbench", "Workbench window (A500 and A1200)", [
                new RetroHardwareSpec(
                    Source.AmigaWorkbench.A500, "Amiga 500, Workbench window", "Motorola 68000 7 MHz", 512,
                    "Window on the 640x256 Workbench screen, its 4 colors (Kickstart 1.3)",
                    new GraphicsProfile(640, 256, 2, PaletteModel.Clut, HardwareSprites: false, TileWidth: 16, TileHeight: 16),
                    CanBuildAndRun: true,
                    Notes: "Games, word processor and spreadsheet as Workbench windows. Runs from its own boot floppy or from your Workbench."),
                new RetroHardwareSpec(
                    Source.AmigaWorkbench.A1200, "Amiga 1200, Workbench window", "Motorola 68EC020 14 MHz", 2048,
                    "Window on the Workbench screen, its pens (AGA, Kickstart 3.1)",
                    new GraphicsProfile(640, 256, 8, PaletteModel.Clut, HardwareSprites: false, TileWidth: 16, TileHeight: 16),
                    CanBuildAndRun: true,
                    Notes: "Games, word processor and spreadsheet as Workbench windows. Runs from a boot folder or floppy, or from your Workbench."),
                new RetroHardwareSpec(
                    Source.AmigaWorkbench.A1200Hires, "Amiga 1200, Workbench window, high resolution", "Motorola 68EC020 14 MHz", 2048,
                    "640x512 interlaced PAL window with native 16x16 art (AGA, Kickstart 3.1)",
                    new GraphicsProfile(640, 512, 8, PaletteModel.Clut, HardwareSprites: false, TileWidth: 16, TileHeight: 16),
                    CanBuildAndRun: true,
                    Notes: "Opens its own 640x512 interlaced screen when the Workbench is smaller. Games with native art, word processor and spreadsheet."),
            ]),
            .. Source.AmigaGraphics.CreateVersions(Source.AmigaGraphics.CreateTargetProfiles()),
        ],
        [
            new RetroProjectTemplate("hello-window", "Hello, Intuition", "An Intuition window with a gadget.", RetroSoftwareType.Desktop),
            new RetroProjectTemplate(Sound.ModTrackerProject.TemplateId, "Music tutorial: MOD tracker (sound project)", "A music project: a ProTracker player for Paula and an on-screen tracker on a 640 x 256 hires screen. The song is edited in the Sound tab.", RetroSoftwareType.Desktop),
            new RetroProjectTemplate("game-loop", "Game loop", "Double-buffered screen, copper list and a frame loop.", RetroSoftwareType.Game),
            new RetroProjectTemplate("portable-puzzle", "Switchboard puzzle", "A turn-based grid puzzle in an Intuition window.", RetroSoftwareType.Game),
            Source.PortableGameTemplate.Harbor,
            Source.PortableGameTemplate.Watershed,
            Source.PortableGameTemplate.Touchline,
            Source.PortableGameTemplate.Depot,
            Source.PortableGameTemplate.Hcm,
            .. Source.PortableGameTemplate.TableGames,
        ],
        [RetroEditorIds.Palette, RetroEditorIds.Sprite, RetroEditorIds.Tile, RetroEditorIds.Level, RetroEditorIds.Map, RetroEditorIds.TextGameGraph]);

    /// <summary>Commodore 64 (PAL), 6510 with the VIC-II.</summary>
    public static DescribedRetroPlatform CreateCommodore64() => new(
        "c64",
        "Commodore 64",
        "Text and sprite games and tools for the C64, built with cc65 or KickAssembler.",
        [
            new RetroPlatformVersion("kernal-3", "KERNAL rev. 3", [
                new RetroHardwareSpec(
                    "c64-pal", "Commodore 64 (PAL)", "MOS 6510 0.985 MHz", 64,
                    "VIC-II 320x200, 16 fixed colors, 8 hardware sprites",
                    new GraphicsProfile(320, 200, 4, PaletteModel.Fixed, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
                    CanBuildAndRun: true,
                    Notes: "Builds with cc65 and runs in VICE."),
            ]),
            .. Source.C64Graphics.CreateVersions(Source.C64Graphics.CreateTargetProfiles()),
            .. Source.Petwin.C128Native.CreateVersions(),
        ],
        CommodoreTemplates(),
        [RetroEditorIds.Palette, RetroEditorIds.Sprite, RetroEditorIds.Tile, RetroEditorIds.Level, RetroEditorIds.Map, RetroEditorIds.TextGameGraph]);

    /// <summary>The project templates of the Commodore 64 and of the Commodore 64 Ultimate (the Ultimate offers what the C64 offers).</summary>
    private static IReadOnlyList<RetroProjectTemplate> CommodoreTemplates() =>
    [
        new RetroProjectTemplate("text-screen", "Text screen program", "A character-mode program.", RetroSoftwareType.Desktop),
        new RetroProjectTemplate(Source.Petwin.PetwinFormSupport.FormTemplateId, "Text-mode form (petwin)", "A windowed form built in the designer from PETSCII-frame widgets: window, buttons, list, menu bar and more.", RetroSoftwareType.Desktop),
        new RetroProjectTemplate(Source.Gfxwin.GfxWinForm.TemplateId, "Graphical form (gfxwin)", "A GEOS-like pixel-graphics form built in the designer: title-barred windows, buttons, check boxes, text fields, lists, sliders, menu bar, icons and a pointer, in a proportional bitmap font (VIC-II hires; C128 VDC 640 x 200).", RetroSoftwareType.Desktop),
        new RetroProjectTemplate(Sound.SidTrackerProject.TemplateId, "Music tutorial: SID tracker (sound project)", "A music project: a SID player and an on-screen tracker that shows the song as it plays (40 columns; C128 also 80 columns; eight SIDs on the Ultimate). The song is edited in the Sound tab.", RetroSoftwareType.Desktop),
        Source.SplitScreenProject.Template,
        new RetroProjectTemplate("sprite-game", "Sprite game", "A raster-synchronised game loop with sprites.", RetroSoftwareType.Game),
        new RetroProjectTemplate("portable-puzzle", "Switchboard puzzle", "A turn-based grid puzzle with portable C rules and a cc65 text backend.", RetroSoftwareType.Game),
        Source.PortableGameTemplate.Harbor,
        Source.PortableGameTemplate.Watershed,
        Source.PortableGameTemplate.Touchline,
        Source.PortableGameTemplate.Depot,
        Source.PortableGameTemplate.Hcm,
        .. Source.PortableGameTemplate.TableGames,
    ];

    /// <summary>
    /// Commodore 64 Ultimate: the FPGA C64 with a programmable CPU clock (up to 48 MHz, 64 MHz on the Elite-II), an REU of up to
    /// 16 MB and cartridge images that run from the device. It has its own platform and three hardware profiles; its VIC-II
    /// graphics and SID sound are those of the C64, so its editors are the same.
    /// </summary>
    public static DescribedRetroPlatform CreateCommodore64Ultimate() => new(
        PlatformFamily.UltimateId,
        "Commodore 64 Ultimate",
        "Games and tools for the Commodore 64 Ultimate (Ultimate 64): a C64 in an FPGA with a turbo CPU clock up to 48 MHz, a 16 MB REU and cartridge images, built with cc65. " +
        "The runtime modules for turbo, REU, banking and frame pacing ship with every project.",
        [
            new RetroPlatformVersion("c64u-firmware", "Ultimate firmware 3.12 or newer", [
                new RetroHardwareSpec(
                    PlatformFamily.UltimateU64, "Commodore 64 Ultimate / Ultimate 64", "MOS 6510 compatible, 1 to 48 MHz", 64,
                    "VIC-II 320x200, 16 fixed colors, 8 hardware sprites; REU up to 16 MB",
                    new GraphicsProfile(320, 200, 4, PaletteModel.Fixed, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
                    CanBuildAndRun: true,
                    Notes: "Builds with cc65 (-DC64U=1) and runs in VICE with a 16 MB REU (VICE does not emulate the turbo registers) or on the device through the REST API."),
                new RetroHardwareSpec(
                    PlatformFamily.UltimateElite2, "Ultimate 64 Elite-II", "MOS 6510 compatible, 1 to 64 MHz", 64,
                    "VIC-II 320x200, 16 fixed colors, 8 hardware sprites; REU up to 16 MB",
                    new GraphicsProfile(320, 200, 4, PaletteModel.Fixed, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
                    CanBuildAndRun: true,
                    Notes: "As the U64 with the speed table of the Elite-II (top speed 64 MHz); the build defines U64_BOARD_ELITE2."),
                new RetroHardwareSpec(
                    PlatformFamily.UltimateStock, "Commodore 64 Ultimate at 1 MHz, no REU", "MOS 6510 compatible, 1 MHz", 64,
                    "VIC-II 320x200, 16 fixed colors, 8 hardware sprites",
                    new GraphicsProfile(320, 200, 4, PaletteModel.Fixed, HardwareSprites: true, TileWidth: 8, TileHeight: 8),
                    CanBuildAndRun: true,
                    Notes: "Behaves as a PAL C64 with the Ultimate's deployment: the compatible build of a game."),
            ]),
        ],
        CommodoreTemplates(),
        [RetroEditorIds.Palette, RetroEditorIds.Sprite, RetroEditorIds.Tile, RetroEditorIds.Level, RetroEditorIds.Map, RetroEditorIds.TextGameGraph]);

    /// <summary>Apple II family: the enhanced Apple IIe under ProDOS.</summary>
    public static DescribedRetroPlatform CreateAppleII() => new(
        "apple2",
        "Apple II / IIe",
        "Text-mode tools and Hi-Res games for the Apple II family under ProDOS, built with cc65.",
        [
            new RetroPlatformVersion("prodos-2.4", "ProDOS 2.4", [
                new RetroHardwareSpec(
                    "apple-iie", "Apple IIe (enhanced)", "WDC 65C02 1.02 MHz", 128,
                    "Hi-Res 280x192, 6 fixed colors, 80-column text",
                    new GraphicsProfile(280, 192, 3, PaletteModel.Fixed),
                    CanBuildAndRun: true,
                    Notes: "Builds with cc65, makes a ProDOS disk with AppleCommander and runs in AppleWin."),
                new RetroHardwareSpec(
                    Source.AppleGraphics.Enhanced128Id, "Apple IIe (enhanced), 128 KB + Language Card", "WDC 65C02 1.02 MHz", 128,
                    "Hi-Res 280x192, 6 fixed colors; Language Card code, auxiliary-memory data",
                    new GraphicsProfile(280, 192, 3, PaletteModel.Fixed),
                    CanBuildAndRun: true,
                    Notes: "Links the 65C02 cc65 target with a custom configuration: part of the program runs from Language Card bank 2 (GAME.LCX on the disk) " +
                           "and the auxiliary 64 KB is a data store, so Canyon Strike, Torchlight Crypt and graphical Watershed Councils fit. Runs in AppleWin."),
            ]),
            .. Source.AppleGraphics.CreateVersions(Source.AppleGraphics.CreateTargetProfiles()),
        ],
        [
            new RetroProjectTemplate("text-app", "Text application", "An 80-column text program.", RetroSoftwareType.Desktop),
            new RetroProjectTemplate("hires-game", "Hi-Res game", "A Hi-Res page-flipping game loop.", RetroSoftwareType.Game),
            new RetroProjectTemplate("portable-puzzle", "Switchboard puzzle", "A turn-based grid puzzle with portable C rules and a cc65 text backend.", RetroSoftwareType.Game),
            Source.PortableGameTemplate.Harbor,
            Source.PortableGameTemplate.Watershed,
            Source.PortableGameTemplate.Touchline,
            Source.PortableGameTemplate.Depot,
            Source.PortableGameTemplate.Hcm,
            .. Source.PortableGameTemplate.TableGames,
        ],
        [RetroEditorIds.Palette, RetroEditorIds.Tile, RetroEditorIds.Map, RetroEditorIds.TextGameGraph]);

    /// <summary>CP/M on the Z80, as in the Commodore 128's Z80 mode (CP/M 3); built with Z88DK.</summary>
    public static DescribedRetroPlatform CreateCpmZ80() => new(
        "cpm-z80",
        "CP/M (Z80)",
        "Text programs for CP/M on Z80 machines such as the Commodore 128 in Z80 mode, built with Z88DK.",
        [
            new RetroPlatformVersion("cpm-3", "CP/M 3.0 (Plus)", [
                new RetroHardwareSpec(
                    "c128-cpm", "Commodore 128 (Z80, CP/M 3)", "Zilog Z80 (Z80A 4 MHz)", 128,
                    "80-column text; ADM-31 console",
                    new GraphicsProfile(640, 200, 4, PaletteModel.Fixed),
                    CanBuildAndRun: true,
                    Notes: "Builds with Z88DK; supply a C128 CP/M system disk to run in VICE."),
            ]),
            .. Source.C128Graphics.CreateVersions(Source.C128Graphics.CreateTargetProfiles()),
        ],
        [
            new RetroProjectTemplate("hello", "Hello, CP/M", "A console program that prints to the terminal.", RetroSoftwareType.Desktop),
            new RetroProjectTemplate("portable-puzzle", "Switchboard puzzle", "A turn-based grid puzzle for the C128 CP/M console.", RetroSoftwareType.Game),
            Source.PortableGameTemplate.Harbor,
            Source.PortableGameTemplate.Watershed,
            Source.PortableGameTemplate.Touchline,
            Source.PortableGameTemplate.Depot,
            Source.PortableGameTemplate.Hcm,
            .. Source.PortableGameTemplate.TableGames,
        ],
        [RetroEditorIds.TextGameGraph]);
}
