using System.Text;
using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The LVGL form template of the classic Macintosh platform. The widget catalogue and the LVGL drawing code are shared
/// with DOS and the Amiga (<see cref="FreeRTOSx86WidgetCatalog"/>, <see cref="FreeRTOSx86GuiCodeGenerator"/>); the glue
/// is the QuickDraw driver in platforms/mac/runtime (mac_gui.c), which supplies <c>main()</c> and calls
/// <c>form_create()</c>. 1-bit Macs (Plus, SE) build LVGL with <c>LV_COLOR_DEPTH 1</c>, colour Macs with RGB332.
/// </summary>
public static class MacLvglForm
{
    public const string TemplateId = "lvgl-form";

    /// <summary>The same form on the whole screen; the project records it as a form without a title bar.</summary>
    public const string FullScreenTemplateId = TemplateId + "+full";

    /// <summary>The form type name that marks a project as an LVGL form (the System 7 controls use "MainForm").</summary>
    public const string FormTypeName = "LvglForm";

    /// <summary>The name of the Retro68 application target the IDE builds.</summary>
    public const string AppName = "DesignerForm";

    public static DesignerWidgetRegistry CreateRegistry() => AmigaLvglForm.CreateRegistry();

    public static bool IsLvglProject(ClassicMacProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return project.PlatformId == ClassicMacProject.DefaultPlatformId && project.FormTypeName == FormTypeName;
    }

    /// <summary>True when the project file text describes an LVGL form (used to choose the widget registry before loading).</summary>
    public static bool IsLvglProjectJson(string json) =>
        ClassicMacProjectSerializer.PeekPlatformId(json) is var platform &&
        (platform == ClassicMacProject.DefaultPlatformId || LvglForms.Includes(platform)) &&
        json.Contains($"\"{FormTypeName}\"", StringComparison.Ordinal);

    /// <summary>The widget registry of a Mac project file: LVGL for LVGL forms, the System 7 controls otherwise.</summary>
    public static DesignerWidgetRegistry RegistryForProjectJson(string json) =>
        IsLvglProjectJson(json) ? CreateRegistry()
        : Gfxwin.GfxWinForm.IsGfxWinProjectJson(json) ? Gfxwin.GfxWinForm.CreateRegistry()
        : ClassicMacWidgetCatalog.CreateRegistry();

    /// <summary>The controls of the "LVGL form" template: a title, a button, a checkbox, a slider, a switch, a bar and a dropdown.</summary>
    public static IReadOnlyList<DesignerControl> CreateSampleControls(DesignerWidgetRegistry registry) =>
    [
        registry.CreateControl("Title", "static-text", 16, 12, "LVGL on the Mac").WithGeometry(16, 12, 220, 22),
        registry.CreateControl("GoButton", "button", 16, 44, "Go").WithEvent("OnClick", "OnGoClick"),
        registry.CreateControl("Agree", "checkbox", 16, 90, "Check me"),
        registry.CreateControl("Level", "lvgl-slider", 16, 126, "50"),
        registry.CreateControl("Power", "lvgl-switch", 16, 160, "Power"),
        registry.CreateControl("Load", "lvgl-bar", 16, 196, "60"),
        registry.CreateControl("Choice", "lvgl-dropdown", 200, 44, "One"),
    ];

    public static MacTemplateOutput CreateProject(string projectName, MacTargetProfile profile, bool fullScreen = false)
    {
        var registry = CreateRegistry();
        var project = new ClassicMacProject(
            projectName, profile.Id, projectName,
            CreateSampleControls(registry).ToList(),
            FormTypeName, null, new MacFormProperties { ShowTitleBar = !fullScreen, HasCloseBox = !fullScreen },
            null, ClassicMacProject.DefaultPlatformId);
        return new MacTemplateOutput(project, new Dictionary<string, string>());
    }

    /// <summary>One of the <see cref="LvglExamples"/>, in a window.</summary>
    public static MacTemplateOutput CreateExample(string templateId, string projectName, MacTargetProfile profile)
    {
        var output = CreateProject(projectName, profile);
        var controls = LvglExamples.Controls(templateId, CreateRegistry()).ToList();
        var project = new ClassicMacProject(
            projectName, profile.Id, projectName, controls, FormTypeName, null, output.Project.FormProperties,
            null, ClassicMacProject.DefaultPlatformId);
        return new MacTemplateOutput(project, new Dictionary<string, string>
        {
            [LvglExamples.SourceFile] = LvglExamples.Source(templateId),
        });
    }

    /// <summary>Writes <c>form.c</c> and the Retro68 <c>CMakeLists.txt</c>; returns the names of the files that changed.</summary>
    public static IReadOnlyList<string> WriteSources(ClassicMacProject project, string sourceDirectory)
    {
        ArgumentNullException.ThrowIfNull(project);
        Directory.CreateDirectory(sourceDirectory);
        var profile = MacTargetProfiles.All.Single(item => item.Id == project.TargetProfileId);
        var written = new List<string>();
        var form = AmigaLvglForm.GenerateForm(profile, project.Controls.ToArray(), CreateRegistry());
        if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(sourceDirectory, "form.c"), form))
        {
            written.Add("form.c");
        }

        if (MacProjectSourceWriter.WriteIfChanged(
                Path.Combine(sourceDirectory, "CMakeLists.txt"),
                CreateCMakeLists(profile, AppName, fullScreen: project.FormProperties?.ShowTitleBar == false)))
        {
            written.Add("CMakeLists.txt");
        }

        return written;
    }

    /// <summary>The Retro68 build: every .c file of the project, LVGL itself and the QuickDraw driver.</summary>
    public static string CreateCMakeLists(MacTargetProfile profile, string appName, bool fullScreen = false)
    {
        var depth = profile.ColorDepthBits == 1 ? 1 : 8;
        return $$"""
            cmake_minimum_required(VERSION 3.13)
            project({{appName}} C)
            # CLASSICMAC_RUNTIME_DIR (platforms/mac/runtime) and LVGL_DIR (LVGL 8.3) are passed by scripts/wsl/build-hello-mac.sh
            if(NOT CLASSICMAC_RUNTIME_DIR OR NOT LVGL_DIR)
                message(FATAL_ERROR "Set CLASSICMAC_RUNTIME_DIR and LVGL_DIR (the IDE build scripts do this).")
            endif()
            include("${CLASSICMAC_RUNTIME_DIR}/lvgl_mac.cmake")
            classicmac_lvgl_sources(LVGL_SOURCES)
            file(GLOB APP_SOURCES CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/*.c")
            {{MacProjectSourceWriter.SkipLegacyFormSources}}
            add_application({{appName}} ${APP_SOURCES} ${LVGL_SOURCES} "${CLASSICMAC_RUNTIME_DIR}/lvgl_size.r")
            target_compile_definitions({{appName}} PRIVATE LV_CONF_INCLUDE_SIMPLE LV_LVGL_H_INCLUDE_SIMPLE LV_COLOR_DEPTH={{depth}}{{(fullScreen ? " CS_GUI_FULLSCREEN" : "")}})
            target_include_directories({{appName}} PRIVATE "${CLASSICMAC_RUNTIME_DIR}" "${CLASSICMAC_RUNTIME_DIR}/../../lvgl" "${LVGL_DIR}" "${LVGL_DIR}/src")
            target_compile_options({{appName}} PRIVATE -w -Os -ffunction-sections)
            set_target_properties({{appName}} PROPERTIES
                LINK_FLAGS "-Wl,-gc-sections -Wl,--mac-single"
            )
            """;
    }
}
