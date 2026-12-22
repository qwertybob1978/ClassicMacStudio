using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>Draws a scene's screen with its hotspots; drag on empty space to add a hotspot, drag a hotspot to move it.</summary>
public sealed class SceneCanvasControl : FrameworkElement
{
    private SceneDocument _document = new();
    private Hotspot? _dragging;
    private Point _dragStart;
    private Point _dragOrigin;
    private bool _creating;

    public event EventHandler? Edited;

    public event EventHandler? SelectionChanged;

    public double Scale { get; set; } = 2;

    public Scene? Scene { get; set; }

    public Hotspot? Selected { get; set; }

    public SceneDocument Document
    {
        get => _document;
        set
        {
            _document = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(_document.ScreenWidth * Scale, _document.ScreenHeight * Scale);

    protected override void OnRender(DrawingContext context)
    {
        context.DrawRectangle(new SolidColorBrush(Color.FromRgb(28, 30, 40)), new Pen(Brushes.Gray, 1), new Rect(0, 0, _document.ScreenWidth * Scale, _document.ScreenHeight * Scale));
        if (Scene is null) return;
        var text = new Typeface("Segoe UI");
        foreach (var spot in Scene.Hotspots)
        {
            var rect = Area(spot);
            var selected = spot == Selected;
            var colour = spot.Goto.Length > 0 ? Color.FromRgb(70, 160, 255) : spot.Take.Length > 0 ? Color.FromRgb(255, 190, 60) : Color.FromRgb(110, 210, 120);
            context.DrawRectangle(new SolidColorBrush(Color.FromArgb(selected ? (byte)110 : (byte)60, colour.R, colour.G, colour.B)), new Pen(selected ? Brushes.White : new SolidColorBrush(colour), selected ? 2 : 1), rect);
            var label = new FormattedText(spot.Name, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, text, 11, Brushes.White, 1.0);
            context.DrawText(label, new Point(rect.X + 3, rect.Y + 2));
        }
    }

    private Rect Area(Hotspot spot) => new(spot.X * Scale, spot.Y * Scale, spot.Width * Scale, spot.Height * Scale);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Scene is null) return;
        Focus();
        var point = e.GetPosition(this);
        Selected = Scene.Hotspots.LastOrDefault(spot => Area(spot).Contains(point));
        _dragStart = point;
        if (Selected is not null)
        {
            _dragging = Selected;
            _dragOrigin = new Point(Selected.X, Selected.Y);
            _creating = false;
        }
        else
        {
            _creating = true;
        }

        CaptureMouse();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured || Scene is null) return;
        var point = e.GetPosition(this);
        var dx = (int)Math.Round((point.X - _dragStart.X) / Scale);
        var dy = (int)Math.Round((point.Y - _dragStart.Y) / Scale);
        if (_resizing && _dragging is { } sizing)
        {
            Resize(sizing, point);
            return;
        }

        if (_dragging is { } spot && !_creating)
        {
            spot.X = Math.Clamp((int)_dragOrigin.X + dx, 0, Math.Max(0, _document.ScreenWidth - spot.Width));
            spot.Y = Math.Clamp((int)_dragOrigin.Y + dy, 0, Math.Max(0, _document.ScreenHeight - spot.Height));
            InvalidateVisual();
        }
        else if (_creating && (Math.Abs(dx) > 3 || Math.Abs(dy) > 3))
        {
            var created = new Hotspot
            {
                Name = NextName(),
                X = Math.Clamp((int)(_dragStart.X / Scale), 0, _document.ScreenWidth - 1),
                Y = Math.Clamp((int)(_dragStart.Y / Scale), 0, _document.ScreenHeight - 1),
                Width = 8,
                Height = 8,
            };
            Scene.Hotspots.Add(created);
            Selected = _dragging = created;
            _creating = false;
            _resizing = true;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            Resize(created, point);
        }
    }

    private void Resize(Hotspot spot, Point point)
    {
        spot.Width = Math.Clamp((int)Math.Round((point.X / Scale) - spot.X), 4, _document.ScreenWidth - spot.X);
        spot.Height = Math.Clamp((int)Math.Round((point.Y / Scale) - spot.Y), 4, _document.ScreenHeight - spot.Y);
        InvalidateVisual();
    }

    private bool _resizing;

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        var changed = _dragging is not null || _resizing;
        _dragging = null;
        _creating = false;
        _resizing = false;
        if (changed) Edited?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    private string NextName()
    {
        var used = Scene!.Hotspots.Select(spot => spot.Name).ToHashSet();
        for (var i = 1; ; i++)
        {
            if (!used.Contains("spot" + i)) return "spot" + i;
        }
    }
}

