
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

internal sealed class MeshEditorCanvas : FrameworkElement
{
    internal MeshDocument Document { get; set; } = MeshDocument.Sample();
    internal IReadOnlyList<ClassicMacRgbColor> Colors { get; set; } = RetroPalette.Commodore64.Colors;
    internal IReadOnlyDictionary<string, MeshDocument> Parts { get; set; } = new Dictionary<string, MeshDocument>();
    internal IReadOnlyCollection<int> Selected { get; set; } = Array.Empty<int>();
    internal MeshRenderMode Mode { get; set; }
    internal bool Reduced { get; set; }
    internal int Angle { get; set; }
    internal string Tool { get; set; } = "Select";
    internal int Snap { get; set; } = 1;
    internal Action<int, MeshVertex>? Clicked { get; set; }
    internal Action<int, MeshVertex>? Moved { get; set; }
    internal Action? DragFinished { get; set; }
    internal Action<int>? LineCount { get; set; }
    private int _dragIndex = -1;
    private int _dragView;
    private double _dragScale;

    private Rect View(int i) => new(ActualWidth * (i % 2) / 2, ActualHeight * (i / 2) / 2,
        Math.Max(0, ActualWidth / 2), Math.Max(0, ActualHeight / 2));

    private double Scale(Rect view)
    {
        var extent = Math.Max(108L, Document.Vertices.Select(v =>
            Math.Max(Math.Abs((long)v.X), Math.Max(Math.Abs((long)v.Y), Math.Abs((long)v.Z)))).DefaultIfEmpty(0).Max());
        return Math.Max(0.01, Math.Min(view.Width, view.Height) * 0.39 / extent);
    }

    private static Point Position(MeshVertex v, int view, Rect rect, double scale)
    {
        var (x, y) = view switch { 0 => (v.X, v.Y), 1 => (v.X, v.Z), _ => (v.Z, v.Y) };
        return new(rect.X + rect.Width / 2 + x * scale, rect.Y + rect.Height / 2 - y * scale);
    }

