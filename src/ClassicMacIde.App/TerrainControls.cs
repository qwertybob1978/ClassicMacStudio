using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>How the map view colours the cells.</summary>
public enum TerrainMapMode { Materials, Relief, Heights }

/// <summary>The top view of a landscape: one pixel a cell, zoomed, with the objects as letters.</summary>
public sealed class TerrainMapCanvas : FrameworkElement
{
    private TerrainDocument _document = TerrainDocument.Create(64);
    private WriteableBitmap? _bitmap;
    private byte[] _colours = TerrainRenderer.Palette([], 100);

    public TerrainMapCanvas()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        Focusable = true;
    }

    public TerrainMapMode Mode { get; set; }
    public double Zoom { get; private set; } = 3;

    /// <summary>The cell under the mouse was pressed (first) or dragged over; right means the eyedropper.</summary>
    public event Action<int, int, bool, bool>? CellInput;
    public event Action<int, int>? CellHover;
    public event Action<int, int>? CellReleased;

    public void Show(TerrainDocument document, byte[] colours)
    {
        _document = document;
        _colours = colours;
        Refresh();
    }

    public void Refresh()
    {
        var size = _document.Size;
        if (_bitmap is null || _bitmap.PixelWidth != size)
        {
            _bitmap = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgr32, null);
            InvalidateMeasure();
        }

        var surface = TerrainMath.Bake(_document);
        var pixels = new int[size * size];
        for (var i = 0; i < pixels.Length; i++)
        {
            int material = surface[i] >> 5, shade = surface[i] & 31, height = _document.Heights[i];
            var index = (16 + (material - 1) * 32 + shade) * 3;
            pixels[i] = Mode switch
            {
                TerrainMapMode.Heights => height << 16 | height << 8 | height,
                TerrainMapMode.Relief => material == 1 ? 0x2040A0 : (shade * 8) * 0x010101,
                _ => _colours[index] << 16 | _colours[index + 1] << 8 | _colours[index + 2],
            };
        }

        _bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, size * 4, 0);
        InvalidateVisual();
    }

    public void SetZoom(double zoom)
    {
        Zoom = Math.Clamp(zoom, 1, 16);
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => new(_document.Size * Zoom, _document.Size * Zoom);

    protected override void OnRender(DrawingContext context)
    {
        if (_bitmap is null) { return; }
        context.DrawImage(_bitmap, new Rect(0, 0, _document.Size * Zoom, _document.Size * Zoom));
        foreach (var o in _document.Objects)
        {
            var centre = new Point((o.X + 0.5) * Zoom, (o.Y + 0.5) * Zoom);
            context.DrawEllipse(Brushes.Black, new Pen(Brushes.White, 1), centre, 7, 7);
            var letter = new FormattedText(o.Type == "drone" ? "D" : o.Type[..1].ToUpperInvariant(), System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface("Consolas"), 11, Brushes.Yellow, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            context.DrawText(letter, new Point(centre.X - letter.Width / 2, centre.Y - letter.Height / 2));
        }
    }

    private (int X, int Y) Cell(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        return (Math.Clamp((int)(p.X / Zoom), 0, _document.Size - 1), Math.Clamp((int)(p.Y / Zoom), 0, _document.Size - 1));
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.ChangedButton is not (MouseButton.Left or MouseButton.Right)) { return; }
        Focus();
        CaptureMouse();
        var (x, y) = Cell(e);
        CellInput?.Invoke(x, y, true, e.ChangedButton == MouseButton.Right);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var (x, y) = Cell(e);
        CellHover?.Invoke(x, y);
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) { CellInput?.Invoke(x, y, false, false); }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (!IsMouseCaptured) { return; }
        ReleaseMouseCapture();
        var (x, y) = Cell(e);
        CellReleased?.Invoke(x, y);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) { return; }
        SetZoom(Zoom + (e.Delta > 0 ? 1 : -1));
        e.Handled = true;
    }
}

