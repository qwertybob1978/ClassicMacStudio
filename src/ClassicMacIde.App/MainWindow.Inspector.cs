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

/// <summary>Property inspector for widgets.</summary>
public partial class MainWindow
{
    private void RefreshPropertyInspector(DesignerControl? model)
    {
        _updatingProperties = true;
        var enabled = model is not null && _selectedControlIds.Count == 1;
        InspectorTabs.SelectedIndex = 0;
        ControlTextLabel.Visibility = Visibility.Visible;
        ControlTextEditor.Visibility = Visibility.Visible;
        ControlGeometryEditors.Visibility = Visibility.Visible;
        FormPropertyEditors.Visibility = Visibility.Collapsed;
        WidgetPropertiesLabel.Text = "Widget properties";
        ControlTextEditor.IsEnabled = enabled;
        ControlXEditor.IsEnabled = enabled;
        ControlYEditor.IsEnabled = enabled;
        ControlWidthEditor.IsEnabled = enabled;
        ControlHeightEditor.IsEnabled = enabled;
        WidgetPropertyEditors.Children.Clear();
        if (model is null)
        {
            ControlTextLabel.Visibility = Visibility.Collapsed;
            ControlTextEditor.Visibility = Visibility.Collapsed;
            ControlGeometryEditors.Visibility = Visibility.Collapsed;
            RefreshEventInspector(
                "The form has no events.",
                [],
                new Dictionary<string, string>(StringComparer.Ordinal));
            ControlIdText.Text = "Form";
            ControlTextEditor.Text = string.Empty;
            ControlXEditor.Text = string.Empty;
            ControlYEditor.Text = string.Empty;
            ControlWidthEditor.Text = string.Empty;
            ControlHeightEditor.Text = string.Empty;
            WidgetPropertiesLabel.Text = "Form properties";
            FormPropertyEditors.Visibility = Visibility.Visible;
            RefreshFormPropertiesInspector();
            _updatingProperties = false;
            return;
        }

        if (_selectedControlIds.Count > 1)
        {
            RefreshEventInspector(
                $"{_selectedControlIds.Count} widgets selected",
                [],
                new Dictionary<string, string>(StringComparer.Ordinal));
            ControlIdText.Text = $"{_selectedControlIds.Count} widgets selected";
            ControlTextEditor.Text = string.Empty;
            ControlXEditor.Text = string.Empty;
            ControlYEditor.Text = string.Empty;
            ControlWidthEditor.Text = string.Empty;
            ControlHeightEditor.Text = string.Empty;
            EventOwnerText.Text = $"{_selectedControlIds.Count} widgets selected";
            _updatingProperties = false;
            return;
        }

        var definition = _widgetRegistry.GetRequired(model.WidgetTypeId);
        ControlIdText.Text = $"{definition.DisplayName} — {model.Id}";
        ControlTextEditor.Text = model.Text;
        ControlXEditor.Text = model.X.ToString("0.##", CultureInfo.InvariantCulture);
        ControlYEditor.Text = model.Y.ToString("0.##", CultureInfo.InvariantCulture);
        ControlWidthEditor.Text = model.Width.ToString("0.##", CultureInfo.InvariantCulture);
        ControlHeightEditor.Text = model.Height.ToString("0.##", CultureInfo.InvariantCulture);
        var showColorProperties =
            TargetProfileSelector.SelectedItem is MacTargetProfile { IsColor: true };
        foreach (var property in definition.Properties)
        {
            if (property.EditorKind == DesignerWidgetPropertyEditorKind.Color &&
                !showColorProperties)
            {
                continue;
            }

            WidgetPropertyEditors.Children.Add(
                new TextBlock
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
                        model.Properties.GetValueOrDefault(property.Id),
                        out var value) && value,
                    Tag = property.Id,
                };
                editor.Checked += WidgetBooleanProperty_Changed;
                editor.Unchecked += WidgetBooleanProperty_Changed;
                WidgetPropertyEditors.Children.Add(editor);
            }
            else
            {
                var editor = new TextBox
                {
                    Text = model.Properties.GetValueOrDefault(property.Id) ??
                        property.DefaultValue,
                    Tag = property.Id,
                    AcceptsReturn =
                        property.EditorKind == DesignerWidgetPropertyEditorKind.MultiLineText,
                    TextWrapping =
                        property.EditorKind == DesignerWidgetPropertyEditorKind.MultiLineText
                            ? TextWrapping.Wrap
                            : TextWrapping.NoWrap,
                    ToolTip = property.EditorKind == DesignerWidgetPropertyEditorKind.Color
                        ? "Enter a hexadecimal RGB color such as #3366CC."
                        : null,
                    Height =
                        property.EditorKind == DesignerWidgetPropertyEditorKind.MultiLineText
                            ? 56
                            : double.NaN,
                };
                editor.LostFocus += WidgetTextProperty_LostFocus;
                WidgetPropertyEditors.Children.Add(editor);
            }
        }

        RefreshEventInspector(
            $"{definition.DisplayName} — {model.Id}",
            definition.Events,
            model.Events);
        _updatingProperties = false;
    }

    private void RefreshEventInspector(
        string ownerText,
        IReadOnlyList<DesignerWidgetEventDefinition> events,
        IReadOnlyDictionary<string, string> bindings)
    {
        EventEditors.Items.Clear();
        EventEditors.IsEnabled = false;
        EventOwnerText.Text = ownerText;
        EventHintText.Text = string.Empty;
        if (events.Count == 0)
        {
            EventHintText.Text = "This object type does not expose any events.";
            return;
        }

        InspectorTabs.SelectedIndex = 1;
        EventEditors.IsEnabled = _projectFilePath is not null;
        EventHintText.Text = _projectFilePath is null
            ? "Create or open a project to enable code event handlers."
            : "Enter a handler name, then use Go (or double-click the value) to create or open its code.";
        foreach (var eventDefinition in events)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(60),
            });
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star),
            });
            row.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(36),
            });
            row.Children.Add(new TextBlock
            {
                Text = eventDefinition.DisplayName,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0),
            });
            var handlerEditor = new TextBox
            {
                Text = bindings.GetValueOrDefault(eventDefinition.Id) ?? string.Empty,
                Tag = eventDefinition.Id,
                MinWidth = 72,
                Margin = new Thickness(0, 0, 4, 0),
            };
            handlerEditor.LostFocus += EventHandlerEditor_LostFocus;
            handlerEditor.MouseDoubleClick += EventHandlerEditor_MouseDoubleClick;
            Grid.SetColumn(handlerEditor, 1);
            row.Children.Add(handlerEditor);
            var openButton = new Button
            {
                Content = "Go",
                Tag = eventDefinition.Id,
                ToolTip = "Create or open the event implementation",
            };
            openButton.Click += OpenEventHandler_Click;
            Grid.SetColumn(openButton, 2);
            row.Children.Add(openButton);
            EventEditors.Items.Add(row);
        }
    }

    private void CommonProperty_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties || _selectedControlId is null)
        {
            return;
        }

        var model = FindControl(_selectedControlId);
        if (model is null)
        {
            return;
        }

        if (!double.TryParse(ControlXEditor.Text, CultureInfo.InvariantCulture, out var x) ||
            !double.TryParse(ControlYEditor.Text, CultureInfo.InvariantCulture, out var y) ||
            !double.TryParse(ControlWidthEditor.Text, CultureInfo.InvariantCulture, out var width) ||
            !double.TryParse(ControlHeightEditor.Text, CultureInfo.InvariantCulture, out var height))
        {
            StatusText.Text = "Position and size values must be valid numbers.";
            RefreshPropertyInspector(model);
            return;
        }

        try
        {
            if (SnapToGridToggle.IsChecked == true)
            {
                if (!TryGetGridSpacing(out var spacing))
                {
                    RefreshPropertyInspector(model);
                    return;
                }

                x = DesignerGeometry.Snap(x, spacing);
                y = DesignerGeometry.Snap(y, spacing);
                width = Math.Max(1, DesignerGeometry.Snap(width, spacing));
                height = Math.Max(1, DesignerGeometry.Snap(height, spacing));
            }

            var updated = model.WithText(ControlTextEditor.Text)
                .WithGeometry(x, y, width, height);
            _widgetRegistry.ValidateControl(updated);
            if (!updated.FitsWithin(FormCanvas.Width, FormCanvas.Height))
            {
                throw new ArgumentException("The widget must fit inside the target form.");
            }

            UpdateControlModel(updated);
            ReplaceWidgetView(updated);
            MarkProjectDirty();
        }
        catch (ArgumentException error)
        {
            StatusText.Text = error.Message;
            RefreshPropertyInspector(model);
        }
    }

    private void WidgetBooleanProperty_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties ||
            _selectedControlId is null ||
            sender is not CheckBox editor ||
            editor.Tag is not string propertyId)
        {
            return;
        }

        UpdateWidgetProperty(propertyId, editor.IsChecked == true ? "true" : "false");
    }

    private void WidgetTextProperty_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!_updatingProperties &&
            _selectedControlId is not null &&
            sender is TextBox editor &&
            editor.Tag is string propertyId)
        {
            UpdateWidgetProperty(propertyId, editor.Text);
        }
    }

    private void UpdateWidgetProperty(string propertyId, string value)
    {
        if (_selectedControlId is null ||
            FindControl(_selectedControlId) is not DesignerControl model)
        {
            return;
        }

        try
        {
            var updated = model.WithProperty(propertyId, value);
            _widgetRegistry.ValidateControl(updated);
            UpdateControlModel(updated);
            ReplaceWidgetView(updated);
            MarkProjectDirty();
        }
        catch (ArgumentException error)
        {
            StatusText.Text = error.Message;
            RefreshPropertyInspector(model);
        }
    }

    private static List<string> ReadLines(string? text) =>
        (text ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    private static int ParseInteger(string? text, int fallback) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
}
