using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Source.Petwin;

/// <summary>The files a petwin form generates (the form is rewritten on every build, the user events file is created once).</summary>
public sealed record PetwinGeneratedForm(
    string FormSource,
    string FormHeader,
    string UserEventsSource,
    string UserEventsHeader,
    IReadOnlyList<string> Handlers);

/// <summary>
/// Generates C against the petwin library from designer controls. Pixel positions are divided by the 8 x 8 cell size;
/// every control that lies inside a window control belongs to that window (the topmost one wins), everything else to
/// the full-screen desktop. Event handlers are plain <c>void Handler(void)</c> functions in <c>user_events.c</c>, as on
/// the other platforms.
/// </summary>
public static class PetwinCodeGenerator
{
    /// <summary>
    /// Gets the text columns of a profile: 40 (VIC-II, VIC-IIe, Atari), 80 (the C128 VDC), 32 (ZX Spectrum) or 22
    /// (VIC-20).
    /// </summary>
    public static int ColumnsOf(MacTargetProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.PlatformId switch
        {
            ClassicComputers.SpectrumId => 32,
            ClassicComputers.Vic20Id => 22,
            ClassicComputers.Atari8Id => 40,
            _ => profile.ScreenWidth >= 640 ? 80 : 40,
        };
    }

    /// <summary>Gets the text rows of a profile: 25 (Commodore 64 and 128), 24 (Atari, Spectrum) or 23 (VIC-20).</summary>
    public static int RowsOf(MacTargetProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.PlatformId switch
        {
            ClassicComputers.SpectrumId or ClassicComputers.Atari8Id => 24,
            ClassicComputers.Vic20Id => 23,
            _ => 25,
        };
    }

    /// <summary>Whether a profile is a text-mode display petwin can run on.</summary>
    public static bool SupportsProfile(MacTargetProfile profile) =>
        ClassicComputers.Includes(profile.PlatformId)
            ? ClassicComputers.SupportsForms(profile.Id)
            : PlatformFamily.Base(profile.PlatformId) == "c64" &&
        (profile.Id == "c64-pal" || profile.PlatformId == PlatformFamily.UltimateId || profile.Id.EndsWith("-text", StringComparison.Ordinal) ||
         profile.Id.StartsWith("c128-native-", StringComparison.Ordinal)) &&
        !profile.Id.EndsWith("mctext", StringComparison.Ordinal) &&
        !profile.Id.EndsWith("ecmtext", StringComparison.Ordinal);

    public static PetwinGeneratedForm Generate(
        MacTargetProfile profile,
        IReadOnlyList<DesignerControl> controls,
        DesignerWidgetRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(registry);
        var columns = ColumnsOf(profile);
        var rows = RowsOf(profile);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var control in controls)
        {
            registry.ValidateControl(control);
            if (!ClassicMacCIdentifier.IsValid(control.Id))
            {
                throw new ArgumentException($"Control ID '{control.Id}' must be a C identifier.", nameof(controls));
            }

            if (!ids.Add(control.Id))
            {
                throw new ArgumentException($"Control ID '{control.Id}' is duplicated.", nameof(controls));
            }

            var cell = Cell.Of(control);
            if (cell.X < 0 || cell.Y < 0 || cell.W < 1 || cell.H < 1 || cell.X + cell.W > columns || cell.Y + cell.H > rows)
            {
                throw new ArgumentException($"Control '{control.Id}' lies outside the {columns} x {rows} character grid.", nameof(controls));
            }
        }

        var windows = controls.Where(control => control.WidgetTypeId == PetwinWidgetCatalog.Window).ToList();
        var dialogs = controls.Where(control => control.WidgetTypeId is PetwinWidgetCatalog.MessageBox or PetwinWidgetCatalog.Confirm).ToList();
        var members = controls.Where(control => control.WidgetTypeId != PetwinWidgetCatalog.Window &&
                                                 control.WidgetTypeId is not (PetwinWidgetCatalog.MessageBox or PetwinWidgetCatalog.Confirm)).ToList();

        var groups = new List<WindowGroup> { new(null, "desktop") };
        groups.AddRange(windows.Select(window => new WindowGroup(window, window.Id)));
        foreach (var member in members)
        {
            var mc = Cell.Of(member);
            var owner = groups.Skip(1).LastOrDefault(group => Cell.Of(group.Window!).Contains(mc)) ?? groups[0];
            owner.Members.Add(member);
        }

