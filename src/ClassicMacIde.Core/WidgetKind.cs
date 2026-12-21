namespace ClassicMacIde.Core;

/// <summary>
/// The kind of a widget, shared by every platform so the ribbon gallery groups widgets the same
/// way everywhere. The declaration order is the display order.
/// </summary>
public enum WidgetKind
{
    /// <summary>Buttons, checkboxes, radio buttons, switches.</summary>
    ButtonsAndToggles,
    /// <summary>Labels, text fields and text areas, keyboards.</summary>
    TextAndInput,
    /// <summary>Lists, dropdowns, rollers, pop-up menus.</summary>
    Selection,
    /// <summary>Sliders, bars, gauges, LEDs, spinboxes, scrollbars.</summary>
    ValuesAndIndicators,
    /// <summary>Panels, tab views, windows, tile views.</summary>
    ContainersAndLayout,
    /// <summary>Menus, message boxes, dialogs.</summary>
    MenusAndDialogs,
    /// <summary>Charts, tables, calendars.</summary>
    DataAndCharts,
    /// <summary>Canvas, images, drawn shapes.</summary>
    Graphics,
    /// <summary>Widgets that exist only on one platform.</summary>
    PlatformSpecific,
}

/// <summary>Display order, titles and a default classification for <see cref="WidgetKind"/>.</summary>
public static class WidgetKinds
{
    /// <summary>All kinds in the fixed order the ribbon shows them.</summary>
    public static IReadOnlyList<WidgetKind> Order { get; } =
        Array.AsReadOnly(Enum.GetValues<WidgetKind>());

    /// <summary>Gets the group title shown in the ribbon.</summary>
    public static string Title(WidgetKind kind) => kind switch
    {
        WidgetKind.ButtonsAndToggles => "Buttons and toggles",
        WidgetKind.TextAndInput => "Text and input",
        WidgetKind.Selection => "Selection",
        WidgetKind.ValuesAndIndicators => "Values and indicators",
        WidgetKind.ContainersAndLayout => "Containers and layout",
        WidgetKind.MenusAndDialogs => "Menus and dialogs",
        WidgetKind.DataAndCharts => "Data and charts",
        WidgetKind.Graphics => "Graphics",
        WidgetKind.PlatformSpecific => "Platform-specific",
        _ => kind.ToString(),
    };

    /// <summary>
    /// Groups definitions by kind in <see cref="Order"/>; kinds without widgets are omitted.
    /// </summary>
    public static IReadOnlyList<(WidgetKind Kind, IReadOnlyList<DesignerWidgetDefinition> Widgets)> Group(
        IEnumerable<DesignerWidgetDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var all = definitions.ToArray();
        return Order
            .Select(kind => (kind, (IReadOnlyList<DesignerWidgetDefinition>)all.Where(d => d.Kind == kind).ToArray()))
            .Where(group => group.Item2.Count > 0)
            .ToArray();
    }

    /// <summary>
    /// Default kind when a definition does not set <c>Kind</c> explicitly. Uses the widget id
    /// (the part after any <c>lvgl-</c>/<c>lv-</c> prefix) and the toolbox category.
    /// </summary>
    public static WidgetKind Infer(string id, DesignerWidgetCategory category)
    {
        if (category == DesignerWidgetCategory.Graphics || id.StartsWith("graphic", StringComparison.Ordinal))
        {
            return WidgetKind.Graphics;
        }

        var name = id;
        foreach (var prefix in new[] { "lvgl-", "lv-" })
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                name = name[prefix.Length..];
            }
        }

        return name switch
        {
            "button" or "checkbox" or "radio-button" or "switch" or "image-button" or "button-matrix" or "toggle" =>
                WidgetKind.ButtonsAndToggles,
            "static-text" or "editable-text" or "textarea" or "label" or "span" or "keyboard" =>
                WidgetKind.TextAndInput,
            "popup-menu" or "list-box" or "dropdown" or "roller" or "list" or "color-wheel" =>
                WidgetKind.Selection,
            "progress-bar" or "scrollbar" or "slider" or "bar" or "arc" or "meter" or "led" or "spinbox" or "spinner" or "gauge" =>
                WidgetKind.ValuesAndIndicators,
            "panel" or "tabview" or "tileview" or "window" or "container" or "group-box" =>
                WidgetKind.ContainersAndLayout,
            "menu" or "message-box" or "dialog" or "msgbox" =>
                WidgetKind.MenusAndDialogs,
            "chart" or "table" or "calendar" =>
                WidgetKind.DataAndCharts,
            "canvas" or "image" or "animimg" or "picture" =>
                WidgetKind.Graphics,
            _ => WidgetKind.PlatformSpecific,
        };
    }
}