using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// Widget toolbars in the ribbon for platforms that design with a widget toolkit (DOS/LVGL):
/// one "Widgets" ribbon tab with a group per widget family, LVGL families in their own groups.
/// All widgets live here; the side palette keeps only components.
/// </summary>
public partial class MainWindow
{
    private TabItem? _widgetsRibbonTab;

    private static readonly Dictionary<string, string> WidgetIcons = new(StringComparer.Ordinal)
    {
        ["static-text"] = "LabelOutline",
        ["button"] = "GestureTapButton",
        ["checkbox"] = "CheckboxMarkedOutline",
        ["editable-text"] = "FormTextbox",
        ["lvgl-arc"] = "ChartArc",
        ["lvgl-bar"] = "ProgressClock",
        ["lvgl-button-matrix"] = "Dialpad",
        ["lvgl-calendar"] = "CalendarMonth",
        ["lvgl-canvas"] = "Brush",
        ["lvgl-chart"] = "ChartLine",
        ["lvgl-color-wheel"] = "ColorHelper",
        ["lvgl-dropdown"] = "FormDropdown",
        ["lvgl-image"] = "ImageOutline",
        ["lvgl-image-button"] = "ImageOutline",
        ["lvgl-keyboard"] = "KeyboardOutline",
        ["lvgl-led"] = "LedOn",
        ["lvgl-list"] = "FormatListBulleted",
        ["lvgl-menu"] = "Menu",
        ["lvgl-message-box"] = "MessageTextOutline",
        ["lvgl-meter"] = "Gauge",
        ["lvgl-roller"] = "SwapVertical",
        ["lvgl-slider"] = "Tune",
        ["lvgl-span"] = "FormatText",
        ["lvgl-spinbox"] = "Numeric",
        ["lvgl-spinner"] = "Reload",
        ["lvgl-switch"] = "ToggleSwitchOutline",
        ["lvgl-table"] = "Table",
        ["lvgl-tabview"] = "TabIcon",
        ["lvgl-textarea"] = "FormTextbox",
        ["lvgl-tileview"] = "ViewGridOutline",
        ["lvgl-window"] = "DockWindow",
        ["lvgl-animimg"] = "Animation",
    };

    private static readonly (string Title, string[] Ids)[] LvglFamilies =
    [
        ("LVGL input", ["lvgl-slider", "lvgl-switch", "lvgl-arc", "lvgl-spinbox", "lvgl-dropdown",
            "lvgl-roller", "lvgl-textarea", "lvgl-keyboard", "lvgl-button-matrix", "lvgl-color-wheel"]),
        ("LVGL display", ["lvgl-bar", "lvgl-meter", "lvgl-chart", "lvgl-led", "lvgl-spinner",
            "lvgl-span", "lvgl-image", "lvgl-image-button", "lvgl-animimg", "lvgl-canvas", "lvgl-table",
            "lvgl-calendar"]),
        ("LVGL containers", ["lvgl-list", "lvgl-menu", "lvgl-message-box", "lvgl-tabview",
            "lvgl-tileview", "lvgl-window"]),
    ];

    /// <summary>Rebuilds the widget toolbars for the current platform (Mac controls and QuickDraw included).</summary>
    private void RebuildWidgetToolbars()
    {
        if (_widgetsRibbonTab is null)
        {
            _widgetsRibbonTab = new TabItem { Header = "Widgets" };
            var design = RibbonTabs.Items.OfType<TabItem>().FirstOrDefault(item => (item.Header as string) == "Design");
            RibbonTabs.Items.Insert(design is null ? RibbonTabs.Items.Count : RibbonTabs.Items.IndexOf(design) + 1, _widgetsRibbonTab);
        }

        _widgetsRibbonTab.Visibility = Visibility.Visible;
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 4, 2) };
        var definitions = _widgetRegistry.Definitions.ToArray();
        var used = new HashSet<string>(StringComparer.Ordinal);

        void AddGroup(string title, IEnumerable<DesignerWidgetDefinition> items)
        {
            var list = items.ToArray();
            if (list.Length == 0)
            {
                return;
            }

            var wrap = new WrapPanel { Orientation = Orientation.Vertical, MaxHeight = 78 };
            foreach (var definition in list)
            {
                used.Add(definition.Id);
                wrap.Children.Add(CreateWidgetToolbarButton(definition));
            }

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(wrap);
            var caption = new TextBlock
            {
                Text = title,
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 11,
            };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
            Grid.SetRow(caption, 1);
            grid.Children.Add(caption);
            panel.Children.Add(new Border
            {
                Style = (Style)FindResource("RibbonGroupStyle"),
                Child = grid,
            });
        }

        foreach (var (title, ids) in Core.Platforms.Source.Petwin.PetwinWidgetCatalog.RibbonGroups(_platform.Id))
        {
            AddGroup(title, ids.Select(id => definitions.FirstOrDefault(d => d.Id == id)).OfType<DesignerWidgetDefinition>());
        }

        AddGroup(
            _platform.Id == "mac" ? "System 7 controls" : "Basic",
            definitions.Where(d => d.Category == DesignerWidgetCategory.Controls && !d.Id.StartsWith("lvgl-", StringComparison.Ordinal) && !used.Contains(d.Id)));
        foreach (var (title, ids) in LvglFamilies)
        {
            AddGroup(title, ids.Select(id => definitions.FirstOrDefault(d => d.Id == id)).OfType<DesignerWidgetDefinition>());
        }

        AddGroup("LVGL other", definitions.Where(d => d.Id.StartsWith("lvgl-", StringComparison.Ordinal) && !used.Contains(d.Id)));
        AddGroup(_platform.Id == "mac" ? "QuickDraw" : "Graphics", definitions.Where(d => d.Category == DesignerWidgetCategory.Graphics));

        _widgetsRibbonTab.Content = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = panel,
        };
    }

    private Button CreateWidgetToolbarButton(DesignerWidgetDefinition definition)
    {
        var icon = WidgetIcons.TryGetValue(definition.Id, out var kind) ? kind : "ShapePlus";
        var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, MinWidth = 52 };
        content.Children.Add(new MaterialIcon { Kind = icon, Size = 20, HorizontalAlignment = HorizontalAlignment.Center });
        content.Children.Add(new TextBlock
        {
            Text = definition.DisplayName,
            FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 64,
        });
        var button = new Button
        {
            Style = (Style)FindResource("RibbonCommandButtonStyle"),
            Content = content,
            ToolTip = $"Place a {definition.DisplayName} on the form",
            Tag = definition.Id,
        };
        System.Windows.Automation.AutomationProperties.SetName(button, definition.DisplayName);
        button.Click += WidgetToolbarButton_Click;
        return button;
    }

    private void WidgetToolbarButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string id })
        {
            return;
        }

        _selectedWidgetTypeId = id;
        WorkspaceTabs.SelectedIndex = 0;
        PlaceWidget_Click(sender, e);
    }

    private void FlowRibbonAddNode_Click(object sender, RoutedEventArgs e)
    {
        WorkspaceTabs.SelectedItem = FlowTab;
        FlowAddNode_Click(sender, e);
    }
}
