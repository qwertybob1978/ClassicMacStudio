namespace ClassicMacIde.Core.Platforms.Source.Petwin;

/// <summary>Grid constants of the petwin text-cell toolkit: every character cell is 8 x 8 pixels on the C64 and C128.</summary>
public static class PetwinGeometry
{
    public const int CellSize = 8;

    public static int ToCells(double pixels) => checked((int)Math.Round(pixels / CellSize, MidpointRounding.AwayFromZero));

    public static double ToPixels(int cells) => cells * CellSize;
}

/// <summary>One petwin widget type: the designer definition plus how it maps onto the C library.</summary>
/// <param name="Definition">The designer toolbox entry (geometry in pixels, always a multiple of 8).</param>
/// <param name="RibbonGroup">Ribbon group: Buttons, Text and input, Selection, Values and indicators, Containers, Menus and dialogs.</param>
/// <param name="CKind">The <c>PW_K_*</c> constant of the C widget, or null for windows and dialogs that have their own structures.</param>
/// <param name="EventId">The single event the widget raises (null when it raises none).</param>
public sealed record PetwinWidgetDescriptor(
    DesignerWidgetDefinition Definition,
    string RibbonGroup,
    string? CKind,
    string? EventId);

/// <summary>The petwin widget catalogue: the C64/C128 counterpart of the LVGL widget catalogue on other platforms.</summary>
public static class PetwinWidgetCatalog
{
    public const string Window = "pw-window";
    public const string Panel = "pw-panel";
    public const string Label = "pw-label";
    public const string Button = "pw-button";
    public const string Checkbox = "pw-checkbox";
    public const string Radio = "pw-radio";
    public const string Input = "pw-input";
    public const string Spin = "pw-spin";
    public const string List = "pw-list";
    public const string Dropdown = "pw-dropdown";
    public const string MenuBar = "pw-menubar";
    public const string Progress = "pw-progress";
    public const string Scrollbar = "pw-scrollbar";
    public const string Tabs = "pw-tabs";
    public const string Status = "pw-status";
    public const string HRule = "pw-hrule";
    public const string VRule = "pw-vrule";
    public const string MessageBox = "pw-msgbox";
    public const string Confirm = "pw-confirm";

    public const string GroupButtons = "Buttons";
    public const string GroupInput = "Text and input";
    public const string GroupSelection = "Selection";
    public const string GroupValues = "Values and indicators";
    public const string GroupContainers = "Containers";
    public const string GroupMenus = "Menus and dialogs";

    private static readonly Lazy<IReadOnlyList<PetwinWidgetDescriptor>> Cache =
        new(() => Array.AsReadOnly(CreateDescriptors().ToArray()));

    public static IReadOnlyList<PetwinWidgetDescriptor> Descriptors => Cache.Value;

    public static DesignerWidgetRegistry CreateRegistry() => new(Descriptors.Select(item => item.Definition));

    /// <summary>The registry for a narrower screen: the sizes a new widget gets are cut to its columns and rows.</summary>
    public static DesignerWidgetRegistry CreateRegistry(int columns, int rows)
    {
        var width = PetwinGeometry.ToPixels(columns);
        var height = PetwinGeometry.ToPixels(rows);
        return new(Descriptors.Select(item => item.Definition).Select(definition =>
            definition.DefaultWidth <= width && definition.DefaultHeight <= height
                ? definition
                : new DesignerWidgetDefinition(
                    definition.Id, definition.DisplayName, definition.PreviewRendererId,
                    Math.Min(definition.DefaultWidth, width), Math.Min(definition.DefaultHeight, height),
                    definition.MinimumWidth, definition.MinimumHeight, definition.DefaultText, definition.IsInteractive,
                    definition.Properties, definition.CodeGenerator, definition.Category, definition.SupportsTextAccess,
                    definition.SupportsValueAccess, definition.Events)
                {
                    Kind = definition.Kind,
                }));
    }

    public static PetwinWidgetDescriptor GetRequired(string widgetTypeId) =>
        Descriptors.FirstOrDefault(item => item.Definition.Id == widgetTypeId) ??
        throw new KeyNotFoundException($"petwin widget type '{widgetTypeId}' is not registered.");

