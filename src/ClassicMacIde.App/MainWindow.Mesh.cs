
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private MeshDocument _mesh = MeshDocument.Sample();
    private TabItem? _meshTab;
    private string? _meshPath;
    private MeshEditorCanvas _meshCanvas = null!;
    private TextBlock _meshStatus = null!;
    private TextBlock _meshLines = null!;
    private StackPanel _meshInspector = null!;
    private DataGrid _meshVertices = null!, _meshEdges = null!, _meshFaces = null!, _meshScene = null!;
    private readonly List<int> _meshSelection = [];
    private readonly List<string> _meshHistory = [];
    private int _meshHistoryIndex;
    private readonly Dictionary<string, MeshDocument> _meshParts = new(StringComparer.Ordinal);
    private string _meshBoundName = "";
    private ComboBox _meshColor = null!;

    private void InitializeMeshEditor()
    {
        _meshCanvas = new() { Selected = _meshSelection };
        _meshStatus = GameStatus();
        _meshLines = GameStatus();
        _meshCanvas.LineCount = lines =>
        {
            var budget = MeshDocument.RecommendedLines(AssetPlatformId);
            var text = $"{lines}/{budget} lines/frame" + (lines > budget ? " · over recommended budget" : "");
            if (_meshLines.Text != text) _meshLines.Text = text;
        };
        _meshCanvas.Clicked = MeshClicked;
        _meshCanvas.Moved = (i, vertex) => { _mesh.Vertices[i] = vertex; _meshCanvas.InvalidateVisual(); };
        _meshCanvas.DragFinished = MeshChanged;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(75) };
        timer.Tick += (_, _) => { _meshCanvas.Angle = (_meshCanvas.Angle + 2) & 255; _meshCanvas.InvalidateVisual(); };
        _meshCanvas.IsVisibleChanged += (_, _) =>
        {
            if (_meshCanvas.IsVisible) timer.Start();
            else timer.Stop();
        };

        var tool = new ComboBox { ItemsSource = new[] { "Select", "Add vertex", "Connect", "Face", "Move" }, SelectedIndex = 0, Margin = new Thickness(2) };
        tool.SelectionChanged += (_, _) =>
        {
            _meshCanvas.Tool = (string)tool.SelectedItem;
            _meshSelection.Clear();
            _meshCanvas.InvalidateVisual();
        };
        var snap = new ComboBox { ItemsSource = new[] { 1, 2, 4, 8 }, SelectedIndex = 0, ToolTip = "Grid snap", Margin = new Thickness(2) };
        snap.SelectionChanged += (_, _) => _meshCanvas.Snap = (int)snap.SelectedItem;
        var render = new ComboBox { ItemsSource = Enum.GetValues<MeshRenderMode>(), SelectedIndex = 0, Margin = new Thickness(2), ToolTip = "Render mode" };
        render.SelectionChanged += (_, _) => { _meshCanvas.Mode = (MeshRenderMode)render.SelectedItem; _meshCanvas.InvalidateVisual(); };
        _meshColor = new ComboBox { ItemsSource = Enumerable.Range(0, 16), SelectedIndex = 1, Margin = new Thickness(2), ToolTip = "Palette colour for new edges and faces" };

        _meshTab = new TabItem
        {
            Header = "Mesh", Visibility = Visibility.Collapsed,
            Content = AssetEditorLayout(_meshCanvas, _meshStatus,
                GameButton("New", (_, _) => LoadMesh(MeshDocument.Sample(), null)),
                GameButton("Load", (_, _) => AssetEditorAction(_meshStatus, () => { if (PickAsset("Mesh documents", MeshDocument.FileExtension) is { } p) OpenMesh(p); })),
                GameButton("Save", (_, _) => AssetEditorAction(_meshStatus, SaveMesh)),
                GameButton("Export C", (_, _) => AssetEditorAction(_meshStatus, ExportMesh)),
                GameButton("Import OBJ", (_, _) => AssetEditorAction(_meshStatus, ImportMesh)),
                GameButton("Undo", (_, _) => MeshHistory(-1)), GameButton("Redo", (_, _) => MeshHistory(1)),
                tool, snap, render, _meshColor,
                GameButton("Finish face", (_, _) => MeshFinishFace()),
                GameButton("Delete", (_, _) => DeleteMeshSelection()),
                GameButton("Mirror X", (_, _) => TransformMesh(v => v with { X = -v.X }, flip: true)),
                GameButton("Mirror Y", (_, _) => TransformMesh(v => v with { Y = -v.Y }, flip: true)),
                GameButton("Mirror Z", (_, _) => TransformMesh(v => v with { Z = -v.Z }, flip: true)),
                GameButton("Scale", (_, _) => ScaleMesh()),
                GameButton("Rotate Y", (_, _) => RotateMesh()),
                _meshLines),
        };
        WorkspaceTabs.Items.Add(_meshTab);
        _meshInspector = AssetPane();
        AssetField(_meshInspector, "Name", nameof(MeshDocument.Name), MeshChanged);
        AssetField(_meshInspector, "Field of view", "Camera.Fov", MeshChanged, "30–150 degrees");
        AssetField(_meshInspector, "Near plane", "Camera.Near", MeshChanged, "1–255");
        AssetField(_meshInspector, "Far plane", "Camera.Far", MeshChanged, "256–32000");
        _meshVertices = AssetGrid(false, ("X", "X"), ("Y", "Y"), ("Z", "Z"));
        _meshEdges = AssetGrid(false, ("A", "A"), ("B", "B"), ("Colour", "Color"));
        _meshFaces = AssetGrid(false, ("Indices", "Indices"), ("Colour", "Color"), ("Visible", "Visible"));
        _meshScene = AssetGrid(false, ("Mesh", "Mesh"), ("X", "X"), ("Y", "Y"), ("Z", "Z"), ("AX", "Ax"), ("AY", "Ay"), ("AZ", "Az"));
        var tables = new TabControl();
        foreach (var (title, grid, delete) in new (string, DataGrid, Action)[]
        {
            ("Vertices", _meshVertices, DeleteMeshSelection),
            ("Edges", _meshEdges, () => RemoveMeshRow(_mesh.Edges, _meshEdges.SelectedIndex)),
            ("Faces", _meshFaces, () => RemoveMeshRow(_mesh.Faces, _meshFaces.SelectedIndex)),
            ("Scene", _meshScene, () => RemoveMeshRow(_mesh.Scene, _meshScene.SelectedIndex)),
        })
        {
            grid.Height = 270;
            var panel = AssetPane();
            panel.Children.Add(grid);
            var buttons = new WrapPanel();
            buttons.Children.Add(GameButton("Delete selected", (_, _) => delete()));
            if (title == "Scene") buttons.Children.Add(GameButton("Add instance", (_, _) =>
            {
                if (_mesh.Scene.Count == 32) return;
                _mesh.Scene.Add(new() { Mesh = _mesh.Name, X = _mesh.Scene.Count * 64 });
                MeshChanged();
            }));
            panel.Children.Add(buttons);
            tables.Items.Add(new TabItem { Header = title, Content = panel });
        }
        _meshInspector.Children.Add(tables);
        AssetEditCommitted(_meshVertices, () => { if (_meshVertices.ItemsSource is MeshVertexRow[] rows) { _mesh.Vertices = rows.Select(r => r.Value).ToList(); MeshChanged(); } });
        AssetEditCommitted(_meshEdges, () => { if (_meshEdges.ItemsSource is MeshEdgeRow[] rows) { _mesh.Edges = rows.Select(r => r.Value).ToList(); MeshChanged(); } });
        AssetEditCommitted(_meshFaces, MeshChanged);
        AssetEditCommitted(_meshScene, MeshChanged);
        _meshVertices.SelectionChanged += (_, _) =>
        {
            if (_meshVertices.SelectedIndex < 0) return;
            _meshSelection.Clear();
            _meshSelection.Add(_meshVertices.SelectedIndex);
            _meshCanvas.InvalidateVisual();
        };
        RegisterAssetPane(DockIds.MeshInspector, _meshInspector);

        var parts = AssetPane();
        var sides = new TextBox { Text = "8", Width = 45, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Cylinder or asteroid sides, 3–32" };
        parts.Children.Add(sides);
        foreach (var part in new[] { "cube", "pyramid", "prism", "cylinder", "ship", "tank", "asteroid" })
            parts.Children.Add(GameButton(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(part), (_, _) =>
                AddMeshPart(MeshDocument.Primitive(part, int.TryParse(sides.Text, out var n) ? n : 8))));
        RegisterAssetPane(DockIds.MeshParts, parts);
        LoadMesh(_mesh, null);
    }

    private void OpenMesh(string path)
    {
        var mesh = MeshDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Mesh));
        if (!_readingWorkspace && !ShowIdeWindow(EditorIds.Mesh)) return;
        LoadMesh(mesh, path);
        TrackWorkspaceAsset(path, EditorIds.Mesh, () => _mesh.ToJson());
    }

    private void LoadMesh(MeshDocument mesh, string? path)
    {
        _meshPath = path;
        _meshParts.Clear();
        foreach (var file in EditorAssetFiles(MeshDocument.FileExtension))
        {
            if (string.Equals(file, path, StringComparison.OrdinalIgnoreCase)) continue;
            try { var item = MeshDocument.Load(file); _meshParts.TryAdd(item.Name, item); }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException) { }
        }
        _meshCanvas.Parts = _meshParts;
        _meshHistory.Clear();
        _meshHistory.Add(mesh.ToJson());
        _meshHistoryIndex = 0;
        _meshSelection.Clear();
        BindMesh(mesh);
    }

    private void BindMesh(MeshDocument mesh)
    {
        _mesh = mesh;
        _meshBoundName = mesh.Name;
        _meshCanvas.Document = mesh;
        _meshInspector.DataContext = mesh;
        RefreshMesh();
    }

    private void RefreshMesh()
    {
        _meshVertices.ItemsSource = _mesh.Vertices.Select(v => new MeshVertexRow { X = v.X, Y = v.Y, Z = v.Z }).ToArray();
        _meshEdges.ItemsSource = _mesh.Edges.Select(e => new MeshEdgeRow { A = e.A, B = e.B, Color = e.Color }).ToArray();
        _meshFaces.ItemsSource = _mesh.Faces.Select(f => new MeshFaceRow(f)).ToArray();
        _meshScene.ItemsSource = _mesh.Scene.ToArray();
        _meshCanvas.Colors = _paletteColors.Count >= 16 ? _paletteColors : RetroPalette.Commodore64.Colors;
        _meshCanvas.Reduced = MeshDocument.VertexLimit(AssetPlatformId) == 64;
        _meshCanvas.InvalidateVisual();
        var errors = _mesh.Validate(AssetPlatformId, AssetHardwareId, _meshParts.Keys);
        var warning = _mesh.Warnings().FirstOrDefault();
        _meshStatus.Text = errors.FirstOrDefault() ?? warning ??
            $"{_mesh.Vertices.Count} vertices · {_mesh.Edges.Count} edges · {_mesh.Faces.Count} faces · {EditorAssetExport.SizeLine(_mesh.StaticBytes() + 512, AssetPlatformId)}";
    }

    private void MeshChanged()
    {
        if (_mesh.Name != _meshBoundName)
        {
            foreach (var item in _mesh.Scene.Where(i => i.Mesh == _meshBoundName)) item.Mesh = _mesh.Name;
            _meshBoundName = _mesh.Name;
        }
        var state = _mesh.ToJson();
        if (state != _meshHistory[_meshHistoryIndex])
        {
            _meshHistory.RemoveRange(_meshHistoryIndex + 1, _meshHistory.Count - _meshHistoryIndex - 1);
            _meshHistory.Add(state);
            if (_meshHistory.Count > 200) _meshHistory.RemoveAt(0);
            _meshHistoryIndex = _meshHistory.Count - 1;
        }
        RefreshMesh();
    }

    private void MeshHistory(int offset)
    {
        var index = _meshHistoryIndex + offset;
        if (index < 0 || index >= _meshHistory.Count) return;
        _meshHistoryIndex = index;
        _meshSelection.Clear();
        BindMesh(MeshDocument.FromJson(_meshHistory[index]));
    }

    private void MeshClicked(int index, MeshVertex position)
    {
        if (_meshCanvas.Tool == "Add vertex")
        {
            if (_mesh.Vertices.Count >= MeshDocument.VertexLimit(AssetPlatformId)) return;
            _mesh.Vertices.Add(position);
            MeshChanged();
            return;
        }
        if (_meshCanvas.Tool is "Select" or "Move" && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) _meshSelection.Clear();
        if (index >= 0 && !_meshSelection.Contains(index)) _meshSelection.Add(index);
        if (_meshCanvas.Tool == "Connect" && _meshSelection.Count == 2)
        {
            var a = _meshSelection[0];
            var b = _meshSelection[1];
            if (_mesh.Edges.Count < 512 && !_mesh.Edges.Any(e => (e.A == a && e.B == b) || (e.B == a && e.A == b)))
                _mesh.Edges.Add(new(a, b, _meshColor.SelectedIndex));
            _meshSelection.Clear();
            MeshChanged();
        }
        _meshCanvas.InvalidateVisual();
    }

    private void MeshFinishFace()
    {
        if (_meshSelection.Count is < 3 or > 8 || _mesh.Faces.Count >= 256)
        {
            _meshStatus.Text = "Select 3 to 8 distinct vertices in winding order, with room for a face.";
            return;
        }
        _mesh.Faces.Add(new() { V = [.. _meshSelection], Color = _meshColor.SelectedIndex });
        _meshSelection.Clear();
        MeshChanged();
    }

    private void RemoveMeshRow<T>(List<T> rows, int index)
    {
        if (index < 0 || index >= rows.Count) return;
        rows.RemoveAt(index);
        MeshChanged();
    }

    private void DeleteMeshSelection()
    {
        foreach (var i in _meshSelection.OrderDescending()) _mesh.RemoveVertex(i);
        _meshSelection.Clear();
        MeshChanged();
    }

    private void TransformMesh(Func<MeshVertex, MeshVertex> transform, bool flip = false)
    {
        var indices = _meshSelection.Count == 0 ? Enumerable.Range(0, _mesh.Vertices.Count).ToHashSet() : _meshSelection.ToHashSet();
        foreach (var i in indices)
        {
            var v = transform(_mesh.Vertices[i]);
            _mesh.Vertices[i] = new(Math.Clamp(v.X, -2048, 2047), Math.Clamp(v.Y, -2048, 2047), Math.Clamp(v.Z, -2048, 2047));
        }
        if (flip) foreach (var face in _mesh.Faces.Where(f => f.V.All(indices.Contains))) face.V.Reverse();
        MeshChanged();
    }

    private void ScaleMesh()
    {
        if (int.TryParse(PromptForText("Scale mesh", "Scale percent (1–800)", "100"), out var percent) && percent is >= 1 and <= 800)
            TransformMesh(v => new(v.X * percent / 100, v.Y * percent / 100, v.Z * percent / 100));
    }

    private void RotateMesh()
    {
        if (int.TryParse(PromptForText("Rotate mesh", "Yaw in 256ths of a turn (0–255)", "32"), out var angle) && angle is >= 0 and <= 255)
            TransformMesh(v => MeshProjection.Transform(v, new MeshInstance { Ay = angle, Z = 0 }));
    }

    private void AddMeshPart(MeshDocument part)
    {
        var offset = _mesh.Vertices.Count;
        if (offset + part.Vertices.Count > MeshDocument.VertexLimit(AssetPlatformId) ||
            _mesh.Edges.Count + part.Edges.Count > 512 || _mesh.Faces.Count + part.Faces.Count > 256)
        {
            _meshStatus.Text = "This part would exceed the mesh limits on this target.";
            return;
        }
        _mesh.Vertices.AddRange(part.Vertices);
        _mesh.Edges.AddRange(part.Edges.Select(e => e with { A = e.A + offset, B = e.B + offset }));
        _mesh.Faces.AddRange(part.Faces.Select(f => new MeshFace { V = f.V.Select(i => i + offset).ToList(), Color = f.Color }));
        MeshChanged();
    }

    private void ImportMesh()
    {
        if (PickAsset("OBJ models", ".obj") is not { } path) return;
        var result = MeshDocument.ImportObj(GameAssetName(Path.GetFileNameWithoutExtension(path), "imported"), File.ReadAllText(path));
        LoadMesh(result.Mesh, null);
        if (result.Warnings.Count > 0) MessageBox.Show(this, string.Join(Environment.NewLine, result.Warnings), "OBJ import");
    }

    private void CommitMeshTables()
    {
        foreach (var grid in new[] { _meshVertices, _meshEdges, _meshFaces, _meshScene })
        {
            if (!grid.CommitEdit(DataGridEditingUnit.Cell, true) || !grid.CommitEdit(DataGridEditingUnit.Row, true))
                throw new InvalidDataException("Correct the invalid table cell before saving or exporting.");
        }
        if (_meshVertices.ItemsSource is MeshVertexRow[] vertices) _mesh.Vertices = vertices.Select(row => row.Value).ToList();
        if (_meshEdges.ItemsSource is MeshEdgeRow[] edges) _mesh.Edges = edges.Select(row => row.Value).ToList();
        MeshChanged();
    }

    private void SaveMesh()
    {
        CommitMeshTables();
        SaveEditorAsset(GameAssetName(_mesh.Name, "ship"), MeshDocument.FileExtension, ref _meshPath, _mesh.ToJson(), _meshStatus);
    }

    private void ExportMesh()
    {
        if (ProjectFolder is not { } folder) return;
        CommitMeshTables();
        CheckEditorAssetSet(MeshDocument.FileExtension, _meshPath, _mesh.Name, _mesh.StaticBytes(), meshTable: true);
        var platform = AssetPlatformId;
        var output = MeshExporters.ToC(_mesh, platform, AssetHardwareId, _meshParts.Keys);
        var directory = Path.Combine(folder, ProjectSourceFolder);
        var exports = new Dictionary<string, (string Header, string Source)>(StringComparer.Ordinal) { [_mesh.Name] = output };
        var pending = new Queue<string>(_mesh.Scene.Select(i => i.Mesh));
        while (pending.TryDequeue(out var name))
        {
            if (exports.ContainsKey(name)) continue;
            var part = _meshParts[name];
            exports.Add(name, MeshExporters.ToC(part, platform, AssetHardwareId, _meshParts.Keys.Append(_mesh.Name)));
            foreach (var instance in part.Scene) pending.Enqueue(instance.Mesh);
        }
        WriteEditorExport("mesh_" + _mesh.Name, output, _meshStatus, _mesh.StaticBytes() + 512, "retro_mesh.h", "retro_mesh.c", "retro_gfx.h");
        foreach (var (name, pair) in exports.Where(pair => pair.Key != _mesh.Name))
        {
            File.WriteAllText(Path.Combine(directory, "mesh_" + name + ".h"), pair.Header);
            File.WriteAllText(Path.Combine(directory, "mesh_" + name + ".c"), pair.Source);
        }
        File.WriteAllText(Path.Combine(directory, "retro_mesh_tables.c"), MeshExporters.TablesToC());
        RefreshProjectTree();
    }

    private sealed class MeshVertexRow
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public MeshVertex Value => new(X, Y, Z);
    }

    private sealed class MeshEdgeRow
    {
        public int A { get; set; }
        public int B { get; set; }
        public int Color { get; set; }
        public MeshEdge Value => new(A, B, Color);
    }

    private sealed class MeshFaceRow(MeshFace face)
    {
        public string Indices
        {
            get => string.Join(", ", face.V);
            set => face.V = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToList();
        }
        public int Color { get => face.Color; set => face.Color = value; }
        public bool Visible { get => face.Visible; set => face.Visible = value; }
    }
}
