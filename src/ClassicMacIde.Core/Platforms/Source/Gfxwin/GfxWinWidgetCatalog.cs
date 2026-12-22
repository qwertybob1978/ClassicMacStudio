namespace ClassicMacIde.Core.Platforms.Source.Gfxwin;

/// <summary>Geometry of the gfxwin toolkit: widgets sit on the 8 x 8 pixel grid of the VIC-II colour cells.</summary>
public static class GfxWinGeometry
{
    public const int Cell = 8;
    public const int TitleBarHeight = 16;
    public const int ScreenHeight = 200;

    /// <summary>Screen width a form is generated for: 640 on the C128 80-column VDC, 320 on every VIC-II display.</summary>
    public static int ScreenWidthOf(MacTargetProfile profile) =>
        profile.Id == Petwin.C128Native.Vdc80 ? 640 : 320;

    public static int Snap(double pixels) => (int)Math.Round(pixels / Cell, MidpointRounding.AwayFromZero) * Cell;
}

/// <summary>One gfxwin widget type: the designer definition plus how it maps onto the C library.</summary>
public sealed record GfxWinWidgetDescriptor(DesignerWidgetDefinition Definition, string? CKind, string? EventId);

/// <summary>The gfxwin widget catalogue: the pixel-graphics counterpart of the petwin text-cell catalogue.</summary>
public static class GfxWinWidgetCatalog
{
    public const string Window = "gw-window";
    public const string Panel = "gw-panel";
    public const string Label = "gw-label";
    public const string Button = "gw-button";
    public const string Checkbox = "gw-checkbox";
    public const string Radio = "gw-radio";
    public const string Input = "gw-input";
    public const string List = "gw-list";
    public const string Dropdown = "gw-dropdown";
    public const string Slider = "gw-slider";
    public const string Progress = "gw-progress";
    public const string MenuBar = "gw-menubar";
    public const string Status = "gw-status";
    public const string HRule = "gw-hrule";
    public const string Icon = "gw-icon";
    public const string MessageBox = "gw-msgbox";
    public const string Confirm = "gw-confirm";

    private static readonly Lazy<IReadOnlyList<GfxWinWidgetDescriptor>> Cache =
        new(() => Array.AsReadOnly(CreateDescriptors().ToArray()));

    public static IReadOnlyList<GfxWinWidgetDescriptor> Descriptors => Cache.Value;

    public static DesignerWidgetRegistry CreateRegistry() => new(Descriptors.Select(item => item.Definition));

    public static GfxWinWidgetDescriptor GetRequired(string widgetTypeId) =>
        Descriptors.FirstOrDefault(item => item.Definition.Id == widgetTypeId) ??
        throw new KeyNotFoundException($"gfxwin widget type '{widgetTypeId}' is not registered.");

    public static bool IsGfxWinWidget(string widgetTypeId) => widgetTypeId.StartsWith("gw-", StringComparison.Ordinal);

    private static DesignerWidgetPropertyDefinition Integer(string id, string name, int value, int min, int max) =>
        new(id, name, DesignerWidgetPropertyEditorKind.Integer, value.ToString(System.Globalization.CultureInfo.InvariantCulture), min, max);

    private static DesignerWidgetPropertyDefinition Bool(string id, string name, bool value) =>
        new(id, name, DesignerWidgetPropertyEditorKind.Boolean, value ? "true" : "false");

    private static DesignerWidgetPropertyDefinition Items(string defaults) =>
        new("items", "Items (one per line)", DesignerWidgetPropertyEditorKind.MultiLineText, defaults);

