using System.Text;
using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The LVGL form on the Atari ST / STE and the Acorn machines. The designer, widget catalogue and LVGL drawing code are
/// the ones of the other LVGL platforms; the C side is <c>platforms/lvgl</c> (<c>cs_gui.h</c>): one driver for the whole
/// screen per platform and one for a native window (GEM, Wimp) on <c>desk.h</c>. A form project is marked by
/// <see cref="MacLvglForm.FormTypeName"/>; the window edition additionally carries the <c>desk.h</c> implementation.
/// </summary>
public static class LvglForms
{
    public const string TemplateId = AmigaLvglForm.TemplateId;
    public const string WindowTemplateId = TemplateId + DesktopEditions.Suffix;

    /// <summary>The platforms of this module (the Macintosh, DOS and Amiga editions have their own glue).</summary>
    public static bool Includes(string? platformId) => platformId == AtariSt.Id || AcornComputers.Includes(platformId);

    /// <summary>The machines that can hold LVGL: all Atari ST models and every Acorn machine with more than 1 MB.</summary>
    public static bool Supports(string? platformId, string? hardwareId) =>
        Includes(platformId) && hardwareId != AcornComputers.A3000;

    public static bool Handles(string templateId) =>
        templateId is TemplateId or WindowTemplateId || LvglExamples.Handles(templateId);

    public static DesignerWidgetRegistry CreateRegistry() => AmigaLvglForm.CreateRegistry();

    internal static IEnumerable<RetroProjectTemplate> Templates(string platformId, string hardwareId)
    {
        if (!Supports(platformId, hardwareId)) return [];
        var desktop = platformId == AtariSt.Id ? "GEM" : "Wimp";
        var screen = platformId == AtariSt.Id && AtariSt.IsMono(hardwareId) ? "the 640 x 400 monochrome screen, black and white"
            : "the whole screen";
        return
        [
            new(TemplateId, "LVGL form", $"An LVGL form designed with the widget toolbar, on {screen}.", RetroSoftwareType.Desktop),
            new(WindowTemplateId, $"LVGL form ({desktop} window)",
                $"An LVGL form designed with the widget toolbar, in a {desktop} window with a File > Quit menu.", RetroSoftwareType.Desktop),
            .. LvglExamples.Templates(),
        ];
    }

    /// <summary>The controls of a new form: they fit every screen size, including the 320 x 176 window of the ST.</summary>
    public static IReadOnlyList<DesignerControl> CreateSampleControls(DesignerWidgetRegistry registry) =>
    [
        registry.CreateControl("Title", "static-text", 16, 8, "LVGL form").WithGeometry(16, 8, 200, 20),
        registry.CreateControl("GoButton", "button", 16, 34, "Go").WithEvent("OnClick", "OnGoClick"),
        registry.CreateControl("Agree", "checkbox", 16, 74, "Check me"),
        registry.CreateControl("Level", "lvgl-slider", 16, 108, "50"),
        registry.CreateControl("Power", "lvgl-switch", 16, 136, "Power"),
        registry.CreateControl("Load", "lvgl-bar", 160, 136, "60"),
    ];

    internal static MacTemplateOutput CreateProject(string platformId, string templateId, string projectName, MacTargetProfile profile)
    {
        var registry = CreateRegistry();
        // The profiles are full-screen ones: no window decorations in the form's own properties (the window edition's
        // window belongs to the desktop).
        var form = new MacFormProperties
        {
            ShowTitleBar = false, CenterOnScreen = true, Movable = false, Resizable = false, HasCloseBox = false, HasZoomBox = false,
            Width = profile.ScreenWidth, Height = profile.ScreenHeight,
        };
        var project = new ClassicMacProject(
            projectName, profile.Id, projectName,
            (LvglExamples.Handles(templateId) ? LvglExamples.Controls(templateId, registry) : CreateSampleControls(registry)).ToList(),
            MacLvglForm.FormTypeName, null, form, null, platformId);
        var files = new Dictionary<string, string>();
        if (LvglExamples.Handles(templateId))
        {
            files[LvglExamples.SourceFile] = LvglExamples.Source(templateId);
        }

        if (templateId == WindowTemplateId || LvglExamples.Handles(templateId))
        {
            DesktopEditions.AddLibrary(platformId, files);
            files.Remove("riscos_font.h");
            if (AcornComputers.Includes(platformId))
            {
                foreach (var (name, content) in AcornComputers.RuntimeFiles(screen: true, wimp: true)) files[name] = content;
            }
        }
        else if (platformId == AtariSt.Id)
        {
            files["st_system.h"] = Assets.EditorAssetExport.RuntimeFile("st_system.h");
        }
        else
        {
            foreach (var (name, content) in AcornComputers.RuntimeFiles(screen: true)) files[name] = content;
        }

        return new MacTemplateOutput(project, files);
    }

