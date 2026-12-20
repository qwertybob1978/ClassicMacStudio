using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ClassicMacIde.App;

/// <summary>
/// Draws a bundled Material Design icon (see <see cref="MaterialIcons"/>) in
/// the inherited foreground brush, so icons follow the IDE theme.
/// Usage: <c>&lt;local:MaterialIcon Kind="ContentSave" Size="24" /&gt;</c>.
/// </summary>
public sealed class MaterialIcon : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(string), typeof(MaterialIcon),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender, OnKindChanged));

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(MaterialIcon),
        new FrameworkPropertyMetadata(24.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner(
            typeof(MaterialIcon),
            new FrameworkPropertyMetadata(SystemColors.ControlTextBrush, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    private Geometry? _geometry;

    public string Kind
    {
        get => (string)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Returns the geometry for an icon name, or null when it is not bundled.</summary>
    public static Geometry? GetGeometry(string kind)
    {
        if (!MaterialIcons.Paths.TryGetValue(kind, out var data))
        {
            return null;
        }

        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    protected override Size MeasureOverride(Size availableSize) => new(Size, Size);

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_geometry is null)
        {
            return;
        }

        // Icons are authored on a 24x24 grid.
        var scale = Size / 24.0;
        drawingContext.PushTransform(new ScaleTransform(scale, scale));
        drawingContext.DrawGeometry(Foreground, null, _geometry);
        drawingContext.Pop();
    }

    private static void OnKindChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var icon = (MaterialIcon)d;
        icon._geometry = GetGeometry((string)e.NewValue);
        icon.InvalidateVisual();
    }
}
