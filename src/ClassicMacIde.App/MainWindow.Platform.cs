using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// Switches the designer between platform modules (Mac, DOS, ...): registries, palettes and the
/// hardware list all come from the project's <see cref="IDesignerPlatform"/>.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// True for a project built from LVGL widgets whose platform registry differs from them: a Mac LVGL form (not the
    /// System 7 controls), an Atari ST or Acorn LVGL form (no other designer there).
    /// </summary>
    private bool CurrentProjectIsLvglForm =>
        (_platform.Id == ClassicMacProject.DefaultPlatformId || ClassicMacIde.Core.Platforms.Source.LvglForms.Includes(_platform.Id)) &&
        _formTypeName == ClassicMacIde.Core.Platforms.Source.MacLvglForm.FormTypeName;

    private void ApplyPlatform(IDesignerPlatform platform, DesignerWidgetRegistry? widgets = null)
    {
        _platform = platform;
        _widgetRegistry = widgets ?? platform.CreateWidgetRegistry();
        _componentRegistry = platform.CreateComponentRegistry();

        var wasLoading = _loadingProject;
        _loadingProject = true;
        try
        {
            TargetProfileSelector.ItemsSource = platform.TargetProfiles;
            TargetProfileSelector.SelectedIndex = 0;
        }
        finally
        {
            _loadingProject = wasLoading;
        }

        WidgetPalette.ItemsSource = _widgetRegistry.Definitions
            .Where(definition => definition.Category == DesignerWidgetCategory.Controls)
            .ToArray();
        GraphicsPalette.ItemsSource = _widgetRegistry.Definitions
            .Where(definition => definition.Category == DesignerWidgetCategory.Graphics)
            .ToArray();
        NonVisualComponentPalette.ItemsSource = _componentRegistry.Definitions;
        RibbonComponentPalette.ItemsSource = _componentRegistry.Definitions;
        GraphicsPalette.SelectedIndex = GraphicsPalette.Items.Count > 0 ? 0 : -1;
        var firstWidget = _widgetRegistry.Definitions.FirstOrDefault(
            definition => definition.Id == "button") ??
            _widgetRegistry.Definitions.FirstOrDefault(
                definition => definition.Category == DesignerWidgetCategory.Controls);
        WidgetPalette.SelectedItem = firstWidget;
        var initialComponent = _componentRegistry.Definitions.FirstOrDefault();
        NonVisualComponentPalette.SelectedItem = initialComponent;
        RibbonComponentPalette.SelectedItem = initialComponent;
        WidgetPaletteTitle.Text = platform.Id == "mac" && widgets is null ? "System 7 controls" : platform.DisplayName + " controls";
        RebuildWidgetToolbars();
        ApplyPetwinGrid();
        ApplyPlatformEditors();
        UpdateBuildRunAvailability();
    }

    /// <summary>Preview for widgets that have no dedicated WPF renderer (non-Mac platforms).</summary>
    private static FrameworkElement CreateGenericWidgetPreview(
        DesignerControl model,
        DesignerWidgetDefinition definition) =>
        new Border
        {
            BorderBrush = Brushes.DimGray,
            BorderThickness = new Thickness(1),
            Background = Brushes.Black,
            Child = new TextBlock
            {
                Text = string.IsNullOrEmpty(model.Text) ? definition.DisplayName : model.Text,
                Foreground = Brushes.WhiteSmoke,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };
}
