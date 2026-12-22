namespace ClassicMacIde.Core.Platforms.Source.Gfxwin;

/// <summary>
/// Measures gfxwin widgets with the real bitmap font so labels always fit: <see cref="RequiredWidth"/> is the narrowest
/// the widget may be for its text, and the code generator widens a widget to <see cref="FittedWidth"/> when the designer
/// made it narrower.
/// </summary>
public static class GfxWinLayout
{
    public static IReadOnlyList<string> Lines(DesignerControl control, string property) =>
        (control.Properties.GetValueOrDefault(property) ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Menu titles and entries of a menu bar item list ("File=New,Open,Quit").</summary>
    public static IReadOnlyList<(string Title, IReadOnlyList<string> Entries)> Menus(DesignerControl control) =>
        Lines(control, "items").Select(line =>
        {
            var split = line.Split('=', 2);
            var entries = split.Length > 1
                ? split[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : [];
            return (split[0].Trim(), (IReadOnlyList<string>)entries);
        }).ToArray();

    /// <summary>The smallest width in pixels at which the widget's text is not cut off.</summary>
    public static int RequiredWidth(DesignerControl control)
    {
        var textWidth = GfxWinAssets.TextWidth(control.Text);
        return control.WidgetTypeId switch
        {
            GfxWinWidgetCatalog.Button => textWidth + 12,
            GfxWinWidgetCatalog.Label => textWidth,
            GfxWinWidgetCatalog.Checkbox or GfxWinWidgetCatalog.Radio => textWidth + 14,
            GfxWinWidgetCatalog.Status => textWidth + 8,
            GfxWinWidgetCatalog.Panel => textWidth + 12,
            GfxWinWidgetCatalog.Window => textWidth + 8,
            GfxWinWidgetCatalog.Icon => textWidth,
            GfxWinWidgetCatalog.Input => textWidth + 12,
            GfxWinWidgetCatalog.Dropdown => Lines(control, "items").Select(GfxWinAssets.TextWidth).DefaultIfEmpty(0).Max() + 24,
            GfxWinWidgetCatalog.List => Lines(control, "items").Select(GfxWinAssets.TextWidth).DefaultIfEmpty(0).Max() + 16,
            GfxWinWidgetCatalog.MenuBar => Menus(control).Sum(menu => GfxWinAssets.TextWidth(menu.Title) + 12) + 4,
            _ => 0,
        };
    }

    /// <summary>Whether the control is wide enough for its text.</summary>
    public static bool Fits(DesignerControl control) => control.Width >= RequiredWidth(control);

    /// <summary>The control's width on the 8-pixel grid, widened when its text would not fit.</summary>
    public static int FittedWidth(DesignerControl control) =>
        Math.Max(GfxWinGeometry.Snap(control.Width), (RequiredWidth(control) + GfxWinGeometry.Cell - 1) / GfxWinGeometry.Cell * GfxWinGeometry.Cell);
}