    public static bool IsPetwinWidget(string widgetTypeId) => widgetTypeId.StartsWith("pw-", StringComparison.Ordinal);

    /// <summary>The ribbon groups of a platform (empty for platforms that do not use petwin).</summary>
    public static IReadOnlyList<(string Title, IReadOnlyList<string> Ids)> RibbonGroups(string platformId) =>
        PlatformFamily.Base(platformId) == "c64" || ClassicComputers.Includes(platformId)
            ? new[] { GroupButtons, GroupInput, GroupSelection, GroupValues, GroupContainers, GroupMenus }
                .Select(group => (group, (IReadOnlyList<string>)Descriptors
                    .Where(item => item.RibbonGroup == group).Select(item => item.Definition.Id).ToArray()))
                .ToArray()
            : [];

    private static DesignerWidgetPropertyDefinition Integer(string id, string name, int value, int min, int max) =>
        new(id, name, DesignerWidgetPropertyEditorKind.Integer, value.ToString(System.Globalization.CultureInfo.InvariantCulture), min, max);

    private static DesignerWidgetPropertyDefinition Bool(string id, string name, bool value) =>
        new(id, name, DesignerWidgetPropertyEditorKind.Boolean, value ? "true" : "false");

    private static DesignerWidgetPropertyDefinition Items(string defaults) =>
        new("items", "Items (one per line)", DesignerWidgetPropertyEditorKind.MultiLineText, defaults);

    private static DesignerWidgetPropertyDefinition Text(string id, string name, string value) =>
        new(id, name, DesignerWidgetPropertyEditorKind.Text, value);

    private static DesignerWidgetPropertyDefinition Page() =>
        Integer("page", "Tab page (-1 = every page)", -1, -1, 15);

    private static DesignerWidgetPropertyDefinition Frame() =>
        Integer("frame", "Frame (0 none, 1 single, 2 heavy, 3 rounded)", 1, 0, 3);

