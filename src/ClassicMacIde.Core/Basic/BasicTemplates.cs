using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.Core.Basic;

/// <summary>
/// The new-project templates of RetroBASIC, and the C program on the same console library (what BASIC has, C
/// programs have too).
/// </summary>
public static class BasicTemplates
{
    public const string ProgramId = "basic-program";
    public const string AdventureId = "basic-adventure";
    public const string WindowId = "basic-window";
    public const string CConsoleId = "c-console";
    public const string GraphicsId = "basic-graphics";

    public static bool Handles(string templateId) => templateId is ProgramId or AdventureId or WindowId or CConsoleId or GraphicsId;

    /// <summary>The templates of a platform's hardware profile; none where RetroBASIC does not build.</summary>
    public static IReadOnlyList<RetroProjectTemplate> For(string platformId, string hardwareId, RetroSoftwareType softwareType)
    {
        if (softwareType != RetroSoftwareType.Desktop || BasicTargets.Unsupported(platformId, hardwareId) is not null) return [];
        var templates = new List<RetroProjectTemplate>
        {
            new(ProgramId, "RetroBASIC program", "A text program in BASIC, translated to C and built with the machine's compiler.",
                RetroSoftwareType.Desktop),
            new(AdventureId, "RetroBASIC text adventure", "A small adventure in BASIC: rooms in DATA statements, typed commands.",
                RetroSoftwareType.Desktop),
            new(WindowId, "RetroBASIC window application",
                "A window with a menu, buttons, a list and a slider in BASIC: the desktop's window where the machine has one.",
                RetroSoftwareType.Desktop),
        };
        if (BasicTargets.HasGraphics(platformId, hardwareId))
        {
            templates.Add(new(GraphicsId, "RetroBASIC graphics and split screen",
                "Hi-res lines, boxes and circles with a text panel below the picture for PRINT and INPUT.", RetroSoftwareType.Desktop));
        }

        // The window library does not fit in the memory of these two.
        if (platformId is "bbc" or "vic20") templates.RemoveAll(template => template.Id == WindowId);
        // The DOS build script of C projects builds the FreeRTOS GUI, so the console program is for the other platforms.
        if (platformId != "dos-x86")
        {
            templates.Add(new(CConsoleId, "C program on retro_console",
                "A portable text program in C with the console and random number libraries of RetroBASIC.", RetroSoftwareType.Desktop));
        }

        return templates;
    }

    public static MacTemplateOutput Create(string platformId, string templateId, string projectName, MacTargetProfile profile)
    {
        if (BasicTargets.Unsupported(platformId, profile.Id) is { } reason) throw new ArgumentException(reason, nameof(profile));
        var target = BasicTargets.For(platformId, profile.Id);
        var basic = templateId != CConsoleId;
        var project = new ClassicMacProject(projectName, profile.Id, projectName, [], "MainForm", null,
            new MacFormProperties { ShowTitleBar = false }, null, platformId)
        {
            Language = basic ? ClassicMacProject.BasicLanguage : ClassicMacProject.CLanguage,
        };
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        if (basic)
        {
            var source = templateId switch { AdventureId => "adventure.bas", WindowId => "window.bas", GraphicsId => "graphics.bas", _ => "program.bas" };
            files["main.bas"] = Read(source).Replace("{name}", Printable(projectName));
        }
        else
        {
            files["main.c"] = Read("console.c").Replace("{name}", Printable(projectName));
            var units = new List<string>
            {
                "retro_console.h", "retro_console_hw.h", "retro_console.c", "retro_console_input.c", "retro_console_time.c",
                "retro_console_" + BasicBuild.ConsoleBackend(target.Backend) + ".c", "retro_random.h", "retro_random.c",
            };
            foreach (var unit in units) files[unit] = BasicBuild.ReadRuntimeFile(unit);
            foreach (var (name, content) in BasicBuild.BackendFiles(target.Backend)) files[name] = content;
            foreach (var (name, content) in BasicBuild.DesktopFiles(target.Backend)) files[name] = content;
        }

        return new MacTemplateOutput(project, files);
    }

    private static string Printable(string name) =>
        new(name.Where(c => c is >= ' ' and <= '~' && c is not '"' and not '\\').Take(30).ToArray());

    private static string Read(string name)
    {
        using var stream = typeof(BasicTemplates).Assembly.GetManifestResourceStream("ClassicMacIde.Basic.Templates." + name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