/// <summary>Draws the projected pseudo-3D road ahead of a track position and a top-down plan of the whole circuit.</summary>
public sealed class TrackCanvasControl : FrameworkElement
{
    public const int ViewWidth = 320;
    public const int ViewHeight = 200;

    public TrackDocument Track { get; set; } = new();

    public int Position { get; set; }

    public double Scale { get; set; } = 1.4;

    protected override Size MeasureOverride(Size availableSize) => new((ViewWidth * Scale) + 200, Math.Max(ViewHeight * Scale, 200));

    protected override void OnRender(DrawingContext context)
    {
        var sky = new SolidColorBrush(Color.FromRgb(90, 150, 230));
        context.DrawRectangle(sky, null, new Rect(0, 0, ViewWidth * Scale, ViewHeight * Scale / 2));
        context.DrawRectangle(new SolidColorBrush(Color.FromRgb(40, 140, 50)), null, new Rect(0, ViewHeight * Scale / 2, ViewWidth * Scale, ViewHeight * Scale / 2));
        if (Track.Segments.Count > 0)
        {
            var strips = Track.Project(Position, ViewWidth, ViewHeight);
            foreach (var strip in strips)
            {
                var y = strip.Y * Scale;
                context.DrawRectangle(new SolidColorBrush(strip.Stripe ? Color.FromRgb(36, 150, 56) : Color.FromRgb(44, 168, 64)), null, new Rect(0, y, ViewWidth * Scale, Scale));
                var rumble = strip.HalfWidth * 1.12;
                context.DrawRectangle(strip.Stripe ? Brushes.White : Brushes.Firebrick, null, new Rect((strip.CenterX - rumble) * Scale, y, rumble * 2 * Scale, Scale));
                context.DrawRectangle(new SolidColorBrush(strip.Stripe ? Color.FromRgb(96, 96, 104) : Color.FromRgb(108, 108, 116)), null, new Rect((strip.CenterX - strip.HalfWidth) * Scale, y, strip.HalfWidth * 2 * Scale, Scale));
            }

            DrawObjects(context, strips);
            DrawPlan(context);
        }

        context.DrawRectangle(null, new Pen(Brushes.Gray, 1), new Rect(0, 0, ViewWidth * Scale, ViewHeight * Scale));
    }

    private void DrawObjects(DrawingContext context, IReadOnlyList<RoadStrip> strips)
    {
        var shown = new HashSet<int>();
        foreach (var strip in strips.Where(strip => strip.Y > ViewHeight / 2 + 4))
        {
            if (!shown.Add(strip.Segment)) continue;
            foreach (var item in Track.Segments[strip.Segment].Objects)
            {
                var size = Math.Max(3, strip.HalfWidth * 0.25);
                var x = strip.CenterX + (strip.HalfWidth * item.Offset / 100.0);
                var brush = item.Type switch { "tree" => Brushes.DarkGreen, "sign" => Brushes.Gold, "billboard" => Brushes.OrangeRed, _ => Brushes.SlateBlue };
                context.DrawRectangle(brush, new Pen(Brushes.Black, 1), new Rect((x - (size / 2)) * Scale, (strip.Y - size) * Scale, size * Scale, size * Scale));
            }
        }
    }

    private void DrawPlan(DrawingContext context)
    {
        var plan = Track.PlanView();
        var area = new Rect((ViewWidth * Scale) + 10, 10, 180, 180);
        context.DrawRectangle(new SolidColorBrush(Color.FromRgb(24, 26, 32)), new Pen(Brushes.Gray, 1), area);
        var minX = plan.Min(p => p.X);
        var maxX = plan.Max(p => p.X);
        var minY = plan.Min(p => p.Y);
        var maxY = plan.Max(p => p.Y);
        var span = Math.Max(Math.Max(maxX - minX, maxY - minY), 1);
        var scale = 160 / span;
        Point Map((double X, double Y) p) => new(area.X + 10 + ((p.X - minX) * scale), area.Y + 10 + ((p.Y - minY) * scale));
        var pen = new Pen(Brushes.LightGray, 2);
        for (var i = 1; i < plan.Count; i++) context.DrawLine(pen, Map(plan[i - 1]), Map(plan[i]));
        var total = Math.Max(Track.TotalSlices, 1);
        var index = Math.Clamp((int)((long)(((Position % total) + total) % total) * (plan.Count - 1) / total), 0, plan.Count - 1);
        context.DrawEllipse(Brushes.Gold, new System.Windows.Media.Pen(Brushes.Black, 1), Map(plan[index]), 5, 5);
    }
}

