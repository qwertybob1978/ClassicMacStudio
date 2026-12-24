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

/// <summary>Widget and graphic preview rendering.</summary>
public partial class MainWindow
{
    private Border CreateWidgetView(
        DesignerControl model,
        DesignerWidgetDefinition definition)
    {
        FrameworkElement content;
        if (_previewRenderers.TryGetValue(definition.PreviewRendererId, out var renderer))
        {
            content = renderer(model);
        }
        else if (definition.PreviewRendererId.StartsWith("gfxwin:", StringComparison.Ordinal))
        {
            content = CreateGfxWinPreview(model);
        }
        else if (definition.PreviewRendererId.StartsWith("petwin:", StringComparison.Ordinal))
        {
            content = CreatePetwinPreview(model);
        }
        else if (_platform.Id != "mac" || CurrentProjectIsLvglForm)
        {
            content = CreateGenericWidgetPreview(model, definition);
        }
        else
        {
            throw new InvalidOperationException(
                $"No WPF preview renderer is registered for '{definition.PreviewRendererId}'.");
        }
        var layout = new Grid();
        layout.Children.Add(content);
        var gripCanvas = new Canvas
        {
            Width = Math.Max(0, model.Width - 2),
            Height = Math.Max(0, model.Height - 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            ClipToBounds = false,
            IsHitTestVisible = true,
        };
        layout.Children.Add(gripCanvas);
        _gripCanvases[model.Id] = gripCanvas;
        var grips = new List<Thumb>();
        _resizeHandles[model.Id] = grips;
        var resizeGrips = new Dictionary<ResizeGripDirection, Thumb>();
        _resizeGrips[model.Id] = resizeGrips;
        foreach (var direction in Enum.GetValues<ResizeGripDirection>())
        {
            var grip = CreateDesignerGrip(
                new ResizeGripTag(model.Id, direction),
                direction switch
                {
                    ResizeGripDirection.NorthWest or ResizeGripDirection.SouthEast =>
                        Cursors.SizeNWSE,
                    ResizeGripDirection.NorthEast or ResizeGripDirection.SouthWest =>
                        Cursors.SizeNESW,
                    ResizeGripDirection.North or ResizeGripDirection.South =>
                        Cursors.SizeNS,
                    _ => Cursors.SizeWE,
                },
                "Drag to resize");
            grip.DragDelta += (_, args) =>
                ResizeFromGrip(model.Id, direction, args.HorizontalChange, args.VerticalChange);
            gripCanvas.Children.Add(grip);
            grips.Add(grip);
            resizeGrips.Add(direction, grip);
        }

        if (model.WidgetTypeId == "graphic-line")
        {
            var linePath = content is Grid graphicsGrid
                ? graphicsGrid.Children.OfType<System.Windows.Shapes.Path>().FirstOrDefault()
                : null;
            if (linePath is not null)
            {
                _graphicLinePaths[model.Id] = linePath;
            }

            var startGrip = CreateDesignerGrip(
                new LineEndpointGripTag(model.Id, IsStart: true),
                Cursors.Cross,
                "Drag the line start point");
            var endGrip = CreateDesignerGrip(
                new LineEndpointGripTag(model.Id, IsStart: false),
                Cursors.Cross,
                "Drag the line end point");
            startGrip.DragDelta += (_, args) =>
                MoveLineEndpoint(model.Id, true, args.HorizontalChange, args.VerticalChange);
            endGrip.DragDelta += (_, args) =>
                MoveLineEndpoint(model.Id, false, args.HorizontalChange, args.VerticalChange);
            gripCanvas.Children.Add(startGrip);
            gripCanvas.Children.Add(endGrip);
            grips.Add(startGrip);
            grips.Add(endGrip);
            _lineEndpointGrips[model.Id] = (startGrip, endGrip);
        }

        var view = new Border
        {
            Width = model.Width,
            Height = model.Height,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = layout,
        };
        PositionDesignerGrips(model);
        return view;
    }

    private static Thumb CreateDesignerGrip(object tag, Cursor cursor, string toolTip) =>
        new()
        {
            Width = 8,
            Height = 8,
            Background = Brushes.White,
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Cursor = cursor,
            Tag = tag,
            Visibility = Visibility.Collapsed,
            ToolTip = toolTip,
        };

    private static FrameworkElement CreateStaticTextPreview(DesignerControl model) =>
        new TextBlock
        {
            Text = model.Text,
            FontFamily = ClassicMacFont,
            FontSize = 9,
            Foreground = Brushes.Black,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

    private static FrameworkElement CreateEditableTextPreview(DesignerControl model) =>
        new TextBox
        {
            Text = model.Text,
            FontFamily = ClassicMacFont,
            FontSize = 9,
            Padding = new Thickness(3, 0, 3, 0),
            Foreground = Brushes.Black,
            Background = Brushes.White,
            BorderBrush = Brushes.Black,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

    private static FrameworkElement CreateButtonPreview(DesignerControl model) =>
        new Border
        {
            CornerRadius = new CornerRadius(5),
            Background = Brushes.White,
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Child = new Border
            {
                Margin = new Thickness(2),
                CornerRadius = new CornerRadius(3),
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = model.Text,
                    Padding = new Thickness(2, 0, 2, 0),
                    FontFamily = ClassicMacFont,
                    FontSize = 9,
                    Foreground = Brushes.Black,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
            },
        };

    private static FrameworkElement CreateCheckboxPreview(DesignerControl model) =>
        CreateClassicBooleanPreview(
            model.Text,
            bool.TryParse(
                model.Properties.GetValueOrDefault("checked"),
                out var isChecked) && isChecked,
            radio: false);

    private static FrameworkElement CreateRadioButtonPreview(DesignerControl model) =>
        CreateClassicBooleanPreview(
            model.Text,
            bool.TryParse(
                model.Properties.GetValueOrDefault("selected"),
                out var isSelected) && isSelected,
            radio: true);

    private static FrameworkElement CreateClassicBooleanPreview(
        string text,
        bool isSelected,
        bool radio)
    {
        var glyph = new Grid
        {
            Width = 13,
            Height = 13,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (radio)
        {
            glyph.Children.Add(new Ellipse
            {
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Fill = Brushes.White,
            });
            if (isSelected)
            {
                glyph.Children.Add(new Ellipse
                {
                    Width = 5,
                    Height = 5,
                    Fill = Brushes.Black,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
        }
        else
        {
            glyph.Children.Add(new Rectangle
            {
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Fill = Brushes.White,
            });
            if (isSelected)
            {
                glyph.Children.Add(new System.Windows.Shapes.Path
                {
                    Stroke = Brushes.Black,
                    StrokeThickness = 1.5,
                    Data = Geometry.Parse("M 2,7 L 5,10 L 11,2"),
                });
            }
        }

        var layout = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
        };
        layout.Children.Add(glyph);
        layout.Children.Add(new TextBlock
        {
            Text = text,
            Margin = new Thickness(4, 0, 0, 0),
            FontFamily = ClassicMacFont,
            FontSize = 9,
            Foreground = Brushes.Black,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        return layout;
    }

    private static FrameworkElement CreatePopupMenuPreview(DesignerControl model)
    {
        var choices = ReadLines(model.Properties.GetValueOrDefault("items"));
        var selectedIndex = ParseInteger(
            model.Properties.GetValueOrDefault("selectedIndex"),
            choices.Count > 0 ? 0 : -1);
        var selectedText = choices.Count > 0 && selectedIndex >= 0 &&
            selectedIndex < choices.Count
            ? choices[selectedIndex]
            : model.Text;
        var layout = new Grid
        {
            Background = Brushes.White,
        };
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        layout.Children.Add(new Border
        {
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = new TextBlock
            {
                Text = selectedText,
                Margin = new Thickness(3, 0, 2, 0),
                FontFamily = ClassicMacFont,
                FontSize = 9,
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
        });
        var arrow = new Border
        {
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(0, 1, 1, 1),
            Background = Brushes.White,
            Child = new Polygon
            {
                Points = new PointCollection
                {
                    new(4, 6),
                    new(14, 6),
                    new(9, 11),
                },
                Fill = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Grid.SetColumn(arrow, 1);
        layout.Children.Add(arrow);
        return layout;
    }

    private static FrameworkElement CreateListBoxPreview(DesignerControl model)
    {
        var items = ReadLines(model.Properties.GetValueOrDefault("items"));
        var selectedIndex = ParseInteger(
            model.Properties.GetValueOrDefault("selectedIndex"),
            -1);
        var rows = new StackPanel();
        for (var index = 0; index < items.Count; index++)
        {
            var selected = index == selectedIndex;
            rows.Children.Add(new TextBlock
            {
                Text = items[index],
                Height = 16,
                Padding = new Thickness(2, 0, 0, 0),
                FontFamily = ClassicMacFont,
                FontSize = 9,
                Foreground = selected ? Brushes.White : Brushes.Black,
                Background = selected ? Brushes.Black : Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }
        return new Border
        {
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = rows,
        };
    }

    private static FrameworkElement CreateScrollbarPreview(DesignerControl model)
    {
        var minimum = ParseInteger(model.Properties.GetValueOrDefault("minimum"), 0);
        var maximum = ParseInteger(model.Properties.GetValueOrDefault("maximum"), 100);
        var value = ParseInteger(model.Properties.GetValueOrDefault("value"), minimum);
        var layout = new Grid
        {
            Background = Brushes.White,
        };
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
        layout.Children.Add(CreateScrollbarArrow(up: true));
        var track = new Border
        {
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1, 0, 1, 0),
            Background = Brushes.White,
        };
        Grid.SetRow(track, 1);
        var range = Math.Max(1, maximum - minimum);
        var offset = Math.Clamp(value - minimum, 0, range);
        var thumbHeight = Math.Max(12, Math.Min(28, model.Height * 0.3));
        var thumbTravel = Math.Max(0, model.Height - 28 - thumbHeight);
        var thumb = new Border
        {
            Height = thumbHeight,
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(1, thumbTravel * offset / range, 1, 0),
        };
        track.Child = thumb;
        layout.Children.Add(track);
        layout.Children.Add(CreateScrollbarArrow(up: false));
        Grid.SetRow(layout.Children[layout.Children.Count - 1], 2);
        return layout;
    }

    private static FrameworkElement CreateProgressBarPreview(DesignerControl model)
    {
        var value = Math.Clamp(
            ParseInteger(model.Properties.GetValueOrDefault("value"), 0),
            0,
            100);
        var layout = new Grid
        {
            Background = Brushes.White,
            ClipToBounds = true,
        };
        layout.Children.Add(new Border
        {
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
        });
        layout.Children.Add(new Rectangle
        {
            Fill = Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(2),
            Width = Math.Max(0, (model.Width - 4) * value / 100),
        });
        return layout;
    }

    private FrameworkElement CreateGraphicLinePreview(DesignerControl model) =>
        CreateGraphicPreview(model, "line");

    private FrameworkElement CreateGraphicRectanglePreview(DesignerControl model) =>
        CreateGraphicPreview(model, "rectangle");

    private FrameworkElement CreateGraphicCirclePreview(DesignerControl model) =>
        CreateGraphicPreview(model, "circle");

    private FrameworkElement CreateGraphicArcPreview(DesignerControl model) =>
        CreateGraphicPreview(model, "arc");

    private FrameworkElement CreateGraphicPreview(
        DesignerControl model,
        string shape)
    {
        var geometry = shape switch
        {
            "line" => CreateGraphicLineGeometry(model),
            "rectangle" => new RectangleGeometry(new Rect(
                1,
                1,
                Math.Max(1, model.Width - 2),
                Math.Max(1, model.Height - 2))),
            "circle" => new EllipseGeometry(new Rect(
                1,
                1,
                Math.Max(1, model.Width - 2),
                Math.Max(1, model.Height - 2))),
            "arc" => CreateGraphicArcGeometry(model),
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
        var isDithered = model.WidgetTypeId.EndsWith(
            "-dithered",
            StringComparison.Ordinal);
        var isFilled = model.WidgetTypeId.EndsWith(
                "-filled",
                StringComparison.Ordinal) || isDithered;
        var isColorTarget =
            TargetProfileSelector.SelectedItem is MacTargetProfile { IsColor: true };
        var color = isColorTarget
            ? CreateGraphicColorBrush(model, "color", Colors.Black)
            : Brushes.Black;
        var backgroundColor = isColorTarget
            ? CreateGraphicColorBrush(model, "backgroundColor", Colors.White)
            : Brushes.White;
        var path = new System.Windows.Shapes.Path
        {
            Data = geometry,
            Stroke = color,
            StrokeThickness = 1,
            Fill = isDithered
                ? CreateGraphicDitherBrush(color, backgroundColor)
                : isFilled ? color : null,
            Stretch = Stretch.Fill,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(1),
        };
        return new Grid
        {
            Background = Brushes.White,
            Children = { path },
        };
    }

    private static Brush CreateGraphicColorBrush(
        DesignerControl model,
        string propertyId,
        Color fallback)
    {
        if (!ClassicMacRgbColor.TryParse(
                model.Properties.GetValueOrDefault(propertyId),
                out var color))
        {
            color = new ClassicMacRgbColor(fallback.R, fallback.G, fallback.B);
        }

        return new SolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue));
    }

    private static Geometry CreateGraphicLineGeometry(DesignerControl model)
    {
        var width = Math.Max(1, model.Width - 2);
        var height = Math.Max(1, model.Height - 2);
        var startX = ParseInteger(model.Properties.GetValueOrDefault("startX"), 0);
        var startY = ParseInteger(model.Properties.GetValueOrDefault("startY"), 0);
        var endX = ParseInteger(model.Properties.GetValueOrDefault("endX"), 100);
        var endY = ParseInteger(model.Properties.GetValueOrDefault("endY"), 100);
        return new LineGeometry(
            new Point(width * startX / 100, height * startY / 100),
            new Point(width * endX / 100, height * endY / 100));
    }

    private void PositionDesignerGrips(DesignerControl model)
    {
        if (!_gripCanvases.TryGetValue(model.Id, out var canvas))
        {
            return;
        }

        var width = Math.Max(0, model.Width - 2);
        var height = Math.Max(0, model.Height - 2);
        const double halfGrip = 4;
        var horizontalCenters = new Dictionary<ResizeGripDirection, double>
        {
            [ResizeGripDirection.NorthWest] = 0,
            [ResizeGripDirection.West] = 0,
            [ResizeGripDirection.SouthWest] = 0,
            [ResizeGripDirection.North] = width / 2,
            [ResizeGripDirection.South] = width / 2,
            [ResizeGripDirection.NorthEast] = width,
            [ResizeGripDirection.East] = width,
            [ResizeGripDirection.SouthEast] = width,
        };
        var verticalCenters = new Dictionary<ResizeGripDirection, double>
        {
            [ResizeGripDirection.NorthWest] = 0,
            [ResizeGripDirection.North] = 0,
            [ResizeGripDirection.NorthEast] = 0,
            [ResizeGripDirection.West] = height / 2,
            [ResizeGripDirection.East] = height / 2,
            [ResizeGripDirection.SouthWest] = height,
            [ResizeGripDirection.South] = height,
            [ResizeGripDirection.SouthEast] = height,
        };
        if (_resizeGrips.TryGetValue(model.Id, out var resizeGrips))
        {
            foreach (var (direction, grip) in resizeGrips)
            {
                Canvas.SetLeft(grip, horizontalCenters[direction] - halfGrip);
                Canvas.SetTop(grip, verticalCenters[direction] - halfGrip);
            }
        }

        if (_lineEndpointGrips.TryGetValue(model.Id, out var endpoints))
        {
            PositionLineEndpointGrip(model, canvas, endpoints.Start, true);
            PositionLineEndpointGrip(model, canvas, endpoints.End, false);
        }
    }

    private static void PositionLineEndpointGrip(
        DesignerControl model,
        Canvas canvas,
        Thumb grip,
        bool isStart)
    {
        var xProperty = isStart ? "startX" : "endX";
        var yProperty = isStart ? "startY" : "endY";
        var x = ParseInteger(model.Properties.GetValueOrDefault(xProperty), isStart ? 0 : 100);
        var y = ParseInteger(model.Properties.GetValueOrDefault(yProperty), isStart ? 0 : 100);
        Canvas.SetLeft(grip, canvas.Width * x / 100 - grip.Width / 2);
        Canvas.SetTop(grip, canvas.Height * y / 100 - grip.Height / 2);
    }

    private void RefreshGraphicLineView(DesignerControl model)
    {
        if (_graphicLinePaths.TryGetValue(model.Id, out var path))
        {
            path.Data = CreateGraphicLineGeometry(model);
        }

        PositionDesignerGrips(model);
    }

    private static Geometry CreateGraphicArcGeometry(DesignerControl model)
    {
        var width = Math.Max(2, model.Width - 2);
        var height = Math.Max(2, model.Height - 2);
        var center = new Point(width / 2 + 1, height / 2 + 1);
        var radiusX = Math.Max(1, width / 2);
        var radiusY = Math.Max(1, height / 2);
        var startAngle = ParseInteger(model.Properties.GetValueOrDefault("startAngle"), 0);
        var sweepAngle = ParseInteger(model.Properties.GetValueOrDefault("sweepAngle"), 180);
        var startRadians = startAngle * Math.PI / 180;
        var endRadians = (startAngle + sweepAngle) * Math.PI / 180;
        var start = new Point(
            center.X + radiusX * Math.Cos(startRadians),
            center.Y + radiusY * Math.Sin(startRadians));
        var end = new Point(
            center.X + radiusX * Math.Cos(endRadians),
            center.Y + radiusY * Math.Sin(endRadians));
        var filled = model.WidgetTypeId.EndsWith(
                "-filled",
                StringComparison.Ordinal) ||
            model.WidgetTypeId.EndsWith("-dithered", StringComparison.Ordinal);
        var figure = new PathFigure
        {
            StartPoint = filled ? center : start,
            IsClosed = filled,
            IsFilled = filled,
        };
        if (filled)
        {
            figure.Segments.Add(new LineSegment(start, isStroked: false));
        }

        figure.Segments.Add(new ArcSegment(
            end,
            new Size(radiusX, radiusY),
            0,
            sweepAngle > 180,
            SweepDirection.Clockwise,
            isStroked: true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    private static Brush CreateGraphicDitherBrush(Brush foreground, Brush background)
    {
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(
            background,
            null,
            new RectangleGeometry(new Rect(0, 0, 2, 2))));
        drawing.Children.Add(new GeometryDrawing(
            foreground,
            null,
            new RectangleGeometry(new Rect(0, 0, 1, 1))));
        drawing.Children.Add(new GeometryDrawing(
            foreground,
            null,
            new RectangleGeometry(new Rect(1, 1, 1, 1))));
        return new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 2, 2),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 2, 2),
            ViewboxUnits = BrushMappingMode.Absolute,
        };
    }

    private static FrameworkElement CreateScrollbarArrow(bool up)
    {
        var button = new Border
        {
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = new Polygon
            {
                Points = up
                    ? [new Point(8, 3), new Point(3, 10), new Point(13, 10)]
                    : [new Point(3, 4), new Point(13, 4), new Point(8, 11)],
                Fill = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        return button;
    }
}
