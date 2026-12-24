using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Terrain tab: paint and generate a height-field landscape, set its light and water, place the mission's objects
/// and walk through it in the game's renderer.
/// </summary>
public partial class MainWindow
{
    private enum TerrainTool { Raise, Lower, Flatten, Smooth, Roughen, Paint, River, Place, Remove, Look }

    private TerrainDocument _terrain = TerrainDocument.Create(128);
    private TabItem? _terrainTab;
    private TerrainMapCanvas? _terrainMap;
    private TerrainViewControl? _terrainView;
    private TextBox? _terrainName;
    private TextBlock? _terrainStatus;
    private TextBlock? _terrainProblems;
    private ComboBox? _terrainTool, _terrainMaterial, _terrainObject, _terrainSize;
    private Slider? _terrainRadius, _terrainStrength, _terrainTarget;
    private readonly List<(Slider Slider, Func<TerrainDocument, int> Read, Action<TerrainDocument, int> Write)> _terrainSettings = [];
    private readonly Stack<string> _terrainUndo = new();
    private readonly Stack<string> _terrainRedo = new();
    private (int X, int Y)? _terrainRiver;
    private bool _terrainUpdating;

    private void InitializeTerrainEditor()
    {
        _terrainMap = new TerrainMapCanvas();
        _terrainView = new TerrainViewControl();
        _terrainName = new TextBox { Text = "landscape", Width = 110, Margin = new Thickness(4) };
        _terrainStatus = GameStatus();
        _terrainProblems = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4), Width = 220 };
        _terrainTool = new ComboBox { ItemsSource = Enum.GetValues<TerrainTool>(), SelectedIndex = 0, Width = 90, Margin = new Thickness(4) };
        _terrainMaterial = new ComboBox { ItemsSource = TerrainDocument.MaterialNames, SelectedIndex = 4, Width = 80, Margin = new Thickness(4) };
        _terrainObject = new ComboBox { ItemsSource = TerrainDocument.ObjectTypes, SelectedIndex = 2, Width = 90, Margin = new Thickness(4) };
        _terrainSize = new ComboBox { ItemsSource = new[] { 64, 128, 256 }, SelectedItem = 128, Width = 60, Margin = new Thickness(4) };
        var mode = new ComboBox { ItemsSource = Enum.GetValues<TerrainMapMode>(), SelectedIndex = 0, Width = 90, Margin = new Thickness(4) };
        mode.SelectionChanged += (_, _) => { _terrainMap.Mode = (TerrainMapMode)mode.SelectedItem; _terrainMap.Refresh(); };

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _terrainName,
            GameButton("New", (_, _) => TerrainChange(() => _terrain = TerrainDocument.Create((int)_terrainSize.SelectedItem))),
            _terrainSize,
            GameButton("Load", (_, _) => TerrainLoad()),
            GameButton("Save", (_, _) => TerrainSave()),
            GameButton("Export C", (_, _) => TerrainExport()),
            GameButton("Undo", (_, _) => TerrainHistory(_terrainUndo, _terrainRedo)),
            GameButton("Redo", (_, _) => TerrainHistory(_terrainRedo, _terrainUndo)),
            TerrainLabel("View"), mode,
            GameButton("Zoom -", (_, _) => _terrainMap.SetZoom(_terrainMap.Zoom - 1)),
            GameButton("Zoom +", (_, _) => _terrainMap.SetZoom(_terrainMap.Zoom + 1)),
            _terrainStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        var tools = new StackPanel { Margin = new Thickness(4), Width = 240 };
        void Row(string label, UIElement element)
        {
            var row = new DockPanel();
            var text = TerrainLabel(label);
            text.Width = 80;
            row.Children.Add(text);
            row.Children.Add(element);
            tools.Children.Add(row);
        }

        Slider Range(string label, int low, int high, int value)
        {
            var slider = new Slider { Minimum = low, Maximum = high, Value = value, IsSnapToTickEnabled = true, TickFrequency = 1, Width = 150 };
            slider.ToolTip = value.ToString();
            slider.ValueChanged += (_, _) => slider.ToolTip = ((int)slider.Value).ToString();
            Row(label, slider);
            return slider;
        }

        Row("Tool", _terrainTool);
        _terrainRadius = Range("Radius", 1, 32, 4);
        _terrainStrength = Range("Strength", 1, 32, 6);
        _terrainTarget = Range("Flatten to", 0, 255, 80);
        Row("Material", _terrainMaterial);
        Row("Object", _terrainObject);

        void Setting(string label, int low, int high, Func<TerrainDocument, int> read, Action<TerrainDocument, int> write)
        {
            var slider = Range(label, low, high, read(_terrain));
            _terrainSettings.Add((slider, read, write));
            // one undo step for a drag of the slider
            slider.ValueChanged += (_, _) =>
            {
                if (_terrainUpdating || read(_terrain) == (int)slider.Value) { return; }
                if (!slider.IsMouseCaptureWithin) { TerrainRemember(); }
                write(_terrain, (int)slider.Value);
                TerrainRefresh();
            };
            slider.PreviewMouseLeftButtonDown += (_, _) => TerrainRemember();
        }

        Setting("Light angle", 0, 359, d => d.Light.Angle, (d, v) => d.Light.Angle = v);
        Setting("Light height", 0, 89, d => d.Light.Elevation, (d, v) => d.Light.Elevation = v);
        Setting("Ambient", -16, 24, d => d.Light.Ambient, (d, v) => d.Light.Ambient = v);
        Setting("Ground noise", 0, 8, d => d.Light.BumpNoise, (d, v) => d.Light.BumpNoise = v);
        Setting("Water level", 0, 255, d => d.WaterLevel, (d, v) => d.WaterLevel = v);
        Setting("Snow line", 0, 255, d => d.SnowLine, (d, v) => d.SnowLine = v);
        Setting("Wade depth", 0, 32, d => d.WadeDepth, (d, v) => d.WadeDepth = v);

        var generators = new WrapPanel();
        void Generator(string text, Action action) => generators.Children.Add(GameButton(text, (_, _) => TerrainChange(action)));
        Generator("Fractal", () => _terrain.Heights = TerrainMath.Fractal(_terrain.Size, ++_terrain.Seed, 54, 40, 230));
        Generator("Erode", () => TerrainMath.Erode(_terrain, 4));
        Generator("Terraces", () => TerrainMath.Terraces(_terrain, 16));
        Generator("Island", () => TerrainMath.Island(_terrain));
        Generator("Auto materials", () => Array.Clear(_terrain.Materials));
        Generator("Resample to size", () => _terrain = TerrainMath.Resample(_terrain, (int)_terrainSize.SelectedItem));
        tools.Children.Add(generators);
        tools.Children.Add(_terrainProblems);

        _terrainMap.CellInput += TerrainInput;
        _terrainMap.CellHover += (x, y) =>
        {
            var surface = TerrainMath.Bake(_terrain)[y * _terrain.Size + x];
            _terrainStatus.Text = $"{x},{y}  height {TerrainMath.Height(_terrain, x, y)}  {TerrainDocument.MaterialNames[surface >> 5]}  shade {surface & 31}";
        };
        _terrainMap.CellReleased += (x, y) =>
        {
            if (_terrainRiver is { } from)
            {
                TerrainMath.River(_terrain, from.X, from.Y, x, y, Math.Max(1, (int)_terrainRadius.Value / 2),
                    Math.Max(0, _terrain.WaterLevel - 8), _terrain.Seed);
                _terrainRiver = null;
            }

            TerrainRefresh();
        };

        var views = new DockPanel();
        var view = new Border { Child = _terrainView, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        DockPanel.SetDock(view, Dock.Right);
        views.Children.Add(view);
        views.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _terrainMap },
        });

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        var side = new ScrollViewer { Content = tools, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(side, Dock.Left);
        layout.Children.Add(side);
        layout.Children.Add(views);
        layout.KeyDown += (_, e) =>
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || e.Key is not (Key.Z or Key.Y)) { return; }
            if (e.Key == Key.Z) { TerrainHistory(_terrainUndo, _terrainRedo); } else { TerrainHistory(_terrainRedo, _terrainUndo); }
            e.Handled = true;
        };

        _terrainTab = new TabItem { Header = "Terrain", Content = layout, Visibility = Visibility.Collapsed };
        WorkspaceTabs.Items.Add(_terrainTab);
        TerrainRefresh();
    }

    private static TextBlock TerrainLabel(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };

    private void TerrainInput(int x, int y, bool first, bool eyedropper)
    {
        var tool = (TerrainTool)_terrainTool!.SelectedItem;
        if (eyedropper)
        {
            _terrainTarget!.Value = TerrainMath.Height(_terrain, x, y);
            _terrainMaterial!.SelectedIndex = _terrain.Materials[y * _terrain.Size + x];
            _terrainView!.Place(x, y);
            return;
        }

        if (tool == TerrainTool.Look)
        {
            _terrainView!.Place(x, y);
            return;
        }

        if (tool == TerrainTool.River)
        {
            if (first) { TerrainRemember(); _terrainRiver = (x, y); }
            return;
        }

        if (tool is TerrainTool.Place or TerrainTool.Remove)
        {
            if (!first) { return; }
            TerrainRemember();
            var type = (string)_terrainObject!.SelectedItem;
            if (tool == TerrainTool.Remove) { _terrain.Objects.RemoveAll(o => Math.Abs(o.X - x) <= 3 && Math.Abs(o.Y - y) <= 3); }
            else
            {
                if (type is "start" or "extraction") { _terrain.Objects.RemoveAll(o => o.Type == type); }
                _terrain.Objects.Add(new TerrainObject { Type = type, X = x, Y = y });
            }

            return;
        }

        if (first) { TerrainRemember(); }
        var brush = Enum.Parse<TerrainMath.Brush>(tool.ToString());
        TerrainMath.Apply(_terrain, brush, x, y, (int)_terrainRadius!.Value, (int)_terrainStrength!.Value,
            brush == TerrainMath.Brush.Paint ? _terrainMaterial!.SelectedIndex : (int)_terrainTarget!.Value);
        _terrainMap!.Refresh();
    }

    private void TerrainRemember()
    {
        var state = _terrain.ToJson();
        if (_terrainUndo.TryPeek(out var last) && last == state) { return; }
        _terrainUndo.Push(state);
        _terrainRedo.Clear();
    }

    private void TerrainChange(Action change)
    {
        TerrainRemember();
        change();
        TerrainRefresh();
    }

    private void TerrainHistory(Stack<string> from, Stack<string> to)
    {
        if (from.Count == 0) { return; }
        to.Push(_terrain.ToJson());
        _terrain = TerrainDocument.FromJson(from.Pop());
        TerrainRefresh();
    }

    private PaletteDocument TerrainPalette()
    {
        if (AssetsDirectory is { } assets)
        {
            var path = GameWorkspace.ResolveAssetPath(assets, Path.GetFileName(_terrain.Palette));
            try
            {
                if (File.Exists(path)) { return PaletteDocument.FromJson(File.ReadAllText(path)); }
            }
            catch (Exception error) when (AssetFileError(error))
            {
                _terrainStatus!.Text = error.Message;
            }
        }

        return Core.Platforms.Source.RidgefallProject.DefaultPalette();
    }

    private void TerrainRefresh()
    {
        if (_terrainMap is null) { return; }
        _terrainUpdating = true;
        foreach (var (slider, read, _) in _terrainSettings) { slider.Value = read(_terrain); }
        _terrainSize!.SelectedItem = _terrain.Size;
        _terrainUpdating = false;

        var bases = TerrainPalette().Colors.ToArray();
        _terrainMap.Show(_terrain, TerrainRenderer.Palette(bases, 100));
        _terrainView!.Show(_terrain, phase => TerrainRenderer.Palette(bases, 100, phase));

        var problems = _terrain.Validate().Concat(TerrainMath.Playability(_terrain)).ToArray();
        _terrainProblems!.Text = (problems.Length == 0 ? "The map is playable." : string.Join("\n", problems)) +
            $"\nIn the game: {_terrain.Size * _terrain.Size * 2 / 1024} KB.";
        RefreshWorkspaceDirty();
    }

    private string? TerrainPath()
    {
        var name = GameAssetName(_terrainName!.Text, "landscape");
        _terrainName.Text = name;
        return GameAssetPath(name + TerrainDocument.FileExtension, _terrainStatus!);
    }

    private void TerrainSave()
    {
        if (TerrainPath() is not { } path) { return; }
        _terrain.Save(path);
        TrackWorkspaceAsset(path, EditorIds.Terrain, () => _terrain.ToJson());
        _terrainStatus!.Text = "Saved " + Path.GetFileName(path);
        RefreshProjectTree();
    }

    private void TerrainLoad()
    {
        if (TerrainPath() is not { } path) { return; }
        try { OpenTerrain(path); }
        catch (Exception error) when (AssetFileError(error)) { _terrainStatus!.Text = error.Message; }
    }

    private void OpenTerrain(string path)
    {
        var document = TerrainDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Terrain));
        _terrain = document;
        _terrainName!.Text = Path.GetFileNameWithoutExtension(path);
        _terrainUndo.Clear();
        _terrainRedo.Clear();
        TrackWorkspaceAsset(path, EditorIds.Terrain, () => _terrain.ToJson());
        TerrainRefresh();
        if (document.Objects.FirstOrDefault(o => o.Type == "start") is { } start) { _terrainView!.Place(start.X, start.Y); }
        if (!_readingWorkspace) { ShowIdeWindow(EditorIds.Terrain); }
        _terrainStatus!.Text = "Loaded " + Path.GetFileName(path);
    }

    private void TerrainExport()
    {
        var name = GameAssetName(_terrainName!.Text, "landscape");
        if (GameAssetPath("terrain_" + name + ".h", _terrainStatus!) is not { } path) { return; }
        try
        {
            File.WriteAllText(path, TerrainExporters.Header(_terrain, name));
            _terrainStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (Exception error) when (AssetFileError(error))
        {
            _terrainStatus!.Text = error.Message;
        }
    }
}