/// <summary>Draws a character set sheet and the pixel grid of the selected glyph; left click paints, right click erases.</summary>
public sealed class CharsetCanvasControl : FrameworkElement
{
    private const int Columns = 16;
    private const double SheetScale = 3;
    private const double CellSize = 28;
    private CharsetDocument _document = new();

    public event EventHandler? Edited;

    public event EventHandler? SelectionChanged;

    public int Glyph { get; set; }

    /// <summary>The colour index painted with the left button (1 in hires, 1-3 in multicolour).</summary>
    public int Ink { get; set; } = 1;

    public CharsetDocument Document
    {
        get => _document;
        set
        {
            _document = value;
            Glyph = Math.Clamp(Glyph, 0, Math.Max(value.Count - 1, 0));
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    private static readonly Color[] Ink4 = [Color.FromRgb(20, 20, 28), Color.FromRgb(240, 240, 240), Color.FromRgb(220, 80, 80), Color.FromRgb(80, 150, 240)];

    private double GridLeft => (Columns * 8 * SheetScale) + 24;

    protected override Size MeasureOverride(Size availableSize) => new(GridLeft + (8 * CellSize) + 8, Math.Max(((_document.Count + Columns - 1) / Columns * 8 * SheetScale) + 4, 8 * CellSize + 8));

    protected override void OnRender(DrawingContext context)
    {
        var width = _document.PixelWidth;
        var pixelWidth = _document.Mode == CharsetMode.Multicolor ? 2 : 1;
        for (var glyph = 0; glyph < _document.Count; glyph++)
        {
            var origin = new Point((glyph % Columns) * 8 * SheetScale, (glyph / Columns) * 8 * SheetScale);
            context.DrawRectangle(new SolidColorBrush(Ink4[0]), null, new Rect(origin.X, origin.Y, 8 * SheetScale, 8 * SheetScale));
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var value = _document.GetPixel(glyph, x, y);
                    if (value == 0) continue;
                    context.DrawRectangle(new SolidColorBrush(Ink4[value]), null, new Rect(origin.X + (x * pixelWidth * SheetScale), origin.Y + (y * SheetScale), pixelWidth * SheetScale, SheetScale));
                }
            }
        }

        var selected = new Rect((Glyph % Columns) * 8 * SheetScale, (Glyph / Columns) * 8 * SheetScale, 8 * SheetScale, 8 * SheetScale);
        context.DrawRectangle(null, new Pen(Brushes.Orange, 1.5), selected);
        var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(70, 74, 86)), 1);
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var value = _document.GetPixel(Glyph, x, y);
                var w = CellSize * (8.0 / width);
                context.DrawRectangle(new SolidColorBrush(Ink4[value]), gridPen, new Rect(GridLeft + (x * w), y * CellSize, w, CellSize));
            }
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        CaptureMouse();
        Apply(e.GetPosition(this), e.ChangedButton == MouseButton.Right, firstPress: true);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured && (e.LeftButton == MouseButtonState.Pressed || e.RightButton == MouseButtonState.Pressed))
        {
            Apply(e.GetPosition(this), e.RightButton == MouseButtonState.Pressed, firstPress: false);
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    private void Apply(Point point, bool erase, bool firstPress)
    {
        if (point.X < Columns * 8 * SheetScale)
        {
            if (!firstPress) return;
            var glyph = ((int)(point.Y / (8 * SheetScale)) * Columns) + (int)(point.X / (8 * SheetScale));
            if (glyph >= 0 && glyph < _document.Count)
            {
                Glyph = glyph;
                SelectionChanged?.Invoke(this, EventArgs.Empty);
                InvalidateVisual();
            }

            return;
        }

        var width = _document.PixelWidth;
        var x = (int)((point.X - GridLeft) / (CellSize * (8.0 / width)));
        var y = (int)(point.Y / CellSize);
        if (x < 0 || x >= width || y < 0 || y >= 8) return;
        var current = _document.GetPixel(Glyph, x, y);
        var value = erase ? 0 : _document.Mode == CharsetMode.Multicolor ? Ink : (firstPress && current == 1 ? 0 : 1);
        _document.SetPixel(Glyph, x, y, value);
        Edited?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }
}
