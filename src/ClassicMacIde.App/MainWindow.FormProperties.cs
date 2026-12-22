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

/// <summary>Form-level properties and the form preview.</summary>
public partial class MainWindow
{
    private void RefreshFormPropertiesInspector()
    {
        if (TargetProfileSelector.SelectedItem is not MacTargetProfile profile)
        {
            return;
        }

        var wasUpdatingProperties = _updatingProperties;
        _updatingProperties = true;
        FormTitleBarEditor.IsChecked = _formProperties.ShowTitleBar;
        FormResizableEditor.IsChecked = _formProperties.Resizable;
        FormCloseBoxEditor.IsChecked = _formProperties.HasCloseBox;
        FormZoomBoxEditor.IsChecked = _formProperties.HasZoomBox;
        FormMovableEditor.IsChecked = _formProperties.Movable;
        FormVisibleEditor.IsChecked = _formProperties.Visible;
        FormCenterOnScreenEditor.IsChecked = _formProperties.CenterOnScreen;
        FormResizableEditor.IsEnabled = _formProperties.ShowTitleBar;
        FormCloseBoxEditor.IsEnabled = _formProperties.ShowTitleBar;
        FormZoomBoxEditor.IsEnabled = _formProperties.ShowTitleBar;
        FormMovableEditor.IsEnabled = _formProperties.ShowTitleBar;
        FormWidthEditor.Text = _formProperties.GetClientWidth(profile)
            .ToString(CultureInfo.InvariantCulture);
        FormHeightEditor.Text = _formProperties.GetClientHeight(profile)
            .ToString(CultureInfo.InvariantCulture);
        FormLeftEditor.Text = _formProperties.Left.ToString(CultureInfo.InvariantCulture);
        FormTopEditor.Text = _formProperties.Top.ToString(CultureInfo.InvariantCulture);
        FormLeftEditor.IsEnabled = !_formProperties.CenterOnScreen;
        FormTopEditor.IsEnabled = !_formProperties.CenterOnScreen;
        _updatingProperties = wasUpdatingProperties;
    }

