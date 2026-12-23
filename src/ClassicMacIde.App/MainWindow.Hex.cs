using ClassicMacIde.Core.Platforms;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>What a click on the strategy map canvas does.</summary>
internal enum HexTool
{
    Terrain,
    Fill,
    Road,
    River,
    Border,
    Owner,
    Counter,
    Objective,
    Province,
    Link,
}

/// <summary>Draws and edits a <see cref="HexMap"/>: hex (or square) outlines, terrain colours, overlays, counters and provinces.</summary>
internal sealed class HexMapControl : FrameworkElement
{
    private static readonly Color[] TerrainColors =
    [
        Color.FromRgb(0xC8, 0xDC, 0x9A), Color.FromRgb(0x4E, 0x8F, 0x4E), Color.FromRgb(0xB8, 0x9B, 0x6A), Color.FromRgb(0x8A, 0x8A, 0x8A),
        Color.FromRgb(0x4A, 0x7E, 0xC8), Color.FromRgb(0xD8, 0x8A, 0x6A), Color.FromRgb(0xE6, 0xD8, 0x7A), Color.FromRgb(0x9A, 0x6A, 0xB8),
    ];

    private static readonly Color[] SideColors = [Color.FromRgb(0x20, 0x50, 0xC0), Color.FromRgb(0xC0, 0x30, 0x30), Color.FromRgb(0x30, 0x90, 0x30), Color.FromRgb(0xA0, 0x70, 0x00)];

    private HexMap _map = new("map1", MapGrid.HexPointy, 8, 6);
    private double _size = 20;
    private Cell? _linkFrom;

