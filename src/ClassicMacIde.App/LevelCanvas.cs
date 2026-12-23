using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

internal sealed class LevelCanvas : FrameworkElement
{
    private LevelDocument _level = LevelDocument.Sample();
    private TileSet _art = new(8, 8, 2, 1);
    private readonly TileDrawing _drawing = new();
    private Vector _pan = new(23, 23);
    private Point _lastMouse;
    private double _zoom = 2;
    private bool _gesture;
    private bool _panning;

    public LevelCanvas()
    {
        Focusable = true;
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
    }

    public event Action<Point, MouseButton, ModifierKeys>? Begin;
    public event Action<Point>? Drag;
    public event Action<Point>? End;
    public event Action<Point>? Hover;
    public event Action? ViewChanged;
    public bool MiniMap { get; init; }
    public bool Grid { get; set; } = true;
    public bool[] VisibleLayers { get; } = [true, true, true, true];
    public double[] OpacityByLayer { get; } = [1, 1, 0.45, 1];
    public Rect? Selection { get; set; }
    public Rect? Preview { get; set; }
    public Rect Viewport => new(-_pan.X / CellWidth, -_pan.Y / CellHeight,
        ActualWidth / CellWidth, ActualHeight / CellHeight);
    public Rect? MiniViewport { get; set; }
    public EntityDocument? EntityOverlay { get; set; }
    private double Scale => MiniMap ? FitScale() : _zoom;
    private double CellWidth => _level.TileWidth * Scale;
    private double CellHeight => _level.TileHeight * Scale;
    private Vector Origin => MiniMap ? new Vector() : _pan;

    public void Bind(LevelDocument level, TileSet art, RetroPalette palette, Func<byte, int, int, bool>? dither)
    {
        _level = level;
        _art = art;
        _drawing.Palette = palette;
        _drawing.Dither = dither;
        InvalidateVisual();
    }

    public void Fit()
    {
        _zoom = Math.Clamp(FitScale(24), 0.25, 8);
        _pan = new Vector(23, 23);
        Changed();
    }

    public void Center(Point cell)
    {
        _pan = new Vector(ActualWidth / 2 - (cell.X + 0.5) * CellWidth, ActualHeight / 2 - (cell.Y + 0.5) * CellHeight);
        Changed();
    }

    private double FitScale(int margin = 0) => Math.Max(0.01,
        Math.Min((ActualWidth - margin) / (_level.Width * _level.TileWidth),
            (ActualHeight - margin) / (_level.Height * _level.TileHeight)));

    public void Zoom(double factor, Point? at = null)
    {
        var anchor = at ?? new Point(ActualWidth / 2, ActualHeight / 2);
        var next = Math.Clamp(_zoom * factor, 0.25, 8);
        _pan = (Vector)anchor - ((Vector)anchor - _pan) * (next / _zoom);
        _zoom = next;
        Changed();
    }

    private void Changed()
    {
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Black, null, new Rect(RenderSize));
        var origin = Origin;
        var width = CellWidth;
        var height = CellHeight;
        var startX = Math.Clamp((int)Math.Floor(-origin.X / width), 0, _level.Width);
        var startY = Math.Clamp((int)Math.Floor(-origin.Y / height), 0, _level.Height);
        var endX = Math.Clamp((int)Math.Ceiling((ActualWidth - origin.X) / width), 0, _level.Width);
        var endY = Math.Clamp((int)Math.Ceiling((ActualHeight - origin.Y) / height), 0, _level.Height);
        var thin = new Pen(Brushes.DimGray, 0.45);
        var guide = new Pen(Brushes.SlateGray, 1);
        for (var y = startY; y < endY; y++)
        for (var x = startX; x < endX; x++)
        {
            var index = y * _level.Width + x;
            var cell = Bounds(x, y);
            if (VisibleLayers[0]) DrawTile(_level.Cells[index], cell, 0);
            if (VisibleLayers[1] && _level.Foreground.Length > 0 && _level.Foreground[index] != 255)
                DrawTile(_level.Foreground[index], cell, 1);
            if (VisibleLayers[2] && _level.Collision.Length > 0 && _level.Collision[index] != 0)
            {
                dc.PushOpacity(OpacityByLayer[2]);
                var ink = (_level.Collision[index] & (byte)LevelCollision.Hazard) != 0 ? Brushes.OrangeRed : Brushes.DeepSkyBlue;
                dc.DrawRectangle(ink, null, cell);
                dc.Pop();
            }
            if (!MiniMap && Grid && Math.Min(width, height) >= 5)
            {
                dc.DrawRectangle(null, thin, cell);
                if (x != 0 && x * _level.TileWidth % 256 == 0) dc.DrawLine(guide, cell.TopLeft, cell.BottomLeft);
                if (y != 0 && y * _level.TileHeight % 192 == 0) dc.DrawLine(guide, cell.TopLeft, cell.TopRight);
            }
        }

