using System.Text;

namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>
/// The MS-DOS platform module: graphical applications built on FreeRTOS and LVGL, compiled with
/// Open Watcom. It comes from the owner's x86Studio project; the widget catalog, code generator and
/// display preview are used unchanged.
/// </summary>
public sealed class DosRetroPlatform : IDesignerPlatform
{
    public const string PlatformId = "dos-x86";

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public string Id => PlatformId;

    public string DisplayName => "MS-DOS (FreeRTOS + LVGL)";

    public string Description =>
        "Graphical DOS applications for 8088-class PCs and later, running as a FreeRTOS task with LVGL, " +
        "built with Open Watcom and run in DOSBox-X or PCem.";

    public string? KernelLayer => "FreeRTOS";

    public string SourceFolderName => "generated";

    public IReadOnlyList<string> SupportedEditors { get; } = [RetroEditorIds.Designer];

    public IReadOnlyList<MacTargetProfile> TargetProfiles => FreeRTOSx86TargetProfiles.Hardware;

    public IReadOnlyList<RetroPlatformVersion> Versions { get; } = CreateVersions();

    public DesignerWidgetRegistry CreateWidgetRegistry() => FreeRTOSx86WidgetCatalog.CreateRegistry();

    public DesignerNonVisualComponentRegistry CreateComponentRegistry() =>
        new(Array.Empty<DesignerNonVisualComponentDefinition>());

    public IReadOnlyList<RetroSoftwareType> GetSoftwareTypes(RetroHardwareSpec hardware)
    {
        ArgumentNullException.ThrowIfNull(hardware);
        return hardware.CanBuildAndRun || Source.PortableGameTemplate.GraphicsAvailable(PlatformId, hardware.Id)
            ? [RetroSoftwareType.Desktop, RetroSoftwareType.Game]
            : [RetroSoftwareType.Desktop];
    }

    private static RetroProjectTemplate RidgefallTemplate => new(Source.RidgefallProject.TemplateId, "Ridgefall",
        "A first person shooter in a bump mapped landscape of water, hills and mountains. Its maps are terrain assets.", RetroSoftwareType.Game);

    public IReadOnlyList<RetroProjectTemplate> GetTemplates(
        RetroPlatformVersion version, RetroHardwareSpec hardware, RetroSoftwareType softwareType)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(hardware);
        if (softwareType == RetroSoftwareType.Game)
        {
            // Graphical variants follow the selected card: VGA mode 13h, CGA 320 or 640, Hercules.
            var graphics = Source.PortableGameTemplate.GraphicsTemplatesFor(PlatformId, hardware.Id);
            if (Source.HiResEditions.IsHiRes(hardware.Id))
                return [.. graphics.Where(template => Source.HiResEditions.OffersGame(template.Id))];
            return hardware.CanBuildAndRun
                ? [new RetroProjectTemplate("portable-puzzle", "Switchboard puzzle",
                    "A turn-based grid puzzle with native Hercules or CGA graphics.", RetroSoftwareType.Game),
                    Source.PortableGameTemplate.Harbor, Source.PortableGameTemplate.Watershed, Source.PortableGameTemplate.Touchline, Source.PortableGameTemplate.Depot,
                    Source.PortableGameTemplate.Hcm, Source.PortableGameTemplate.CryptDelve, Source.PortableGameTemplate.PongDuel, .. Source.WorkshopGameAssets.TextTemplates, .. Source.PortableGameTemplate.TableGames, .. graphics, .. Source.RidgefallProject.Supports(PlatformId, hardware.Id) ? new[] { RidgefallTemplate } : []]
                : graphics;
        }
        if (softwareType == RetroSoftwareType.Desktop && Source.HiResEditions.IsHiRes(hardware.Id))
        {
            // Programs that use the whole 640 x 480 screen (or the text screen) themselves.
            return [Source.Apps.SpreadsheetApp.Template(PlatformId),
                .. Source.Apps.WordProcessorTemplate.For(PlatformId, hardware, softwareType)
                    .Where(template => template.Id == Source.Apps.WordProcessorTemplate.TextTemplateId)];
        }

