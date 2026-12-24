using ClassicMacIde.Core.Platforms.Source.Petwin;

namespace ClassicMacIde.Core.Platforms.Source.Gfxwin;

/// <summary>The "Graphical form (gfxwin)" template: a GEOS-like pixel-graphics form for the C64 and C128.</summary>
public static class GfxWinForm
{
    public const string TemplateId = "gfxwin-form";

    /// <summary>The form type name that marks a C64/C128 project as a gfxwin form (the petwin forms use "MainForm").</summary>
    public const string FormTypeName = "GfxWinForm";

    public static DesignerWidgetRegistry CreateRegistry() => GfxWinWidgetCatalog.CreateRegistry();

    public static bool IsGfxWinProject(ClassicMacProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return PlatformFamily.Base(project.PlatformId) == "c64" && project.FormTypeName == FormTypeName;
    }

    /// <summary>True when the project file text describes a gfxwin form (used to choose the widget registry before loading).</summary>
    public static bool IsGfxWinProjectJson(string json) =>
        PlatformFamily.Base(ClassicMacProjectSerializer.PeekPlatformId(json) ?? "") == "c64" &&
        json.Contains($"\"{FormTypeName}\"", StringComparison.Ordinal);

    /// <summary>The controls of the sample form: menu bar, status line, desktop icons and a Settings window using every common widget.</summary>
    public static IReadOnlyList<DesignerControl> CreateSampleControls(MacTargetProfile profile)
    {
        var registry = CreateRegistry();
        var screenWidth = GfxWinGeometry.ScreenWidthOf(profile);
        var left = screenWidth == 320 ? 56 : 192;
        const int Top = 24;

        DesignerControl At(string id, string type, int x, int y, int w, int h, string? text = null) =>
            registry.CreateControl(id, type, x, y, text).WithGeometry(x, y, w, h);

        return
        [
            At("Menu", GfxWinWidgetCatalog.MenuBar, 0, 0, screenWidth, 16)
                .WithProperty("items", "File=New,Open,Quit\nHelp=About")
                .WithEvent("OnSelect", "OnMenuSelect"),
            At("Status", GfxWinWidgetCatalog.Status, 0, 192, screenWidth, 8, "F1 = menu, cursor keys, RETURN"),
            At("DiskIcon", GfxWinWidgetCatalog.Icon, 8, 32, 40, 32, "Disk").WithProperty("icon", "2").WithEvent("OnClick", "OnDiskClick"),
            At("TrashIcon", GfxWinWidgetCatalog.Icon, 8, 80, 40, 32, "Trash").WithProperty("icon", "3"),
            At("Main", GfxWinWidgetCatalog.Window, left, Top, 256, 168, "Settings"),
            At("NameLabel", GfxWinWidgetCatalog.Label, left + 16, Top + 28, 48, 8, "Name:"),
            At("NameInput", GfxWinWidgetCatalog.Input, left + 72, Top + 24, 168, 16, "C64 USER").WithProperty("maxLength", "17"),
            At("Options", GfxWinWidgetCatalog.Panel, left + 8, Top + 44, 112, 76, "Options"),
            At("SoundCheck", GfxWinWidgetCatalog.Checkbox, left + 16, Top + 56, 96, 16, "Sound").WithProperty("checked", "true"),
            At("PalRadio", GfxWinWidgetCatalog.Radio, left + 16, Top + 76, 48, 16, "PAL").WithProperty("checked", "true"),
            At("NtscRadio", GfxWinWidgetCatalog.Radio, left + 64, Top + 76, 48, 16, "NTSC"),
            At("SpeedDrop", GfxWinWidgetCatalog.Dropdown, left + 16, Top + 96, 96, 16)
                .WithProperty("items", "Slow\nNormal\nFast").WithProperty("selected", "1"),
            At("ColorList", GfxWinWidgetCatalog.List, left + 128, Top + 48, 112, 72)
                .WithProperty("items", "Blue\nGreen\nRed\nYellow\nWhite\nBlack\nCyan\nOrange"),
            At("Volume", GfxWinWidgetCatalog.Slider, left + 16, Top + 124, 112, 16)
                .WithProperty("value", "8").WithProperty("maximum", "15")
                .WithEvent("OnChange", "OnVolumeChange"),
            At("Load", GfxWinWidgetCatalog.Progress, left + 136, Top + 124, 104, 16).WithProperty("value", "53"),
            At("OkButton", GfxWinWidgetCatalog.Button, left + 32, Top + 144, 72, 16, "OK")
                .WithEvent("OnClick", "OnOkClick"),
            At("QuitButton", GfxWinWidgetCatalog.Button, left + 152, Top + 144, 72, 16, "Quit")
                .WithEvent("OnClick", "OnQuitClick"),
        ];
    }

    public const string SampleUserEvents = """
        #include "gfxwin_form.h"
        #include "user_events.h"

        /* Your code for the form. The designer binds widget events to the handlers below. */

        void user_app_init(void)
        {
        }

        void user_app_poll(void)
        {
        }

        void user_app_shutdown(void)
        {
        }

        void OnMenuSelect(void)
        {
            if (gw_menu_index == 0 && gw_item_index == 2) {
                gw_quit();
            } else if (gw_menu_index == 1) {
                gw_msgbox("About", "gfxwin graphical form\nbuilt in the designer");
            }
        }

        void OnDiskClick(void)
        {
            gw_msgbox("Disk", "The disk icon was opened.");
        }

        void OnVolumeChange(void)
        {
            /* The progress bar follows the slider (0..15 -> 0..100). */
            gw_set_value(&gwf_Load, gw_get_value(&gwf_Volume) * 100 / 15);
        }

        void OnOkClick(void)
        {
            gw_msgbox("Settings", "Settings saved.");
        }

        void OnQuitClick(void)
        {
            if (gw_confirm("Quit", "Leave the form?")) {
                gw_quit();
            }
        }
        """;

