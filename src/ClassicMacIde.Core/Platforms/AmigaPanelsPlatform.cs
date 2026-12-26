using System.Text;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Platforms;

/// <summary>
/// Amiga Panels, the window system of MS-DOS Panels on the Amiga (<c>platforms/amiga/panels</c>). The build compiles the
/// desktop and writes a bootable floppy that starts straight into it; the project holds the settings the machine starts
/// with. See docs/amiga-panels.md.
/// </summary>
public sealed class AmigaPanelsPlatform : IDesignerPlatform
{
    public const string PlatformId = "amiga-desktop";
    public const string A500ProfileId = "amiga-panels-a500";
    public const string A1200ProfileId = "amiga-panels-a1200";
    public const string DesktopTemplateId = "amiga-desktop";

    /// <summary>The settings file of the project, copied to the floppy as <c>DWM.CFG</c>.</summary>
    public const string SettingsFile = "assets/config/panels.cfg";

    public string Id => PlatformId;

    public string DisplayName => "Amiga Panels";

    public string Description =>
        "The Panels desktop on an Amiga 500 or 1200: windows, a menu bar, a Task Manager and a Control Panel. The build " +
        "writes a floppy that boots into it, run in WinUAE.";

    public string? KernelLayer => null;

    public string SourceFolderName => "src";

    public IReadOnlyList<string> SupportedEditors { get; } = [];

    public IReadOnlyList<MacTargetProfile> TargetProfiles => Profiles;

    public static IReadOnlyList<MacTargetProfile> Profiles { get; } = Array.AsReadOnly(new[]
    {
        new MacTargetProfile(A500ProfileId, "Amiga Panels: A500, Kickstart 1.3, 1 MB", MacArchitecture.M68k, 640, 256,
            DisplayColorMode.Color, 4, TargetVerificationState.Candidate, graphicsBackendId: "ocs", isFullScreen: true)
        { PlatformId = PlatformId },
        new MacTargetProfile(A1200ProfileId, "Amiga Panels: A1200, Kickstart 3.1, AGA", MacArchitecture.M68k, 640, 256,
            DisplayColorMode.Color, 8, TargetVerificationState.Candidate, graphicsBackendId: "aga", isFullScreen: true)
        { PlatformId = PlatformId },
    });

    public IReadOnlyList<RetroPlatformVersion> Versions { get; } =
    [
        new RetroPlatformVersion("amiga-panels", "Amiga Panels on Kickstart 1.3 and later",
        [
            Hardware(Profiles[0], 1024, "Motorola 68000", "640x256, 16 colours (OCS)", 4),
            Hardware(Profiles[1], 2048, "Motorola 68EC020", "640x256, 256 colours (AGA)", 8),
        ]),
    ];

    private static RetroHardwareSpec Hardware(MacTargetProfile profile, int memory, string cpu, string screen, int depth) =>
        new(profile.Id, profile.DisplayName, cpu, memory, screen,
            new GraphicsProfile(profile.ScreenWidth, profile.ScreenHeight, depth, PaletteModel.Clut, HardwareSprites: false),
            CanBuildAndRun: true);

    public IReadOnlyList<RetroSoftwareType> GetSoftwareTypes(RetroHardwareSpec hardware) => [RetroSoftwareType.Desktop];

    public IReadOnlyList<RetroProjectTemplate> GetTemplates(
        RetroPlatformVersion version, RetroHardwareSpec hardware, RetroSoftwareType softwareType) =>
        softwareType != RetroSoftwareType.Desktop
            ? []
            :
            [
                new RetroProjectTemplate(DesktopTemplateId, "Desktop that boots from floppy",
                    "Task Manager, Control Panel, Clock and Calculator on a floppy that starts straight into the desktop, " +
                    "with settings that are known to work.",
                    RetroSoftwareType.Desktop),
            ];

    public DesignerWidgetRegistry CreateWidgetRegistry() => new([]);

    public DesignerNonVisualComponentRegistry CreateComponentRegistry() => new([]);

    public MacTemplateOutput CreateProject(string templateId, string projectName, MacTargetProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (templateId != DesktopTemplateId)
        {
            throw new ArgumentException($"Unknown Amiga Panels template '{templateId}'.", nameof(templateId));
        }

        var files = new Dictionary<string, string>
        {
            [SettingsFile] = DefaultSettings,
            ["src/README.md"] =
                "Amiga Panels is built from platforms/amiga/panels. This project chooses the machine (the target profile) " +
                $"and the settings it starts with: {SettingsFile}.\n",
        };
        var project = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null,
            new MacFormProperties { ShowTitleBar = false }, null, PlatformId);
        return new MacTemplateOutput(project, files);
    }

    /// <summary>The known-good settings: 24 hour clock, sound on, dotted background, non-interlaced.</summary>
    public const string DefaultSettings = "clock12=0\nsound=1\npattern=1\nscheme=0\nvideo=hires\n";

    public IReadOnlyList<string> WriteGeneratedSources(ClassicMacProject project, string projectDirectory) => [];

    /// <summary>The bootable floppy: the program, a startup script that runs it, and the project's settings.</summary>
    public static byte[] CreateFloppy(byte[] program, string projectDirectory)
    {
        ArgumentNullException.ThrowIfNull(program);
        var settingsPath = Path.Combine(projectDirectory, SettingsFile);
        var settings = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : DefaultSettings;
        return AmigaBootMedia.CreateBootDisk("Panels", new Dictionary<string, byte[]>
        {
            ["Panels"] = program,
            ["DWM.CFG"] = Encoding.Latin1.GetBytes(settings.ReplaceLineEndings("\n")),
            ["s/Startup-Sequence"] = Encoding.ASCII.GetBytes(AmigaBootMedia.StartupSequence("Panels", "SYS")),
        });
    }

    /// <summary>The WSL step that runs <c>platforms/amiga/panels/build.sh</c>, which leaves <c>Panels</c> in the output folder.</summary>
    public static ToolCommand CreateBuild(AmigaGccToolchain compiler, string repositoryRoot, string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(compiler);
        var script = Path.Combine(repositoryRoot, "platforms", "amiga", "panels", "build.sh");
        return new ToolCommand("wsl.exe",
            ["-e", "bash", "-lc",
                $"export AMIGA_GCC_PREFIX={compiler.WslPrefix} && mkdir -p \"$(wslpath '{outputDirectory}')\" && " +
                $"bash \"$(wslpath '{script}')\" \"$(wslpath '{outputDirectory}')\""],
            repositoryRoot);
    }
}