    private static IEnumerable<PetwinWidgetDescriptor> CreateDescriptors()
    {
        // id, name, group, kind, cols x rows (default), min cols x rows, text, event, text-access, value-access, properties
        yield return Make(Button, "Button", GroupButtons, "PW_K_BUTTON", 10, 1, 3, 1, "OK", "OnClick", true, false,
            [Bool("enabled", "Enabled", true), Page()]);
        yield return Make(Checkbox, "Check box", GroupSelection, "PW_K_CHECK", 14, 1, 5, 1, "Option", "OnChange", true, true,
            [Bool("checked", "Checked", false), Bool("enabled", "Enabled", true), Page()]);
        yield return Make(Radio, "Radio button", GroupSelection, "PW_K_RADIO", 14, 1, 5, 1, "Choice", "OnChange", true, true,
            [Bool("checked", "Selected", false), Integer("group", "Group", 0, 0, 15), Bool("enabled", "Enabled", true), Page()]);
        yield return Make(List, "List box", GroupSelection, "PW_K_LIST", 14, 5, 3, 1, "", "OnSelect", false, true,
            [Items("One\nTwo\nThree\nFour\nFive\nSix"), Integer("selected", "Selected item", 0, 0, 250), Page()]);
        yield return Make(Dropdown, "Drop-down", GroupSelection, "PW_K_DROPDOWN", 12, 1, 4, 1, "", "OnChange", false, true,
            [Items("First\nSecond\nThird"), Integer("selected", "Selected item", 0, 0, 250), Bool("enabled", "Enabled", true), Page()]);
        yield return Make(Tabs, "Tab strip", GroupSelection, "PW_K_TABS", 24, 1, 6, 1, "", "OnChange", false, true,
            [Items("General\nColors\nAbout"), Integer("selected", "Selected tab", 0, 0, 15)]);

        yield return Make(Label, "Label", GroupInput, "PW_K_LABEL", 12, 1, 1, 1, "Label", null, true, false,
            [Bool("enabled", "Enabled", true), Page()]);
        yield return Make(Input, "Text input", GroupInput, "PW_K_INPUT", 16, 1, 3, 1, "", "OnChange", true, false,
            [Integer("maxLength", "Maximum length", 20, 1, 79), Bool("enabled", "Enabled", true), Page()]);
        yield return Make(Spin, "Number spin", GroupInput, "PW_K_SPIN", 8, 1, 5, 1, "", "OnChange", false, true,
            [Integer("value", "Value", 0, -9999, 9999), Integer("minimum", "Minimum", 0, -9999, 9999),
             Integer("maximum", "Maximum", 100, -9999, 9999), Integer("step", "Step", 1, 1, 100), Bool("enabled", "Enabled", true), Page()]);

        yield return Make(Progress, "Progress bar", GroupValues, "PW_K_PROGRESS", 20, 1, 2, 1, "", null, false, true,
            [Integer("value", "Value", 50, 0, 9999), Integer("maximum", "Maximum", 100, 1, 9999), Bool("vertical", "Vertical", false), Page()]);
        yield return Make(Scrollbar, "Scroll bar", GroupValues, "PW_K_SCROLLBAR", 20, 1, 1, 1, "", "OnChange", false, true,
            [Integer("value", "Value", 0, -9999, 9999), Integer("minimum", "Minimum", 0, -9999, 9999),
             Integer("maximum", "Maximum", 100, -9999, 9999), Bool("vertical", "Vertical", false), Page()]);
        yield return Make(Status, "Status line", GroupValues, "PW_K_STATUS", 40, 1, 4, 1, "Ready", null, true, false, []);

        yield return Make(Window, "Window", GroupContainers, null, 24, 12, 6, 3, "Window", null, true, false,
            [Frame(), Bool("shadow", "Drop shadow", true)]);
        yield return Make(Panel, "Panel", GroupContainers, "PW_K_PANEL", 20, 6, 4, 3, "Group", null, true, false, [Frame(), Page()]);
        yield return Make(HRule, "Horizontal rule", GroupContainers, "PW_K_HRULE", 16, 1, 1, 1, "", null, false, false, [Page()]);
        yield return Make(VRule, "Vertical rule", GroupContainers, "PW_K_VRULE", 1, 8, 1, 1, "", null, false, false, [Page()]);

        yield return Make(MenuBar, "Menu bar", GroupMenus, "PW_K_MENUBAR", 40, 1, 8, 1, "", "OnSelect", false, false,
            [Items("File=New,Open,Quit\nEdit=Cut,Copy,Paste")]);
        yield return Make(MessageBox, "Message dialog", GroupMenus, null, 24, 7, 12, 5, "Something happened.", null, true, false,
            [Text("title", "Title", "Message")]);
        yield return Make(Confirm, "Confirm dialog", GroupMenus, null, 24, 7, 12, 5, "Are you sure?", null, true, false,
            [Text("title", "Title", "Confirm")]);
    }

    private static PetwinWidgetDescriptor Make(
        string id, string name, string group, string? kind, int cols, int rows, int minCols, int minRows,
        string text, string? eventId, bool textAccess, bool valueAccess,
        IReadOnlyList<DesignerWidgetPropertyDefinition> properties)
    {
        var events = eventId is null ? [] : new[] { new DesignerWidgetEventDefinition(eventId, eventId) };
        var definition = new DesignerWidgetDefinition(
            id, name, "petwin:" + id,
            PetwinGeometry.ToPixels(cols), PetwinGeometry.ToPixels(rows),
            PetwinGeometry.ToPixels(minCols), PetwinGeometry.ToPixels(minRows),
            text, eventId is not null, properties, new MetadataCodeGenerator(id),
            DesignerWidgetCategory.Controls, textAccess, valueAccess, events);
        return new PetwinWidgetDescriptor(definition, group, kind, eventId);
    }

    private sealed class MetadataCodeGenerator(string widgetTypeId) : MacWidgetCodeGenerator
    {
        public override string WidgetTypeId { get; } = widgetTypeId;

        public override void AppendResourceItem(System.Text.StringBuilder source, MacWidgetCodeGenerationContext context) =>
            throw new NotSupportedException("petwin widgets do not generate Macintosh resources.");
    }
}