    /// <summary>
    /// Writes <c>src/form.c</c>. The Acorn compiler has no weak symbols, so there the default click handlers go into
    /// <c>src/form_stubs.c</c>, which holds only those no other source defines.
    /// </summary>
    internal static IReadOnlyList<string> WriteSources(ClassicMacProject project, MacTargetProfile profile, string sourceDirectory)
    {
        var registry = CreateRegistry();
        var weak = !AcornComputers.Includes(project.PlatformId);
        var written = new List<string>();
        var controls = project.Controls.ToArray();
        var form = AmigaLvglForm.GenerateForm(profile, controls, registry, weak);
        if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(sourceDirectory, "form.c"), form)) written.Add("form.c");
        if (weak) return written;

        var others = Directory.EnumerateFiles(sourceDirectory, "*.c")
            .Where(path => Path.GetFileName(path) is not ("form.c" or StubsFile))
            .Select(File.ReadAllText)
            .ToArray();
        bool Defined(string name) => others.Any(text =>
            System.Text.RegularExpressions.Regex.IsMatch(text, @"\bvoid\s+" + name + @"\s*\(\s*(void)?\s*\)\s*\{"));
        var stubs = new StringBuilder("/* Generated by ClassicStudio: empty click handlers for those you have not written. */\n");
        foreach (var handler in FreeRTOSx86GuiCodeGenerator.GetClickHandlers(controls).Append("form_ready"))
        {
            if (!Defined(handler)) stubs.Append("void ").Append(handler).Append("(void) {}\n");
        }

        if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(sourceDirectory, StubsFile), stubs.ToString())) written.Add(StubsFile);
        return written;
    }

    private const string StubsFile = "form_stubs.c";

    /// <summary>The folder of the shared drivers inside a checkout.</summary>
    public static string RuntimeDirectory(string repositoryRoot) => Path.Combine(repositoryRoot, "platforms", "lvgl");

    /// <summary>The LVGL sources of a checkout (the copy the DOS platform vendors).</summary>
    public static string LvglDirectory(string repositoryRoot) =>
        Path.Combine(repositoryRoot, "platforms", "dos", "runtime", "third_party", "lvgl-v8.3");

    /// <summary>Every LVGL source file that is compiled (the GPU back ends of other chips are not).</summary>
    public static IReadOnlyList<string> LvglSources(string repositoryRoot)
    {
        var source = Path.Combine(LvglDirectory(repositoryRoot), "src");
        string[] unused = ["sdl", "swm341_dma2d", "stm32_dma2d", "nxp", "arm2d", "renesas"];
        return Directory.EnumerateFiles(source, "*.c", SearchOption.AllDirectories)
            .Where(path => !unused.Any(name => path.Contains(
                Path.DirectorySeparatorChar + "draw" + Path.DirectorySeparatorChar + name + Path.DirectorySeparatorChar,
                StringComparison.Ordinal)))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// The driver sources of a project: the window driver when the project carries a desk.h implementation, else the
    /// full-screen driver of the platform; the theme; and the default <c>main()</c> unless the project has its own.
    /// </summary>
    public static IReadOnlyList<string> DriverSources(string platformId, IReadOnlyList<string> projectSources, string repositoryRoot)
    {
        var runtime = RuntimeDirectory(repositoryRoot);
        var window = projectSources.Any(path => Path.GetFileName(path).StartsWith("desk_", StringComparison.OrdinalIgnoreCase));
        var driver = window ? "cs_gui_desk.c" : platformId == AtariSt.Id ? "cs_gui_st.c" : "cs_gui_riscos.c";
        var files = new List<string> { Path.Combine(runtime, driver), Path.Combine(runtime, "cs_gui_theme.c") };
        if (platformId != AtariSt.Id) files.Add(Path.Combine(runtime, "cs_gui_arm.c"));
        // A definition of main (not a declaration such as riscos_libc.c's) keeps the program's own loop.
        if (!projectSources.Any(path => File.Exists(path) &&
                System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"\bint\s+main\s*\([^;)]*\)\s*\{")))
        {
            files.Add(Path.Combine(runtime, "cs_gui_main.c"));
        }

        return files;
    }

    /// <summary>The canvas of the window driver: the designer's screen, less the room menu and title bars need.</summary>
    public static (int Width, int Height) WindowSize(string platformId, string profileId) => platformId != AtariSt.Id
        ? (320, 256)
        : AtariSt.IsMono(profileId) ? (640, 360) : (320, 176);
}
