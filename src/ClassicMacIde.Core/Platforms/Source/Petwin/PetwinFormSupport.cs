using System.Reflection;

namespace ClassicMacIde.Core.Platforms.Source.Petwin;

/// <summary>Visual-form support of a source platform: widget registry, template forms and generated sources.</summary>
public interface ISourceFormSupport
{
    DesignerWidgetRegistry CreateRegistry();

    /// <summary>Controls of a new project's form for a template id (empty for templates without a form).</summary>
    IReadOnlyList<DesignerControl> CreateTemplateControls(string templateId, MacTargetProfile profile);

    /// <summary>Extra source files a template starts with (for example a <c>user_events.c</c> with working handlers).</summary>
    IReadOnlyDictionary<string, string> CreateTemplateFiles(string templateId);

    /// <summary>Writes the generated form sources into <paramref name="directory"/>; returns the changed file names.</summary>
    IReadOnlyList<string> WriteSources(ClassicMacProject project, MacTargetProfile profile, string directory);

    /// <summary>Whether the project should get generated form sources (it has controls, or already has a generated form).</summary>
    bool AppliesTo(ClassicMacProject project, string directory);

    /// <summary>Whether a template is offered for a hardware profile (a text form is not offered on a bitmap profile).</summary>
    bool OffersTemplate(string templateId, string profileId) => true;
}

/// <summary>The petwin runtime library shipped inside the IDE (single source: <c>platforms/c64/petwin</c>).</summary>
public static class PetwinRuntime
{
    public static IReadOnlyList<string> FileNames { get; } = ["petwin.h", "petwin.c"];

    /// <summary>The Spectrum's runtime reads its keyboard and draws through the terminal layer of the applications.</summary>
    public static IReadOnlyList<string> SpectrumFileNames { get; } = ["ss_term.h", "ss_term_zx.c"];

