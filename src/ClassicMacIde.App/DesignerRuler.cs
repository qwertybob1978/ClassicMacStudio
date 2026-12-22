using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// A pixel ruler that follows a target element (the form canvas). Zero is the
/// target's top-left corner, so values match control coordinates. It reads the
/// target's on-screen transform, so it tracks zoom, scrolling and resizing.
/// </summary>
public sealed class DesignerRuler : FrameworkElement
{
    // Chrome colours come from the active theme (see ThemeManager); the cursor mark keeps its red.
    private static Brush Background => ThemeBrush("Theme.Surface", Brushes.WhiteSmoke);
    private static Pen TickPen => CreatePen(((SolidColorBrush)ThemeBrush("Theme.MutedText", Brushes.DimGray)).Color);
    private static Pen EdgePen => CreatePen(((SolidColorBrush)ThemeBrush("Theme.SurfaceBorder", Brushes.LightGray)).Color);
    private static readonly Pen CursorPen = CreatePen(Color.FromRgb(0xD0, 0x20, 0x20));
    private static readonly Typeface LabelFace = new("Segoe UI");

    private static Brush ThemeBrush(string key, Brush fallback) =>
        Application.Current?.TryFindResource(key) as SolidColorBrush ?? fallback;

    private (double Origin, double Scale, double Length) _lastLayout;

    public DesignerRuler()
    {
        SnapsToDevicePixels = true;
        LayoutUpdated += (_, _) => InvalidateIfMoved();
        ThemeManager.ThemeChanged += (_, _) => InvalidateVisual();
    }

    public static readonly DependencyProperty IsVerticalProperty =
        DependencyProperty.Register(
            nameof(IsVertical), typeof(bool), typeof(DesignerRuler),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TargetProperty =
        DependencyProperty.Register(
            nameof(Target), typeof(FrameworkElement), typeof(DesignerRuler),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MarkerPositionProperty =
        DependencyProperty.Register(
            nameof(MarkerPosition), typeof(double?), typeof(DesignerRuler),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool IsVertical
    {
        get => (bool)GetValue(IsVerticalProperty);
        set => SetValue(IsVerticalProperty, value);
    }

    public FrameworkElement? Target
    {
        get => (FrameworkElement?)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    /// <summary>Mouse marker position in design pixels along this ruler's axis, or null.</summary>
    public double? MarkerPosition
    {
        get => (double?)GetValue(MarkerPositionProperty);
        set => SetValue(MarkerPositionProperty, value);
    }

    private bool TryGetLayout(out double origin, out double scale, out double length)
    {
        origin = scale = length = 0;
        if (Target is null || !Target.IsVisible || !IsVisible)
        {
            return false;
        }

        try
        {
            var transform = Target.TransformToVisual(this);
            var zero = transform.Transform(new Point(0, 0));
            var one = transform.Transform(new Point(1, 1));
            origin = IsVertical ? zero.Y : zero.X;
            scale = IsVertical ? one.Y - zero.Y : one.X - zero.X;
            length = IsVertical ? ActualHeight : ActualWidth;
            return scale > 0.0001 && length > 0;
        }
        catch (InvalidOperationException)
        {
            return false; // Not in the same visual tree yet.
        }
    }

    private void InvalidateIfMoved()
    {
        if (!TryGetLayout(out var origin, out var scale, out var length))
        {
            return;
        }

        var current = (origin, scale, length);
        if (current != _lastLayout)
        {
            _lastLayout = current;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext context)
    {
        base.OnRender(context);
        context.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (!TryGetLayout(out var origin, out var scale, out var length))
        {
            return;
        }

        var (minor, major) = DesignerZoom.RulerSteps(scale);
        var breadth = IsVertical ? ActualWidth : ActualHeight;
        var first = (int)(Math.Floor(-origin / scale / minor) * minor);
        var last = (int)Math.Ceiling((length - origin) / scale);
        for (var value = first; value <= last; value += minor)
        {
            var position = Math.Round(origin + (value * scale)) + 0.5;
            if (position < 0 || position > length)
            {
                continue;
            }

            var isMajor = value % major == 0;
            var tick = isMajor ? breadth : breadth * (value % (minor * 5) == 0 ? 0.5 : 0.3);
            DrawLine(context, TickPen, position, breadth - tick, position, breadth);
            if (isMajor)
            {
                DrawLabel(context, value.ToString(CultureInfo.InvariantCulture), position);
            }
        }

        // Edge line between the ruler and the work area.
        DrawLine(context, EdgePen, 0, breadth - 0.5, length, breadth - 0.5);
        if (MarkerPosition is { } cursor)
        {
            var position = Math.Round(origin + (cursor * scale)) + 0.5;
            if (position >= 0 && position <= length)
            {
                DrawLine(context, CursorPen, position, 0, position, breadth);
            }
        }
    }

    // Lines are described along the ruler axis (u) and across it (v).
    private void DrawLine(
        DrawingContext context, Pen pen, double u1, double v1, double u2, double v2) =>
        context.DrawLine(
            pen,
            IsVertical ? new Point(v1, u1) : new Point(u1, v1),
            IsVertical ? new Point(v2, u2) : new Point(u2, v2));

    private void DrawLabel(DrawingContext context, string text, double position)
    {
        var label = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            LabelFace,
            9,
            ThemeBrush("Theme.MutedText", Brushes.DimGray),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if (IsVertical)
        {
            // Rotated so the number reads along the ruler.
            context.PushTransform(new TranslateTransform(1, position + 2));
            context.PushTransform(new RotateTransform(-90, 0, 0));
            context.DrawText(label, new Point(-label.Width - 2, 0));
            context.Pop();
            context.Pop();
        }
        else
        {
            context.DrawText(label, new Point(position + 2, 1));
        }
    }

    private static Pen CreatePen(Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), 1);
        pen.Freeze();
        return pen;
    }
}