    private void FormBooleanProperty_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties ||
            sender is not CheckBox editor ||
            editor.Tag is not string propertyId)
        {
            return;
        }

        var value = editor.IsChecked == true;
        var updated = propertyId switch
        {
            "showTitleBar" => _formProperties with
            {
                ShowTitleBar = value,
                Resizable = value && _formProperties.Resizable,
                HasCloseBox = value && _formProperties.HasCloseBox,
                HasZoomBox = value && _formProperties.HasZoomBox,
                Movable = value && _formProperties.Movable,
            },
            "resizable" => _formProperties with { Resizable = value },
            "hasCloseBox" => _formProperties with { HasCloseBox = value },
            "hasZoomBox" => _formProperties with { HasZoomBox = value },
            "movable" => _formProperties with { Movable = value },
            "visible" => _formProperties with { Visible = value },
            "centerOnScreen" => _formProperties with { CenterOnScreen = value },
            _ => _formProperties,
        };
        ApplyFormProperties(updated);
    }

    private void FormGeometryProperty_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_updatingProperties ||
            sender is not TextBox editor ||
            editor.Tag is not string propertyId)
        {
            return;
        }

        if (!int.TryParse(
                editor.Text,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var value))
        {
            StatusText.Text = "Form size and position values must be whole numbers.";
            RefreshFormPropertiesInspector();
            return;
        }

        var updated = propertyId switch
        {
            "width" => _formProperties with { Width = value },
            "height" => _formProperties with { Height = value },
            "left" => _formProperties with { Left = value },
            "top" => _formProperties with { Top = value },
            _ => _formProperties,
        };
        ApplyFormProperties(updated);
    }

    private void ApplyFormProperties(MacFormProperties updated)
    {
        if (TargetProfileSelector.SelectedItem is not MacTargetProfile profile)
        {
            return;
        }

        try
        {
            updated.ValidateFor(profile);
        }
        catch (ArgumentException error)
        {
            StatusText.Text = error.Message;
            RefreshFormPropertiesInspector();
            return;
        }

        if (_controls.Any(control =>
                !control.Model.FitsWithin(
                    updated.GetClientWidth(profile),
                    updated.GetClientHeight(profile))))
        {
            StatusText.Text = "All widgets must fit inside the configured form bounds.";
            RefreshFormPropertiesInspector();
            return;
        }

        if (updated == _formProperties)
        {
            return;
        }

        _formProperties = updated;
        UpdateFormPreview(profile);
        RefreshFormPropertiesInspector();
        MarkProjectDirty();
    }

    private void UpdateFormPreview(MacTargetProfile? profile = null)
    {
        profile ??= TargetProfileSelector.SelectedItem as MacTargetProfile;
        if (profile is null)
        {
            return;
        }

        var clientWidth = profile.IsFullScreen
            ? profile.ScreenWidth
            : Math.Clamp(_formProperties.GetClientWidth(profile), 100, Math.Max(100, profile.ScreenWidth - 50));
        var clientHeight = profile.IsFullScreen
            ? profile.ScreenHeight
            : Math.Clamp(_formProperties.GetClientHeight(profile), 60, Math.Max(60, profile.ScreenHeight - 80));
        var titleBarHeight = _formProperties.ShowTitleBar ? 20 : 0;
        FormFrame.Width = clientWidth + 2;
        FormFrame.Height = clientHeight + titleBarHeight + 2;
        FormCanvas.Width = clientWidth;
        FormCanvas.Height = clientHeight;
        FormTitleBarRow.Height = new GridLength(titleBarHeight);
        FormTitleBar.Visibility = _formProperties.ShowTitleBar
            ? Visibility.Visible
            : Visibility.Collapsed;
        FormCloseBox.Visibility = _formProperties.HasCloseBox
            ? Visibility.Visible
            : Visibility.Collapsed;
        FormZoomBox.Visibility = _formProperties.HasZoomBox
            ? Visibility.Visible
            : Visibility.Collapsed;
        FormGrowBox.Visibility = _formProperties.Resizable
            ? Visibility.Visible
            : Visibility.Collapsed;
        Canvas.SetLeft(
            FormFrame,
            _formProperties.CenterOnScreen
                ? (profile.ScreenWidth - FormFrame.Width) / 2
                : Math.Clamp(_formProperties.Left, 0, Math.Max(0, profile.ScreenWidth - FormFrame.Width)));
        Canvas.SetTop(
            FormFrame,
            _formProperties.CenterOnScreen
                ? (profile.ScreenHeight - FormFrame.Height) / 2
                : Math.Clamp(_formProperties.Top, 0, Math.Max(0, profile.ScreenHeight - FormFrame.Height)));
    }

    private void FormTitleEditor_LostFocus(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FormTitleEditor.Text))
        {
            FormTitleEditor.Text = FormTitle.Text;
            StatusText.Text = "Form title cannot be empty.";
            return;
        }

        if (!string.Equals(FormTitle.Text, FormTitleEditor.Text, StringComparison.Ordinal))
        {
            FormTitle.Text = FormTitleEditor.Text;
            MarkProjectDirty();
        }
    }

    private void FormTypeNameEditor_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!MacFormCodeGenerator.IsValidFormTypeName(FormTypeNameEditor.Text))
        {
            FormTypeNameEditor.Text = _formTypeName;
            StatusText.Text =
                "Form type name must be a C identifier with at most 31 letters, digits, or underscores.";
            return;
        }

        if (!string.Equals(_formTypeName, FormTypeNameEditor.Text, StringComparison.Ordinal))
        {
            var newFormTypeName = FormTypeNameEditor.Text;
            try
            {
                UpdateBoundEventHandlerFormTypes(_formTypeName, newFormTypeName);
                _formTypeName = newFormTypeName;
                // The rename rewrote user_events.c, which cannot be undone
                // from memory, so earlier undo steps would be inconsistent.
                MarkProjectDirty(record: false);
                ResetHistory();
            }
            catch (Exception error) when (
                error is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                FormTypeNameEditor.Text = _formTypeName;
                StatusText.Text = $"Could not update event handler signatures: {error.Message}";
            }
        }
    }
}