        var handlers = controls
            .SelectMany(control => control.Events.Values)
            .Where(handler => !string.IsNullOrWhiteSpace(handler))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        var tables = new StringBuilder();
        var widgetsCode = new StringBuilder();
        var header = new StringBuilder();
        var counter = 0;

        header.AppendLine("/* Generated by ClassicStudio from the form designer. Do not edit; changes are overwritten. */");
        header.AppendLine("#ifndef PETWIN_FORM_H");
        header.AppendLine("#define PETWIN_FORM_H");
        header.AppendLine();
        header.AppendLine("#include \"petwin.h\"");
        header.AppendLine();
        header.AppendLine($"#define PETWIN_MODE PW_MODE_{columns}");
        header.AppendLine("#ifndef PETWIN_CHARSET");
        header.AppendLine("#define PETWIN_CHARSET PW_CHARSET_GRAPHICS");
        header.AppendLine("#endif");
        header.AppendLine();
        header.AppendLine("void petwin_form_run(void);");
        header.AppendLine();

        foreach (var group in groups)
        {
            var window = group.Window;
            var name = group.Name;
            var ordered = group.Members
                .OrderBy(member => member.WidgetTypeId == PetwinWidgetCatalog.Panel ? 0 : 1)
                .ThenBy(member => Cell.Of(member).Y)
                .ThenBy(member => Cell.Of(member).X)
                .ToList();
            widgetsCode.AppendLine($"pw_widget pwf_{name}_w[] =");
            widgetsCode.AppendLine("{");
            for (var index = 0; index < ordered.Count; index++)
            {
                var control = ordered[index];
                widgetsCode.Append("    ").Append(WidgetInitializer(control, tables, ref counter)).AppendLine(index + 1 < ordered.Count ? "," : string.Empty);
                header.AppendLine($"#define pwf_{control.Id} (pwf_{name}_w[{index}])");
            }

            if (ordered.Count == 0)
            {
                widgetsCode.AppendLine("    PW_W(PW_K_LABEL, 0, 0, 1, 1, PW_F_HIDDEN, 255, 0, 0, \"\", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)");
            }

            widgetsCode.AppendLine("};");
            if (window is null)
            {
                widgetsCode.AppendLine($"pw_win pwf_{name} = {{ 0, 0, {columns}, {rows}, PW_FRAME_NONE, PW_WF_BASE, PW_R_DESKTOP, 0, pwf_{name}_w, {Math.Max(ordered.Count, 1)}, 0, 0, 0, 0 }};");
            }
            else
            {
                var c = Cell.Of(window);
                var frame = Int(window, "frame", 1);
                var shadow = Bool(window, "shadow", true) ? "PW_WF_SHADOW" : "0";
                widgetsCode.AppendLine(
                    $"pw_win pwf_{name} = {{ {c.X}, {c.Y}, {c.W}, {c.H}, {frame}, {shadow}, PW_R_WINDOW, \"{Escape(window.Text)}\", pwf_{name}_w, {Math.Max(ordered.Count, 1)}, 0, 0, 0, 0 }};");
            }

            widgetsCode.AppendLine();
            header.AppendLine($"extern pw_widget pwf_{name}_w[];");
            header.AppendLine($"extern pw_win pwf_{name};");
            header.AppendLine();
        }

        foreach (var dialog in dialogs)
        {
            var title = Escape(dialog.Properties.GetValueOrDefault("title") ?? "Message");
            var text = EscapeMessage(dialog.Text);
            if (dialog.WidgetTypeId == PetwinWidgetCatalog.MessageBox)
            {
                header.AppendLine($"void pwf_{dialog.Id}_show(void);");
                widgetsCode.AppendLine($"void pwf_{dialog.Id}_show(void)");
                widgetsCode.AppendLine("{");
                widgetsCode.AppendLine($"    pw_msgbox(\"{title}\", \"{text}\");");
                widgetsCode.AppendLine("}");
            }
            else
            {
                header.AppendLine($"unsigned char pwf_{dialog.Id}_ask(void);");
                widgetsCode.AppendLine($"unsigned char pwf_{dialog.Id}_ask(void)");
                widgetsCode.AppendLine("{");
                widgetsCode.AppendLine($"    return pw_confirm(\"{title}\", \"{text}\");");
                widgetsCode.AppendLine("}");
            }

            widgetsCode.AppendLine();
        }

        header.AppendLine("#endif");