    public static string Read(string fileName)
    {
        var assembly = typeof(PetwinRuntime).Assembly;
        var resource = SpectrumFileNames.Contains(fileName) ? "ClassicMacIde.Apps." : "petwin/";
        using var stream = assembly.GetManifestResourceStream(resource + fileName) ??
            throw new FileNotFoundException($"The petwin runtime file '{fileName}' is not embedded.");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

/// <summary>petwin form support for the Commodore 64 platform (and the C128 native profiles that belong to it).</summary>
public sealed class PetwinFormSupport : ISourceFormSupport
{
    public const string FormTemplateId = "petwin-form";

    public DesignerWidgetRegistry CreateRegistry() => PetwinWidgetCatalog.CreateRegistry();

    public IReadOnlyList<DesignerControl> CreateTemplateControls(string templateId, MacTargetProfile profile)
    {
        if (templateId != FormTemplateId)
        {
            return [];
        }

        var registry = CreateRegistry();
        var columns = PetwinCodeGenerator.ColumnsOf(profile);
        var rows = PetwinCodeGenerator.RowsOf(profile);
        var width = Math.Min(30, columns);
        var narrow = width < 30;
        var left = (columns - width) / 2;
        const int Top = 3;
        var menuKey = profile.PlatformId switch
        {
            ClassicComputers.Atari8Id => "ESC",
            ClassicComputers.SpectrumId => "BREAK",
            _ => "F1",
        };

        DesignerControl At(string id, string type, int x, int y, int w, int h, string? text = null) =>
            registry.CreateControl(id, type, PetwinGeometry.ToPixels(x), PetwinGeometry.ToPixels(y), text)
                .WithGeometry(PetwinGeometry.ToPixels(x), PetwinGeometry.ToPixels(y), PetwinGeometry.ToPixels(w), PetwinGeometry.ToPixels(h));

        var list = new List<DesignerControl>
        {
            At("Menu", PetwinWidgetCatalog.MenuBar, 0, 0, columns, 1)
                .WithProperty("items", "File=New,Open,Quit\nHelp=About")
                .WithEvent("OnSelect", "OnMenuSelect"),
            At("Status", PetwinWidgetCatalog.Status, 0, rows - 1, columns, 1, narrow ? menuKey + " menu" : menuKey + " menu, cursors, " + (columns == 32 ? "ENTER" : "RETURN")),
            At("Main", PetwinWidgetCatalog.Window, left, Top, width, 17, "Settings"),
            At("NameLabel", PetwinWidgetCatalog.Label, left + 2, Top + 2, 5, 1, "Name:"),
            At("NameInput", PetwinWidgetCatalog.Input, left + 8, Top + 2, width - 11, 1, "USER").WithProperty("maxLength", "17"),
            At("SoundCheck", PetwinWidgetCatalog.Checkbox, left + 2, Top + 4, narrow ? 9 : 12, 1, "Sound").WithProperty("checked", "true"),
            At("PalRadio", PetwinWidgetCatalog.Radio, left + 2, Top + 6, narrow ? 9 : 10, 1, "PAL").WithProperty("checked", "true"),
            At("NtscRadio", PetwinWidgetCatalog.Radio, left + 2, Top + 7, narrow ? 9 : 10, 1, "NTSC"),
            At("ColorList", PetwinWidgetCatalog.List, left + width - (narrow ? 10 : 14), Top + 4, narrow ? 8 : 11, 4, string.Empty)
                .WithProperty("items", "Blue\nGreen\nRed\nYellow\nWhite\nBlack"),
            At("Volume", PetwinWidgetCatalog.Spin, left + 2, Top + 9, 8, 1)
                .WithProperty("value", "8").WithProperty("maximum", "15"),
            At("Load", PetwinWidgetCatalog.Progress, left + 2, Top + 11, width - (narrow ? 4 : 6), 1).WithProperty("value", "60"),
            At("OkButton", PetwinWidgetCatalog.Button, left + (narrow ? 2 : 3), Top + 13, narrow ? 8 : 9, 1, "OK")
                .WithEvent("OnClick", "OnOkClick"),
            At("QuitButton", PetwinWidgetCatalog.Button, left + width - (narrow ? 10 : 14), Top + 13, narrow ? 8 : 9, 1, "Quit")
                .WithEvent("OnClick", "OnQuitClick"),
        };
        return list;
    }

    public IReadOnlyDictionary<string, string> CreateTemplateFiles(string templateId) =>
        templateId == FormTemplateId
            ? new Dictionary<string, string> { ["user_events.c"] = SampleUserEvents }
            : new Dictionary<string, string>();

    private const string SampleUserEvents = """
        #include "petwin_form.h"
        #include "user_events.h"

        /* Your code for the form. The designer binds widget events to the handlers below. */

        void user_app_init(void)
        {
            pw_set_text(&pwf_Status, "F1 menu, cursors, RETURN");
        }

        void user_app_poll(void)
        {
        }

        void user_app_shutdown(void)
        {
        }

        void OnMenuSelect(void)
        {
            if (pw_menu_index == 0 && pw_item_index == 2) {
                pw_quit();
            } else if (pw_menu_index == 1) {
                pw_msgbox("About", "petwin text-mode form\nbuilt in the designer");
            }
        }

        void OnOkClick(void)
        {
            pw_msgbox("Settings", "Settings saved.");
        }

        void OnQuitClick(void)
        {
            if (pw_confirm("Quit", "Leave the form?")) {
                pw_quit();
            }
        }
        """;

    public bool AppliesTo(ClassicMacProject project, string directory) =>
        project.Controls.Count > 0 || File.Exists(Path.Combine(directory, "petwin_form.c"));

    public IReadOnlyList<string> WriteSources(ClassicMacProject project, MacTargetProfile profile, string directory)
    {
        if (!PetwinCodeGenerator.SupportsProfile(profile))
        {
            return [];
        }

        var generated = PetwinCodeGenerator.Generate(profile, project.Controls.ToArray(), CreateRegistry());
        Directory.CreateDirectory(directory);
        var written = new List<string>();
        foreach (var name in profile.PlatformId == ClassicComputers.SpectrumId
                     ? PetwinRuntime.FileNames.Concat(PetwinRuntime.SpectrumFileNames)
                     : PetwinRuntime.FileNames)
        {
            if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(directory, name), PetwinRuntime.Read(name)))
            {
                written.Add(name);
            }
        }

        foreach (var (name, content) in new[]
        {
            ("petwin_form.c", generated.FormSource),
            ("petwin_form.h", generated.FormHeader),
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
            File.WriteAllText(userEvents, LicenseHeader.Apply(userEvents, generated.UserEventsSource), new System.Text.UTF8Encoding(false));
            written.Add("user_events.c");
        }
        else
        {
            AppendMissingHandlers(userEvents, generated.Handlers);
        }

        return written;
    }

    /// <summary>Adds an empty handler to <c>user_events.c</c> for every bound handler it does not define yet.</summary>
    private static void AppendMissingHandlers(string path, IReadOnlyList<string> handlers)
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

/// <summary>The Commodore 128 in native mode (cc65 <c>-t c128</c>): 40-column VIC-IIe and 80-column VDC text.</summary>
public static class C128Native
{
    public const string Vdc80 = "c128-native-80";
    public const string Vic40 = "c128-native-40";

    public static bool IsNative(string profileId) => profileId.StartsWith("c128-native-", StringComparison.Ordinal);

    public static IReadOnlyList<MacTargetProfile> CreateTargetProfiles() =>
    [
        new MacTargetProfile(Vdc80, "Commodore 128 (native) — VDC 80-column text 80 x 25", MacArchitecture.Mos6502, 640, 200,
            DisplayColorMode.Color, 4, TargetVerificationState.Candidate, graphicsBackendId: "c128", isFullScreen: true) { PlatformId = "c64" },
        new MacTargetProfile(DualScreenEditions.ProfileD, "Commodore 128D — dual screen (VIC-II 40 and VDC 80 columns, 16 KB VDC, 16 MB REU)",
            MacArchitecture.Mos6502, 640, 200, DisplayColorMode.Color, 4, TargetVerificationState.Candidate, graphicsBackendId: "c128", isFullScreen: true) { PlatformId = "c64" },
        new MacTargetProfile(DualScreenEditions.ProfileDcr, "Commodore 128DCR — dual screen (VIC-II 40 and VDC 80 columns, 64 KB VDC, 16 MB REU)",
            MacArchitecture.Mos6502, 640, 200, DisplayColorMode.Color, 4, TargetVerificationState.Candidate, graphicsBackendId: "c128", isFullScreen: true) { PlatformId = "c64" },
        new MacTargetProfile(Vic40, "Commodore 128 (native) — VIC-IIe 40-column text 40 x 25", MacArchitecture.Mos6502, 320, 200,
            DisplayColorMode.Color, 4, TargetVerificationState.Candidate, graphicsBackendId: "c128", isFullScreen: true) { PlatformId = "c64" },
    ];

    public static IReadOnlyList<RetroPlatformVersion> CreateVersions() =>
    [
        new RetroPlatformVersion("c128-native", "Commodore 128, native mode (KERNAL C128)",
            CreateTargetProfiles().Select(profile => new RetroHardwareSpec(
                profile.Id, profile.DisplayName, "MOS 8502 2 MHz", 128,
                DualScreenEditions.IsDual(profile.Id)
                    ? "VIC-IIe 40 columns and VDC 80 columns on two screens, REU 16 MB, cartridge (.crt)"
                    : profile.ScreenWidth >= 640 ? "VDC 80-column text, 16 colors" : "VIC-IIe 40-column text, 16 colors",
                new GraphicsProfile(profile.ScreenWidth, profile.ScreenHeight, 4, PaletteModel.Fixed, TileWidth: 8, TileHeight: 8),
                CanBuildAndRun: true,
                Notes: DualScreenEditions.IsDual(profile.Id)
                    ? "Builds with cc65 into a C128 cartridge; runs in VICE x128 with a 16 MB REU. Use two monitors."
                    : "Builds with cc65 (-t c128) and runs in VICE x128.")).ToArray()),
    ];

    /// <summary>x128 options for a native profile: the 80-column VDC display or the 40-column VIC-IIe display.</summary>
    public static IReadOnlyList<string> OptionsForProfile(string profileId) =>
        DualScreenEditions.IsDual(profileId) ? DualScreenEditions.ViceOptions(profileId)
        : profileId == Vdc80 ? ["-80col"] : ["-40col"];
}