    private MeshVertex Vertex(Point p, int view, Rect rect, double scale, MeshVertex original)
    {
        int Coord(double value) => (int)Math.Clamp(Math.Round(value / scale / Snap) * Snap, -2048, 2047);
        var x = Coord(p.X - rect.X - rect.Width / 2);
        var y = Coord(rect.Y + rect.Height / 2 - p.Y);
        return view switch { 0 => new(x, y, original.Z), 1 => new(x, original.Y, y), _ => new(original.X, y, x) };
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth < 10 || ActualHeight < 10) return;
        var surface = (Brush)FindResource("Theme.Surface");
        var foreground = (Brush)FindResource("Theme.WindowText");
        var muted = (Brush)FindResource("Theme.MutedText");
        var border = new Pen((Brush)FindResource("Theme.SurfaceBorder"), 1);
        var highlight = new Pen(foreground, 2);
        var ink = Colors.Select((c, i) => new Pen(i == 1 ? foreground : new SolidColorBrush(Color.FromRgb(c.Red, c.Green, c.Blue)), 1)).ToArray();
        Pen Ink(int i) => i >= 0 && i < ink.Length ? ink[i] : new Pen(foreground, 1);
        string[] labels = ["Front · XY", "Top · XZ", "Side · ZY", "Perspective"];
        var lines = 0;
        for (var i = 0; i < 4; i++)
        {
            var view = View(i);
            dc.PushClip(new RectangleGeometry(view));
            dc.DrawRectangle(surface, border, view);
            if (i < 3)
            {
                var scale = _dragIndex >= 0 ? _dragScale : Scale(view);
                var center = Position(default, i, view, scale);
                var spacing = Snap * scale;
                while (spacing < 12) spacing *= 2;
                for (var x = center.X % spacing; x < view.Right; x += spacing)
                    if (x >= view.Left) dc.DrawLine(border, new(x, view.Top), new(x, view.Bottom));
                for (var y = center.Y % spacing; y < view.Bottom; y += spacing)
                    if (y >= view.Top) dc.DrawLine(border, new(view.Left, y), new(view.Right, y));
                dc.DrawLine(new Pen(muted, 1), new(center.X, view.Top), new(center.X, view.Bottom));
                dc.DrawLine(new Pen(muted, 1), new(view.Left, center.Y), new(view.Right, center.Y));
                foreach (var edge in Document.Edges)
                {
                    if (edge.A < 0 || edge.A >= Document.Vertices.Count || edge.B < 0 || edge.B >= Document.Vertices.Count) continue;
                    dc.DrawLine(Ink(edge.Color), Position(Document.Vertices[edge.A], i, view, scale), Position(Document.Vertices[edge.B], i, view, scale));
                }
                for (var index = 0; index < Document.Vertices.Count; index++)
                {
                    var p = Position(Document.Vertices[index], i, view, scale);
                    var selected = Selected.Contains(index);
                    dc.DrawEllipse(selected ? foreground : muted, selected ? highlight : null, p, selected ? 4 : 2, selected ? 4 : 2);
                }
            }
            else if (Document.Camera.Fov is >= 30 and <= 150 && Document.Camera.Near is >= 1 and <= 255 && Document.Camera.Far > Document.Camera.Near)
            {
                var poses = Document.Scene.Count == 0 ? [new MeshInstance { Mesh = Document.Name }] : Document.Scene;
                foreach (var pose in poses)
                {
                    var mesh = pose.Mesh == Document.Name ? Document : Parts.GetValueOrDefault(pose.Mesh);
                    if (mesh is null || pose.X is < -32768 or > 32767 || pose.Y is < -32768 or > 32767 || pose.Z is < -32768 or > 32767 ||
                        mesh.Vertices.Any(v => v.X is < -2048 or > 2047 || v.Y is < -2048 or > 2047 || v.Z is < -2048 or > 2047) ||
                        mesh.Edges.Any(e => e.A < 0 || e.A >= mesh.Vertices.Count || e.B < 0 || e.B >= mesh.Vertices.Count) ||
                        mesh.Faces.Any(f => f.V.Count < 3 || f.V.Any(v => v < 0 || v >= mesh.Vertices.Count))) continue;
                    var turn = new MeshInstance { X = pose.X, Y = pose.Y, Z = pose.Z, Ax = pose.Ax + 19, Ay = pose.Ay + Angle, Az = pose.Az };
                    var frame = MeshProjection.Render(mesh, turn, 256, 192, Reduced ? MeshRenderMode.Wireframe : Mode, Document.Camera);
                    var scale = Math.Min(view.Width / 256, view.Height / 192);
                    var x = view.X + (view.Width - 256 * scale) / 2;
                    var y = view.Y + (view.Height - 192 * scale) / 2;
                    Point Pixel(MeshPixel p) => new(x + p.X * scale, y + p.Y * scale);
                    foreach (var span in frame.Spans)
                    {
                        var a = Pixel(span.A);
                        dc.DrawRectangle(Ink(span.Color).Brush, null, new Rect(a.X, a.Y, (span.B.X - span.A.X + 1) * scale, scale));
                    }
                    foreach (var line in frame.Lines) dc.DrawLine(Ink(line.Color), Pixel(line.A), Pixel(line.B));
                    lines += frame.Lines.Count;
                }
            }
            dc.DrawText(new FormattedText(labels[i], CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 13, foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip), new(view.X + 10, view.Y + 7));
            dc.Pop();
        }
        LineCount?.Invoke(lines);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this);
        var view = (p.X >= ActualWidth / 2 ? 1 : 0) + (p.Y >= ActualHeight / 2 ? 2 : 0);
        if (view == 3) return;
        var rect = View(view);
        var scale = Scale(rect);
        var nearest = -1;
        var limit = 9.0;
        for (var i = 0; i < Document.Vertices.Count; i++)
        {
            var distance = (Position(Document.Vertices[i], view, rect, scale) - p).Length;
            if (distance < limit) { nearest = i; limit = distance; }
        }
        Clicked?.Invoke(nearest, Vertex(p, view, rect, scale, default));
        if (nearest >= 0 && Tool == "Move")
        {
            _dragIndex = nearest;
            _dragView = view;
            _dragScale = scale;
            CaptureMouse();
        }
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragIndex < 0 || _dragIndex >= Document.Vertices.Count || e.LeftButton != MouseButtonState.Pressed) return;
        Moved?.Invoke(_dragIndex, Vertex(e.GetPosition(this), _dragView, View(_dragView), _dragScale, Document.Vertices[_dragIndex]));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_dragIndex < 0) return;
        ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _dragIndex = -1;
        DragFinished?.Invoke();
        base.OnLostMouseCapture(e);
    }
}
