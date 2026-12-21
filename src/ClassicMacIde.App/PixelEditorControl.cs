using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>Paints an <see cref="IndexedBitmap"/> pixel by pixel: left button paints, right button erases (color 0).</summary>
public sealed class PixelEditorControl : FrameworkElement
{
    private IndexedBitmap _bitmap = new(8, 8, 2);
    private RetroPalette _palette = RetroPalette.GrayRamp(2);

    /// <summary>Raised after a stroke changed the bitmap.</summary>
    public event EventHandler? BitmapChanged;

    public int CellSize { get; set; } = 16;

    public int CurrentColor { get; set; } = 1;

    public bool FillMode { get; set; }

    public IndexedBitmap Bitmap
    {
        get => _bitmap;
        set
        {
            _bitmap = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public RetroPalette Palette
    {
        get => _palette;
        set
        {
            _palette = value;
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(_bitmap.Width * CellSize, _bitmap.Height * CellSize);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var gridPen = new Pen(Brushes.Gray, 0.5);
        for (var y = 0; y < _bitmap.Height; y++)
        {
            for (var x = 0; x < _bitmap.Width; x++)
            {
                var index = Math.Min(_bitmap.Get(x, y), _palette.Colors.Count - 1);
                var color = _palette.Colors[index];
                var brush = new SolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue));
                drawingContext.DrawRectangle(
                    brush, gridPen, new Rect(x * CellSize, y * CellSize, CellSize, CellSize));
            }
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        CaptureMouse();
        Apply(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured && !FillMode)
        {
            Apply(e);
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        ReleaseMouseCapture();
    }

    private void Apply(MouseEventArgs e)
    {
        var position = e.GetPosition(this);
        var x = (int)(position.X / CellSize);
        var y = (int)(position.Y / CellSize);
        if (!_bitmap.Contains(x, y))
        {
            return;
        }

        var erase = e.RightButton == MouseButtonState.Pressed;
        var color = erase ? 0 : Math.Min(CurrentColor, _bitmap.ColorCount - 1);
        if (FillMode)
        {
            _bitmap.FloodFill(x, y, color);
        }
        else if (_bitmap.Get(x, y) == color)
        {
            return;
        }
        else
        {
            _bitmap.Set(x, y, color);
        }

        InvalidateVisual();
        BitmapChanged?.Invoke(this, EventArgs.Empty);
    }
}
