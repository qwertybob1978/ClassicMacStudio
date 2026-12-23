using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// Widget toolbars in the ribbon for platforms that design with a widget toolkit (DOS/LVGL):
/// one "Widgets" ribbon tab with a group per <see cref="WidgetKind"/> (fixed order, empty kinds hidden).
/// All widgets live here; the side palette keeps only components.
/// </summary>
public partial class MainWindow
{
    private TabItem? _widgetsRibbonTab;

    private static readonly Dictionary<string, string> WidgetIcons = new(StringComparer.Ordinal)
    {
        ["static-text"] = "LabelOutline",
        ["pw-button"] = "GestureTapButton",
        ["pw-checkbox"] = "CheckboxMarkedOutline",
        ["pw-radio"] = "RadioboxMarked",
        ["pw-label"] = "LabelOutline",
        ["pw-input"] = "FormTextbox",
        ["pw-list"] = "FormatListBulletedSquare",
        ["pw-dropdown"] = "FormDropdown",
        ["pw-progress"] = "ProgressClock",
        ["pw-status"] = "DockBottom",
        ["pw-window"] = "DockWindow",
        ["pw-panel"] = "RectangleOutline",
        ["pw-hrule"] = "Minus",
        ["pw-vrule"] = "ArrowExpandVertical",
        ["pw-menubar"] = "MenuOpen",
        ["pw-msgbox"] = "MessageTextOutline",
        ["pw-confirm"] = "CommentQuestionOutline",
        ["pw-scrollbar"] = "UnfoldMoreHorizontal",
        ["pw-spin"] = "Numeric",
        ["pw-tabs"] = "Tab",
        ["gw-button"] = "GestureTapButton",
        ["gw-checkbox"] = "CheckboxMarkedOutline",
        ["gw-radio"] = "RadioboxMarked",
        ["gw-label"] = "LabelOutline",
        ["gw-input"] = "FormTextbox",
        ["gw-list"] = "FormatListBulletedSquare",
        ["gw-dropdown"] = "FormDropdown",
        ["gw-progress"] = "ProgressClock",
        ["gw-status"] = "DockBottom",
        ["gw-window"] = "DockWindow",
        ["gw-panel"] = "RectangleOutline",
        ["gw-hrule"] = "Minus",
        ["gw-menubar"] = "MenuOpen",
        ["gw-msgbox"] = "MessageTextOutline",
        ["gw-confirm"] = "CommentQuestionOutline",
        ["gw-slider"] = "Tune",
        ["gw-icon"] = "ImageOutline",
        ["radio-button"] = "RadioboxMarked",
        ["list-box"] = "FormatListBulletedSquare",
        ["popup-menu"] = "MenuDown",
        ["progress-bar"] = "ProgressClock",
        ["scrollbar"] = "UnfoldMoreHorizontal",
        ["graphic-line"] = "VectorLine",
        ["graphic-rectangle-outline"] = "RectangleOutline",
        ["graphic-rectangle-filled"] = "Rectangle",
        ["graphic-rectangle-dithered"] = "GridLarge",
        ["graphic-circle-outline"] = "CircleOutline",
        ["graphic-circle-filled"] = "Circle",
        ["graphic-circle-dithered"] = "CircleHalfFull",
        ["graphic-arc-outline"] = "ChartArc",
        ["graphic-arc-filled"] = "CircleSlice3",
        ["graphic-arc-dithered"] = "CircleSlice5",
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

    /// <summary>Rebuilds the widget toolbars for the current platform (Mac controls and QuickDraw included).</summary>
    private void RebuildWidgetToolbars()
    {
        if (_widgetsRibbonTab is null)
        {
            _widgetsRibbonTab = new TabItem { Header = "Widgets" };
            var design = RibbonTabs.Items.OfType<TabItem>().FirstOrDefault(item => (item.Header as string) == "Design");
            RibbonTabs.Items.Insert(design is null ? RibbonTabs.Items.Count : RibbonTabs.Items.IndexOf(design) + 1, _widgetsRibbonTab);
        }

        _widgetsRibbonTab.Visibility = _widgetRegistry.Definitions.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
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

        foreach (var (kind, widgets) in WidgetKinds.Group(definitions))
        {
            AddGroup(WidgetKinds.Title(kind), widgets);
        }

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

    /// <summary>Titles of the ribbon gallery groups in display order (for self-checks).</summary>
    internal string[] WidgetGalleryGroupTitles() =>
        _widgetsRibbonTab is { Visibility: Visibility.Visible, Content: ScrollViewer { Content: StackPanel panel } }
            ? panel.Children.OfType<Border>()
                .Select(border => ((border.Child as Grid)?.Children.OfType<TextBlock>().FirstOrDefault())?.Text ?? string.Empty)
                .ToArray()
            : [];

    /// <summary>Smoke-test check: the gallery shows the current platform's widgets grouped by kind in the fixed order, and changes on platform switch.</summary>
    internal string? SelfTestWidgetGallery()
    {
        var original = _platform;
        var originalTab = WorkspaceTabs.SelectedItem;
        try
        {
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var id in new[] { "mac", "dos-x86", "mac" })
            {
                ApplyPlatform(DesignerPlatforms.For(id));
                var expected = WidgetKinds.Group(_widgetRegistry.Definitions).Select(g => WidgetKinds.Title(g.Kind)).ToArray();
                var actual = WidgetGalleryGroupTitles();
                if (expected.Length == 0 || !expected.SequenceEqual(actual))
                {
                    return $"{id}: gallery groups [{string.Join(", ", actual)}] differ from kinds [{string.Join(", ", expected)}].";
                }

                seen[id] = string.Join('|', _widgetsRibbonTab!.Content is ScrollViewer { Content: StackPanel p }
                    ? p.Children.OfType<Border>().SelectMany(b => ((b.Child as Grid)?.Children.OfType<WrapPanel>().FirstOrDefault()?.Children.OfType<Button>() ?? []).Select(x => (string)x.Tag))
                    : []);
            }

            return seen["mac"] == seen["dos-x86"] ? "Widget gallery did not change with the platform." : null;
        }
        finally
        {
            ApplyPlatform(original);
            WorkspaceTabs.SelectedItem = originalTab;
        }
    }
}
