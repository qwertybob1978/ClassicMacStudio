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

/// <summary>Designer surface: placing, selecting, moving, resizing and aligning widgets.</summary>
public partial class MainWindow
{
    private void WidgetPalette_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: DesignerWidgetDefinition definition })
        {
            _selectedWidgetTypeId = definition.Id;
        }
    }

    private void PaletteTabs_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, PaletteTabs))
        {
            return;
        }

        var activePalette = PaletteTabs.SelectedIndex == 1
            ? GraphicsPalette
            : WidgetPalette;
        if (activePalette.SelectedItem is DesignerWidgetDefinition definition)
        {
            _selectedWidgetTypeId = definition.Id;
        }
    }

    private void PlaceWidget_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedWidgetTypeId is null)
        {
            StatusText.Text = "Choose a widget type before placing it.";
            return;
        }

        var definition = _widgetRegistry.GetRequired(_selectedWidgetTypeId);
        var location = FindAvailableLocation(
            definition.DefaultWidth,
            definition.DefaultHeight);
        if (location is null)
        {
            StatusText.Text = "No room for another widget in this target window.";
            return;
        }

        AddWidgetAt(_selectedWidgetTypeId, location.Value.X, location.Value.Y);
    }

    private void FormCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DesignerToolSelector.SelectedIndex == 1 &&
            _selectedWidgetTypeId is not null)
        {
            var position = e.GetPosition(FormCanvas);
            AddWidgetAt(
                _selectedWidgetTypeId,
                Math.Max(0, position.X),
                Math.Max(0, position.Y));
            e.Handled = true;
            return;
        }

        ClearSelection();
    }

    private void DesignerToolSelector_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        var resizing = DesignerToolSelector.SelectedIndex == 2;
        if (FormCanvas is not null)
        {
            FormCanvas.Cursor = resizing ? Cursors.SizeNWSE : Cursors.Arrow;
            UpdateSelectionVisuals();
        }
    }

    private void GridSettings_Changed(object sender, RoutedEventArgs e) =>
        UpdateGridAppearance();

    private void GridSpacing_LostFocus(object sender, RoutedEventArgs e) =>
        UpdateGridAppearance();

    private void UpdateGridAppearance()
    {
        if (FormCanvas is null ||
            GridSpacingSelector is null ||
            !TryGetGridSpacing(out var spacing))
        {
            return;
        }

        var dots = new GeometryDrawing(
            Brushes.LightGray,
            null,
            new EllipseGeometry(new Point(0.5, 0.5), 0.5, 0.5));
        FormCanvas.Background = new DrawingBrush(dots)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, spacing, spacing),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, spacing, spacing),
            ViewboxUnits = BrushMappingMode.Absolute,
        };
        StatusText.Text = SnapToGridToggle.IsChecked == true
            ? $"Grid {spacing}px | snap enabled"
            : $"Grid {spacing}px | snap disabled";
    }

    private void AddWidgetAt(string widgetTypeId, double x, double y)
    {
        var definition = _widgetRegistry.GetRequired(widgetTypeId);
        if (SnapToGridToggle.IsChecked == true)
        {
            if (!TryGetGridSpacing(out var spacing))
            {
                return;
            }

            x = DesignerGeometry.Snap(x, spacing);
            y = DesignerGeometry.Snap(y, spacing);
        }
        var model = _widgetRegistry.CreateControl(
            CreateNextControlId(widgetTypeId),
            widgetTypeId,
            Math.Round(x, MidpointRounding.AwayFromZero),
            Math.Round(y, MidpointRounding.AwayFromZero));
        if (!model.FitsWithin(FormCanvas.Width, FormCanvas.Height))
        {
            StatusText.Text = "The selected widget does not fit at that position.";
            return;
        }

        var view = CreateWidgetView(model, definition);
        AttachWidgetInput(model.Id, view);
        Canvas.SetLeft(view, model.X);
        Canvas.SetTop(view, model.Y);
        _controls.Add((model, view));
        FormCanvas.Children.Add(view);
        SelectControl(model.Id);
        UpdateBuildRunAvailability();
        MarkProjectDirty();
    }

    private void AttachWidgetInput(string controlId, Border view)
    {
        view.AddHandler(
            UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler((_, args) =>
        {
            var model = FindControl(controlId);
            if (model is null || DesignerToolSelector.SelectedIndex == 1)
            {
                return;
            }

            if (_resizeHandles.TryGetValue(controlId, out var handles) &&
                handles.Any(handle =>
                    handle.Visibility == Visibility.Visible && handle.IsMouseOver))
            {
                return;
            }

            var additiveSelection =
                Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            SelectControl(controlId, additiveSelection);
            if (!_selectedControlIds.Contains(controlId))
            {
                args.Handled = true;
                return;
            }

            _dragStart = args.GetPosition(FormCanvas);
            if (DesignerToolSelector.SelectedIndex == 2)
            {
                _selectedControlIds.Clear();
                _selectedControlIds.Add(controlId);
                _selectedControlId = controlId;
                UpdateSelectionVisuals();
                RefreshPropertyInspector(model);
                _resizingControlId = controlId;
                _dragStartWidth = model.Width;
                _dragStartHeight = model.Height;
            }
            else
            {
                _dragOrigins.Clear();
                foreach (var selectedId in _selectedControlIds)
                {
                    if (FindControl(selectedId) is DesignerControl selected)
                    {
                        _dragOrigins[selectedId] = (selected.X, selected.Y);
                    }
                }
            }

            view.CaptureMouse();
            args.Handled = true;
        }),
            handledEventsToo: true);
        view.MouseMove += (_, args) =>
        {
            if (!view.IsMouseCaptured)
            {
                return;
            }

            var position = args.GetPosition(FormCanvas);
            if (_resizingControlId == controlId)
            {
                SetControlSize(
                    controlId,
                    _dragStartWidth + position.X - _dragStart.X,
                    _dragStartHeight + position.Y - _dragStart.Y);
                return;
            }

            MoveSelection(position);
        };
        view.MouseLeftButtonUp += (_, args) =>
        {
            if (view.IsMouseCaptured &&
                (_selectedControlIds.Contains(controlId) ||
                 _resizingControlId == controlId))
            {
                _resizingControlId = null;
                _dragOrigins.Clear();
                view.ReleaseMouseCapture();
                args.Handled = true;
            }
        };
    }

    private void MoveSelection(Point position)
    {
        if (_selectedControlId is null || _dragOrigins.Count == 0)
        {
            return;
        }

        var anchor = FindControl(_selectedControlId);
        if (anchor is null)
        {
            return;
        }

        var deltaX = position.X - _dragStart.X;
        var deltaY = position.Y - _dragStart.Y;
        if (SnapToGridToggle.IsChecked == true)
        {
            if (!TryGetGridSpacing(out var spacing))
            {
                return;
            }

            var origin = _dragOrigins[_selectedControlId];
            deltaX = DesignerGeometry.Snap(origin.X + deltaX, spacing) - origin.X;
            deltaY = DesignerGeometry.Snap(origin.Y + deltaY, spacing) - origin.Y;
        }

        var selected = _dragOrigins
            .Select(origin => (Model: FindControl(origin.Key), origin.Value))
            .Where(item => item.Model is not null)
            .Select(item => (Model: item.Model!, item.Value))
            .ToArray();
        if (selected.Length == 0)
        {
            return;
        }

        deltaX = Math.Clamp(
            deltaX,
            -selected.Min(item => item.Value.X),
            FormCanvas.Width - selected.Max(item => item.Value.X + item.Model.Width));
        deltaY = Math.Clamp(
            deltaY,
            -selected.Min(item => item.Value.Y),
            FormCanvas.Height - selected.Max(item => item.Value.Y + item.Model.Height));
        foreach (var item in selected)
        {
            var updated = item.Model.WithGeometry(
                item.Value.X + deltaX,
                item.Value.Y + deltaY,
                item.Model.Width,
                item.Model.Height);
            UpdateControlModel(updated);
            var view = _controls.First(control => control.Model.Id == updated.Id).View;
            Canvas.SetLeft(view, updated.X);
            Canvas.SetTop(view, updated.Y);
        }

        if (deltaX != 0 || deltaY != 0)
        {
            MarkProjectDirty();
        }

        RefreshPropertyInspector(FindControl(_selectedControlId));
    }

    private void ResizeControl(string controlId, double horizontalChange, double verticalChange)
    {
        if (FindControl(controlId) is not DesignerControl model)
        {
            return;
        }

        SetControlSize(
            controlId,
            model.Width + horizontalChange,
            model.Height + verticalChange);
    }

    private void ResizeFromGrip(
        string controlId,
        ResizeGripDirection direction,
        double horizontalChange,
        double verticalChange)
    {
        if (FindControl(controlId) is not DesignerControl model)
        {
            return;
        }

        var definition = _widgetRegistry.GetRequired(model.WidgetTypeId);
        var left = model.X;
        var top = model.Y;
        var right = model.X + model.Width;
        var bottom = model.Y + model.Height;
        var spacing = 0;
        if (SnapToGridToggle.IsChecked == true && !TryGetGridSpacing(out spacing))
        {
            return;
        }

        double SnapEdge(double edge) =>
            spacing > 0 ? DesignerGeometry.Snap(edge, spacing) : edge;

        if (direction is ResizeGripDirection.NorthWest or
            ResizeGripDirection.West or
            ResizeGripDirection.SouthWest)
        {
            left = Math.Clamp(
                SnapEdge(left + horizontalChange),
                0,
                right - definition.MinimumWidth);
        }
        else if (direction is ResizeGripDirection.NorthEast or
            ResizeGripDirection.East or
            ResizeGripDirection.SouthEast)
        {
            right = Math.Clamp(
                SnapEdge(right + horizontalChange),
                left + definition.MinimumWidth,
                FormCanvas.Width);
        }

        if (direction is ResizeGripDirection.NorthWest or
            ResizeGripDirection.North or
            ResizeGripDirection.NorthEast)
        {
            top = Math.Clamp(
                SnapEdge(top + verticalChange),
                0,
                bottom - definition.MinimumHeight);
        }
        else if (direction is ResizeGripDirection.SouthWest or
            ResizeGripDirection.South or
            ResizeGripDirection.SouthEast)
        {
            bottom = Math.Clamp(
                SnapEdge(bottom + verticalChange),
                top + definition.MinimumHeight,
                FormCanvas.Height);
        }

        SetControlGeometry(model, left, top, right - left, bottom - top);
    }

    private void MoveLineEndpoint(
        string controlId,
        bool isStart,
        double horizontalChange,
        double verticalChange)
    {
        if (FindControl(controlId) is not DesignerControl { WidgetTypeId: "graphic-line" } model)
        {
            return;
        }

        var start = new Point(
            model.X + model.Width * ParseInteger(model.Properties.GetValueOrDefault("startX"), 0) / 100,
            model.Y + model.Height * ParseInteger(model.Properties.GetValueOrDefault("startY"), 0) / 100);
        var end = new Point(
            model.X + model.Width * ParseInteger(model.Properties.GetValueOrDefault("endX"), 100) / 100,
            model.Y + model.Height * ParseInteger(model.Properties.GetValueOrDefault("endY"), 100) / 100);
        var moved = isStart ? start : end;
        moved.Offset(horizontalChange, verticalChange);
        if (SnapToGridToggle.IsChecked == true)
        {
            if (!TryGetGridSpacing(out var spacing))
            {
                return;
            }

            moved.X = DesignerGeometry.Snap(moved.X, spacing);
            moved.Y = DesignerGeometry.Snap(moved.Y, spacing);
        }

        moved.X = Math.Clamp(moved.X, 0, FormCanvas.Width);
        moved.Y = Math.Clamp(moved.Y, 0, FormCanvas.Height);
        if (isStart)
        {
            start = moved;
        }
        else
        {
            end = moved;
        }

        var definition = _widgetRegistry.GetRequired(model.WidgetTypeId);
        var left = Math.Min(start.X, end.X);
        var top = Math.Min(start.Y, end.Y);
        var right = Math.Max(start.X, end.X);
        var bottom = Math.Max(start.Y, end.Y);
        EnsureMinimumSpan(ref left, ref right, definition.MinimumWidth, FormCanvas.Width);
        EnsureMinimumSpan(ref top, ref bottom, definition.MinimumHeight, FormCanvas.Height);
        var width = right - left;
        var height = bottom - top;
        var updated = model.WithGeometry(left, top, width, height)
            .WithProperty("startX", ToPercent(start.X - left, width))
            .WithProperty("startY", ToPercent(start.Y - top, height))
            .WithProperty("endX", ToPercent(end.X - left, width))
            .WithProperty("endY", ToPercent(end.Y - top, height));
        SetControlGeometry(updated, left, top, width, height);
    }

    private static void EnsureMinimumSpan(
        ref double leading,
        ref double trailing,
        double minimum,
        double surfaceSize)
    {
        if (trailing - leading >= minimum)
        {
            return;
        }

        var center = (leading + trailing) / 2;
        leading = Math.Clamp(center - minimum / 2, 0, surfaceSize - minimum);
        trailing = leading + minimum;
    }

    private static string ToPercent(double offset, double span) =>
        Math.Clamp(
            (int)Math.Round(offset * 100 / span, MidpointRounding.AwayFromZero),
            0,
            100).ToString(CultureInfo.InvariantCulture);

    private void SetControlSize(string controlId, double width, double height)
    {
        if (FindControl(controlId) is not DesignerControl model)
        {
            return;
        }

        var definition = _widgetRegistry.GetRequired(model.WidgetTypeId);
        if (SnapToGridToggle.IsChecked == true)
        {
            if (!TryGetGridSpacing(out var spacing))
            {
                return;
            }

            width = DesignerGeometry.Snap(width, spacing);
            height = DesignerGeometry.Snap(height, spacing);
        }

        width = Math.Clamp(
            width,
            definition.MinimumWidth,
            Math.Max(definition.MinimumWidth, FormCanvas.Width - model.X));
        height = Math.Clamp(
            height,
            definition.MinimumHeight,
            Math.Max(definition.MinimumHeight, FormCanvas.Height - model.Y));
        SetControlGeometry(model, model.X, model.Y, width, height);
    }

    private void SetControlGeometry(
        DesignerControl model,
        double x,
        double y,
        double width,
        double height)
    {
        var updated = model.WithGeometry(x, y, width, height);
        _widgetRegistry.ValidateControl(updated);
        if (!updated.FitsWithin(FormCanvas.Width, FormCanvas.Height))
        {
            return;
        }

        UpdateControlModel(updated);
        var view = _controls.First(control => control.Model.Id == model.Id).View;
        view.Width = width;
        view.Height = height;
        Canvas.SetLeft(view, x);
        Canvas.SetTop(view, y);
        if (_gripCanvases.TryGetValue(model.Id, out var canvas))
        {
            canvas.Width = Math.Max(0, width - 2);
            canvas.Height = Math.Max(0, height - 2);
        }
        RefreshGraphicLineView(updated);
        MarkProjectDirty();
        RefreshPropertyInspector(updated);
    }

    private void SelectControl(string controlId, bool toggleSelection = false)
    {
        _selectedNonVisualComponentId = null;
        NonVisualComponentTray.SelectedItem = null;
        if (toggleSelection && _selectedControlIds.Contains(controlId))
        {
            _selectedControlIds.Remove(controlId);
            if (_selectedControlId == controlId)
            {
                _selectedControlId = _selectedControlIds.LastOrDefault();
            }
        }
        else if (toggleSelection)
        {
            _selectedControlIds.Add(controlId);
            _selectedControlId = controlId;
        }
        else
        {
            _selectedControlIds.Clear();
            _selectedControlIds.Add(controlId);
            _selectedControlId = controlId;
        }

        UpdateSelectionVisuals();
        RefreshPropertyInspector(
            _selectedControlId is null ? null : FindControl(_selectedControlId));
    }

    private void ClearSelection()
    {
        _selectedControlIds.Clear();
        _selectedControlId = null;
        _selectedNonVisualComponentId = null;
        NonVisualComponentTray.SelectedItem = null;
        UpdateSelectionVisuals();
        RefreshPropertyInspector(null);
    }

    private void UpdateSelectionVisuals()
    {
        foreach (var (model, view) in _controls)
        {
            var selected = _selectedControlIds.Contains(model.Id);
            var showGrips = selected && _selectedControlIds.Count == 1;
            view.BorderBrush = selected ? Brushes.Black : Brushes.Transparent;
            view.BorderThickness = new Thickness(selected ? 2 : 1);
            if (_resizeHandles.TryGetValue(model.Id, out var handles))
            {
                foreach (var handle in handles)
                {
                    handle.Visibility = showGrips ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        RefreshComponentTree();
        var canAlign = _selectedControlIds.Count > 1;
        AlignLeftButton.IsEnabled = canAlign;
        AlignRightButton.IsEnabled = canAlign;
        AlignTopButton.IsEnabled = canAlign;
        AlignBottomButton.IsEnabled = canAlign;
    }

    private void AlignControls_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string alignmentText } ||
            !Enum.TryParse<DesignerControlAlignment>(
                alignmentText,
                ignoreCase: true,
                out var alignment))
        {
            return;
        }

        var selected = _selectedControlIds
            .Select(FindControl)
            .Where(control => control is not null)
            .Cast<DesignerControl>()
            .ToArray();
        if (selected.Length < 2)
        {
            return;
        }

        var aligned = DesignerGeometry.Align(selected, alignment);
        if (aligned.Any(control =>
                !control.FitsWithin(FormCanvas.Width, FormCanvas.Height)))
        {
            StatusText.Text = "Alignment would place a widget outside the form.";
            return;
        }

        foreach (var model in aligned)
        {
            UpdateControlModel(model);
            var view = _controls.First(control => control.Model.Id == model.Id).View;
            Canvas.SetLeft(view, model.X);
            Canvas.SetTop(view, model.Y);
        }

        MarkProjectDirty();
        RefreshPropertyInspector(
            _selectedControlId is null ? null : FindControl(_selectedControlId));
    }

    private bool TryGetGridSpacing(out int spacing)
    {
        if (GridSpacingSelector is not null &&
            int.TryParse(
                GridSpacingSelector.Text,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out spacing) &&
            spacing is >= 2 and <= 64)
        {
            return true;
        }

        spacing = 0;
        if (StatusText is not null)
        {
            StatusText.Text = "Grid spacing must be an integer from 2 to 64 pixels.";
        }

        return false;
    }

    private void UpdateControlModel(DesignerControl updated)
    {
        var index = _controls.FindIndex(control => control.Model.Id == updated.Id);
        if (index >= 0)
        {
            _controls[index] = (updated, _controls[index].View);
        }
    }

    private void ReplaceWidgetView(DesignerControl model)
    {
        var index = _controls.FindIndex(control => control.Model.Id == model.Id);
        if (index < 0 || _widgetRegistry.Definitions.All(definition => definition.Id != model.WidgetTypeId))
        {
            // Unknown here: the form still holds controls of another platform while the platform is being switched.
            return;
        }

        var oldView = _controls[index].View;
        var newView = CreateWidgetView(model, _widgetRegistry.GetRequired(model.WidgetTypeId));
        AttachWidgetInput(model.Id, newView);
        Canvas.SetLeft(newView, model.X);
        Canvas.SetTop(newView, model.Y);
        newView.BorderBrush = Brushes.Black;
        newView.BorderThickness = new Thickness(2);
        var childIndex = FormCanvas.Children.IndexOf(oldView);
        FormCanvas.Children.RemoveAt(childIndex);
        FormCanvas.Children.Insert(childIndex, newView);
        _controls[index] = (model, newView);
        UpdateSelectionVisuals();
    }

    private DesignerControl? FindControl(string controlId) =>
        _controls.FirstOrDefault(control => control.Model.Id == controlId).Model;

    private Point? FindAvailableLocation(double width, double height)
    {
        const double inset = 8;
        const double spacing = 8;
        for (var y = inset; y + height <= FormCanvas.Height; y += spacing)
        {
            for (var x = inset; x + width <= FormCanvas.Width; x += spacing)
            {
                var overlaps = _controls.Any(control =>
                    x < control.Model.X + control.Model.Width + spacing &&
                    x + width + spacing > control.Model.X &&
                    y < control.Model.Y + control.Model.Height + spacing &&
                    y + height + spacing > control.Model.Y);
                if (!overlaps)
                {
                    return new Point(x, y);
                }
            }
        }

        return null;
    }

    private enum ResizeGripDirection
    {
        NorthWest,
        North,
        NorthEast,
        East,
        SouthEast,
        South,
        SouthWest,
        West,
    }

    private sealed record ResizeGripTag(string ControlId, ResizeGripDirection Direction);

    private sealed record LineEndpointGripTag(string ControlId, bool IsStart);
}