    public const string MainSource = """
        /* {0} - a gfxwin pixel-graphics form. The form is drawn by the designer (gfxwin_form.c);
           put your code in user_events.c. */
        #include "gfxwin_form.h"

        int main(void)
        {
            gfxwin_form_run();
            return 0;
        }
        """;
}

/// <summary>gfxwin form support: generated sources for C64 / C128 projects whose form type is <see cref="GfxWinForm.FormTypeName"/>.</summary>
public sealed class GfxWinFormSupport : ISourceFormSupport
{
    public DesignerWidgetRegistry CreateRegistry() => GfxWinForm.CreateRegistry();

    public IReadOnlyList<DesignerControl> CreateTemplateControls(string templateId, MacTargetProfile profile) =>
        templateId == GfxWinForm.TemplateId ? GfxWinForm.CreateSampleControls(profile) : [];

    public IReadOnlyDictionary<string, string> CreateTemplateFiles(string templateId) =>
        templateId == GfxWinForm.TemplateId
            ? new Dictionary<string, string> { ["user_events.c"] = GfxWinForm.SampleUserEvents }
            : new Dictionary<string, string>();

    public bool AppliesTo(ClassicMacProject project, string directory) =>
        project.FormTypeName == GfxWinForm.FormTypeName;

    public IReadOnlyList<string> WriteSources(ClassicMacProject project, MacTargetProfile profile, string directory)
    {
        var generated = GfxWinCodeGenerator.Generate(profile, project.Controls.ToArray(), CreateRegistry());
        Directory.CreateDirectory(directory);
        var written = new List<string>();
        foreach (var name in GfxWinRuntime.FileNames)
        {
            if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(directory, name), GfxWinRuntime.Read(name)))
            {
                written.Add(name);
            }
        }

        foreach (var (name, content) in new[]
        {
            ("gfxwin_cfg.h", generated.ConfigHeader),
            ("gfxwin_form.c", generated.FormSource),
            ("gfxwin_form.h", generated.FormHeader),
            ("user_events.h", generated.UserEventsHeader),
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
            File.WriteAllText(userEvents, generated.UserEventsSource, new System.Text.UTF8Encoding(false));
            written.Add("user_events.c");
        }
        else
        {
            FormSupportFiles.AppendMissingHandlers(userEvents, generated.Handlers);
        }

        return written;
    }
}

/// <summary>Shared helper of the form supports.</summary>
internal static class FormSupportFiles
{
    /// <summary>Adds an empty handler to <c>user_events.c</c> for every bound handler it does not define yet.</summary>
    public static void AppendMissingHandlers(string path, IReadOnlyList<string> handlers)
    {
        var source = File.ReadAllText(path);
        var added = new System.Text.StringBuilder();
        foreach (var handler in handlers)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(source, $@"\b{System.Text.RegularExpressions.Regex.Escape(handler)}\s*\("))
            {
                added.AppendLine().AppendLine($"void {handler}(void)").AppendLine("{").AppendLine("    /* Add application-specific action here. */").AppendLine("}");
            }
        }

        if (added.Length > 0)
        {
            File.WriteAllText(path, source.TrimEnd() + Environment.NewLine + added, new System.Text.UTF8Encoding(false));
        }
    }
}

/// <summary>
/// The Commodore 64 platform's form support: petwin text forms on the text profiles, gfxwin graphical forms on every
/// profile (the form type of the project decides which generator runs).
/// </summary>
public sealed class C64FormSupport : ISourceFormSupport
{
    private readonly PetwinFormSupport _petwin = new();
    private readonly GfxWinFormSupport _gfxwin = new();

    public DesignerWidgetRegistry CreateRegistry() => _petwin.CreateRegistry();

    public IReadOnlyList<DesignerControl> CreateTemplateControls(string templateId, MacTargetProfile profile) =>
        templateId == GfxWinForm.TemplateId ? _gfxwin.CreateTemplateControls(templateId, profile) : _petwin.CreateTemplateControls(templateId, profile);

    public IReadOnlyDictionary<string, string> CreateTemplateFiles(string templateId) =>
        templateId == GfxWinForm.TemplateId ? _gfxwin.CreateTemplateFiles(templateId) : _petwin.CreateTemplateFiles(templateId);

    public bool AppliesTo(ClassicMacProject project, string directory) =>
        project.FormTypeName == GfxWinForm.FormTypeName ? _gfxwin.AppliesTo(project, directory) : _petwin.AppliesTo(project, directory);

    public IReadOnlyList<string> WriteSources(ClassicMacProject project, MacTargetProfile profile, string directory) =>
        project.FormTypeName == GfxWinForm.FormTypeName
            ? _gfxwin.WriteSources(project, profile, directory)
            : _petwin.WriteSources(project, profile, directory);

    public bool OffersTemplate(string templateId, string profileId) =>
        templateId == Sound.SidTrackerProject.TemplateId
            ? profileId == "c64-pal" || profileId.StartsWith("c64u-", StringComparison.Ordinal) || profileId.StartsWith("c128-native-", StringComparison.Ordinal)
            : templateId != PetwinFormSupport.FormTemplateId || SupportsPetwin(profileId);

    private static bool SupportsPetwin(string profileId) =>
        profileId == "c64-pal" || profileId.StartsWith("c64u-", StringComparison.Ordinal) || profileId.StartsWith("c128-native-", StringComparison.Ordinal) ||
        (profileId.EndsWith("-text", StringComparison.Ordinal) && !profileId.EndsWith("mctext", StringComparison.Ordinal) &&
         !profileId.EndsWith("ecmtext", StringComparison.Ordinal));
}