        var source = new StringBuilder();
        source.AppendLine("/* Generated by ClassicStudio from the form designer. Do not edit; changes are overwritten. */");
        source.AppendLine("#include \"petwin.h\"");
        source.AppendLine("#include \"user_events.h\"");
        source.AppendLine("#include \"petwin_form.h\"");
        source.AppendLine();
        source.Append(tables);
        source.Append(widgetsCode);
        source.AppendLine("void petwin_form_run(void)");
        source.AppendLine("{");
        source.AppendLine("    pw_init(PETWIN_MODE, PETWIN_CHARSET);");
        foreach (var group in groups)
        {
            source.AppendLine($"    pw_win_show(&pwf_{group.Name});");
        }

        source.AppendLine("    user_app_init();");
        source.AppendLine("    pw_idle = user_app_poll;");
        source.AppendLine("    pw_run();");
        source.AppendLine("    user_app_shutdown();");
        source.AppendLine("    pw_done();");
        source.AppendLine("}");

        return new PetwinGeneratedForm(
            source.ToString(), header.ToString(), UserEventsSource(handlers), UserEventsHeader(handlers), handlers);
    }

    private static string WidgetInitializer(DesignerControl control, StringBuilder tables, ref int counter)
    {
        var descriptor = PetwinWidgetCatalog.GetRequired(control.WidgetTypeId);
        var c = Cell.Of(control);
        var flags = new List<string>();
        if (!Bool(control, "enabled", true)) flags.Add("PW_F_DISABLED");
        if (Bool(control, "checked", false)) flags.Add("PW_F_CHECKED");
        if (Bool(control, "vertical", false)) flags.Add("PW_F_VERT");
        var flagText = flags.Count == 0 ? "0" : string.Join(" | ", flags);
        var page = Int(control, "page", -1);
        var pageText = page < 0 ? "PW_PAGE_ALL" : page.ToString(CultureInfo.InvariantCulture);
        string a = "0", b = "0", text = "0", items = "0", buf = "0", menus = "0";
        int value = 0, min = 0, max = 0, count = 0, sel = 0, maxLen = 0;
        var on = control.Events.GetValueOrDefault(descriptor.EventId ?? string.Empty);
        var onText = string.IsNullOrWhiteSpace(on) ? "0" : on;
        var id = counter++;
        switch (control.WidgetTypeId)
        {
            case PetwinWidgetCatalog.Label:
            case PetwinWidgetCatalog.Button:
            case PetwinWidgetCatalog.Checkbox:
            case PetwinWidgetCatalog.Radio:
            case PetwinWidgetCatalog.Status:
                text = $"\"{Escape(control.Text)}\"";
                b = control.WidgetTypeId == PetwinWidgetCatalog.Radio ? Int(control, "group", 0).ToString(CultureInfo.InvariantCulture) : "0";
                break;
            case PetwinWidgetCatalog.Panel:
                text = $"\"{Escape(control.Text)}\"";
                a = Int(control, "frame", 1).ToString(CultureInfo.InvariantCulture);
                break;
            case PetwinWidgetCatalog.Input:
                maxLen = Math.Min(Int(control, "maxLength", 20), 79);
                tables.AppendLine($"static char pwf_buf_{id}[{maxLen + 1}] = \"{Escape(control.Text.Length > maxLen ? control.Text[..maxLen] : control.Text)}\";");
                buf = $"pwf_buf_{id}";
                break;
            case PetwinWidgetCatalog.Spin:
                value = Int(control, "value", 0);
                min = Int(control, "minimum", 0);
                max = Int(control, "maximum", 100);
                if (max < min) max = min;
                value = Math.Clamp(value, min, max);
                a = Int(control, "step", 1).ToString(CultureInfo.InvariantCulture);
                break;
            case PetwinWidgetCatalog.Progress:
                value = Int(control, "value", 50);
                max = Int(control, "maximum", 100);
                break;
            case PetwinWidgetCatalog.Scrollbar:
                value = Int(control, "value", 0);
                min = Int(control, "minimum", 0);
                max = Int(control, "maximum", 100);
                if (max < min) max = min;
                value = Math.Clamp(value, min, max);
                break;
            case PetwinWidgetCatalog.List:
            case PetwinWidgetCatalog.Dropdown:
            case PetwinWidgetCatalog.Tabs:
            {
                var lines = Lines(control, "items");
                count = lines.Count;
                sel = Math.Clamp(Int(control, "selected", 0), 0, Math.Max(count - 1, 0));
                AppendStringTable(tables, $"pwf_items_{id}", lines);
                items = $"pwf_items_{id}";
                break;
            }

            case PetwinWidgetCatalog.MenuBar:
            {
                var lines = Lines(control, "items");
                var titles = new List<string>();
                var menuRefs = new List<string>();
                for (var index = 0; index < lines.Count; index++)
                {
                    var split = lines[index].Split('=', 2);
                    titles.Add(split[0].Trim());
                    var entries = split.Length > 1
                        ? split[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                        : [];
                    AppendStringTable(tables, $"pwf_mi_{id}_{index}", entries);
                    menuRefs.Add($"{{ pwf_mi_{id}_{index}, {entries.Count} }}");
                }

                AppendStringTable(tables, $"pwf_items_{id}", titles);
                tables.AppendLine($"static const pw_menu pwf_menus_{id}[] = {{ {string.Join(", ", menuRefs)} }};");
                items = $"pwf_items_{id}";
                menus = $"pwf_menus_{id}";
                count = titles.Count;
                break;
            }
        }

        return $"PW_W({descriptor.CKind}, {c.X}, {c.Y}, {c.W}, {c.H}, {flagText}, {pageText}, {a}, {b}, {text}, {value}, {min}, {max}, {items}, {count}, {sel}, {buf}, {maxLen}, {menus}, {onText})";
    }

    private static void AppendStringTable(StringBuilder tables, string name, IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            tables.AppendLine($"static const char *const {name}[] = {{ \"\" }};");
            return;
        }

        tables.AppendLine($"static const char *const {name}[] = {{ {string.Join(", ", values.Select(value => $"\"{Escape(value)}\""))} }};");
    }

    private static IReadOnlyList<string> Lines(DesignerControl control, string property) =>
        (control.Properties.GetValueOrDefault(property) ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static int Int(DesignerControl control, string property, int fallback) =>
        int.TryParse(control.Properties.GetValueOrDefault(property), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    private static bool Bool(DesignerControl control, string property, bool fallback) =>
        bool.TryParse(control.Properties.GetValueOrDefault(property), out var value) ? value : fallback;

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

    private static string EscapeMessage(string value) =>
        Escape(value.Replace("\\n", "\n", StringComparison.Ordinal)).Replace("\n", "\\n", StringComparison.Ordinal);

    private static string UserEventsHeader(IReadOnlyList<string> handlers)
    {
        var source = new StringBuilder();
        source.AppendLine("#ifndef PETWIN_USER_EVENTS_H");
        source.AppendLine("#define PETWIN_USER_EVENTS_H");
        source.AppendLine("void user_app_init(void);");
        source.AppendLine("void user_app_poll(void);");
        source.AppendLine("void user_app_shutdown(void);");
        foreach (var handler in handlers)
        {
            source.AppendLine($"void {handler}(void);");
        }

        source.AppendLine("#endif");
        return source.ToString();
    }

    private static string UserEventsSource(IReadOnlyList<string> handlers)
    {
        var source = new StringBuilder();
        source.AppendLine("#include \"petwin_form.h\"");
        source.AppendLine("#include \"user_events.h\"");
        source.AppendLine();
        source.AppendLine("/* Called once before the event loop starts. */");
        source.AppendLine("void user_app_init(void)");
        source.AppendLine("{");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine("/* Called repeatedly while the form waits for a key. */");
        source.AppendLine("void user_app_poll(void)");
        source.AppendLine("{");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine("/* Called after pw_quit() ends the event loop. */");
        source.AppendLine("void user_app_shutdown(void)");
        source.AppendLine("{");
        source.AppendLine("}");
        foreach (var handler in handlers)
        {
            source.AppendLine();
            source.AppendLine($"void {handler}(void)");
            source.AppendLine("{");
            source.AppendLine("    /* Add application-specific action here. */");
            source.AppendLine("}");
        }

        return source.ToString();
    }

    private sealed class WindowGroup(DesignerControl? window, string name)
    {
        public DesignerControl? Window { get; } = window;

        public string Name { get; } = name;

        public List<DesignerControl> Members { get; } = [];
    }

    private readonly record struct Cell(int X, int Y, int W, int H)
    {
        public static Cell Of(DesignerControl control) => new(
            PetwinGeometry.ToCells(control.X), PetwinGeometry.ToCells(control.Y),
            PetwinGeometry.ToCells(control.Width), PetwinGeometry.ToCells(control.Height));

        public bool Contains(Cell other) =>
            other.X >= X && other.Y >= Y && other.X + other.W <= X + W && other.Y + other.H <= Y + H;
    }
}
