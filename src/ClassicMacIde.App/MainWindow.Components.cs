using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>Nonvisual components: tray, palette, inspector, menu bar preview.</summary>
public partial class MainWindow
{
    private void AddNonVisualComponent_Click(object sender, RoutedEventArgs e)
    {
        if (NonVisualComponentPalette.SelectedItem is not DesignerNonVisualComponentDefinition definition)
        {
            StatusText.Text = "Choose a component type before adding it.";
            return;
        }

        var id = CreateNextNonVisualComponentId(definition.Id);
        var component = _componentRegistry.CreateComponent(id, definition.Id);
        _nonVisualComponents.Add(component);
        _selectedNonVisualComponentId = component.Id;
        MarkProjectDirty();
        RefreshNonVisualComponentTray();
        NonVisualComponentTray.SelectedItem = component;
        RefreshMenuBarPreview();
        StatusText.Text = $"Added {definition.DisplayName} component {component.Id}.";
    }

    private void NonVisualComponentPalette_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_synchronizingComponentPaletteSelection)
        {
            return;
        }

        _synchronizingComponentPaletteSelection = true;
        RibbonComponentPalette.SelectedItem = NonVisualComponentPalette.SelectedItem;
        _synchronizingComponentPaletteSelection = false;
    }

    private void RibbonComponentPalette_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_synchronizingComponentPaletteSelection)
        {
            return;
        }

        _synchronizingComponentPaletteSelection = true;
        NonVisualComponentPalette.SelectedItem = RibbonComponentPalette.SelectedItem;
        _synchronizingComponentPaletteSelection = false;
    }

    private void RemoveNonVisualComponent_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedNonVisualComponentId is null)
        {
            StatusText.Text = "Select a component in the tray to remove it.";
            return;
        }

        var referencedByTransfer = _nonVisualComponents.Any(component =>
            component.ComponentTypeId == "protocol-transfer" &&
            component.Properties.GetValueOrDefault("serialPortId") ==
                _selectedNonVisualComponentId);
        if (referencedByTransfer)
        {
            StatusText.Text =
                "Remove or reassign the protocol component before removing its serial port.";
            return;
        }

        _nonVisualComponents.RemoveAll(
            component => component.Id == _selectedNonVisualComponentId);
        _selectedNonVisualComponentId = null;
        RefreshNonVisualComponentTray();
        RefreshPropertyInspector(null);
        RefreshMenuBarPreview();
        MarkProjectDirty();
        StatusText.Text = "Removed the selected nonvisual component.";
    }

    private void NonVisualComponentTray_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_loadingProject ||
            NonVisualComponentTray.SelectedItem is not DesignerNonVisualComponent component)
        {
            return;
        }

        _selectedControlIds.Clear();
        _selectedControlId = null;
        _selectedNonVisualComponentId = component.Id;
        UpdateSelectionVisuals();
        RefreshNonVisualComponentInspector(component);
    }

    private string CreateNextNonVisualComponentId(string componentTypeId)
    {
        var prefix = string.Concat(componentTypeId.Split('-')
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
        var usedIds = _controls.Select(control => control.Model.Id)
            .Concat(_nonVisualComponents.Select(component => component.Id))
            .ToHashSet(StringComparer.Ordinal);
        for (var index = 1; index < int.MaxValue; index++)
        {
            var candidate = $"{prefix}{index}";
            if (!usedIds.Contains(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("No component identifier is available.");
    }

    private void RefreshNonVisualComponentTray()
    {
        var selectedId = _selectedNonVisualComponentId;
        NonVisualComponentTray.ItemsSource = _nonVisualComponents.ToArray();
        NonVisualComponentTray.SelectedItem = _nonVisualComponents.FirstOrDefault(
            component => component.Id == selectedId);
    }

    private void RefreshMenuBarPreview()
    {
        DesignerMenuTitles.Children.Clear();
        var menuTitles = _nonVisualComponents
            .Where(component => component.ComponentTypeId == "menu-item")
            .Select(component =>
                component.Properties.GetValueOrDefault("menuTitle") ?? string.Empty)
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var previewText = menuTitles.Length == 0
            ? "File  Edit  View  Special"
            : string.Join("  ", menuTitles);
        DesignerMenuTitles.Children.Add(new TextBlock
        {
            Text = previewText,
            FontFamily = ClassicMacFont,
            FontSize = 9,
            Foreground = Brushes.Black,
            VerticalAlignment = VerticalAlignment.Center,
        });
    }

    private void RefreshNonVisualComponentInspector(
        DesignerNonVisualComponent? component)
    {
        _updatingProperties = true;
        FormPropertyEditors.Visibility = Visibility.Collapsed;
        InspectorTabs.SelectedIndex = 0;
        ControlTextLabel.Visibility = Visibility.Collapsed;
        ControlTextEditor.Visibility = Visibility.Collapsed;
        ControlGeometryEditors.Visibility = Visibility.Collapsed;
        WidgetPropertiesLabel.Text = "Component properties";
        ControlTextEditor.IsEnabled = false;
        ControlXEditor.IsEnabled = false;
        ControlYEditor.IsEnabled = false;
        ControlWidthEditor.IsEnabled = false;
        ControlHeightEditor.IsEnabled = false;
        WidgetPropertyEditors.Children.Clear();
        if (component is null)
        {
            ControlIdText.Text = "None";
            ControlTextEditor.Clear();
            ControlTextEditor.Visibility = Visibility.Visible;
            ControlTextLabel.Visibility = Visibility.Visible;
            ControlGeometryEditors.Visibility = Visibility.Visible;
            RefreshEventInspector(
                "Select a widget or component to inspect its events.",
                [],
                new Dictionary<string, string>(StringComparer.Ordinal));
            _updatingProperties = false;
            return;
        }

        var definition = _componentRegistry.GetRequired(component.ComponentTypeId);
        ControlIdText.Text = $"{definition.DisplayName} — {component.Id}";
        foreach (var property in definition.Properties)
        {
            WidgetPropertyEditors.Children.Add(new TextBlock
            {
                Text = property.DisplayName,
                Margin = new Thickness(0, 5, 0, 2),
                FontWeight = FontWeights.SemiBold,
            });
            if (property.EditorKind == DesignerWidgetPropertyEditorKind.Boolean)
            {
                var editor = new CheckBox
                {
                    IsChecked = bool.TryParse(
                        component.Properties.GetValueOrDefault(property.Id),
                        out var value) && value,
                    Tag = property.Id,
                };
                editor.Checked += NonVisualBooleanProperty_Changed;
                editor.Unchecked += NonVisualBooleanProperty_Changed;
                WidgetPropertyEditors.Children.Add(editor);
            }
            else if (property.Id == "serialPortId")
            {
                var editor = new ComboBox
                {
                    ItemsSource = new[] { string.Empty }.Concat(
                        _nonVisualComponents
                            .Where(item => item.ComponentTypeId == "serial-port")
                            .Select(item => item.Id))
                        .ToArray(),
                    SelectedItem = component.Properties.GetValueOrDefault(property.Id) ??
                        property.DefaultValue,
                    Tag = property.Id,
                };
                editor.SelectionChanged += NonVisualChoiceProperty_Changed;
                WidgetPropertyEditors.Children.Add(editor);
            }
            else if (property.Options is not null)
            {
                var editor = new ComboBox
                {
                    ItemsSource = property.Options,
                    SelectedItem = component.Properties.GetValueOrDefault(property.Id) ??
                        property.DefaultValue,
                    Tag = property.Id,
                };
                editor.SelectionChanged += NonVisualChoiceProperty_Changed;
                WidgetPropertyEditors.Children.Add(editor);
            }
            else
            {
                var editor = new TextBox
                {
                    Text = component.Properties.GetValueOrDefault(property.Id) ??
                        property.DefaultValue,
                    Tag = property.Id,
                    AcceptsReturn =
                        property.EditorKind == DesignerWidgetPropertyEditorKind.MultiLineText,
                    TextWrapping =
                        property.EditorKind == DesignerWidgetPropertyEditorKind.MultiLineText
                            ? TextWrapping.Wrap
                            : TextWrapping.NoWrap,
                    Height =
                        property.EditorKind == DesignerWidgetPropertyEditorKind.MultiLineText
                            ? 56
                            : double.NaN,
                };
                editor.LostFocus += NonVisualTextProperty_LostFocus;
                WidgetPropertyEditors.Children.Add(editor);
            }
        }

        RefreshEventInspector(
            $"{definition.DisplayName} — {component.Id}",
            definition.Events,
            component.Events);
        _updatingProperties = false;
    }

    private bool TryBindNonVisualComponentEventHandler(
        DesignerNonVisualComponent model,
        string eventId,
        string handlerName)
    {
        var index = _nonVisualComponents.FindIndex(
            component => component.Id == model.Id);
        if (index < 0)
        {
            return false;
        }

        try
        {
            var previousHandler = model.Events.GetValueOrDefault(eventId);
            if (string.IsNullOrWhiteSpace(handlerName) &&
                string.IsNullOrWhiteSpace(previousHandler))
            {
                return true;
            }

            var updated = model.WithEvent(
                eventId,
                string.IsNullOrWhiteSpace(handlerName) ? null : handlerName);
            _componentRegistry.ValidateComponent(updated);
            if (string.IsNullOrWhiteSpace(handlerName))
            {
                _nonVisualComponents[index] = updated;
                RefreshNonVisualComponentTray();
                RefreshNonVisualComponentInspector(updated);
                MarkProjectDirty();
                StatusText.Text = $"{eventId} handler was cleared.";
                return true;
            }

            if (_projectFilePath is null)
            {
                throw new InvalidOperationException(
                    "Create or open a project before generating an event handler.");
            }

            EnsureEventHandlerImplementation(handlerName);
            if (!string.Equals(previousHandler, handlerName, StringComparison.Ordinal))
            {
                _nonVisualComponents[index] = updated;
                RefreshNonVisualComponentTray();
                RefreshNonVisualComponentInspector(updated);
                MarkProjectDirty();
            }
            StatusText.Text = $"{eventId} is bound to {handlerName}.";
            return true;
        }
        catch (Exception error) when (
            error is ArgumentException or
                InvalidDataException or
                InvalidOperationException or
                IOException or
                UnauthorizedAccessException)
        {
            StatusText.Text = error.Message;
            RefreshNonVisualComponentInspector(
                FindNonVisualComponent(model.Id));
            return false;
        }
    }

    private void NonVisualBooleanProperty_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties ||
            sender is not CheckBox editor ||
            editor.Tag is not string propertyId)
        {
            return;
        }

        UpdateNonVisualComponentProperty(
            propertyId,
            editor.IsChecked == true ? "true" : "false");
    }

    private void NonVisualChoiceProperty_Changed(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_updatingProperties ||
            sender is not ComboBox { SelectedItem: string value } editor ||
            editor.Tag is not string propertyId)
        {
            return;
        }

        UpdateNonVisualComponentProperty(propertyId, value);
    }

    private void NonVisualTextProperty_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!_updatingProperties &&
            sender is TextBox editor &&
            editor.Tag is string propertyId)
        {
            UpdateNonVisualComponentProperty(propertyId, editor.Text);
        }
    }

    private void UpdateNonVisualComponentProperty(string propertyId, string value)
    {
        if (_selectedNonVisualComponentId is null)
        {
            return;
        }

        var index = _nonVisualComponents.FindIndex(
            component => component.Id == _selectedNonVisualComponentId);
        if (index < 0)
        {
            return;
        }

        try
        {
            var updated = _nonVisualComponents[index].WithProperty(propertyId, value);
            _componentRegistry.ValidateComponent(updated);
            if (updated.ComponentTypeId == "protocol-transfer" &&
                propertyId == "serialPortId" &&
                !string.IsNullOrWhiteSpace(value) &&
                !_nonVisualComponents.Any(component =>
                    component.ComponentTypeId == "serial-port" &&
                    component.Id == value))
            {
                throw new ArgumentException(
                    $"Serial component '{value}' does not exist.");
            }
            _nonVisualComponents[index] = updated;
            RefreshNonVisualComponentTray();
            RefreshNonVisualComponentInspector(updated);
            RefreshMenuBarPreview();
            MarkProjectDirty();
        }
        catch (ArgumentException error)
        {
            StatusText.Text = error.Message;
            RefreshNonVisualComponentInspector(_nonVisualComponents[index]);
        }
    }

    private DesignerNonVisualComponent? FindNonVisualComponent(string componentId) =>
        _nonVisualComponents.FirstOrDefault(component => component.Id == componentId);
}
