using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>Draws a level grid with paths, patrol vision cones and the simulated entities; waypoints can be dragged.</summary>
public sealed class EntityCanvasControl : FrameworkElement
{
    private const double HitRadius = 7;
    private EntityDocument _document = new();
    private (PathPoint Point, bool Handle)? _drag;

    public event EventHandler? DocumentEdited;

    public double Scale { get; set; } = 2;

    public EntityPath? SelectedPath { get; set; }

    public EntitySimulator? Simulation { get; set; }

    public bool AddPointMode { get; set; }

    public EntityDocument Document
    {
        get => _document;
        set
        {
            _document = value;
            SelectedPath = value.Paths.FirstOrDefault();
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(_document.LevelWidth * Scale, _document.LevelHeight * Scale);

    protected override void OnRender(DrawingContext context)
    {
        var width = _document.LevelWidth * Scale;
        var height = _document.LevelHeight * Scale;
        context.DrawRectangle(new SolidColorBrush(Color.FromRgb(24, 26, 32)), new Pen(Brushes.Gray, 1), new Rect(0, 0, width, height));
        var grid = new Pen(new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), 1);
        for (var x = 16; x < _document.LevelWidth; x += 16)
        {
            context.DrawLine(grid, new Point(x * Scale, 0), new Point(x * Scale, height));
        }

        for (var y = 16; y < _document.LevelHeight; y += 16)
        {
            context.DrawLine(grid, new Point(0, y * Scale), new Point(width, y * Scale));
        }

        foreach (var path in _document.Paths)
        {
            DrawPath(context, path, path == SelectedPath);
        }

        if (Simulation is { } sim)
        {
            foreach (var entity in sim.Entities)
            {
                if (entity.Patrol is { } patrol)
                {
                    DrawCone(context, entity, patrol, entity.Alerted);
                }

                var w = entity.Type.HitBoxWidth * Scale;
                var h = entity.Type.HitBoxHeight * Scale;
                context.DrawRectangle(entity.Patrol is not null ? Brushes.OrangeRed : Brushes.DeepSkyBlue, new Pen(Brushes.White, 1), new Rect((entity.X * Scale) - (w / 2), (entity.Y * Scale) - (h / 2), w, h));
            }

            foreach (var bullet in sim.Bullets)
            {
                context.DrawEllipse(Brushes.Yellow, null, new Point(bullet.X * Scale, bullet.Y * Scale), 2, 2);
            }

            context.DrawEllipse(Brushes.LimeGreen, null, new Point(sim.TargetX * Scale, sim.TargetY * Scale), 5, 5);
        }
    }

    private void DrawCone(DrawingContext context, SimEntity entity, PatrolRoute patrol, bool alerted)
    {
        var a1 = (entity.Heading - patrol.VisionHalfAngle) * Math.PI / 180;
        var a2 = (entity.Heading + patrol.VisionHalfAngle) * Math.PI / 180;
        var origin = new Point(entity.X * Scale, entity.Y * Scale);
        var r = patrol.VisionRange * Scale;
        var figure = new PathFigure { StartPoint = origin, IsClosed = true };
        figure.Segments.Add(new LineSegment(new Point(origin.X + (Math.Cos(a1) * r), origin.Y + (Math.Sin(a1) * r)), true));
        figure.Segments.Add(new ArcSegment(new Point(origin.X + (Math.Cos(a2) * r), origin.Y + (Math.Sin(a2) * r)), new Size(r, r), 0, patrol.VisionHalfAngle > 90, SweepDirection.Clockwise, true));
        var geometry = new PathGeometry([figure]);
        var color = alerted ? Color.FromArgb(110, 255, 40, 40) : Color.FromArgb(70, 255, 220, 60);
        context.DrawGeometry(new SolidColorBrush(color), null, geometry);
    }

    private void DrawPath(DrawingContext context, EntityPath path, bool selected)
    {
        var pen = new Pen(selected ? Brushes.Orange : Brushes.SlateGray, selected ? 2 : 1);
        var flat = path.Flatten();
        for (var i = 1; i < flat.Count; i++)
        {
            context.DrawLine(pen, new Point(flat[i - 1].X * Scale, flat[i - 1].Y * Scale), new Point(flat[i].X * Scale, flat[i].Y * Scale));
        }

        foreach (var p in path.Points)
        {
            context.DrawEllipse(selected ? Brushes.Gold : Brushes.Gray, null, new Point(p.X * Scale, p.Y * Scale), 4, 4);
            if (selected && path.Kind == PathKind.Bezier)
            {
                var h = new Point((p.X + p.OutX) * Scale, (p.Y + p.OutY) * Scale);
                context.DrawLine(new Pen(Brushes.Cyan, 1), new Point(p.X * Scale, p.Y * Scale), h);
                context.DrawRectangle(Brushes.Cyan, null, new Rect(h.X - 3, h.Y - 3, 6, 6));
            }
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (SelectedPath is null)
        {
            return;
        }

        var position = e.GetPosition(this);
        _drag = HitTest(position);
        if (_drag is null && AddPointMode)
        {
            var point = new PathPoint { X = Math.Round(position.X / Scale), Y = Math.Round(position.Y / Scale) };
            SelectedPath.Points.Add(point);
            _drag = (point, false);
            Edited();
        }

        if (_drag is not null)
        {
            CaptureMouse();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag is not { } drag)
        {
            return;
        }

        var position = e.GetPosition(this);
        var x = Math.Round(position.X / Scale);
        var y = Math.Round(position.Y / Scale);
        if (drag.Handle)
        {
            drag.Point.OutX = x - drag.Point.X;
            drag.Point.OutY = y - drag.Point.Y;
            drag.Point.InX = -drag.Point.OutX;
            drag.Point.InY = -drag.Point.OutY;
        }
        else
        {
            drag.Point.X = x;
            drag.Point.Y = y;
        }

        Edited();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _drag = null;
        ReleaseMouseCapture();
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (SelectedPath is not null && HitTest(e.GetPosition(this)) is { Handle: false } hit)
        {
            SelectedPath.Points.Remove(hit.Point);
            Edited();
        }
    }

    private (PathPoint Point, bool Handle)? HitTest(Point position)
    {
        if (SelectedPath is null)
        {
            return null;
        }

        foreach (var p in SelectedPath.Points)
        {
            if (SelectedPath.Kind == PathKind.Bezier && Distance(position, (p.X + p.OutX) * Scale, (p.Y + p.OutY) * Scale) <= HitRadius && (p.OutX != 0 || p.OutY != 0))
            {
                return (p, true);
            }

            if (Distance(position, p.X * Scale, p.Y * Scale) <= HitRadius)
            {
                return (p, false);
            }
        }

        return null;
    }

    private static double Distance(Point a, double x, double y) => Math.Sqrt(((a.X - x) * (a.X - x)) + ((a.Y - y) * (a.Y - y)));

    private void Edited()
    {
        InvalidateVisual();
        DocumentEdited?.Invoke(this, EventArgs.Empty);
    }
}