    public HexMap Map
    {
        get => _map;
        set
        {
            _map = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public double CellSize
    {
        get => _size;
        set
        {
            _size = Math.Clamp(value, 6, 60);
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public HexTool Tool { get; set; }

    public int TerrainIndex { get; set; }

    public int UnitTypeIndex { get; set; }

    public int Side { get; set; }

    public int ScenarioIndex { get; set; }

    public event EventHandler? Edited;

    private static readonly double Root3 = Math.Sqrt(3);

    private Point Centre(int col, int row) => _map.Grid switch
    {
        MapGrid.HexPointy => new Point((_size * Root3 * (col + (0.5 * (row & 1)))) + (_size * Root3 / 2), (_size * 1.5 * row) + _size),
        MapGrid.HexFlat => new Point((_size * 1.5 * col) + _size, (_size * Root3 * (row + (0.5 * (col & 1)))) + (_size * Root3 / 2)),
        _ => new Point((_size * 2 * col) + _size, (_size * 2 * row) + _size),
    };

    protected override Size MeasureOverride(Size availableSize)
    {
        var far = Centre(_map.Columns, _map.Rows);
        return new Size(far.X + _size, far.Y + _size);
    }

    private StreamGeometry Outline(Point centre, double size)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        if (_map.Grid == MapGrid.Square)
        {
            context.BeginFigure(new Point(centre.X - size, centre.Y - size), true, true);
            context.LineTo(new Point(centre.X + size, centre.Y - size), true, false);
            context.LineTo(new Point(centre.X + size, centre.Y + size), true, false);
            context.LineTo(new Point(centre.X - size, centre.Y + size), true, false);
        }
        else
        {
            var offset = _map.Grid == MapGrid.HexPointy ? 30.0 : 0.0;
            for (var corner = 0; corner < 6; corner++)
            {
                var angle = (Math.PI / 180) * ((60 * corner) + offset);
                var point = new Point(centre.X + (size * Math.Cos(angle)), centre.Y + (size * Math.Sin(angle)));
                if (corner == 0)
                {
                    context.BeginFigure(point, true, true);
                }
                else
                {
                    context.LineTo(point, true, false);
                }
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static Brush Solid(Color color) => new SolidColorBrush(color);

    protected override void OnRender(DrawingContext dc)
    {
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        dc.DrawRectangle(Brushes.White, null, new Rect(RenderSize));
        var edge = new Pen(Brushes.Black, 0.8);
        for (var row = 0; row < _map.Rows; row++)
        {
            for (var col = 0; col < _map.Columns; col++)
            {
                var centre = Centre(col, row);
                var terrain = _map.TerrainAt(col, row);
                var fill = Solid(TerrainColors[terrain % TerrainColors.Length]);
                dc.DrawGeometry(fill, edge, Outline(centre, _size));
                var owner = _map.Owner[_map.Index(col, row)];
                if (owner > 0)
                {
                    dc.DrawGeometry(null, new Pen(Solid(SideColors[(owner - 1) % SideColors.Length]), 2), Outline(centre, _size * 0.82));
                }

                var overlay = _map.OverlayAt(col, row);
                if (overlay.HasFlag(HexOverlay.Road))
                {
                    dc.DrawLine(new Pen(Brushes.SaddleBrown, 3), new Point(centre.X - (_size * 0.5), centre.Y), new Point(centre.X + (_size * 0.5), centre.Y));
                }

                if (overlay.HasFlag(HexOverlay.River))
                {
                    dc.DrawLine(new Pen(Brushes.DeepSkyBlue, 3), new Point(centre.X, centre.Y - (_size * 0.5)), new Point(centre.X, centre.Y + (_size * 0.5)));
                }

                if (overlay.HasFlag(HexOverlay.Border))
                {
                    dc.DrawGeometry(null, new Pen(Brushes.Magenta, 2) { DashStyle = DashStyles.Dash }, Outline(centre, _size * 0.95));
                }

                if (_size >= 16)
                {
                    Text(dc, _map.Terrain[terrain].Glyph, new Point(centre.X - (_size * 0.55), centre.Y - (_size * 0.55)), Brushes.Black, _size * 0.45, dpi);
                }
            }
        }

        DrawProvinces(dc);
        if (_map.Scenarios.Count > 0)
        {
            var scenario = _map.Scenarios[Math.Clamp(ScenarioIndex, 0, _map.Scenarios.Count - 1)];
            foreach (var objective in scenario.Objectives.Where(o => _map.InBounds(o.Col, o.Row)))
            {
                var centre = Centre(objective.Col, objective.Row);
                dc.DrawEllipse(null, new Pen(Solid(SideColors[objective.Side % SideColors.Length]), 2), centre, _size * 0.6, _size * 0.6);
            }

            var stacks = new Dictionary<Cell, int>();
            foreach (var counter in scenario.Units.Where(u => _map.InBounds(u.Col, u.Row) && u.Type >= 0 && u.Type < _map.UnitTypes.Count))
            {
                var key = new Cell(counter.Col, counter.Row);
                var depth = stacks.GetValueOrDefault(key);
                stacks[key] = depth + 1;
                var centre = Centre(counter.Col, counter.Row);
                var box = new Rect(centre.X - (_size * 0.45) + (depth * 3), centre.Y - (_size * 0.3) - (depth * 3), _size * 0.9, _size * 0.6);
                dc.DrawRectangle(Solid(SideColors[counter.Side % SideColors.Length]), new Pen(counter.Hidden ? Brushes.Yellow : Brushes.White, 1.2), box);
                Text(dc, _map.UnitTypes[counter.Type].Glyph + counter.Strength.ToString(CultureInfo.InvariantCulture), new Point(box.X + 1, box.Y + 1), Brushes.White, Math.Max(7, _size * 0.38), dpi);
            }
        }
    }

    private void DrawProvinces(DrawingContext dc)
    {
        var linkPen = new Pen(Brushes.DarkSlateGray, 1.5);
        for (var index = 0; index < _map.Provinces.Count; index++)
        {
            var province = _map.Provinces[index];
            foreach (var neighbour in province.Neighbours.Where(n => n >= 0 && n < _map.Provinces.Count && n > index))
            {
                dc.DrawLine(linkPen, Centre(province.Col, province.Row), Centre(_map.Provinces[neighbour].Col, _map.Provinces[neighbour].Row));
            }
        }

        foreach (var province in _map.Provinces.Where(p => _map.InBounds(p.Col, p.Row)))
        {
            var brush = province.Owner > 0 ? Solid(SideColors[(province.Owner - 1) % SideColors.Length]) : Brushes.Gray;
            dc.DrawEllipse(brush, new Pen(Brushes.White, 1.5), Centre(province.Col, province.Row), _size * 0.3, _size * 0.3);
        }
    }

    private void Text(DrawingContext dc, string text, Point at, Brush brush, double size, double dpi) =>
        dc.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Consolas"), size, brush, dpi), at);

    /// <summary>The cell whose centre is nearest to the point, or null outside the map.</summary>
    public Cell? HitTest(Point point)
    {
        Cell? best = null;
        var bestDistance = double.MaxValue;
        var approxCol = (int)(point.X / (_size * 1.2));
        var approxRow = (int)(point.Y / (_size * 1.2));
        for (var col = Math.Max(0, approxCol - 4); col <= Math.Min(_map.Columns - 1, approxCol + 4); col++)
        {
            for (var row = Math.Max(0, approxRow - 4); row <= Math.Min(_map.Rows - 1, approxRow + 4); row++)
            {
                var centre = Centre(col, row);
                var distance = ((centre.X - point.X) * (centre.X - point.X)) + ((centre.Y - point.Y) * (centre.Y - point.Y));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = new Cell(col, row);
                }
            }
        }

        return best is { } cell && bestDistance <= _size * _size * 1.1 ? cell : null;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e) => Apply(e.GetPosition(this), e.ChangedButton == MouseButton.Right, true);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed || e.RightButton == MouseButtonState.Pressed)
        {
            Apply(e.GetPosition(this), e.RightButton == MouseButtonState.Pressed, false);
        }
    }

    private void Apply(Point point, bool erase, bool initial)
    {
        if (HitTest(point) is not { } cell)
        {
            return;
        }

        var scenario = _map.Scenarios.Count == 0 ? null : _map.Scenarios[Math.Clamp(ScenarioIndex, 0, _map.Scenarios.Count - 1)];
        switch (Tool)
        {
            case HexTool.Terrain:
                _map.SetTerrain(cell.Col, cell.Row, erase ? 0 : TerrainIndex);
                break;
            case HexTool.Fill when initial:
                _map.FloodFill(cell, erase ? 0 : TerrainIndex);
                break;
            case HexTool.Road:
                _map.SetOverlay(cell.Col, cell.Row, HexOverlay.Road, !erase);
                break;
            case HexTool.River:
                _map.SetOverlay(cell.Col, cell.Row, HexOverlay.River, !erase);
                break;
            case HexTool.Border:
                _map.SetOverlay(cell.Col, cell.Row, HexOverlay.Border, !erase);
                break;
            case HexTool.Owner:
                _map.Owner[_map.Index(cell.Col, cell.Row)] = (byte)(erase ? 0 : Side + 1);
                break;
            case HexTool.Counter when initial && scenario is not null && _map.UnitTypes.Count > 0:
                if (erase)
                {
                    var index = scenario.Units.FindLastIndex(u => u.Col == cell.Col && u.Row == cell.Row);
                    if (index >= 0)
                    {
                        scenario.Units.RemoveAt(index);
                    }
                }
                else
                {
                    scenario.Units.Add(new Counter { Type = Math.Clamp(UnitTypeIndex, 0, _map.UnitTypes.Count - 1), Side = Side, Col = cell.Col, Row = cell.Row });
                }

                break;
            case HexTool.Objective when initial && scenario is not null:
                scenario.Objectives.RemoveAll(o => o.Col == cell.Col && o.Row == cell.Row);
                if (!erase)
                {
                    scenario.Objectives.Add(new Objective { Side = Side, Col = cell.Col, Row = cell.Row });
                }

                break;
            case HexTool.Province when initial:
                if (erase)
                {
                    RemoveProvince(_map.Provinces.FindIndex(p => p.Col == cell.Col && p.Row == cell.Row));
                }
                else if (!_map.Provinces.Any(p => p.Col == cell.Col && p.Row == cell.Row) && _map.Provinces.Count < 255)
                {
                    _map.Provinces.Add(new Province { Name = "Province" + (_map.Provinces.Count + 1).ToString(CultureInfo.InvariantCulture), Owner = Side + 1, Col = cell.Col, Row = cell.Row });
                }

                break;
            case HexTool.Link when initial:
                LinkProvinces(cell);
                break;
            default:
                return;
        }

        InvalidateVisual();
        Edited?.Invoke(this, EventArgs.Empty);
    }

    private void RemoveProvince(int index)
    {
        if (index < 0)
        {
            return;
        }

        _map.Provinces.RemoveAt(index);
        foreach (var province in _map.Provinces)
        {
            province.Neighbours.RemoveAll(n => n == index);
            province.Neighbours = province.Neighbours.Select(n => n > index ? n - 1 : n).ToList();
        }
    }

    private void LinkProvinces(Cell cell)
    {
        var index = _map.Provinces.FindIndex(p => p.Col == cell.Col && p.Row == cell.Row);
        if (index < 0)
        {
            _linkFrom = null;
            return;
        }

        if (_linkFrom is not { } from)
        {
            _linkFrom = cell;
            return;
        }

        var other = _map.Provinces.FindIndex(p => p.Col == from.Col && p.Row == from.Row);
        _linkFrom = null;
        if (other < 0 || other == index)
        {
            return;
        }

        if (!_map.Provinces[other].Neighbours.Remove(index) & !_map.Provinces[index].Neighbours.Remove(other))
        {
            _map.Provinces[other].Neighbours.Add(index);
        }
    }
}

/// <summary>The Map strategy tab: hex/grid maps, terrain and unit tables, scenarios, province graphs and C export.</summary>
public partial class MainWindow
{
    private HexMap _hexMap = HexMapSamples.Wargame20x15();
    private TabItem? _hexTab;
    private HexMapControl? _hexView;
    private ComboBox? _hexGridBox;
    private ComboBox? _hexToolBox;
    private ComboBox? _hexTerrainBox;
    private ComboBox? _hexUnitBox;
    private ComboBox? _hexSideBox;
    private ComboBox? _hexScenarioBox;
    private TextBox? _hexNameBox;
    private TextBox? _hexColumnsBox;
    private TextBox? _hexRowsBox;
    private TextBox? _hexTerrainText;
    private TextBox? _hexUnitText;
    private CheckBox? _hexZocBox;
    private TextBlock? _hexStatus;
    private bool _hexUpdating;

    private void InitializeHexEditor()
    {
        _hexView = new HexMapControl();
        _hexNameBox = new TextBox { Text = "river_war", Width = 100, Margin = new Thickness(4) };
        _hexColumnsBox = new TextBox { Text = "20", Width = 36, Margin = new Thickness(2) };
        _hexRowsBox = new TextBox { Text = "15", Width = 36, Margin = new Thickness(2) };
        _hexGridBox = new ComboBox { ItemsSource = new[] { "Hex pointy", "Hex flat", "Square" }, SelectedIndex = 0, Margin = new Thickness(4) };
        _hexToolBox = new ComboBox { ItemsSource = Enum.GetValues<HexTool>(), SelectedIndex = 0, Margin = new Thickness(4), ToolTip = "Left button applies, right button erases" };
        _hexTerrainBox = new ComboBox { MinWidth = 90, Margin = new Thickness(4) };
        _hexUnitBox = new ComboBox { MinWidth = 90, Margin = new Thickness(4) };
        _hexSideBox = new ComboBox { MinWidth = 70, Margin = new Thickness(4) };
        _hexScenarioBox = new ComboBox { MinWidth = 130, Margin = new Thickness(4) };
        _hexZocBox = new CheckBox { Content = "Zones of control", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        _hexTerrainText = new TextBox { AcceptsReturn = true, Height = 120, Margin = new Thickness(4), FontFamily = new FontFamily("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _hexUnitText = new TextBox { AcceptsReturn = true, Height = 90, Margin = new Thickness(4), FontFamily = new FontFamily("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _hexStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _hexStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        var zoom = new Slider { Minimum = 8, Maximum = 48, Value = 20, Width = 100, Margin = new Thickness(4), ToolTip = "Zoom" };

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        TextBlock Label(string text) => new() { Text = text, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _hexNameBox, _hexGridBox, _hexColumnsBox, _hexRowsBox,
            Make("New map", (_, _) => NewHexMap()),
            Make("Sample", (_, _) => LoadHexMap(HexMapSamples.Wargame20x15())),
            Make("Save", SaveHex_Click), Make("Load", LoadHex_Click), Make("Export C", ExportHex_Click), Make("Check", CheckHex_Click),
            Label("Tool"), _hexToolBox, Label("Terrain"), _hexTerrainBox, Label("Unit"), _hexUnitBox, Label("Side"), _hexSideBox,
            Label("Scenario"), _hexScenarioBox, Make("Add scenario", (_, _) => AddHexScenario()),
            _hexZocBox, Label("Zoom"), zoom, _hexStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        var apply = Make("Apply tables", (_, _) => ApplyHexTables());
        var side = new StackPanel { Width = 330, Margin = new Thickness(8) };
        side.Children.Add(new TextBlock { Text = "Terrain: name, glyph, defence %, cost per unit class (255 = impassable)", TextWrapping = TextWrapping.Wrap });
        side.Children.Add(_hexTerrainText);
        side.Children.Add(new TextBlock { Text = "Unit types: name, glyph, class index, move, attack, defence", TextWrapping = TextWrapping.Wrap });
        side.Children.Add(_hexUnitText);
        side.Children.Add(new TextBlock { Text = "Classes and sides are edited in the .cmhex file; provinces: Province tool adds, Link tool joins two.", TextWrapping = TextWrapping.Wrap });
        side.Children.Add(apply);

        _hexView.Edited += (_, _) => _hexStatus!.Text = string.Empty;
        zoom.ValueChanged += (_, _) => _hexView.CellSize = zoom.Value;
        _hexToolBox.SelectionChanged += (_, _) => { if (_hexToolBox.SelectedItem is HexTool tool) { _hexView.Tool = tool; } };
        _hexTerrainBox.SelectionChanged += (_, _) => _hexView.TerrainIndex = Math.Max(0, _hexTerrainBox.SelectedIndex);
        _hexUnitBox.SelectionChanged += (_, _) => _hexView.UnitTypeIndex = Math.Max(0, _hexUnitBox.SelectedIndex);
        _hexSideBox.SelectionChanged += (_, _) => _hexView.Side = Math.Max(0, _hexSideBox.SelectedIndex);
        _hexScenarioBox.SelectionChanged += (_, _) =>
        {
            _hexView.ScenarioIndex = Math.Max(0, _hexScenarioBox.SelectedIndex);
            _hexView.InvalidateVisual();
        };
        _hexZocBox.Checked += (_, _) => { if (!_hexUpdating) { _hexMap.Rules.ZonesOfControl = true; } };
        _hexZocBox.Unchecked += (_, _) => { if (!_hexUpdating) { _hexMap.Rules.ZonesOfControl = false; } };

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        DockPanel.SetDock(side, Dock.Right);
        layout.Children.Add(side);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _hexView },
        });

        _hexTab = new TabItem { Header = "Map strategy", Content = layout };
        WorkspaceTabs.Items.Add(_hexTab);
        LoadHexMap(_hexMap);
        ApplyHexEditor(AssetPlatformId);
    }

    /// <summary>Shows the Map strategy tab only on platforms that export strategy maps.</summary>
    private void ApplyHexEditor(string platformId)
    {
        if (_hexTab is null)
        {
            return;
        }

        _hexTab.Visibility = HexEditorPlatforms.IsVisible(platformId) ? Visibility.Visible : Visibility.Collapsed;
        if (WorkspaceTabs.SelectedItem is TabItem { Visibility: Visibility.Collapsed })
        {
            WorkspaceTabs.SelectedIndex = 0;
        }
    }

    private void LoadHexMap(HexMap map)
    {
        _hexUpdating = true;
        try
        {
            _openStrategyMapPath = null;
            if (_hexMap.Scenarios.Count == 0)
            {
                _hexMap.Scenarios.Add(new Scenario { Name = "Scenario 1" });
            }

            _hexNameBox!.Text = map.Name;
            _hexGridBox!.SelectedIndex = (int)map.Grid;
            _hexColumnsBox!.Text = map.Columns.ToString(CultureInfo.InvariantCulture);
            _hexRowsBox!.Text = map.Rows.ToString(CultureInfo.InvariantCulture);
            _hexZocBox!.IsChecked = map.Rules.ZonesOfControl;
            _hexView!.Map = map;
            RefreshHexLists();
        }
        finally
        {
            _hexUpdating = false;
        }
    }

    private void RefreshHexLists()
    {
        _hexTerrainBox!.ItemsSource = _hexMap.Terrain.Select(t => t.Name).ToList();
        _hexTerrainBox.SelectedIndex = 0;
        _hexUnitBox!.ItemsSource = _hexMap.UnitTypes.Select(t => t.Name).ToList();
        _hexUnitBox.SelectedIndex = _hexMap.UnitTypes.Count > 0 ? 0 : -1;
        _hexSideBox!.ItemsSource = _hexMap.Sides.ToList();
        _hexSideBox.SelectedIndex = 0;
        _hexScenarioBox!.ItemsSource = _hexMap.Scenarios.Select(s => s.Name).ToList();
        _hexScenarioBox.SelectedIndex = 0;
        _hexTerrainText!.Text = string.Join(Environment.NewLine, _hexMap.Terrain.Select(t => $"{t.Name}, {t.Glyph}, {t.Defence}, {string.Join(" ", t.MoveCosts)}"));
        _hexUnitText!.Text = string.Join(Environment.NewLine, _hexMap.UnitTypes.Select(u => $"{u.Name}, {u.Glyph}, {u.UnitClass}, {u.Move}, {u.Attack}, {u.Defence}"));
    }

    private void NewHexMap()
    {
        if (!int.TryParse(_hexColumnsBox!.Text, out var columns) || !int.TryParse(_hexRowsBox!.Text, out var rows)
            || columns is < 1 or > HexMap.MaxSize || rows is < 1 or > HexMap.MaxSize)
        {
            _hexStatus!.Text = "Columns and rows must be 1 to 255.";
            return;
        }

        var name = System.Text.RegularExpressions.Regex.IsMatch(_hexNameBox!.Text, "^[A-Za-z_][A-Za-z0-9_]{0,15}$") ? _hexNameBox.Text : "map1";
        var map = new HexMap(name, (MapGrid)Math.Max(0, _hexGridBox!.SelectedIndex), columns, rows);
        map.Terrain.Add(new TerrainType { Name = "Water", Glyph = "~", MoveCosts = [HexMap.Impassable] });
        map.Terrain.Add(new TerrainType { Name = "Forest", Glyph = "f", Defence = 25, MoveCosts = [2] });
        map.UnitTypes.Add(new UnitType { Name = "Infantry", Glyph = "I" });
        LoadHexMap(map);
    }

    private void AddHexScenario()
    {
        _hexMap.Scenarios.Add(new Scenario { Name = "Scenario " + (_hexMap.Scenarios.Count + 1).ToString(CultureInfo.InvariantCulture) });
        _hexScenarioBox!.ItemsSource = _hexMap.Scenarios.Select(s => s.Name).ToList();
        _hexScenarioBox.SelectedIndex = _hexMap.Scenarios.Count - 1;
    }

    /// <summary>Re-reads the two text tables (one entry per line) into the map's terrain and unit-type lists.</summary>
    private void ApplyHexTables()
    {
        try
        {
            var classes = _hexMap.UnitClasses.Count;
            var terrain = new List<TerrainType>();
            foreach (var line in _hexTerrainText!.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split(',', StringSplitOptions.TrimEntries);
                var costs = parts[3].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
                terrain.Add(new TerrainType { Name = parts[0], Glyph = parts[1], Defence = int.Parse(parts[2], CultureInfo.InvariantCulture), MoveCosts = costs });
            }

            var units = new List<UnitType>();
            foreach (var line in _hexUnitText!.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var p = line.Split(',', StringSplitOptions.TrimEntries);
                units.Add(new UnitType { Name = p[0], Glyph = p[1], UnitClass = int.Parse(p[2], CultureInfo.InvariantCulture), Move = int.Parse(p[3], CultureInfo.InvariantCulture), Attack = int.Parse(p[4], CultureInfo.InvariantCulture), Defence = int.Parse(p[5], CultureInfo.InvariantCulture) });
            }

            _hexMap.Terrain = terrain;
            _hexMap.UnitTypes = units;
            _ = classes;
            var problems = _hexMap.Validate();
            _hexStatus!.Text = problems.Count == 0 ? "Tables applied." : problems[0];
            var terrainIndex = _hexTerrainBox!.SelectedIndex;
            _hexTerrainBox.ItemsSource = terrain.Select(t => t.Name).ToList();
            _hexTerrainBox.SelectedIndex = Math.Min(Math.Max(0, terrainIndex), terrain.Count - 1);
            _hexUnitBox!.ItemsSource = units.Select(t => t.Name).ToList();
            _hexUnitBox.SelectedIndex = units.Count > 0 ? 0 : -1;
            _hexView!.InvalidateVisual();
        }
        catch (Exception error) when (error is FormatException or IndexOutOfRangeException or OverflowException)
        {
            _hexStatus!.Text = "Bad table line: " + error.Message;
        }
    }

    private string? _openStrategyMapPath;

    private void OpenStrategyMap(string path)
    {
        WorkspaceTabs.SelectedItem = _hexTab;
        try
        {
            var map = HexMap.Load(path);
            var problems = map.Validate();
            if (problems.Count != 0)
            {
                throw new InvalidDataException(problems[0]);
            }
            LoadHexMap(map);
            _openStrategyMapPath = path;
            _hexStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _hexStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private string? HexPath(string extension)
    {
        if (AssetsDirectory is not { } directory)
        {
            _hexStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return null;
        }

        Directory.CreateDirectory(directory);
        return GameWorkspace.ResolveAssetPath(directory, _hexMap.Name + extension);
    }

    private void SaveHex_Click(object sender, RoutedEventArgs e)
    {
        if ((_openStrategyMapPath ?? HexPath(HexMap.FileExtension)) is { } path)
        {
            _hexMap.Save(path);
            _hexStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void LoadHex_Click(object sender, RoutedEventArgs e)
    {
        var name = System.Text.RegularExpressions.Regex.IsMatch(_hexNameBox!.Text, "^[A-Za-z_][A-Za-z0-9_]{0,15}$") ? _hexNameBox.Text : _hexMap.Name;
        if (AssetsDirectory is not { } directory)
        {
            _hexStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return;
        }

        var path = _openStrategyMapPath ?? GameWorkspace.ResolveAssetPath(directory, name + HexMap.FileExtension);
        if (!File.Exists(path))
        {
            _hexStatus!.Text = "No saved map with that name.";
            return;
        }

        OpenStrategyMap(path);
    }

    private void ExportHex_Click(object sender, RoutedEventArgs e)
    {
        var exportPath = _openStrategyMapPath is { } mapPath &&
            Path.GetFileName(mapPath).Equals("watershed.cmhex", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(Path.Combine(Path.GetDirectoryName(mapPath)!, "watershed_map.h"))
            ? Path.Combine(Path.GetDirectoryName(mapPath)!, "watershed_map.h")
            : HexPath(".map.h");
        if (exportPath is not { } path)
        {
            return;
        }

        try
        {
            File.WriteAllText(path, HexMapExporters.ToC(_hexMap, AssetPlatformId));
            _hexStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _hexStatus!.Text = error.Message;
        }
    }

    private void CheckHex_Click(object sender, RoutedEventArgs e)
    {
        var problems = _hexMap.Validate().Concat(HexPathfinder.CheckMap(_hexMap)).ToList();
        _hexStatus!.Text = problems.Count == 0 ? "Map is valid; every unit can reach an objective." : $"{problems.Count} problem(s): {problems[0]}";
    }
}