/// <summary>
/// The view from the ground, drawn by the game's own column renderer (without its sprites). Click it, then W/S walk,
/// A/D turn, Q/E step aside, R/F look up and down, G switches between walking and flying, Space/C rise and sink.
/// </summary>
public sealed class TerrainViewControl : FrameworkElement
{
    private const int ViewWidth = 160, ViewHeight = 200;
    private readonly WriteableBitmap _bitmap = new(ViewWidth, ViewHeight, 96, 96, PixelFormats.Bgr32, null);
    private readonly DispatcherTimer _water;
    private TerrainDocument _document = TerrainDocument.Create(64);
    private byte[] _surface = [];
    private Func<int, byte[]> _palette = _ => TerrainRenderer.Palette([], 100);
    private int _x = 32 * 256, _y = 32 * 256, _angle, _horizon = 100, _lift, _phase;
    private bool _flying;

    public TerrainViewControl()
    {
        Focusable = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        _water = new DispatcherTimer(TimeSpan.FromMilliseconds(220), DispatcherPriority.Background, (_, _) => { _phase++; Draw(); }, Dispatcher) { IsEnabled = false };
        IsVisibleChanged += (_, _) => _water.IsEnabled = IsVisible;
    }

    /// <summary>Eye height above the ground in height units, as in the game's tuning table.</summary>
    public int EyeHeight { get; set; } = 22;

    public void Show(TerrainDocument document, Func<int, byte[]> palette)
    {
        var another = document.Size != _document.Size;
        _document = document;
        _palette = palette;
        _surface = TerrainMath.Bake(document);
        if (another && document.Objects.FirstOrDefault(o => o.Type == "start") is { } start) { Place(start.X, start.Y); }
        Draw();
    }

    public void Place(int x, int y)
    {
        (_x, _y) = (x * 256 + 128, y * 256 + 128);
        Draw();
    }

    private int Ground(int x, int y) => Math.Max(TerrainMath.Height(_document, x >> 8, y >> 8), _document.WaterLevel);

    private void Draw()
    {
        if (_surface.Length != _document.Size * _document.Size) { return; }
        var camera = new TerrainCamera((ushort)_x, (ushort)_y, _angle, Ground(_x, _y) + EyeHeight + _lift, _horizon);
        var frame = TerrainRenderer.Render(_document, _surface, camera, ViewWidth, ViewHeight);
        var colours = _palette(_phase);
        var pixels = new int[frame.Length];
        for (var i = 0; i < frame.Length; i++) { pixels[i] = colours[frame[i] * 3] << 16 | colours[frame[i] * 3 + 1] << 8 | colours[frame[i] * 3 + 2]; }
        _bitmap.WritePixels(new Int32Rect(0, 0, ViewWidth, ViewHeight), pixels, ViewWidth * 4, 0);
        InvalidateVisual();
    }

    private void Move(int forward, int side)
    {
        int fx = TerrainMath.Cos(_angle), fy = TerrainMath.Sin(_angle);
        var x = (ushort)(_x + ((fx * forward - fy * side) * 90 >> 8));
        var y = (ushort)(_y + ((fy * forward + fx * side) * 90 >> 8));
        // the game's rule: not deeper than the wade depth, and no climb of more than 14 at once
        var there = TerrainMath.Height(_document, x >> 8, y >> 8);
        if (_flying || there >= _document.WaterLevel - _document.WadeDepth && there - TerrainMath.Height(_document, _x >> 8, _y >> 8) <= 14)
        {
            (_x, _y) = (x, y);
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(480, 300);

    protected override void OnRender(DrawingContext context) => context.DrawImage(_bitmap, new Rect(0, 0, 480, 300));

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) { return; }
        switch (e.Key)
        {
            case Key.W or Key.Up: Move(1, 0); break;
            case Key.S or Key.Down: Move(-1, 0); break;
            case Key.A or Key.Left: _angle = (_angle - 24) & 1023; break;
            case Key.D or Key.Right: _angle = (_angle + 24) & 1023; break;
            case Key.Q: Move(0, -1); break;
            case Key.E: Move(0, 1); break;
            case Key.R: _horizon = Math.Min(160, _horizon + 8); break;
            case Key.F: _horizon = Math.Max(40, _horizon - 8); break;
            case Key.G: _flying = !_flying; _lift = 0; break;
            case Key.Space when _flying: _lift += 8; break;
            case Key.C when _flying: _lift -= 8; break;
            default: return;
        }

        e.Handled = true;
        Draw();
    }
}
