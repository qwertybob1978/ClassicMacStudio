using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private TabItem? _techTab, _unitTab;
    private readonly NodeEditorControl _techGraph = new();
    private readonly StackPanel _techInspector = AssetPane(), _unitInspector = AssetPane();
    private readonly ListBox _unitList = new() { MinWidth = 120, DisplayMemberPath = nameof(UnitBlueprint.Id) };
    private readonly Image _unitImage = new() { Stretch = Stretch.Uniform, Height = 190, Width = 190 };
    private readonly Slider _unitFrame = new() { Minimum = 0, Maximum = 4, TickFrequency = 1, IsSnapToTickEnabled = true };
    private readonly TextBlock _techStatus = GameStatus(), _unitStatus = GameStatus();
    private TechDocument _tech = new();
    private UnitDocument _unit = new();
    private string? _techPath, _unitPath;
    private const int TechColumn = 175, TechRow = 116;

    private void InitializeMarsEditors()
    {
        _techGraph.Kinds = new Dictionary<string, NodeKindDefinition>
        {
            ["tech"] = new("tech", "Technology", [new("AND", false), new("OR", false), new("Produces", false), new("Unlocks", true)], []),
        };
        _techGraph.SelectionChanged += (_, _) => RefreshTechInspector();
        _techGraph.GraphChanged += (_, graph) => ApplyTechGraph(graph);
        _techTab = new TabItem
        {
            Header = "Tech", Visibility = Visibility.Collapsed,
            Content = AssetEditorLayout(MarsEditorSplit(_techGraph, _techInspector), _techStatus,
                GameButton("Load", (_, _) => AssetEditorAction(_techStatus, () => { if (PickAsset("Tech trees", TechDocument.FileExtension) is { } path) OpenTech(path); })),
                GameButton("Save", (_, _) => AssetEditorAction(_techStatus, () => SaveEditorAsset("mars", TechDocument.FileExtension, ref _techPath, _tech.ToJson(), _techStatus))),
                GameButton("Add node", (_, _) =>
                {
                    var id = _techGraph.Graph.NewNodeId("technology");
                    _tech.Nodes.Add(new() { Id = id, X = 1, Y = _tech.Nodes.Count });
                    BindTech();
                    ValidateTech();
                }),
                GameButton("Auto-layout", (_, _) => { _tech.Arrange(); BindTech(); ValidateTech(); }),
                GameButton("Validate", (_, _) => ValidateTech()),
                GameButton("Export C", (_, _) => AssetEditorAction(_techStatus, ExportTech))),
        };
        WorkspaceTabs.Items.Add(_techTab);

        var art = AssetPane();
        art.Children.Add(_unitImage);
        RenderOptions.SetBitmapScalingMode(_unitImage, BitmapScalingMode.NearestNeighbor);
        AssetHeading(art, "Preview frame");
        art.Children.Add(_unitFrame);
        _unitFrame.ValueChanged += (_, _) => RefreshUnitPreview();
        _unitList.SelectionChanged += (_, _) => RefreshUnitInspector();
        var center = new DockPanel();
        DockPanel.SetDock(_unitList, Dock.Left);
        center.Children.Add(_unitList);
        center.Children.Add(art);
        _unitTab = new TabItem
        {
            Header = "Unit", Visibility = Visibility.Collapsed,
            Content = AssetEditorLayout(MarsEditorSplit(center, _unitInspector), _unitStatus,
                GameButton("Load", (_, _) => AssetEditorAction(_unitStatus, () => { if (PickAsset("Unit documents", UnitDocument.FileExtension) is { } path) OpenUnit(path); })),
                GameButton("Save", (_, _) => AssetEditorAction(_unitStatus, () => SaveEditorAsset("mars", UnitDocument.FileExtension, ref _unitPath, _unit.ToJson(), _unitStatus))),
                GameButton("Add unit", (_, _) =>
                {
                    var index = _unit.Units.Count + 1;
                    while (_unit.Units.Any(u => u.Id == "unit" + index)) index++;
                    var blueprint = new UnitBlueprint { Id = "unit" + index };
                    _unit.Units.Add(blueprint);
                    BindUnits(blueprint);
                }),
                GameButton("Validate", (_, _) => AssetEditorAction(_unitStatus, () =>
                {
                    var errors = _unit.Validate(MarsSpriteSource());
                    _unitStatus.Text = errors.Count == 0 ? "Unit definitions are valid." : string.Join(Environment.NewLine, errors);
                }))),
        };
        WorkspaceTabs.Items.Add(_unitTab);
    }

    private static DockPanel MarsEditorSplit(UIElement main, StackPanel inspector)
    {
        var panel = new DockPanel();
        var scroll = new ScrollViewer { Width = 245, Content = inspector, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(scroll, Dock.Right);
        panel.Children.Add(scroll);
        panel.Children.Add(main);
        return panel;
    }

    private void RefreshMarsEditorProject()
    {
        if (_techTab is null || _unitTab is null) return;
        _techPath = EditorAssetFiles(TechDocument.FileExtension).FirstOrDefault();
        _unitPath = EditorAssetFiles(UnitDocument.FileExtension).FirstOrDefault();
        _tech = new TechDocument();
        _unit = new UnitDocument();
        AssetEditorAction(_techStatus, () => { if (_techPath is not null) _tech = TechDocument.Load(_techPath); });
        AssetEditorAction(_unitStatus, () => { if (_unitPath is not null) _unit = UnitDocument.Load(_unitPath); });
        BindTech();
        BindUnits();
    }

    private void OpenTech(string path)
    {
        _tech = TechDocument.Load(path);
        _techPath = path;
        BindTech();
        if (!_readingWorkspace) ShowIdeWindow(EditorIds.Tech);
        ValidateTech();
    }

    private void BindTech()
    {
        var nodes = _tech.Nodes.Where(n => n is not null).DistinctBy(n => n.Id).ToArray();
        _techGraph.Graph = new NodeGraph
        {
            Nodes = nodes.Select(n => new GraphNode(n.Id, "tech", $"{n.Name} [{string.Join("/", n.AvailableIn ?? [])}]",
                n.X * TechColumn + 16, n.Y * TechRow + 16, new Dictionary<string, string>())).ToArray(),
            Edges = nodes.SelectMany(n =>
                (n.Requires?.All ?? []).Select(id => new GraphEdge(id, "Unlocks", n.Id, "AND"))
                .Concat((n.Requires?.Any ?? []).Select(id => new GraphEdge(id, "Unlocks", n.Id, "OR")))
                .Concat(string.IsNullOrEmpty(n.Producer) ? [] : [new GraphEdge(n.Producer, "Unlocks", n.Id, "Produces")])).ToArray(),
        };
        RefreshTechInspector();
    }

    private void ApplyTechGraph(NodeGraph graph)
    {
        _tech.Nodes.RemoveAll(n => graph.FindNode(n.Id) is null);
        foreach (var node in _tech.Nodes)
        {
            var view = graph.FindNode(node.Id)!;
            var incoming = graph.Edges.Where(e => e.ToNode == node.Id).ToArray();
            node.X = Math.Clamp((int)Math.Round((view.X - 16) / TechColumn), 0, 255);
            node.Y = Math.Clamp((int)Math.Round((view.Y - 16) / TechRow), 0, 255);
            node.Requires = new TechPrerequisites
            {
                All = incoming.Where(e => e.ToPort == "AND").Select(e => e.FromNode).ToList(),
                Any = incoming.Where(e => e.ToPort == "OR").Select(e => e.FromNode).ToList(),
            };
            node.Producer = incoming.LastOrDefault(e => e.ToPort == "Produces")?.FromNode ?? "";
        }
        BindTech();
        ValidateTech();
    }

    private DataTable? MarsStats(string kind)
    {
        var path = EditorAssetFiles(".cmdata").FirstOrDefault(p => Path.GetFileName(p) == "mars.cmdata");
        return path is null ? null : DataSet.Load(path).FindTable(kind == "unit" ? "units" : "structures");
    }

    private HashSet<string> MarsStatIds() => new[] { "unit", "structure" }
        .Select(MarsStats).OfType<DataTable>()
        .SelectMany(table => table.Rows.Select(row => table.Name + "." + row[0])).ToHashSet(StringComparer.Ordinal);

    private void RefreshTechInspector()
    {
        _techInspector.Children.Clear();
        var node = _tech.Nodes.FirstOrDefault(n => n.Id == _techGraph.SelectedNodeId);
        if (node is null)
        {
            _techInspector.Children.Add(new TextBlock { Text = "Drag Unlocks to an AND, OR or Produces port. Select a node to edit its mission list.", TextWrapping = TextWrapping.Wrap });
            return;
        }
        _techInspector.DataContext = node;
        AssetHeading(_techInspector, node.Id);
        AssetField(_techInspector, "Label", nameof(TechNode.Name), TechChanged);
        AssetField(_techInspector, "Kind", nameof(TechNode.Kind), TechChanged, options: ["structure", "unit"]);
        var missions = new TextBox { Text = string.Join(",", node.AvailableIn ?? []) };
        missions.LostKeyboardFocus += (_, _) =>
        {
            node.AvailableIn = missions.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.TryParse(s, out var value) ? value : 0).ToList();
            TechChanged();
        };
        AssetHeading(_techInspector, "Missions");
        _techInspector.Children.Add(missions);
        AssetEditorAction(_techStatus, () =>
        {
            var stats = MarsStats(node.Kind);
            AssetField(_techInspector, "Stats ID", nameof(TechNode.DataRef), TechChanged,
                options: stats?.Rows.Select(r => stats.Name + "." + r[0]).ToArray());
            if (stats?.Rows.FirstOrDefault(row => stats.Name + "." + row[0] == node.DataRef) is { } row && row.Count >= 4)
                AssetHeading(_techInspector, $"{row[2]} credits · {row[3]} seconds");
        });
        void TechChanged() { BindTech(); ValidateTech(); }
    }

    private void ValidateTech() => AssetEditorAction(_techStatus, () =>
    {
        var errors = _tech.Validate(MarsStatIds(), "castrum");
        _techStatus.Text = errors.Count == 0 ? "All technologies are reachable." : string.Join(Environment.NewLine, errors);
    });

    private void ExportTech()
    {
        if (ProjectFolder is not { } project) { _techStatus.Text = "Open a project first."; return; }
        var path = Path.Combine(project, ProjectSourceFolder, "tech_table.h");
        File.WriteAllText(path, TechExporters.ToHeader(_tech, MarsStatIds(), "castrum"));
        RefreshProjectTree();
        _techStatus.Text = "Exported tech_table.h.";
    }

    private void OpenUnit(string path)
    {
        _unit = UnitDocument.Load(path);
        _unitPath = path;
        BindUnits();
        if (!_readingWorkspace) ShowIdeWindow(EditorIds.Unit);
        _unitStatus.Text = "Loaded " + Path.GetFileName(path);
    }

    private void BindUnits(UnitBlueprint? select = null)
    {
        _unitList.ItemsSource = _unit.Units.ToArray();
        _unitList.SelectedItem = select ?? _unit.Units.FirstOrDefault();
    }

    private SpriteDataset? MarsSpriteSource()
    {
        var file = EditorAssetFiles(".cmsprites").FirstOrDefault(path => Path.GetFileName(path) == _unit.SpriteSet);
        return file is null ? null : SpriteDataset.FromJson(File.ReadAllText(file));
    }

    private void RefreshUnitInspector()
    {
        _unitInspector.Children.Clear();
        if (_unitList.SelectedItem is not UnitBlueprint unit) { _unitImage.Source = null; return; }
        _unitInspector.DataContext = unit;
        AssetField(_unitInspector, "ID", nameof(UnitBlueprint.Id), RefreshUnitPreview);
        AssetField(_unitInspector, "Stats ID", nameof(UnitBlueprint.DataRef), RefreshUnitPreview);
        AssetField(_unitInspector, "Width", nameof(UnitBlueprint.Width), RefreshUnitPreview);
        AssetField(_unitInspector, "Height", nameof(UnitBlueprint.Height), RefreshUnitPreview);
        AssetField(_unitInspector, "Squad", nameof(UnitBlueprint.Members), RefreshUnitPreview);
        AssetHeading(_unitInspector, "Sprite layers");
        var layers = AssetGrid(false, ("Sprite", nameof(UnitLayer.Sprite)), ("X", nameof(UnitLayer.X)), ("Y", nameof(UnitLayer.Y)));
        AssetEditorAction(_unitStatus, () =>
        {
            var choices = MarsSpriteSource()?.Sprites.Where(s => s.Tile is null).Select(s => s.Name).ToArray() ?? [];
            layers.Columns[0] = new DataGridComboBoxColumn { Header = "Sprite", ItemsSource = choices,
                SelectedItemBinding = AssetBinding(nameof(UnitLayer.Sprite)), Width = new(3, DataGridLengthUnitType.Star) };
            _unitInspector.Children.Add(GameButton("Add layer", (_, _) =>
            {
                if (unit.Layers.Count >= 8 || choices.Length == 0) return;
                unit.Layers.Add(new UnitLayer { Sprite = choices[0] });
                layers.ItemsSource = unit.Layers.ToArray();
                RefreshUnitPreview();
            }));
        });
        layers.ItemsSource = unit.Layers.ToArray();
        AssetEditCommitted(layers, RefreshUnitPreview);
        _unitInspector.Children.Add(layers);
        _unitInspector.Children.Add(GameButton("Remove layer", (_, _) =>
        {
            if (layers.SelectedItem is not UnitLayer layer) return;
            unit.Layers.Remove(layer);
            layers.ItemsSource = unit.Layers.ToArray();
            RefreshUnitPreview();
        }));
        _unitInspector.Children.Add(GameButton("Remove unit", (_, _) => { _unit.Units.Remove(unit); BindUnits(); }));
        RefreshUnitPreview();
    }

    private void RefreshUnitPreview() => AssetEditorAction(_unitStatus, () =>
    {
        _unitImage.Source = null;
        if (_unitList.SelectedItem is not UnitBlueprint unit || unit.Width is < 1 or > 3 || unit.Height is < 1 or > 3 ||
            unit.Layers is null || MarsSpriteSource() is not { } sprites || sprites.Palette.Count == 0) return;
        var bitmap = _unit.Compose(unit, sprites, (int)_unitFrame.Value);
        var stride = bitmap.Width * 4;
        var pixels = new byte[stride * bitmap.Height];
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var ink = bitmap.Get(x, y);
            if (ink == 0 || ink >= sprites.Palette.Count) continue;
            var color = sprites.Palette[ink];
            var offset = y * stride + x * 4;
            pixels[offset] = color.Blue;
            pixels[offset + 1] = color.Green;
            pixels[offset + 2] = color.Red;
            pixels[offset + 3] = 255;
        }
        _unitImage.Source = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
    });
}