    private static IEnumerable<GfxWinWidgetDescriptor> CreateDescriptors()
    {
        // id, name, kind, WidgetKind, width x height (pixels), minimum width x height, text, event, text access, value access
        yield return Make(Button, "Button", "GW_K_BUTTON", WidgetKind.ButtonsAndToggles, 72, 16, 24, 16, "OK", "OnClick", true, false,
            [Bool("enabled", "Enabled", true)]);
        yield return Make(Checkbox, "Check box", "GW_K_CHECK", WidgetKind.ButtonsAndToggles, 112, 16, 24, 16, "Option", "OnChange", true, true,
            [Bool("checked", "Checked", false), Bool("enabled", "Enabled", true)]);
        yield return Make(Radio, "Radio button", "GW_K_RADIO", WidgetKind.ButtonsAndToggles, 112, 16, 24, 16, "Choice", "OnChange", true, true,
            [Bool("checked", "Selected", false), Integer("group", "Group", 0, 0, 15), Bool("enabled", "Enabled", true)]);

        yield return Make(Label, "Label", "GW_K_LABEL", WidgetKind.TextAndInput, 80, 8, 8, 8, "Label", null, true, false,
            [Bool("enabled", "Enabled", true)]);
        yield return Make(Input, "Text field", "GW_K_INPUT", WidgetKind.TextAndInput, 128, 16, 24, 16, "", "OnChange", true, false,
            [Integer("maxLength", "Maximum length", 17, 1, 79), Bool("enabled", "Enabled", true)]);

        yield return Make(List, "List box", "GW_K_LIST", WidgetKind.Selection, 112, 56, 24, 24, "", "OnSelect", false, true,
            [Items("One\nTwo\nThree\nFour\nFive\nSix"), Integer("selected", "Selected item", 0, 0, 250)]);
        yield return Make(Dropdown, "Drop-down", "GW_K_DROPDOWN", WidgetKind.Selection, 104, 16, 32, 16, "", "OnChange", false, true,
            [Items("First\nSecond\nThird"), Integer("selected", "Selected item", 0, 0, 250), Bool("enabled", "Enabled", true)]);

        yield return Make(Slider, "Slider", "GW_K_SLIDER", WidgetKind.ValuesAndIndicators, 128, 16, 32, 16, "", "OnChange", false, true,
            [Integer("value", "Value", 50, -9999, 9999), Integer("minimum", "Minimum", 0, -9999, 9999),
             Integer("maximum", "Maximum", 100, -9999, 9999), Integer("step", "Step", 1, 1, 100), Bool("enabled", "Enabled", true)]);
        yield return Make(Progress, "Progress bar", "GW_K_PROGRESS", WidgetKind.ValuesAndIndicators, 128, 16, 16, 16, "", null, false, true,
            [Integer("value", "Value", 50, 0, 9999), Integer("maximum", "Maximum", 100, 1, 9999)]);
        yield return Make(Status, "Status line", "GW_K_STATUS", WidgetKind.ValuesAndIndicators, 320, 8, 32, 8, "Ready", null, true, false, []);

        yield return Make(Window, "Window", null, WidgetKind.ContainersAndLayout, 192, 128, 64, 40, "Window", null, true, false,
            [Bool("shadow", "Drop shadow", true)]);
        yield return Make(Panel, "Panel", "GW_K_PANEL", WidgetKind.ContainersAndLayout, 128, 64, 32, 16, "Group", null, true, false, []);
        yield return Make(HRule, "Horizontal rule", "GW_K_HRULE", WidgetKind.ContainersAndLayout, 128, 8, 8, 8, "", null, false, false, []);

        yield return Make(MenuBar, "Menu bar", "GW_K_MENUBAR", WidgetKind.MenusAndDialogs, 320, 16, 64, 16, "", "OnSelect", false, false,
            [Items("File=New,Open,Quit\nHelp=About")]);
        yield return Make(MessageBox, "Message dialog", null, WidgetKind.MenusAndDialogs, 192, 64, 96, 48, "Something happened.", null, true, false,
            [new("title", "Title", DesignerWidgetPropertyEditorKind.Text, "Message")]);
        yield return Make(Confirm, "Confirm dialog", null, WidgetKind.MenusAndDialogs, 192, 64, 112, 48, "Are you sure?", null, true, false,
            [new("title", "Title", DesignerWidgetPropertyEditorKind.Text, "Confirm")]);

        yield return Make(Icon, "Icon", "GW_K_ICON", WidgetKind.Graphics, 40, 32, 24, 32, "Disk", "OnClick", true, false,
            [Integer("icon", "Icon (0 document, 1 folder, 2 disk, 3 trash)", 2, 0, GfxWinAssets.IconCount - 1), Bool("enabled", "Enabled", true)]);
    }

    private static GfxWinWidgetDescriptor Make(
        string id, string name, string? kind, WidgetKind widgetKind, int width, int height, int minWidth, int minHeight,
        string text, string? eventId, bool textAccess, bool valueAccess,
        IReadOnlyList<DesignerWidgetPropertyDefinition> properties)
    {
        var events = eventId is null ? [] : new[] { new DesignerWidgetEventDefinition(eventId, eventId) };
        var definition = new DesignerWidgetDefinition(
            id, name, "gfxwin:" + id, width, height, minWidth, minHeight,
            text, eventId is not null, properties, new MetadataCodeGenerator(id),
            DesignerWidgetCategory.Controls, textAccess, valueAccess, events)
        { Kind = widgetKind };
        return new GfxWinWidgetDescriptor(definition, kind, eventId);
    }

    private sealed class MetadataCodeGenerator(string widgetTypeId) : MacWidgetCodeGenerator
    {
        public override string WidgetTypeId { get; } = widgetTypeId;

        public override void AppendResourceItem(System.Text.StringBuilder source, MacWidgetCodeGenerationContext context) =>
            throw new NotSupportedException("gfxwin widgets do not generate Macintosh resources.");
    }
}
