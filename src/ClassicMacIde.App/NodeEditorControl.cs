using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>
/// A reusable node-graph canvas: drag nodes, drag from an output port to an
/// input port to connect, Delete removes the selection. The control never
/// edits the graph itself; it raises <see cref="GraphChanged"/> with a new
/// immutable <see cref="NodeGraph"/>, so hosts keep undo and persistence.
/// </summary>
public sealed class NodeEditorControl : UserControl
{
    private const double PortSize = 12;

    private readonly Canvas _canvas = new() { Width = 3000, Height = 2000, Background = Brushes.Transparent };
    private readonly Dictionary<string, Border> _nodeViews = [];
    private readonly Dictionary<(string Node, string Port, bool Output), Ellipse> _portViews = [];
    private readonly List<(Path Path, GraphEdge Edge)> _edgeViews = [];
    private IReadOnlyDictionary<string, NodeKindDefinition> _kinds = TextGameFlowKinds.All;
    private NodeGraph _graph = NodeGraph.Empty;
    private string? _selectedNode;
    private GraphEdge? _selectedEdge;
    private string? _draggingNode;
    private Point _dragOffset;
    private (string Node, string Port)? _connectFrom;
    private Path? _connectPreview;

    public NodeEditorControl()
    {
        Content = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _canvas,
        };
        _canvas.SetResourceReference(Panel.BackgroundProperty, "Theme.Window");
        Focusable = true;
        KeyDown += OnKeyDown;
        _canvas.MouseMove += OnCanvasMouseMove;
        _canvas.MouseLeftButtonUp += OnCanvasMouseUp;
        _canvas.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource == _canvas)
            {
                Select(null, null);
                Focus();
            }
        };
    }

    /// <summary>Raised with the new graph after the user edits it.</summary>
    public event EventHandler<NodeGraph>? GraphChanged;

    public event EventHandler? SelectionChanged;

    public string? SelectedNodeId => _selectedNode;

    public NodeGraph Graph
    {
        get => _graph;
        set
        {
            _graph = value ?? NodeGraph.Empty;
            Rebuild();
        }
    }

    public IReadOnlyDictionary<string, NodeKindDefinition> Kinds
    {
        get => _kinds;
        set
        {
            _kinds = value;
            Rebuild();
        }
    }

    private void Rebuild()
    {
        _canvas.Children.Clear();
        _nodeViews.Clear();
        _portViews.Clear();
        _edgeViews.Clear();

        foreach (var node in _graph.Nodes)
        {
            var view = CreateNodeView(node);
            _nodeViews[node.Id] = view;
            Canvas.SetLeft(view, node.X);
            Canvas.SetTop(view, node.Y);
            Panel.SetZIndex(view, 1);
            _canvas.Children.Add(view);
        }

        // Port positions are known only after layout.
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _canvas.UpdateLayout();
            RebuildEdges();
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private Border CreateNodeView(GraphNode node)
    {
        _kinds.TryGetValue(node.KindId, out var kind);
        var title = new TextBlock
        {
            Text = node.Title,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(8, 4, 8, 4),
            Cursor = Cursors.SizeAll,
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Theme.WindowText");
        var header = new Border { Child = title, Tag = node.Id };
        header.SetResourceReference(Border.BackgroundProperty, "Theme.Hover");
        header.MouseLeftButtonDown += OnNodeMouseDown;

        var inputs = new StackPanel();
        var outputs = new StackPanel();
        foreach (var port in kind?.Ports ?? [])
        {
            var row = CreatePortRow(node.Id, port);
            (port.IsOutput ? outputs : inputs).Children.Add(row);
        }

        var body = new Grid { Margin = new Thickness(0, 2, 0, 4) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(outputs, 2);
        body.Children.Add(inputs);
        body.Children.Add(outputs);

        var stack = new StackPanel { MinWidth = 140 };
        stack.Children.Add(header);
        stack.Children.Add(body);
        var border = new Border
        {
            Child = stack,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Tag = node.Id,
        };
        border.SetResourceReference(Border.BackgroundProperty, "Theme.Surface");
        border.SetResourceReference(Border.BorderBrushProperty, "Theme.SurfaceBorder");
        UpdateSelectionVisual(border, node.Id == _selectedNode);
        return border;
    }

    private UIElement CreatePortRow(string nodeId, NodePortDefinition port)
    {
        var dot = new Ellipse { Width = PortSize, Height = PortSize, Margin = new Thickness(3), Cursor = Cursors.Cross };
        dot.SetResourceReference(Shape.FillProperty, port.IsOutput ? "Theme.Accent" : "Theme.MutedText");
        dot.Tag = (nodeId, port.Name, port.IsOutput);
        if (port.IsOutput)
        {
            dot.MouseLeftButtonDown += OnOutputPortMouseDown;
        }

        _portViews[(nodeId, port.Name, port.IsOutput)] = dot;
        var label = new TextBlock { Text = port.Name, VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = port.IsOutput ? HorizontalAlignment.Right : HorizontalAlignment.Left,
        };
        if (port.IsOutput)
        {
            row.Children.Add(label);
            row.Children.Add(dot);
        }
        else
        {
            row.Children.Add(dot);
            row.Children.Add(label);
        }

        return row;
    }

    private void RebuildEdges()
    {
        foreach (var (path, _) in _edgeViews)
        {
            _canvas.Children.Remove(path);
        }

        _edgeViews.Clear();
        foreach (var edge in _graph.Edges)
        {
            if (!_portViews.TryGetValue((edge.FromNode, edge.FromPort, true), out var from) ||
                !_portViews.TryGetValue((edge.ToNode, edge.ToPort, false), out var to))
            {
                continue;
            }

            var path = new Path { StrokeThickness = 2.5, Cursor = Cursors.Hand, Data = Curve(PortCenter(from), PortCenter(to)) };
            path.SetResourceReference(Shape.StrokeProperty, edge == _selectedEdge ? "Theme.Danger" : "Theme.Accent");
            path.MouseLeftButtonDown += (_, e) =>
            {
                Select(null, edge);
                Focus();
                e.Handled = true;
            };
            Panel.SetZIndex(path, 2);
            _canvas.Children.Add(path);
            _edgeViews.Add((path, edge));
        }
    }

    private Point PortCenter(UIElement port) =>
        port.TransformToAncestor(_canvas).Transform(new Point(PortSize / 2 + 3, PortSize / 2 + 3));

    private static Geometry Curve(Point from, Point to)
    {
        var dx = Math.Max(40, Math.Abs(to.X - from.X) / 2);
        var figure = new PathFigure { StartPoint = from };
        figure.Segments.Add(new BezierSegment(
            new Point(from.X + dx, from.Y), new Point(to.X - dx, to.Y), to, true));
        return new PathGeometry([figure]);
    }

    private void OnNodeMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border { Tag: string id } header)
        {
            return;
        }

        Focus();
        Select(id, null);
        _draggingNode = id;
        _dragOffset = e.GetPosition(_nodeViews[id]);
        header.CaptureMouse();
        e.Handled = true;
    }

    private void OnOutputPortMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Ellipse { Tag: ValueTuple<string, string, bool> tag } dot)
        {
            _connectFrom = (tag.Item1, tag.Item2);
            _connectPreview = new Path { StrokeThickness = 2, StrokeDashArray = [4, 3], IsHitTestVisible = false };
            _connectPreview.SetResourceReference(Shape.StrokeProperty, "Theme.MutedText");
            _canvas.Children.Add(_connectPreview);
            _canvas.CaptureMouse();
            e.Handled = true;
            _ = dot;
        }
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        var position = e.GetPosition(_canvas);
        if (_draggingNode is { } id && _nodeViews.TryGetValue(id, out var view))
        {
            Canvas.SetLeft(view, Math.Max(0, position.X - _dragOffset.X));
            Canvas.SetTop(view, Math.Max(0, position.Y - _dragOffset.Y));
            RebuildEdges();
        }
        else if (_connectFrom is { } from && _connectPreview is not null &&
                 _portViews.TryGetValue((from.Node, from.Port, true), out var dot))
        {
            _connectPreview.Data = Curve(PortCenter(dot), position);
        }
    }

    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggingNode is { } id && _nodeViews.TryGetValue(id, out var view))
        {
            _draggingNode = null;
            Mouse.Capture(null);
            Commit(_graph.MoveNode(id, Canvas.GetLeft(view), Canvas.GetTop(view)));
            return;
        }

        if (_connectFrom is { } from)
        {
            _connectFrom = null;
            _canvas.ReleaseMouseCapture();
            if (_connectPreview is not null)
            {
                _canvas.Children.Remove(_connectPreview);
                _connectPreview = null;
            }

            var target = _portViews.FirstOrDefault(entry =>
                !entry.Key.Output && IsOver(entry.Value, e.GetPosition(_canvas)));
            if (target.Value is not null && target.Key.Node != from.Node)
            {
                Commit(_graph.Connect(new GraphEdge(from.Node, from.Port, target.Key.Node, target.Key.Port)));
            }
        }
    }

    private bool IsOver(UIElement port, Point canvasPoint)
    {
        var center = PortCenter(port);
        return Math.Abs(center.X - canvasPoint.X) <= PortSize && Math.Abs(center.Y - canvasPoint.Y) <= PortSize;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
        {
            return;
        }

        if (_selectedNode is { } node)
        {
            Select(null, null);
            Commit(_graph.RemoveNode(node));
            e.Handled = true;
        }
        else if (_selectedEdge is { } edge)
        {
            Select(null, null);
            Commit(_graph.Disconnect(edge));
            e.Handled = true;
        }
    }

    private void Select(string? node, GraphEdge? edge)
    {
        _selectedNode = node;
        _selectedEdge = edge;
        foreach (var (id, view) in _nodeViews)
        {
            UpdateSelectionVisual(view, id == node);
        }

        RebuildEdges();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void UpdateSelectionVisual(Border border, bool selected)
    {
        border.SetResourceReference(Border.BorderBrushProperty, selected ? "Theme.Accent" : "Theme.SurfaceBorder");
    }

    private void Commit(NodeGraph graph)
    {
        _graph = graph;
        Rebuild();
        GraphChanged?.Invoke(this, graph);
    }

    /// <summary>Adds a node of the given kind near the top-left of the view and selects it.</summary>
    public void AddNode(string kindId)
    {
        if (!_kinds.TryGetValue(kindId, out var kind))
        {
            return;
        }

        var id = _graph.NewNodeId(kindId);
        var count = _graph.Nodes.Count;
        var node = new GraphNode(id, kindId, kind.DisplayName, 30 + count % 6 * 40, 30 + count % 6 * 40,
            kind.PropertyNames.ToDictionary(name => name, _ => string.Empty));
        _selectedNode = id;
        Commit(_graph.AddNode(node));
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }
}
