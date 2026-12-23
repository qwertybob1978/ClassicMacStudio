using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private sealed class OpenLevelFile(string? path, LevelDocument document, string? saved)
    {
        public string? Path = path;
        public LevelDocument Document = document;
        public string? Saved = saved;
        public Stack<string> Undo { get; } = new();
        public Stack<string> Redo { get; } = new();
        public override string ToString() => Document.Name;
    }

    private enum LevelTool { Pencil, Line, Rectangle, FilledRectangle, Fill, Select, Move, Stamp, Eyedropper }

    private readonly List<OpenLevelFile> _levelFiles = [];
    private readonly List<string> _deletedLevels = [];
    private OpenLevelFile _activeLevel = new(null, LevelDocument.Sample(), null);
    private TabItem? _levelTab;
    private LevelCanvas? _levelCanvas;
    private LevelCanvas? _levelMini;
    private LevelCanvas LevelView => _levelCanvas!;
    private TileStripControl? _levelTiles;
    private TextBlock? _levelStatus;
    private TextBlock? _levelCursor;
    private ComboBox? _levelList;
    private ComboBox? _levelTools;
    private ComboBox? _levelLayer;
    private ComboBox? _levelCollision;
    private ListBox? _levelObjects;
    private readonly bool[] _levelLocks = new bool[4];
    private readonly List<int> _recentLevelTiles = [];
    private WrapPanel? _levelRecent;
    private LevelTool _strokeTool;
    private Point _strokeStart;
    private Point _strokeLast;
    private bool _strokeErase;
    private bool _strokeReplace;
    private string? _strokeBefore;
    private byte[]? _levelClipboard;
    private int _clipboardWidth;
    private LevelDocument Level => _activeLevel.Document;
    private int EditLayer => _levelLayer?.SelectedIndex ?? 0;

    private void InitializeLevelEditor()
    {
        _levelCanvas = new LevelCanvas();
        _levelMini = new LevelCanvas { MiniMap = true, Height = 110, Margin = new Thickness(2) };
        _levelStatus = GameStatus();
        _levelCursor = GameStatus();
        _levelCanvas.Begin += BeginLevelGesture;
        _levelCanvas.Drag += DragLevelGesture;
        _levelCanvas.End += EndLevelGesture;
        _levelCanvas.Hover += cell => _levelCursor.Text = $"Cell {(int)cell.X}, {(int)cell.Y}";
        _levelCanvas.ViewChanged += RefreshLevelMinimap;
        _levelCanvas.SizeChanged += (_, _) => RefreshLevelMinimap();
        _levelCanvas.IsVisibleChanged += (_, _) => { if (_levelCanvas.IsVisible) Dispatcher.BeginInvoke(() => LevelView.Fit()); };
        _levelCanvas.KeyDown += LevelKeys;
        _levelMini.Begin += (cell, _, _) => LevelView.Center(cell);

        _levelList = new ComboBox { MinWidth = 115, Margin = new Thickness(3) };
        _levelList.SelectionChanged += (_, _) =>
        {
            if (_levelList.SelectedItem is OpenLevelFile item && item != _activeLevel) BindLevel(item);
        };
        _levelTools = new ComboBox { ItemsSource = Enum.GetValues<LevelTool>(), SelectedIndex = 0, Margin = new Thickness(3) };
        _levelLayer = new ComboBox
        {
            ItemsSource = new[] { "Tiles", "Foreground", "Collision", "Objects" }, SelectedIndex = 0, Margin = new Thickness(3),
        };
        _levelLayer.SelectionChanged += (_, _) => LevelView.Selection = null;

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (var control in new UIElement[]
        {
            _levelList, GameButton("New", (_, _) => AddLevel(false)), GameButton("Duplicate", (_, _) => AddLevel(true)),
            GameButton("Delete", (_, _) => DeleteLevel()), GameButton("Move up", (_, _) => MoveLevel(-1)),
            GameButton("Move down", (_, _) => MoveLevel(1)), GameButton("Level properties", (_, _) => LevelProperties()),
            GameButton("Import C", (_, _) => ImportLevel()), GameButton("Save workspace", (_, _) => SaveProject_Click(this, new RoutedEventArgs())),
            GameButton("Export C", (_, _) => AssetEditorAction(_levelStatus, () => ExportLevel())),
            _levelTools, _levelLayer, GameButton("Undo", (_, _) => LevelHistory(false)), GameButton("Redo", (_, _) => LevelHistory(true)),
            GameButton("Copy", (_, _) => CopyLevelCells()), GameButton("Cut", (_, _) => CutLevelCells()),
            GameButton("Paste", (_, _) => PasteLevelCells()),
            GameButton("Mirror", (_, _) => TransformLevelSelection(false)), GameButton("Rotate", (_, _) => TransformLevelSelection(true)),
            GameButton("Zoom +", (_, _) => LevelView.Zoom(1.25)), GameButton("Zoom ?", (_, _) => LevelView.Zoom(0.8)),
            GameButton("Fit", (_, _) => LevelView.Fit()), GameButton("Validate", (_, _) => UpdateLevelStatus(true)),
        }) toolbar.Children.Add(control);

        var root = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);
        var status = new WrapPanel();
        status.Children.Add(_levelCursor);
        status.Children.Add(_levelStatus);
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(status);
        root.Children.Add(LevelView);
        _levelTab = new TabItem { Header = "Level", Content = root };
        WorkspaceTabs.Items.Add(_levelTab);
        InitializeLevelPanes();
        RefreshLevelArt();
    }

    private void InitializeLevelPanes()
    {
        _levelTiles = new TileStripControl { Columns = 3, Scale = 3, NameOf = id => Level.Tiles[id].Name };
        _levelTiles.SelectionChanged += (_, _) => RememberLevelTile();
        _levelRecent = new WrapPanel();
        var tilePane = AssetPane();
        tilePane.Children.Add(_levelMini!);
        var filter = new TextBox { ToolTip = "Search tiles by ID or name", Margin = new Thickness(2) };
        filter.TextChanged += (_, _) => { _levelTiles.Search = filter.Text; _levelTiles.Refresh(); };
        tilePane.Children.Add(filter);
        tilePane.Children.Add(_levelRecent);
        tilePane.Children.Add(GameButton("Tile mapping", (_, _) => EditLevelTile()));
        tilePane.Children.Add(_levelTiles);
        RegisterAssetPane(DockIds.LevelTiles, tilePane);

        var inspector = AssetPane();
        var labels = new[] { "Tiles", "Foreground", "Collision", "Objects" };
        for (var index = 0; index < labels.Length; index++)
        {
            var layer = index;
            AssetHeading(inspector, labels[layer]);
            var row = new WrapPanel();
            var visible = new CheckBox { Content = "Show", IsChecked = true, Margin = new Thickness(2) };
            visible.Click += (_, _) =>
            {
                LevelView.VisibleLayers[layer] = _levelMini!.VisibleLayers[layer] = visible.IsChecked == true;
                LevelView.InvalidateVisual();
                _levelMini.InvalidateVisual();
            };
            var locked = new CheckBox { Content = "Lock", Margin = new Thickness(2) };
            locked.Click += (_, _) => _levelLocks[layer] = locked.IsChecked == true;
            var opacity = new Slider { Minimum = 0, Maximum = 1, Width = 75, Value = LevelView.OpacityByLayer[layer], ToolTip = "Opacity" };
            opacity.ValueChanged += (_, _) =>
            {
                LevelView.OpacityByLayer[layer] = _levelMini!.OpacityByLayer[layer] = opacity.Value;
                LevelView.InvalidateVisual();
                _levelMini.InvalidateVisual();
            };
            row.Children.Add(visible);
            row.Children.Add(locked);
            row.Children.Add(opacity);
            inspector.Children.Add(row);
        }
        var grid = new CheckBox { Content = "Grid and screen guides", IsChecked = true, Margin = new Thickness(2) };
        grid.Click += (_, _) => { LevelView.Grid = grid.IsChecked == true; LevelView.InvalidateVisual(); };
        inspector.Children.Add(grid);
        _levelCollision = new ComboBox { ItemsSource = Enum.GetValues<LevelCollision>(), SelectedIndex = 1, ToolTip = "Collision brush" };
        inspector.Children.Add(_levelCollision);
        _levelObjects = new ListBox { DisplayMemberPath = nameof(LevelObject.Kind), MinHeight = 65 };
        inspector.Children.Add(_levelObjects);
        inspector.Children.Add(GameButton("Object properties", (_, _) => EditLevelObject()));
        inspector.Children.Add(GameButton("Open matching Entities", (_, _) =>
        {
            var path = MatchingEntityPath();
            if (path is not null) OpenGameAsset(path);
            else _levelStatus!.Text = "No entity document with the level's name.";
        }));
        inspector.Children.Add(new TextBlock { Text = "Select an object, then click the map to move it. Right-click removes it.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2) });
        RegisterAssetPane(DockIds.LevelInspector, inspector);
    }

    private void RememberLevelTile()
    {
        var index = _levelTiles!.Selected;
        _recentLevelTiles.Remove(index);
        _recentLevelTiles.Insert(0, index);
        if (_recentLevelTiles.Count > 5) _recentLevelTiles.RemoveAt(5);
        _levelRecent!.Children.Clear();
        foreach (var item in _recentLevelTiles.Where(i => i < Level.Tiles.Count))
            _levelRecent.Children.Add(GameButton(Level.Tiles[item].Name, (_, _) => _levelTiles.Select(item)));
    }

    partial void RefreshLevelArt()
    {
        if (_levelCanvas is null || _levelTiles is null) return;
        var dataset = LevelArtDataset();
        var tiles = DatasetTiles.Items(dataset);
        var art = tiles.Length > 0 ? new TileSet(tiles.Select(tile => tile.Frames[0])) : _tileSet;
        var palette = dataset.Palette.Count > 1 ? new RetroPalette(dataset.Palette, false) : WorkspaceArtPalette;
        var dither = TileDither(palette);
        var fallback = new IndexedBitmap(art.TileWidth, art.TileHeight, art.ColorCount);
        fallback.Fill(1);
        _levelTiles.Tiles = new TileSet(Level.Tiles.Select(tile => tile.Art >= 0 && tile.Art < art.Count ? art[tile.Art] : fallback));
        _levelTiles.Palette = palette;
        _levelTiles.Refresh();
        LevelView.Bind(Level, art, palette, dither);
        _levelMini!.Bind(Level, art, palette, dither);
        RefreshLevelEntities();
        RefreshLevelMinimap();
    }

    private SpriteDataset LevelArtDataset() => _workspaceSprites.FirstOrDefault(pair =>
        string.Equals(Path.GetFileName(pair.Key), Level.TileSet, StringComparison.OrdinalIgnoreCase)).Value ?? _spriteDataset;

    private string? MatchingEntityPath() => _workspaceAssets.Keys.FirstOrDefault(path =>
        string.Equals(Path.GetFileName(path), Level.Name + EntityDocument.FileExtension, StringComparison.OrdinalIgnoreCase));

    private void RefreshLevelEntities()
    {
        if (_levelCanvas is null || _levelMini is null) return;
        EntityDocument? entities = null;
        if (MatchingEntityPath() is { } path)
        {
            if (_activeAsset.TryGetValue(EditorIds.Entities, out var active) && active == path)
                entities = _entityDocument;
            else if (_workspaceAssets.TryGetValue(path, out var cached))
                entities = EntityDocument.FromJson(cached.Read());
        }
        LevelView.EntityOverlay = _levelMini.EntityOverlay = entities;
        RedrawLevel();
    }

    private void RefreshLevelMinimap()
    {
        _levelMini!.MiniViewport = LevelView.Viewport;
        _levelMini.InvalidateVisual();
    }

    private void BindLevel(OpenLevelFile item)
    {
        _activeLevel = item;
        LevelView.Selection = null;
        LevelView.Preview = null;
        _recentLevelTiles.Clear();
        _levelRecent!.Children.Clear();
        RefreshLevelArt();
        _levelTiles!.Select(0);
        _levelObjects!.ItemsSource = Level.Objects.ToArray();
        UpdateLevelStatus();
        Dispatcher.BeginInvoke(() => LevelView.Fit(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ListLevels(OpenLevelFile selected)
    {
        _levelList!.ItemsSource = _levelFiles.ToArray();
        _levelList.SelectedItem = _levelFiles.Contains(selected) ? selected : null;
        BindLevel(selected);
    }

    private void OpenLevel(string path)
    {
        var item = _levelFiles.FirstOrDefault(item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            var doc = LevelDocument.Load(path);
            var errors = doc.Validate(checkReachability: false);
            if (errors.Count != 0) throw new InvalidDataException(string.Join(" ", errors));
            item = new(path, doc, doc.ToJson());
            _levelFiles.Add(item);
        }
        ListLevels(item);
        ShowIdeWindow(EditorIds.Level);
    }

    private void AddLevel(bool duplicate)
    {
        var doc = duplicate ? LevelDocument.FromJson(Level.ToJson()) : LevelDocument.Sample();
        var stem = duplicate ? Level.Name + "_copy" : "level";
        var id = 1;
        doc.Name = stem;
        while (_levelFiles.Any(item => string.Equals(item.Document.Name, doc.Name, StringComparison.OrdinalIgnoreCase)))
            doc.Name = stem + "_" + ++id;
        doc.ArrayName = doc.Name + "_rows";
        doc.Order = _levelFiles.Count;
        if (!duplicate && _matrixTiles.Length > 0)
        {
            doc.TileSet = Path.GetFileName(_loadedSpritesPath) ?? "";
            doc.Tiles = _matrixTiles.Take(256).Select((tile, index) =>
                new LevelTile(tile.Tile?.Name ?? tile.Name, (byte)index, index, tile.Tile?.Solid == true)).ToList();
            doc.Encoding = LevelEncoding.Bytes;
        }
        var entry = new OpenLevelFile(null, doc, null);
        _levelFiles.Add(entry);
        ListLevels(entry);
        RefreshWorkspaceDirty();
    }

    private void DeleteLevel()
    {
        if (!_levelFiles.Contains(_activeLevel) || IsPilot(Level)) return;
        if (MessageBox.Show(this, $"Remove {Level.Name} on the next workspace save?", "Delete level",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        if (_activeLevel.Path is { } path)
        {
            if (!IsWorkspaceFile(path)) { _levelStatus!.Text = "Remove the file from its own workspace."; return; }
            _deletedLevels.Add(path);
        }
        _levelFiles.Remove(_activeLevel);
        ListLevels(_levelFiles.FirstOrDefault() ?? new(null, LevelDocument.Sample(), null));
        RefreshWorkspaceDirty();
    }

    private void MoveLevel(int direction)
    {
        var from = _levelFiles.IndexOf(_activeLevel);
        var to = from + direction;
        if (from < 0 || to < 0 || to >= _levelFiles.Count) return;
        (_levelFiles[from], _levelFiles[to]) = (_levelFiles[to], _levelFiles[from]);
        for (var i = 0; i < _levelFiles.Count; i++) _levelFiles[i].Document.Order = i;
        ListLevels(_activeLevel);
        RefreshWorkspaceDirty();
    }

    private static bool IsPilot(LevelDocument level) => level.Name == "maze" && level.ArrayName == "maze_rows" && level.GridValidation;

    private bool IsWorkspaceFile(string path) => ProjectFolder is { } project &&
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(project) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private void LevelProperties()
    {
        var body = AssetPane();
        var name = new TextBox { Text = Level.Name, IsReadOnly = IsPilot(Level) };
        var array = new TextBox { Text = Level.ArrayName, IsReadOnly = IsPilot(Level) };
        var width = new TextBox { Text = Level.Width.ToString(), IsReadOnly = IsPilot(Level) };
        var height = new TextBox { Text = Level.Height.ToString(), IsReadOnly = IsPilot(Level) };
        var music = new TextBox { Text = Level.Music };
        var set = new TextBox { Text = Level.TileSet };
        var encoding = new ComboBox { ItemsSource = Enum.GetValues<LevelEncoding>(), SelectedItem = Level.Encoding, IsEnabled = !IsPilot(Level) };
        var anchor = new ComboBox { ItemsSource = new[] { "Top left", "Centre", "Bottom right" }, SelectedIndex = 0 };
        var grid = new CheckBox { Content = "Check reachability", IsChecked = Level.GridValidation, IsEnabled = !IsPilot(Level) };
        foreach (var (label, field) in new (string, UIElement)[]
        {
            ("Level name", name), ("C array", array), ("Width", width), ("Height", height),
            ("Resize anchor", anchor), ("Tile dataset", set), ("Music", music), ("C format", encoding),
        })
        {
            AssetHeading(body, label);
            body.Children.Add(field);
        }
        body.Children.Add(grid);
        if (!TileDialog("Level properties", body)) return;
        AssetEditorAction(_levelStatus!, () =>
        {
            var levelName = name.Text.Trim();
            var arrayName = array.Text.Trim();
            if (GameAssetName(levelName, "") == "" || GameAssetName(arrayName, "") == "" ||
                _levelFiles.Any(item => item != _activeLevel && string.Equals(item.Document.Name, levelName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Use unique level and C identifier names.");
            if (!int.TryParse(width.Text, out var w) || !int.TryParse(height.Text, out var h) || !LevelDocument.FitsDimensions(w, h))
                throw new InvalidDataException("The level dimensions are out of range.");
            var before = Level.ToJson();
            var offsetX = (w - Level.Width) * anchor.SelectedIndex / 2;
            var offsetY = (h - Level.Height) * anchor.SelectedIndex / 2;
            if (w != Level.Width || h != Level.Height) Level.Resize(w, h, offsetX, offsetY);
            Level.Name = levelName;
            Level.ArrayName = arrayName;
            Level.TileSet = set.Text;
            Level.Music = music.Text;
            Level.GridValidation = grid.IsChecked == true;
            Level.Encoding = (LevelEncoding)encoding.SelectedItem;
            CommitLevelEdit(before);
            ListLevels(_activeLevel);
        });
    }

    private void EditLevelTile()
    {
        if (_levelTiles is null) return;
        var index = _levelTiles.Selected;
        var tile = Level.Tiles[index];
        var body = AssetPane();
        var name = new TextBox { Text = tile.Name };
        var tiles = DatasetTiles.Items(LevelArtDataset());
        var art = new ComboBox
        {
            ItemsSource = new[] { "No art" }.Concat(tiles.Select((item, i) => $"{i} {item.Tile?.Name ?? item.Name}")).ToArray(),
            SelectedIndex = Math.Clamp(tile.Art + 1, 0, tiles.Length),
        };
        var solid = new CheckBox { Content = "Solid", IsChecked = tile.Solid, IsEnabled = !IsPilot(Level) };
        var collectible = new CheckBox { Content = "Collectible", IsChecked = tile.Collectible, IsEnabled = !IsPilot(Level) };
        AssetHeading(body, $"C value {tile.Value}");
        body.Children.Add(name);
        body.Children.Add(art);
        body.Children.Add(solid);
        body.Children.Add(collectible);
        if (!TileDialog("Level tile mapping", body) || string.IsNullOrWhiteSpace(name.Text)) return;
        var before = Level.ToJson();
        Level.Tiles[index] = tile with { Name = name.Text.Trim(), Art = art.SelectedIndex - 1,
            Solid = solid.IsChecked == true, Collectible = collectible.IsChecked == true };
        CommitLevelEdit(before);
        RefreshLevelArt();
    }

    private void EditLevelObject(Point? at = null)
    {
        if (_levelLocks[3]) return;
        var item = at is null ? _levelObjects!.SelectedItem as LevelObject : null;
        var position = at ?? new Point(item?.X ?? 0, item?.Y ?? 0);
        var body = AssetPane();
        var mars = Level.ArrayName == "mars_terrain";
        var kind = new TextBox { Text = item?.Kind ?? (mars ? "legionary" : "player_start"), IsReadOnly = IsPilot(Level) };
        var symbol = new TextBox { Text = item?.Symbol is byte value ? ((char)value).ToString() : "", IsReadOnly = IsPilot(Level) };
        var player = new CheckBox { Content = "Player start", IsChecked = item?.PlayerStart ?? !mars, IsEnabled = !IsPilot(Level) };
        var start = new CheckBox { Content = "Actor start", IsChecked = item?.Start == true, IsEnabled = !IsPilot(Level) };
        var properties = new TextBox { Text = System.Text.Json.JsonSerializer.Serialize(item?.Properties ??
            (mars ? new Dictionary<string, string> { ["side"] = "0" } : [])), Width = 225 };
        FrameworkElement kindField = kind;
        if (mars && EditorAssetFiles(UnitDocument.FileExtension).FirstOrDefault() is { } unitPath)
        {
            AssetEditorAction(_levelStatus!, () =>
            {
                var ids = UnitDocument.Load(unitPath).Units.Select(u => u.Id).Append("ferrite").ToArray();
                var choices = new ComboBox { ItemsSource = ids, SelectedItem = kind.Text };
                choices.SelectionChanged += (_, _) =>
                {
                    if (choices.SelectedItem is not string value) return;
                    kind.Text = value;
                    if (item is null) properties.Text = value == "ferrite" ? "{\"amount\":\"3000\"}" : "{\"side\":\"0\"}";
                };
                kindField = choices;
            });
        }
        foreach (var (label, field) in new (string, FrameworkElement)[] { ("Kind", kindField), ("C symbol", symbol), ("Properties (JSON)", properties) })
        {
            AssetHeading(body, label);
            body.Children.Add(field);
        }
        body.Children.Add(player);
        body.Children.Add(start);
        if (!TileDialog("Level object", body)) return;
        AssetEditorAction(_levelStatus!, () =>
        {
            if (GameAssetName(kind.Text, "") == "" || symbol.Text.Length > 1 || symbol.Text.Any(c => c > 255))
                throw new InvalidDataException("Use a C identifier and a single byte for the symbol.");
            var attributes = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(properties.Text);
            var obj = new LevelObject(kind.Text, (int)position.X, (int)position.Y, symbol.Text.Length == 0 ? null : (byte)symbol.Text[0],
                player.IsChecked == true, start.IsChecked == true, attributes);
            var before = Level.ToJson();
            if (item is not null) Level.Objects[Level.Objects.IndexOf(item)] = obj;
            else Level.Objects.Add(obj);
            CommitLevelEdit(before);
            _levelObjects!.SelectedItem = obj;
        });
    }

    private void ImportLevel()
    {
        if (PickAsset("C source", ".c;*.h") is not { } path) return;
        AssetEditorAction(_levelStatus!, () =>
        {
            var source = File.ReadAllText(path);
            var arrays = LevelExporters.FindArrays(source);
            if (arrays.Count == 0) throw new InvalidDataException("No supported map arrays found.");
            var body = AssetPane();
            var choice = new ComboBox { ItemsSource = arrays, DisplayMemberPath = nameof(LevelArray.Name), SelectedIndex = 0 };
            var width = new TextBox();
            var preview = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };
            void Preview()
            {
                var array = (LevelArray)choice.SelectedItem;
                width.Text = array.Width?.ToString() ?? "";
                preview.Text = $"{array.Encoding}, {array.Values.Length} cells\n" +
                    string.Join(" ", array.Values.Take(60).Select(v => array.Encoding == LevelEncoding.StringRows ? ((char)v).ToString() : v.ToString()));
            }
            choice.SelectionChanged += (_, _) => Preview();
            Preview();
            body.Children.Add(choice);
            body.Children.Add(preview);
            AssetHeading(body, "Width");
            body.Children.Add(width);
            if (!TileDialog("Import C map", body)) return;
            var doc = LevelExporters.Import(source, ((LevelArray)choice.SelectedItem).Name,
                int.TryParse(width.Text, out var w) ? w : null);
            if (_levelFiles.Any(item => string.Equals(item.Document.Name, doc.Name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("A level with this name is already open.");
            doc.Order = _levelFiles.Count;
            var entry = new OpenLevelFile(null, doc, null);
            _levelFiles.Add(entry);
            ListLevels(entry);
            RefreshWorkspaceDirty();
        });
    }

    private void ExportLevel()
    {
        if (ProjectFolder is not { } project) throw new InvalidDataException("Open a workspace before exporting.");
        var file = Path.Combine(project, ProjectSourceFolder, Level.Name + "_level.h");
        MacProjectSourceWriter.WriteIfChanged(file, LevelExporters.ToC(Level, _platform.Id).Header);
        _levelStatus!.Text = $"Exported {Path.GetFileName(file)}";
        RefreshProjectTree();
    }

    private void UpdateLevelStatus(bool messages = false)
    {
        var errors = Level.Validate(_platform.Id);
        _levelStatus!.Text = $"{Level.Width} x {Level.Height} | {EditorAssetExport.SizeLine(Level.StaticBytes(_platform.Id), _platform.Id)}" +
            (errors.Count == 0 ? "" : $" | {errors[0]}");
        if (messages && errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), "Level validation", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
