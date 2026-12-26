using System.Text;
using ClassicMacIde.Core.Platforms.Source.Petwin;
using ClassicMacIde.Core.Platforms.Source.Gfxwin;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// A platform whose projects are plain C source (no widget designer yet): Commodore 64, Commodore 128 CP/M,
/// Apple II and Amiga. It wraps the wizard metadata of a <see cref="DescribedRetroPlatform"/> and adds target
/// profiles plus new-project templates, so the wizard can create a project and the shell can build and run it.
/// </summary>
public sealed class SourceRetroPlatform : IDesignerPlatform
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private readonly DescribedRetroPlatform _meta;
    private readonly Func<string, string, string> _mainSource;
    private readonly ISourceFormSupport? _form;
    private readonly bool _lvgl;

    public SourceRetroPlatform(
        DescribedRetroPlatform meta,
        IReadOnlyList<MacTargetProfile> profiles,
        Func<string, string, string> mainSource,
        ISourceFormSupport? form = null,
        bool lvgl = false)
    {
        _meta = meta;
        _form = form;
        TargetProfiles = profiles;
        _mainSource = mainSource;
        _lvgl = lvgl;
    }

    public string Id => _meta.Id;

    public string DisplayName => _meta.DisplayName;

    public string Description => _meta.Description;

    public string? KernelLayer => _meta.KernelLayer;

    public IReadOnlyList<RetroPlatformVersion> Versions => _meta.Versions;

    public IReadOnlyList<string> SupportedEditors => _meta.SupportedEditors;

    public IReadOnlyList<MacTargetProfile> TargetProfiles { get; }

    public string SourceFolderName => "src";

    public IReadOnlyList<RetroSoftwareType> GetSoftwareTypes(RetroHardwareSpec hardware)
    {
        var types = _meta.GetSoftwareTypes(hardware);
        // The games are appended by the described platform, not listed in it: a platform whose own list holds only
        // programs (NES, Master System, Game Gear, Lynx) must still offer the Game type.
        return !types.Contains(RetroSoftwareType.Game) && PortableGameTemplate.GraphicsTemplatesFor(Id, hardware.Id).Count > 0
            ? [.. types, RetroSoftwareType.Game]
            : types;
    }

    public IReadOnlyList<RetroProjectTemplate> GetTemplates(
        RetroPlatformVersion version, RetroHardwareSpec hardware, RetroSoftwareType softwareType)
    {
        var templates = _meta.GetTemplates(version, hardware, softwareType)
            .Where(template => _form?.OffersTemplate(template.Id, hardware.Id) ?? true)
            .Where(template => RetroMachines.Offers(Id, hardware.Id, template.Id))
            .Where(template => Id != Nes.Id || Nes.Offers(template.Id))
            .Where(template => !Sega.Includes(Id) || Sega.Offers(Id, template.Id))
            .Where(template => Id != MegaDrive.Id || MegaDrive.Offers(template.Id))
            // The Game Boy has its own editions of a few games; the shared catalog's other games are not offered.
            .Where(template => Id != GameBoy.Id || GameBoy.Offers(template.Id))
            .Where(template => Id != Lynx.Id || Lynx.Offers(template.Id))
            // The MOD tracker draws its own 640-wide hires screen: offered for the two machines, not for single display modes.
            .Where(template => template.Id != Sound.ModTrackerProject.TemplateId || hardware.Id is "amiga-500" or "amiga-1200")
            // The Atari, Spectrum and VIC-20 offer only the games that work on the selected machine.
            .Where(template => !ClassicComputers.Includes(Id) || template.SoftwareType != RetroSoftwareType.Game ||
                ClassicComputers.Offers(Id, template.Id, hardware.Id))
            .Concat(Apps.WordProcessorTemplate.For(Id, hardware, softwareType))
            .Concat(AmigaWorkbench.IsWorkbench(hardware.Id) ? [] : Basic.BasicTemplates.For(Id, hardware.Id, softwareType))
            .Where(template => !AmigaWorkbench.IsWorkbench(hardware.Id) || AmigaWorkbench.Offers(template.Id))
            .Where(template => !AmigaWorkbench.IsHires(hardware.Id) || AmigaWorkbench.OffersHires(template.Id))
            .Where(template => template.Id != SplitScreenProject.TemplateId || SplitScreenProject.Offers(hardware.Id)).ToArray();
        if (softwareType == RetroSoftwareType.Desktop && ((Apps.SpreadsheetApp.AppliesTo(Id) && (Id != Msx.Id || Msx.IsDisk(hardware.Id))) || RetroMachines.Spreadsheet(Id, hardware.Id)))
        {
            templates = [.. templates, Apps.SpreadsheetApp.Template(Id)];
        }

        // Desktop-window editions (GEM, Wimp) of the games and applications offered above.
        templates = [.. templates, .. DesktopEditions.Variants(Id, hardware.Id, templates, softwareType)];

        if (softwareType == RetroSoftwareType.Desktop)
        {
            templates = [.. templates, .. LvglForms.Templates(Id, hardware.Id)];
        }

        if (DualScreenEditions.IsDual(hardware.Id))
        {
            // The dual screen profiles offer the programs that have a dual screen edition and nothing else.
            return templates.Where(template => DualScreenEditions.Offers(template.Id)).ToArray();
        }

        if (softwareType == RetroSoftwareType.Game && hardware.Id is PlatformFamily.UltimateU64 or PlatformFamily.UltimateElite2 &&
            templates.Any(template => template.Id == PortableGameTemplate.MarsId + PortableGameTemplate.GraphicsSuffix))
        {
            templates = [.. templates, MarsProjectAssets.LargeTemplate];
        }

        if (hardware.Id == AcornComputers.RiscPcHires)
        {
            // Games with native art, and the two applications as tasks of the (high-resolution) Wimp desktop.
            return templates.Where(template => softwareType == RetroSoftwareType.Game
                ? !DesktopEditions.IsWindowed(template.Id) && HiResEditions.OffersGame(template.Id)
                : DesktopEditions.IsWindowed(template.Id)).ToArray();
        }

        return _lvgl && softwareType == RetroSoftwareType.Desktop && !AmigaWorkbench.IsHires(hardware.Id)
            ? [.. templates, new RetroProjectTemplate(
                AmigaLvglForm.TemplateId, "LVGL form",
                AmigaWorkbench.IsWorkbench(hardware.Id)
                    ? "An LVGL form designed with the widget toolbar, in a Workbench window."
                    : "An LVGL window designed with the widget toolbar (OCS/ECS 32 colours, AGA 256 colours).",
                RetroSoftwareType.Desktop),
                // The full-screen driver needs Kickstart 2.0, which the Amiga 500 profile does not boot.
                .. hardware.Id == "amiga-500" ? [] : LvglExamples.Templates()]
            : templates;
    }

    public DesignerWidgetRegistry CreateWidgetRegistry() =>
        _lvgl ? AmigaLvglForm.CreateRegistry() : _form?.CreateRegistry() ?? new([]);

    public DesignerNonVisualComponentRegistry CreateComponentRegistry() => new([]);

    public MacTemplateOutput CreateProject(string templateId, string projectName, MacTargetProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var large = templateId == MarsProjectAssets.LargeTemplateId;
        var output = CreateEdition(large ? PortableGameTemplate.MarsId + PortableGameTemplate.GraphicsSuffix : templateId, projectName, profile);
        if (large)
        {
            var edition = output.SourceFiles.ToDictionary(file => file.Key, file => file.Value);
            MarsProjectAssets.MakeLarge(edition);
            return output with { SourceFiles = edition };
        }

        if (!DualScreenEditions.IsDual(profile.Id))
        {
            return output;
        }

        // The wizard only offers the templates with a dual screen edition; any other builds as on the plain C128.
        if (!DualScreenEditions.Offers(templateId))
        {
            return output;
        }

        var files = output.SourceFiles.ToDictionary(file => file.Key, file => file.Value);
        DualScreenEditions.Add(files, templateId, profile.Id);
        return output with { SourceFiles = files };
    }

    private MacTemplateOutput CreateEdition(string templateId, string projectName, MacTargetProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.PlatformId != Id)
        {
            throw new ArgumentException($"Profile '{profile.Id}' does not belong to platform '{Id}'.", nameof(profile));
        }

        if (LvglForms.Includes(Id) && LvglForms.Handles(templateId))
        {
            if (!LvglForms.Supports(Id, profile.Id))
            {
                throw new NotSupportedException($"'{profile.DisplayName}' has too little memory for LVGL.");
            }

            return LvglForms.CreateProject(Id, templateId, projectName, profile);
        }

        if (DesktopEditions.Supports(Id) && DesktopEditions.IsWindowed(templateId))
        {
            return DesktopEditions.Create(this, templateId, projectName, profile);
        }

        if (Basic.BasicTemplates.Handles(templateId))
        {
            return Basic.BasicTemplates.Create(Id, templateId, projectName, profile);
        }

        if (Apps.WordProcessorTemplate.Handles(templateId))
        {
            return Apps.WordProcessorTemplate.Create(Id, templateId, projectName, profile);
        }

        var form = new MacFormProperties
        {
            ShowTitleBar = false,
            CenterOnScreen = true,
            Movable = false,
            Resizable = false,
            HasCloseBox = false,
            HasZoomBox = false,
            Width = profile.ScreenWidth,
            Height = profile.ScreenHeight,
        };
        if (Apps.SpreadsheetApp.IsSpreadsheet(templateId))
        {
            var sheet = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null, form, null, Id);
            var sheetFiles = Apps.SpreadsheetApp.SourceFiles(Id, profile);
            foreach (var (fileName, content) in RetroMachines.Runtime(Id))
            {
                sheetFiles[fileName] = content;
            }

            return new MacTemplateOutput(sheet, sheetFiles);
        }

        if (Sound.SidTrackerProject.Supports(Id) && templateId == Sound.SidTrackerProject.TemplateId)
        {
            // A sound project: the tracker and its player only. The song data is generated with the other sources.
            var tracker = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null, form, null, Id);
            return new MacTemplateOutput(tracker, Sound.SidTrackerProject.SourceFiles());
        }

        if (Sound.ModTrackerProject.Supports(Id) && templateId == Sound.ModTrackerProject.TemplateId)
        {
            var player = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null, form, null, Id);
            return new MacTemplateOutput(player, Sound.ModTrackerProject.SourceFiles());
        }

        if (Id == GameBoy.Id)
        {
            var cartridge = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null, form, null, Id);
            return new MacTemplateOutput(cartridge, templateId == GameBoy.TextTemplateId
                ? new Dictionary<string, string> { ["main.c"] = GameBoy.Main(templateId, projectName) }
                : GameBoy.GameFiles(templateId, profile.Id));
        }

        if (Id == MegaDrive.Id && templateId == MegaDriveSgdk.TemplateId)
        {
            var sgdk = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null, form, null, Id);
            return new MacTemplateOutput(sgdk, MegaDriveSgdk.Files());
        }

        if (PlatformFamily.Base(Id) == "c64" && templateId == SplitScreenProject.TemplateId)
        {
            var split = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null, form, null, Id);
            return new MacTemplateOutput(split, SplitScreenProject.Files());
        }

        var controls = _form?.CreateTemplateControls(templateId, profile) ?? [];
        if (_lvgl && (templateId == AmigaLvglForm.TemplateId || LvglExamples.Handles(templateId)))
        {
            // The form is generated into src/form.c and the runtime supplies main(): no main.c.
            var registry = AmigaLvglForm.CreateRegistry();
            var formProject = new ClassicMacProject(
                projectName, profile.Id, projectName,
                (LvglExamples.Handles(templateId) ? LvglExamples.Controls(templateId, registry) : AmigaLvglForm.CreateSampleControls(registry)).ToList(),
                "MainForm", null, form, null, Id);
            var formFiles = AmigaWorkbench.IsWorkbench(profile.Id)
                ? AmigaWorkbench.Library().ToDictionary(file => file.Name, file => file.Content)
                : new Dictionary<string, string>();
            if (LvglExamples.Handles(templateId)) formFiles[LvglExamples.SourceFile] = LvglExamples.Source(templateId);
            return new MacTemplateOutput(formProject, formFiles);
        }

        var project = new ClassicMacProject(
            projectName, profile.Id, projectName, controls,
            templateId == GfxWinForm.TemplateId ? GfxWinForm.FormTypeName : "MainForm", null, form, null, Id);
        var gameBackend = PortableGameTemplate.IsGraphics(templateId)
            ? PortableGameTemplate.GraphicsBackend(Id)
            : Id switch
        {
            "c64" or "c64u" or "apple2" => "retro_game_cc65.c",
            "cpm-z80" => "retro_game_cpm.c",
            "amiga" => "retro_game_amiga.c",
            "atari-st" => "retro_game_atarist.c",
            "atari8" => "retro_game_atari.c",
            "zx-spectrum" => "retro_game_spectrum.c",
            "vic20" => "retro_game_vic20.c",
            AcornComputers.ArchimedesId or AcornComputers.RiscPcId => "retro_game_riscos.c",
            Msx.Id => "retro_game_msx.c",
            _ => RetroMachines.Find(Id)?.TextBackend,
        };
        var sourceFiles = PortableGameTemplate.IsGame(templateId) && gameBackend is not null
            ? PortableGameTemplate.ReadSourceFiles(gameBackend, templateId, profile.Id)
            : new Dictionary<string, string>(_form?.CreateTemplateFiles(templateId) ?? new Dictionary<string, string>())
            {
                ["main.c"] = _mainSource(templateId, projectName),
            };
        if (AmigaWorkbench.IsWorkbench(profile.Id))
        {
            AmigaWorkbench.ConvertGame(sourceFiles, profile.Id, templateId);
        }

        if (Id == Msx.Id && !PortableGameTemplate.IsGame(templateId))
        {
            foreach (var (fileName, content) in PortableGameTemplate.MsxTextRuntime())
            {
                sourceFiles[fileName] = content;
            }
        }

        if (Id == RetroMachines.SorcererId && !PortableGameTemplate.IsGame(templateId))
        {
            foreach (var (fileName, content) in PortableGameTemplate.Resources("sorcerer_screen.h"))
            {
                sourceFiles[fileName] = content;
            }

            RetroMachines.AddSorcererGlyphs(sourceFiles);
        }

        if (Id == Nes.Id && !PortableGameTemplate.IsGame(templateId))
        {
            NesProject.AddRuntime(sourceFiles);
        }

        if (Sega.Includes(Id) && !PortableGameTemplate.IsGame(templateId))
        {
            SegaProject.AddRuntime(sourceFiles, Id);
        }

        if (Id == Lynx.Id && !PortableGameTemplate.IsGame(templateId))
        {
            LynxProject.AddRuntime(sourceFiles);
        }

        if (Id == MegaDrive.Id && !PortableGameTemplate.IsGame(templateId))
        {
            MegaDriveProject.AddRuntime(sourceFiles);
        }

        if (Id == "apple2" && AppleGraphics.Is128K(profile.Id) && PortableGameTemplate.IsGraphics(templateId))
        {
            // The auxiliary-memory store of the 128 KB profile (retro_aux.h) ships with the game for the program to use.
            using var aux = typeof(SourceRetroPlatform).Assembly.GetManifestResourceStream("ClassicMacIde.Games.retro_aux.h")!;
            using var reader = new StreamReader(aux);
            sourceFiles["retro_aux.h"] = reader.ReadToEnd();
        }

        if (profile.Id == AcornComputers.RiscPcHires && PortableGameTemplate.IsGraphics(templateId))
        {
            HiResEditions.ConvertRiscOsGame(sourceFiles, templateId);
        }

        if (Id == AtariSt.Id)
        {
            AtariSt.AddRuntime(sourceFiles, templateId);
        }

        if (AcornComputers.Includes(Id) && !PortableGameTemplate.IsGame(templateId))
        {
            foreach (var (fileName, content) in AcornComputers.RuntimeFiles(wimp: templateId == AcornComputers.HelloWindowTemplateId))
            {
                sourceFiles[fileName] = content;
            }
        }

        foreach (var (fileName, content) in RetroMachines.Runtime(Id))
        {
            sourceFiles[fileName] = content;
        }

        if (Id == PlatformFamily.UltimateId)
        {
            // The runtime modules of the Ultimate (turbo, REU, banking, overlays, frame pacing) are part of the project.
            foreach (var (fileName, content) in UltimateRuntime.Files())
            {
                sourceFiles[fileName] = content;
            }
        }

        return new MacTemplateOutput(project, sourceFiles);
    }

    /// <summary>Source projects have no generated code; only a missing <c>main.c</c> is created.</summary>
    public IReadOnlyList<string> WriteGeneratedSources(ClassicMacProject project, string projectDirectory)
    {
        ArgumentNullException.ThrowIfNull(project);
        var directory = Path.Combine(projectDirectory, SourceFolderName);
        Directory.CreateDirectory(directory);
        if (project.Language == ClassicMacProject.BasicLanguage)
        {
            // The BASIC sources are the user's; the C they become is made in build/ when the project is built.
            return [];
        }

        if (LvglForms.Includes(Id) && project.FormTypeName == MacLvglForm.FormTypeName)
        {
            var target = TargetProfiles.FirstOrDefault(item => item.Id == project.TargetProfileId) ?? TargetProfiles[0];
            return LvglForms.WriteSources(project, target, directory);
        }

        if (_lvgl && project.Controls.Count > 0)
        {
            var lvglProfile = TargetProfiles.FirstOrDefault(item => item.Id == project.TargetProfileId) ?? TargetProfiles[0];
            var lvglForm = AmigaLvglForm.GenerateForm(lvglProfile, project.Controls.ToArray(), CreateWidgetRegistry());
            return MacProjectSourceWriter.WriteIfChanged(Path.Combine(directory, "form.c"), lvglForm) ? ["form.c"] : [];
        }

        if (Id == GameBoy.Id)
        {
            var generated = new List<string>(GameBoy.Refresh(projectDirectory, SourceFolderName));
            var source = Path.Combine(directory, "main.c");
            if (!File.Exists(source))
            {
                File.WriteAllText(source, LicenseHeader.Apply(source, _mainSource("hello", project.Name)), Utf8NoBom);
                generated.Add("main.c");
            }

            return generated;
        }

        if (Id == MegaDrive.Id && MegaDriveSgdk.IsProject(projectDirectory, SourceFolderName))
        {
            return MegaDriveSgdk.Refresh(projectDirectory, SourceFolderName);
        }

        var written = new List<string>(WorkshopGameAssets.Refresh(projectDirectory, SourceFolderName, RetroMachines.Includes(Id) ? "cpm-z80" : PlatformFamily.Base(Id)));
        written.AddRange(Sound.SidTrackerProject.Refresh(projectDirectory, SourceFolderName, Id));
        written.AddRange(Sound.ModTrackerProject.Refresh(projectDirectory, SourceFolderName, Id));
        written.AddRange(MarsProjectAssets.Refresh(projectDirectory, SourceFolderName));
        written.AddRange(SplitScreenProject.Refresh(projectDirectory, SourceFolderName));
        if (RetroMachines.Find(Id) is { } machine)
        {
            written.AddRange(RetroMachineAssets.Refresh(projectDirectory, SourceFolderName, machine));
        }

        written.AddRange(MonoGameArt.Refresh(projectDirectory, SourceFolderName));
        written.AddRange(MonoGameArt.RefreshHires(projectDirectory, SourceFolderName));
        written.AddRange(Assets.LevelProjectAssets.Refresh(projectDirectory, SourceFolderName, PlatformFamily.Base(Id)));
        written.AddRange(ClassicGameAssets.Refresh(projectDirectory, SourceFolderName, Id));
        written.AddRange(FlightGameAssets.Refresh(projectDirectory, SourceFolderName, Id));
        if (_form is not null && _form.AppliesTo(project, directory) &&
            TargetProfiles.FirstOrDefault(item => item.Id == project.TargetProfileId) is { } formProfile)
        {
            written.AddRange(_form.WriteSources(project, formProfile, directory));
        }

        var main = Path.Combine(directory, "main.c");
        if (!File.Exists(main))
        {
            File.WriteAllText(main, LicenseHeader.Apply(main, _mainSource("hello", project.Name)), Utf8NoBom);
            written.Add("main.c");
        }

        return written;
    }

    private static MacTargetProfile Profile(
        string id, string name, MacArchitecture architecture, int width, int height,
        DisplayColorMode color, int depth, string platformId) =>
        new(id, name, architecture, width, height, color, depth, TargetVerificationState.Candidate,
            graphicsBackendId: "text", isFullScreen: true) { PlatformId = platformId };

    /// <summary>The target profiles of every source platform (used by the profile catalog).</summary>
    public static IReadOnlyList<MacTargetProfile> AllProfiles { get; } =
        Array.AsReadOnly(
            new[] { CreateCommodore64(), CreateCommodore64Ultimate(), CreateAppleII(), CreateAmiga(), CreateCpmZ80(),
                    ClassicComputers.CreateAtari8(), ClassicComputers.CreateSpectrum(), ClassicComputers.CreateVic20(), AtariSt.CreatePlatform(),
                    AcornComputers.CreateArchimedes(), AcornComputers.CreateRiscPc(), Msx.Create(), Nes.Create(), GameBoy.Create(), Sega.CreateMasterSystem(), Sega.CreateGameGear(), Lynx.Create(), MegaDrive.Create() }
                .Concat(RetroMachines.All.Select(RetroMachines.Create))
                .SelectMany(platform => platform.TargetProfiles).ToArray());

    public static SourceRetroPlatform CreateCommodore64() => new(
        DescribedRetroPlatform.CreateCommodore64(),
        [
            Profile("c64-pal", "Commodore 64 (PAL) — VIC-II 320 × 200", MacArchitecture.Mos6502, 320, 200, DisplayColorMode.Color, 4, "c64"),
            .. C64Graphics.CreateTargetProfiles(),
            .. C128Native.CreateTargetProfiles(),
        ],
        SourceTemplates.Commodore64,
        new Gfxwin.C64FormSupport());

    public static SourceRetroPlatform CreateCommodore64Ultimate() => new(
        DescribedRetroPlatform.CreateCommodore64Ultimate(),
        [
            Profile(PlatformFamily.UltimateU64, "Commodore 64 Ultimate / Ultimate 64 (1 to 48 MHz, REU)", MacArchitecture.Mos6502, 320, 200, DisplayColorMode.Color, 4, PlatformFamily.UltimateId),
            Profile(PlatformFamily.UltimateElite2, "Ultimate 64 Elite-II (1 to 64 MHz, REU)", MacArchitecture.Mos6502, 320, 200, DisplayColorMode.Color, 4, PlatformFamily.UltimateId),
            Profile(PlatformFamily.UltimateStock, "Commodore 64 Ultimate at 1 MHz, no REU", MacArchitecture.Mos6502, 320, 200, DisplayColorMode.Color, 4, PlatformFamily.UltimateId),
        ],
        SourceTemplates.Commodore64,
        new Gfxwin.C64FormSupport());

    public static SourceRetroPlatform CreateAppleII() => new(
        DescribedRetroPlatform.CreateAppleII(),
        [
            Profile("apple-iie", "Apple IIe (enhanced) — Hi-Res 280 × 192", MacArchitecture.Mos6502, 280, 192, DisplayColorMode.Color, 3, "apple2"),
            Profile(AppleGraphics.Enhanced128Id, "Apple IIe (enhanced), 128 KB + Language Card — Hi-Res 280 × 192", MacArchitecture.Mos6502, 280, 192, DisplayColorMode.Color, 3, "apple2"),
            .. AppleGraphics.CreateTargetProfiles(),
        ],
        SourceTemplates.AppleII);

    public static SourceRetroPlatform CreateAmiga() => new(
        DescribedRetroPlatform.CreateAmiga(),
        [
            Profile("amiga-500", "Amiga 500 (OCS) — 320 × 256", MacArchitecture.M68k, 320, 256, DisplayColorMode.Color, 5, "amiga"),
            Profile("amiga-1200", "Amiga 1200 (AGA) — 320 × 256", MacArchitecture.M68k, 320, 256, DisplayColorMode.Color, 8, "amiga"),
            Profile(AmigaWorkbench.A500, "Amiga 500 (OCS) — Workbench window", MacArchitecture.M68k, 640, 256, DisplayColorMode.Color, 2, "amiga"),
            Profile(AmigaWorkbench.A1200, "Amiga 1200 (AGA) — Workbench window", MacArchitecture.M68k, 640, 256, DisplayColorMode.Color, 8, "amiga"),
            Profile(AmigaWorkbench.A1200Hires, "Amiga 1200 (AGA) — Workbench window, high resolution", MacArchitecture.M68k, 640, 512, DisplayColorMode.Color, 8, "amiga"),
            .. AmigaGraphics.CreateTargetProfiles(),
        ],
        SourceTemplates.Amiga,
        lvgl: true);

    public static SourceRetroPlatform CreateCpmZ80() => new(
        DescribedRetroPlatform.CreateCpmZ80(),
        [
            Profile("c128-cpm", "Commodore 128 (Z80, CP/M 3) — 80-column text", MacArchitecture.Z80, 640, 200, DisplayColorMode.Color, 4, "cpm-z80"),
            .. C128Graphics.CreateTargetProfiles(),
        ],
        SourceTemplates.Cpm);
}