        if (VisibleLayers[3])
        {
            dc.PushOpacity(OpacityByLayer[3]);
            foreach (var obj in _level.Objects)
            {
                var cell = Bounds(obj.X, obj.Y);
                dc.DrawRoundedRectangle(obj.PlayerStart ? Brushes.Gold : Brushes.MediumPurple, null, cell, 2, 2);
                if (!MiniMap && width >= 10)
                    DrawText(obj.Symbol is byte symbol ? ((char)symbol).ToString() : obj.Kind[..1], cell.TopLeft, Brushes.Black);
            }
            if (EntityOverlay is { } entities)
            {
                var route = new Pen(Brushes.MediumTurquoise, 1);
                foreach (var path in entities.Paths)
                {
                    var points = path.Flatten();
                    for (var i = 1; i < points.Count; i++)
                        dc.DrawLine(route, EntityPoint(points[i - 1].X, points[i - 1].Y), EntityPoint(points[i].X, points[i].Y));
                }
                foreach (var spawn in entities.Waves.SelectMany(wave => wave.Spawns))
                    dc.DrawEllipse(Brushes.MediumTurquoise, null, EntityPoint(spawn.X, spawn.Y), 3, 3);
            }
            dc.Pop();
        }

        DrawOutline(MiniMap ? MiniViewport : Selection, Brushes.Gold);
        if (!MiniMap)
        {
            DrawOutline(Preview, Brushes.White);
            for (var x = Math.Max(0, startX / 5 * 5); x < endX; x += 5)
                DrawText(x.ToString(CultureInfo.CurrentCulture), new Point(Bounds(x, 0).Left, 1), Brushes.LightGray);
            for (var y = Math.Max(0, startY / 5 * 5); y < endY; y += 5)
                DrawText(y.ToString(CultureInfo.CurrentCulture), new Point(1, Bounds(0, y).Top), Brushes.LightGray);
        }

        Point EntityPoint(double x, double y) => new(origin.X + x * Scale, origin.Y + y * Scale);

        Rect Bounds(int x, int y) => new(origin.X + x * width, origin.Y + y * height, width, height);

        void DrawTile(byte id, Rect cell, int layer)
        {
            var tile = _level.Tiles[id];
            dc.PushOpacity(OpacityByLayer[layer]);
            if (tile.Art >= 0 && tile.Art < _art.Count)
                _drawing.Draw(dc, _art, tile.Art, cell.X, cell.Y, Scale * _level.TileHeight / _art.TileHeight,
                    (int)((cell.X - origin.X) / Scale), (int)((cell.Y - origin.Y) / Scale), cell);
            else
            {
                dc.DrawRectangle(tile.Solid ? Brushes.SlateGray : Brushes.DarkSlateGray, null, cell);
                if (!MiniMap && width >= 10)
                    DrawText(tile.Value is >= 33 and <= 126 ? ((char)tile.Value).ToString() : tile.Value.ToString(CultureInfo.InvariantCulture),
                        cell.TopLeft, Brushes.White);
            }
            dc.Pop();
        }

        void DrawOutline(Rect? outline, Brush brush)
        {
            if (outline is not Rect r) return;
            dc.DrawRectangle(null, new Pen(brush, 1.5),
                new Rect(origin.X + r.X * width, origin.Y + r.Y * height, r.Width * width, r.Height * height));
        }

        void DrawText(string text, Point p, Brush brush) =>
            dc.DrawText(new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 10, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip), p);
    }

    private Point Cell(Point p) => new(Math.Floor((p.X - Origin.X) / CellWidth), Math.Floor((p.Y - Origin.Y) / CellHeight));

    private Point Clamp(Point p) => new(Math.Clamp(p.X, 0, _level.Width - 1), Math.Clamp(p.Y, 0, _level.Height - 1));

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        _lastMouse = e.GetPosition(this);
        if (!MiniMap) Focus();
        if (!MiniMap && e.ChangedButton == MouseButton.Middle)
        {
            _panning = CaptureMouse();
            e.Handled = true;
            return;
        }
        var cell = Cell(_lastMouse);
        if (cell != Clamp(cell)) return;
        if (!MiniMap) _gesture = CaptureMouse();
        Begin?.Invoke(cell, e.ChangedButton, Keyboard.Modifiers);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var here = e.GetPosition(this);
        if (_panning)
        {
            _pan += here - _lastMouse;
            Changed();
        }
        else
        {
            var cell = Cell(here);
            Hover?.Invoke(cell);
            if (_gesture) Drag?.Invoke(Clamp(cell));
        }
        _lastMouse = here;
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (_gesture) End?.Invoke(Clamp(Cell(e.GetPosition(this))));
        _gesture = false;
        _panning = false;
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (_gesture) End?.Invoke(Clamp(Cell(_lastMouse)));
        _gesture = false;
        _panning = false;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (MiniMap) return;
        Zoom(e.Delta > 0 ? 1.25 : 0.8, e.GetPosition(this));
        e.Handled = true;
    }
}