        return softwareType == RetroSoftwareType.Desktop
            ? [
                .. SpreadsheetOffered(hardware.Id) ? [Source.Apps.SpreadsheetApp.Template(PlatformId)] : Array.Empty<RetroProjectTemplate>(),
                new RetroProjectTemplate(
                    "blank", "Blank screen",
                    "An empty full-screen LVGL screen. Add widgets in the designer.", RetroSoftwareType.Desktop),
                new RetroProjectTemplate(
                    "hello", "Hello, DOS",
                    "A title and a button whose OnClick handler you fill in. Shows the generated task and user_events.c.",
                    RetroSoftwareType.Desktop),
                new RetroProjectTemplate(
                    Sound.DosTrackerProject.TemplateId, "Music tutorial: DOS tracker (sound project)",
                    "A music project: a player for the PC's sound cards and an on-screen tracker on the 80 column text screen. " +
                    "The song is edited in the Sound tab.", RetroSoftwareType.Desktop),
                .. Source.Apps.WordProcessorTemplate.For(PlatformId, hardware, softwareType),
                .. Basic.BasicTemplates.For(PlatformId, hardware.Id, softwareType),
                // The examples need a display with a FreeRTOS driver: a design-only card gets no generated code.
                .. FreeRTOSx86TargetProfiles.All.Any(item => item.Id == hardware.Id) ? Source.LvglExamples.Templates() : [],
            ]
            : [];
    }

    public MacTemplateOutput CreateProject(string templateId, string projectName, MacTargetProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.PlatformId != PlatformId)
        {
            throw new ArgumentException($"Profile '{profile.Id}' is not a DOS profile.", nameof(profile));
        }

        if (Basic.BasicTemplates.Handles(templateId))
        {
            return Basic.BasicTemplates.Create(PlatformId, templateId, projectName, profile);
        }

        if (Source.Apps.SpreadsheetApp.IsSpreadsheet(templateId))
        {
            if (!SpreadsheetOffered(profile.Id))
            {
                throw new ArgumentException($"The spreadsheet needs a VGA display, not '{profile.Id}'.", nameof(profile));
            }

            var sheet = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null,
                new MacFormProperties { ShowTitleBar = false }, null, PlatformId);
            return new MacTemplateOutput(sheet, Source.Apps.SpreadsheetApp.SourceFiles(PlatformId));
        }

        if (templateId == Source.RidgefallProject.TemplateId)
        {
            var shooter = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null,
                new MacFormProperties { ShowTitleBar = false }, null, PlatformId);
            return new MacTemplateOutput(shooter, Source.RidgefallProject.SourceFiles());
        }

        if (templateId == Sound.DosTrackerProject.TemplateId)
        {
            var player = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null,
                new MacFormProperties { ShowTitleBar = false }, null, PlatformId);
            return new MacTemplateOutput(player, Sound.DosTrackerProject.SourceFiles());
        }

        if (Source.Apps.WordProcessorTemplate.Handles(templateId))
        {
            return Source.Apps.WordProcessorTemplate.Create(PlatformId, templateId, projectName, profile);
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
        var widgets = CreateWidgetRegistry();
        if (Source.LvglExamples.Handles(templateId))
        {
            var example = new ClassicMacProject(projectName, profile.Id, projectName,
                Source.LvglExamples.Controls(templateId, widgets).ToList(), "MainForm", null, form, null, PlatformId);
            // On DOS the generated task calls user_app_init() and user_app_poll() instead of form_ready().
            return new MacTemplateOutput(example, new Dictionary<string, string>
            {
                ["user_events.c"] = "#include \"user_events.h\"\n" + Source.LvglExamples.Source(templateId) +
                    "\nvoid user_app_init(void) { form_ready(); }\nvoid user_app_poll(void) {}\n",
            });
        }

        var controls = new List<DesignerControl>();
        if (templateId == "hello")
        {
            controls.Add(widgets.CreateControl("Title", "static-text", 24, 24, "HELLO FROM DOS"));
            controls.Add(widgets.CreateControl("GoButton", "button", 24, 64, "GO")
                .WithEvent("OnClick", "OnGoClick"));
        }
        else if (templateId != "blank" && (!Source.PortableGameTemplate.IsGame(templateId) ||
                 !(profile.BuildSupported || Source.PortableGameTemplate.IsGraphics(templateId))))
        {
            throw new ArgumentException($"Unknown template '{templateId}'.", nameof(templateId));
        }

        var project = new ClassicMacProject(
            projectName, profile.Id, projectName, controls, "MainForm", null, form, null, PlatformId);
        var files = Source.PortableGameTemplate.IsGame(templateId)
            ? Source.PortableGameTemplate.ReadSourceFiles(
                Source.PortableGameTemplate.IsGraphics(templateId)
                    ? Source.PortableGameTemplate.GraphicsBackend(PlatformId, profile.Id)
                      ?? throw new ArgumentException($"'{profile.Id}' has no graphics backend.", nameof(profile))
                    : "retro_game_dos.c",
                templateId,
                // The flight games have a native Hercules edition, so their assets depend on the selected card.
                Source.FlightGameAssets.Handles(Source.PortableGameTemplate.BaseId(templateId)) ? profile.Id : null)
            : new Dictionary<string, string>();
        if (Source.HiResEditions.IsHiRes(profile.Id) && Source.PortableGameTemplate.IsGraphics(templateId))
        {
            if (!Source.HiResEditions.OffersGame(templateId))
                throw new ArgumentException($"'{templateId}' has no 640 x 480 edition.", nameof(templateId));
            Source.HiResEditions.ConvertDosGame(files, templateId);
        }

        return new MacTemplateOutput(project, files);
    }

    /// <summary>The spreadsheet is a native 640x480 VGA application: it is offered for the 386 VGA display.</summary>
    private static bool SpreadsheetOffered(string profileId) =>
        profileId is "dos-80386-vga" or Source.HiResEditions.DosVga;

    public IReadOnlyList<string> WriteGeneratedSources(ClassicMacProject project, string projectDirectory)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        var sourceFolder = GameWorkspace.ResolveSourceFolder(projectDirectory, SourceFolderName);
        var directory = Path.Combine(projectDirectory, sourceFolder);
        if (project.Language == ClassicMacProject.BasicLanguage)
        {
            return [];
        }

        if (File.Exists(Path.Combine(directory, Source.RidgefallProject.EngineFile)))
        {
            return Source.RidgefallProject.Refresh(projectDirectory, sourceFolder);
        }

        if (GameWorkspace.IsGameProject(projectDirectory, sourceFolder))
            return [.. Source.WorkshopGameAssets.Refresh(projectDirectory, sourceFolder, PlatformId),
                .. Source.MarsProjectAssets.Refresh(projectDirectory, sourceFolder),
                .. Source.MonoGameArt.Refresh(projectDirectory, sourceFolder),
                .. Source.MonoGameArt.RefreshHires(projectDirectory, sourceFolder),
                .. Assets.LevelProjectAssets.Refresh(projectDirectory, sourceFolder, PlatformId),
                .. Source.FlightGameAssets.Refresh(projectDirectory, sourceFolder, PlatformId)];
        if (Sound.DosTrackerProject.IsSoundProject(directory))
        {
            return Sound.DosTrackerProject.Refresh(projectDirectory, sourceFolder, PlatformId);
        }

        if (File.Exists(Path.Combine(directory, "ss_dos.c")) || File.Exists(Path.Combine(directory, "wp_dos_text.c")))
        {
            return [];
        }

        var profile = FreeRTOSx86TargetProfiles.Hardware.FirstOrDefault(item => item.Id == project.TargetProfileId) ??
            throw new ArgumentException($"'{project.TargetProfileId}' is not a DOS target profile.", nameof(project));
        if (!FreeRTOSx86TargetProfiles.All.Contains(profile))
        {
            // A PCem card/mode without a FreeRTOS display driver yet: design only, no generated code.
            return [];
        }

        var generated = FreeRTOSx86GuiCodeGenerator.Generate(profile, project.Controls.ToArray(), CreateWidgetRegistry());
        Directory.CreateDirectory(directory);
        var written = new List<string>();
        foreach (var (name, content) in new[]
        {
            ("gui_task.c", generated.TaskSource),
            ("gui_task.h", generated.TaskHeader),
            ("user_events.h", generated.UserEventsHeader),
            ("lvgl_widget_config.h", generated.LvglWidgetConfiguration),
            ("lvgl_widget_sources.txt",
                string.Join('\n', generated.WidgetSourcePaths.Select(path => path.Replace('/', Path.DirectorySeparatorChar))) + "\n"),
        })
        {
            if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(directory, name), content))
            {
                written.Add(name);
            }
        }

        var userEvents = Path.Combine(directory, "user_events.c");
        if (!File.Exists(userEvents))
        {
            File.WriteAllText(userEvents, LicenseHeader.Apply(userEvents, generated.UserEventsSource), Utf8NoBom);
            written.Add("user_events.c");
        }

        return written;
    }

    private static IReadOnlyList<RetroPlatformVersion> CreateVersions()
    {
        RetroHardwareSpec Spec(MacTargetProfile profile, string cpu, int memoryKilobytes, bool sprites) => new(
            profile.Id,
            profile.DisplayName,
            cpu,
            memoryKilobytes,
            $"{profile.ScreenWidth}x{profile.ScreenHeight}, {profile.ColorDepthBits}-bit {profile.GraphicsBackendId}",
            new GraphicsProfile(
                profile.ScreenWidth, profile.ScreenHeight, profile.ColorDepthBits,
                profile.ColorMode == DisplayColorMode.Monochrome ? PaletteModel.Fixed : profile.ColorDepthBits >= 16 ? PaletteModel.Rgb : PaletteModel.Clut,
                HardwareSprites: sprites),
            CanBuildAndRun: profile.BuildSupported,
            Notes: profile.BuildSupported
                ? null
                : "Design and code generation only; there is no runtime for this display yet.");

        var all = FreeRTOSx86TargetProfiles.All;
        var cardVersions = FreeRTOSx86TargetProfiles.Hardware.Except(all)
            .GroupBy(profile => PcemVideoCards.FamilyOf(profile.GraphicsBackendId))
            .OrderBy(group => group.Key)
            .Select(group => new RetroPlatformVersion(
                "dos-pcem-" + group.Key.ToString().ToLowerInvariant(),
                "PCem graphics cards: " + FamilyTitle(group.Key),
                group.Select(profile => Spec(
                    profile,
                    profile.Architecture == MacArchitecture.Intel8088 ? "Intel 8088/8086" : "Intel 80386 or newer",
                    profile.Architecture == MacArchitecture.Intel8088 ? 640 : 8192,
                    false)).ToArray()));
        return
        [
            new RetroPlatformVersion(
                "dos-8088",
                "MS-DOS 8088 (640 KB, 16-bit)",
                all.Where(profile => profile.Architecture == MacArchitecture.Intel8088)
                    .Select(profile => Spec(profile, "Intel 8088/8086", 640, false)).ToArray()),
            new RetroPlatformVersion(
                "dos-386",
                "MS-DOS 80386 (protected mode, planned)",
                all.Where(profile => profile.Architecture == MacArchitecture.Intel80386)
                    .Select(profile => Spec(profile, "Intel 80386", 4096, false)).ToArray()),
            .. cardVersions,
        ];
    }

    private static string FamilyTitle(PcemCardFamily family) => family switch
    {
        PcemCardFamily.Mda => "MDA text",
        PcemCardFamily.Hercules => "Hercules and InColor",
        PcemCardFamily.Cga => "CGA and compatibles",
        PcemCardFamily.Ega => "EGA",
        PcemCardFamily.Vga => "VGA",
        PcemCardFamily.Svga => "SVGA (ISA)",
        PcemCardFamily.Accelerated => "accelerated SVGA (VLB/PCI)",
        PcemCardFamily.ThreeD => "3D accelerators",
        _ => "professional and unusual adapters",
    };
}
