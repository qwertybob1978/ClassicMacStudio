using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Tiles tab: a character/tile set editor plus a map painter (text screens, maps and scrolling levels)
/// for the C64, Apple II and Amiga. Assets live in <c>assets</c> beside the project and export as C arrays.
/// </summary>
public partial class MainWindow
{
    private sealed record TileFormat(string PlatformId, string Name, int TileWidth, int TileHeight, int Colors, int Columns, int Rows, RetroPalette Palette)
    {
        public override string ToString() => Name;
    }

    private static readonly TileFormat[] TileFormats =
    [
        new("c64", "C64 characters 8x8 (hires)", 8, 8, 2, 40, 25, RetroPalette.Commodore64),
        new("c64", "C64 characters 4x8 (multicolor)", 4, 8, 4, 40, 25, RetroPalette.Commodore64),
        new("apple2", "Apple II Hi-Res tiles 7x8", 7, 8, 2, 40, 24, RetroPalette.GrayRamp(2)),
        new("archimedes", "Acorn tiles 8x8 (16 colors)", 8, 8, 16, 40, 32, RetroPalette.Commodore64),
        new("amiga", "Amiga tiles 16x16 (4 colors)", 16, 16, 4, 20, 16, RetroPalette.GrayRamp(4)),
        new("msx", "MSX1 screen 2 tiles 8x8 (2 colours per row)", 8, 8, 16, 32, 24, RetroPalette.Tms9918),
        new("msx", "MSX2 screen 5 tiles 8x8", 8, 8, 16, 32, 24, RetroPalette.Msx2Game),
        new("megadrive", "Mega Drive patterns 8x8 (16 colours)", 8, 8, 16, 40, 28, RetroPalette.MegaDrive),
        new("nes", "NES pattern tiles 8x8 (3 colours and background)", 8, 8, 16, 32, 30, RetroPalette.NesGame),
        new("sms", "Master System tiles 8x8 (16 colours)", 8, 8, 16, 32, 24, RetroPalette.MasterSystemGame),
        new("gamegear", "Game Gear tiles 8x8 (16 colours)", 8, 8, 16, 20, 18, RetroPalette.GameGearGame),
        new("gameboy", "Game Boy tiles 8x8 (4 shades)", 8, 8, 4, 20, 18, RetroPalette.GameBoy),
        new("lynx", "Lynx tiles 8x8 (15 colours and clear)", 8, 8, 16, 32, 24, RetroPalette.LynxGame),
        new("portable", ClassicMacIde.Core.Platforms.Source.WorkshopGameAssets.TileFormat, 8, 8, 16, 12, 8, RetroPalette.Commodore64),
    ];

    private TileSet _tileSet = new(8, 8, 2, 64);
    private TileSet? _legacyTileSet;
    private bool _editingLegacyTiles;
    private TileMap _tileMap = new(40, 25);
    private TabItem? _tilesTab;
    private TileStripControl? _tileStrip;
    private TileMapControl? _tileMapView;
    private PixelEditorControl? _tileEditor;
    private ComboBox? _tileFormatBox;
    private TextBox? _tileNameBox;
    private TextBlock? _tileStatus;
    private WrapPanel? _tileSwatches;
    private CheckBox? _tileLevelBox;

    private void InitializeTileEditor()
    {
        _tileStrip = new TileStripControl { AllowMultiple = true, NameOf = TileDisplayName, UsageOf = TileUsage };
        _tileStrip.ReorderRequested += MoveDatasetTile;
        _tileMapView = new TileMapControl();
        _tileEditor = new PixelEditorControl { CellSize = 14 };
        _tileFormatBox = new ComboBox { ItemsSource = TileFormats.Where(f => f.PlatformId == "c64").ToArray(), SelectedIndex = 0, MinWidth = 230, Margin = new Thickness(4) };
        _tileNameBox = new TextBox { Text = "tiles1", Width = 120, Margin = new Thickness(4) };
        _tileStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _tileStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _tileSwatches = new WrapPanel { Margin = new Thickness(4) };
        _tileLevelBox = new CheckBox { Content = "Scrolling level (3 screens wide)", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        _tileLevelBox.Checked += (_, _) => ApplyTileFormat();
        _tileLevelBox.Unchecked += (_, _) => ApplyTileFormat();

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        var fill = new CheckBox { Content = "Fill map", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        fill.Checked += (_, _) => _tileMapView.FillMode = true;
        fill.Unchecked += (_, _) => _tileMapView.FillMode = false;
        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _tileFormatBox, _tileNameBox, _tileLevelBox, fill,
            Make("Add tile", (_, _) => AddDatasetTile(false)),
            Make("Duplicate tile", (_, _) => AddDatasetTile(true)),
            Make("Copy tiles", (_, _) => CopyDatasetTiles()),
            Make("Paste tiles", (_, _) => PasteDatasetTiles()),
            Make("Swap tiles", (_, _) => SwapDatasetTiles()),
            Make("Remove tile", (_, _) => RemoveDatasetTile()),
            Make("Tile properties", (_, _) => EditTileProperties()),
            Make("Game tiles", (_, _) => { _editingLegacyTiles = false; BindDatasetTiles(); }),
            Make("Legacy map", (_, _) => { _editingLegacyTiles = _legacyTileSet is not null; BindDatasetTiles(); }),
            Make("Import PNG", (_, _) => ImportDatasetTile()),
            Make("Undo art", (_, _) => UndoArt()),
            Make("Redo art", (_, _) => RedoArt()),
            Make("Clear tile", (_, _) => { RecordArt(); _tileEditor.Bitmap.Fill(0); _tileEditor.InvalidateVisual(); RefreshTileViews(); }),
            Make("Clear map", (_, _) => { if (_tileMapView.CanPaint) { RecordArt(); _tileMap.Fill(0); _tileMapView.InvalidateVisual(); RefreshWorkspaceDirty(); } }),
            Make("Save art", (_, _) => AssetEditorAction(_tileStatus, () => SaveWorkspaceAssets())),
            Make("Export .tiles.json", SaveTiles_Click),
            Make("Import .tiles.json", LoadTiles_Click),
            Make("Copy legacy tiles to art", (_, _) => CopyLegacyTilesToArt()),
            Make("Export C", ExportTiles_Click),
            _tileStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _tileFormatBox.SelectionChanged += (_, _) => ApplyTileFormat();
        _tileStrip.SelectionChanged += (_, _) =>
        {
            _tileEditor.Bitmap = _tileSet[_tileStrip.Selected];
            _tileMapView.SelectedTile = Math.Min(_tileStrip.Selected, (_legacyTileSet ?? _tileSet).Count - 1);
            RefreshTileTest();
        };
        _tileEditor.PreviewMouseDown += (_, _) => RecordArt();
        _tileEditor.BitmapChanged += (_, _) => RefreshTileViews();
        _tileMapView.PreviewMouseDown += (_, _) => { if (_tileMapView.CanPaint) RecordArt(); };
        _tileMapView.MapChanged += (_, _) => RefreshWorkspaceDirty();

        var left = new DockPanel { Margin = new Thickness(8), Width = 280 };
        DockPanel.SetDock(_tileSwatches, Dock.Top);
        left.Children.Add(_tileSwatches);
        var editorHost = new Border { Margin = new Thickness(0, 4, 0, 8), HorizontalAlignment = HorizontalAlignment.Left, Child = _tileEditor };
        DockPanel.SetDock(editorHost, Dock.Top);
        left.Children.Add(editorHost);
        var zoom = new Slider { Minimum = 1, Maximum = 8, Value = 3, TickFrequency = 1, IsSnapToTickEnabled = true, ToolTip = "Tile matrix zoom" };
        zoom.ValueChanged += (_, _) => { _tileStrip.Scale = zoom.Value; _tileStrip.Refresh(); };
        DockPanel.SetDock(zoom, Dock.Top);
        left.Children.Add(zoom);
        left.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _tileStrip });

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        DockPanel.SetDock(left, Dock.Left);
        layout.Children.Add(left);
        var test = CreateTileTest();
        DockPanel.SetDock(test, Dock.Right);
        layout.Children.Add(test);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _tileMapView },
        });

        _tilesTab = new TabItem { Header = "Tiles", Content = layout };
        WorkspaceTabs.Items.Add(_tilesTab);
        ApplyTileFormat();
        ApplyPlatformEditors();
    }

    private TileFormat CurrentTileFormat => (TileFormat)_tileFormatBox!.SelectedItem;

    private string TileName => System.Text.RegularExpressions.Regex.IsMatch(_tileNameBox!.Text, "^[A-Za-z_][A-Za-z0-9_]*$") ? _tileNameBox.Text : "tiles1";

    private void RefreshTileViews()
    {
        var index = _tileStrip!.Selected;
        _tileStrip.InvalidateTile(index);
        _tileMapView!.InvalidateTile(index);
        _tileTest?.InvalidateTile(index);
        RefreshLevelArt();
        RefreshWorkspaceDirty();
    }

    private void ApplyTileFormat()
    {
        if (_tileFormatBox!.SelectedItem is null)
        {
            return;
        }

        if (_legacyTileSet is not null || DatasetTiles.Items(_spriteDataset).Length != 0) return;
        var format = CurrentTileFormat;
        _tileSet = new TileSet(format.TileWidth, format.TileHeight, format.Colors, 64);
        _tileMap = new TileMap(format.Columns * (_tileLevelBox!.IsChecked == true ? 3 : 1), format.Rows);
        BindTileModel();
        _tileSwatches!.Children.Clear();
        for (var index = 0; index < Math.Min(format.Colors, format.Palette.Colors.Count); index++)
        {
            var color = format.Palette.Colors[index];
            var swatch = new Button
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(2),
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(color.Red, color.Green, color.Blue)),
                ToolTip = $"Color {index}",
                Tag = index,
            };
            swatch.Click += (_, _) => _tileEditor!.CurrentColor = (int)swatch.Tag;
            _tileSwatches.Children.Add(swatch);
        }

        _tileStatus!.Text = "Pick a tile, draw it, then paint it into the map. Right button erases.";
    }

    private void BindTileModel()
    {
        var palette = _editingLegacyTiles && _tileFormatBox?.SelectedItem is TileFormat format ? format.Palette : WorkspaceArtPalette;
        _tileStrip!.Palette = palette;
        _tileStrip.Columns = Math.Max(4, 280 / (int)(TileDrawing.TileDrawWidth(_tileSet, _tileStrip.Scale) + 2));
        _tileStrip.Tiles = _tileSet;
        _tileMapView!.Palette = palette;
        _tileMapView.Tiles = _legacyTileSet ?? _tileSet;
        _tileMapView.CanPaint = _legacyTileSet is null || _editingLegacyTiles;
        _tileMapView.Map = _tileMap;
        _tileEditor!.Palette = palette;
        _tileEditor.CurrentColor = 1;
        _tileStrip.Select(_tileStrip.Selected);
    }

    private bool TryGetTilePath(string extension, out string path)
    {
        path = string.Empty;
        if (AssetsDirectory is not { } directory)
        {
            _tileStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return false;
        }

        Directory.CreateDirectory(directory);
        path = GameWorkspace.EnsureAssetPath(directory, TileName + extension);
        return true;
    }

    private void SaveTiles_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetTilePath(".tiles.json", out var path))
        {
            var document = System.Text.Json.JsonSerializer.Serialize(new { Format = CurrentTileFormat.Name, Tiles = _tileSet.ToJson(), Map = _tileMap.ToJson() });
            File.WriteAllText(path, document);
            _tileStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void LoadTiles_Click(object sender, RoutedEventArgs e)
    {
        if (PickAsset("Tile maps", ".tiles.json") is { } path) LoadTiles(path);
    }

    private void LoadTiles(string path)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(ReadWorkspaceAsset(path, EditorIds.Tiles));
            var formatName = document.RootElement.GetProperty("Format").GetString();
            var format = _tileFormatBox!.Items.OfType<TileFormat>().FirstOrDefault(item => item.Name == formatName);
            if (format is null)
            {
                throw new InvalidDataException("This tile format is unavailable on the active platform.");
            }

            var tiles = TileSet.FromJson(document.RootElement.GetProperty("Tiles").GetString()!);
            var map = TileMap.FromJson(document.RootElement.GetProperty("Map").GetString()!);
            if (tiles.TileWidth != format.TileWidth || tiles.TileHeight != format.TileHeight ||
                tiles.ColorCount != format.Colors)
            {
                throw new InvalidDataException("Saved tiles do not match the specified format.");
            }

            if (path.EndsWith(".tiles.json", StringComparison.OrdinalIgnoreCase))
                _tileNameBox!.Text = Path.GetFileName(path)[..^".tiles.json".Length];
            _tileFormatBox.SelectedItem = format;
            _legacyTileSet = tiles;
            _editingLegacyTiles = !_readingWorkspace;
            _tileSet = tiles;
            _tileMap = map;
            BindTileModel();
            TrackWorkspaceAsset(path, EditorIds.Tiles, () => System.Text.Json.JsonSerializer.Serialize(
                new { Format = format.Name, Tiles = (_legacyTileSet ?? tiles).ToJson(), Map = _tileMap.ToJson() }));
            _tileStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or FormatException or KeyNotFoundException or InvalidOperationException or ArgumentException or OverflowException)
        {
            if (_readingWorkspace) throw;
            _tileStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private void ExportTiles_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetTilePath(".tiles.h", out var path))
        {
            return;
        }

        try
        {
            var name = TileName;
            var format = CurrentTileFormat.Name;
            var msx = CurrentTileFormat.PlatformId == "msx";
            var nes = CurrentTileFormat.PlatformId == "nes";
            var sega = Core.Platforms.Source.Sega.Includes(CurrentTileFormat.PlatformId);
            var gameBoy = CurrentTileFormat.PlatformId == "gameboy";
            var lynx = CurrentTileFormat.PlatformId == "lynx";
            var megaDrive = CurrentTileFormat.PlatformId == "megadrive";
            var characters = msx || nes || sega || gameBoy || lynx || megaDrive ? [] : format == ClassicMacIde.Core.Platforms.Source.WorkshopGameAssets.TileFormat
                ? Enumerable.Range(0, _tileSet.Count).SelectMany(i => AssetExporters.ToChunky(_tileSet[i])).ToArray()
                : format.StartsWith("C64", StringComparison.Ordinal) ? TileExporters.ToCommodore64Charset(_tileSet)
                : format.StartsWith("Apple", StringComparison.Ordinal) ? TileExporters.ToAppleHiResShapes(_tileSet)
                : TileExporters.ToAmigaInterleavedTiles(_tileSet, 2);
            var text = new StringBuilder();
            text.AppendLine($"/* {format}: {_tileSet.Count} tiles, map {_tileMap.Columns}x{_tileMap.Rows} (generated by the Tiles editor) */");
            text.AppendLine($"#define {name.ToUpperInvariant()}_TILES {_tileSet.Count}");
            text.AppendLine($"#define {name.ToUpperInvariant()}_COLUMNS {_tileMap.Columns}");
            text.AppendLine($"#define {name.ToUpperInvariant()}_ROWS {_tileMap.Rows}");
            text.Append(sega
                ? SegaTileExporters.TilesC(name, [.. Enumerable.Range(0, _tileSet.Count).Select(i => _tileSet[i])])
                : lynx
                ? LynxSpriteExporters.SpritesC(name, [.. Enumerable.Range(0, _tileSet.Count).Select(i => _tileSet[i])])
                : megaDrive
                ? MegaDriveArtExporter.TilesC(name, [.. Enumerable.Range(0, _tileSet.Count).Select(i => _tileSet[i])])
                : nes
                ? NesSpriteExporters.TilesC(name, [.. Enumerable.Range(0, _tileSet.Count).Select(i => _tileSet[i])])
                : gameBoy
                ? GameBoyArtExporter.TilesC(name, [.. Enumerable.Range(0, _tileSet.Count).Select(i => _tileSet[i])])
                : msx
                ? MsxSpriteExporters.TilesC(name, [.. Enumerable.Range(0, _tileSet.Count).Select(i => _tileSet[i])], format.StartsWith("MSX2", StringComparison.Ordinal))
                : AssetExporters.ToCArray(name + "_chars", characters, 8));
            text.Append(AssetExporters.ToCArray(name + "_map", TileExporters.ToScreenBytes(_tileMap), _tileMap.Columns));
            text.Append(AssetExporters.ToCArray(name + "_map_columns", TileExporters.ToColumnMajorBytes(_tileMap), _tileMap.Rows));
            File.WriteAllText(path, text.ToString());
            _tileStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _tileStatus!.Text = error.Message;
        }
    }

    private bool _gameMode;
    private bool _editorsShowAll;
    private EditorLayout _editorLayout = EditorLayouts.Capabilities("mac");

    private string? ProjectFolder => _projectFilePath is null ? null : Path.GetDirectoryName(_projectFilePath);

    /// <summary>The editors for the open project: the platform's abilities narrowed to the project kind and the user's choices.</summary>
    private EditorLayout ComputeEditorLayout()
    {
        if (_editorsShowAll)
        {
            var capabilities = EditorLayouts.Capabilities(_platform.Id, AssetHardwareId);
            return CurrentProjectKind is ProjectKind.SourceApplication or ProjectKind.Sound
                ? capabilities with { Designer = false, Flow = false }
                : capabilities;
        }

        if (ProjectFolder is not { } folder)
        {
            return EditorLayouts.Resolve(_platform.Id, ProjectKind.Application, null, EditorPrefs.Empty);
        }

        var source = ProjectSourceFolder;
        return EditorLayouts.Resolve(
            _platform.Id, CurrentProjectKind, GameProfile.Detect(folder, source), EditorPrefs.Load(folder), AssetHardwareId, EditorLayouts.ProjectEditors(folder));
    }

    /// <summary>Shows only the editors the project needs and its platform can do, with that platform's formats.</summary>
    private void ApplyPlatformEditors()
    {
        NativePreviewButton.Visibility = _platform.Id == "dos-x86" && CurrentProjectKind == ProjectKind.Application
            ? Visibility.Visible : Visibility.Collapsed;
        LiveNativeToggle.Visibility = NativePreviewButton.Visibility;
        if (LiveNativeToggle.Visibility != Visibility.Visible)
        {
            LiveNativeToggle.IsChecked = false;
        }

        if (_spritesTab is null || _tilesTab is null)
        {
            return;
        }

        var platformId = AssetPlatformId;
        var layout = ComputeEditorLayout();
        _editorLayout = layout;
        _changingDatasetFrame = true;
        _spriteFormatBox!.ItemsSource = SpriteFormats.Where(format => format.PlatformId == platformId ||
            (format.PlatformId == "portable" && layout.Sprites)).ToArray();
        _spriteFormatBox.SelectedIndex = _spriteFormatBox.Items.Count > 0 ? 0 : -1;
        _changingDatasetFrame = false;
        _tileFormatBox!.ItemsSource = TileFormats.Where(format => format.PlatformId == platformId ||
            (format.PlatformId == "portable" && layout.Tiles)).ToArray();
        _tileFormatBox.SelectedIndex = _tileFormatBox.Items.Count > 0 ? 0 : -1;
        ApplyPaletteEditor(layout.Palette);
        ApplyDataEditor();
        ApplyAnimationEditorVisibility();
        ApplyEntityEditor();
        ApplySoundEditor();
        ApplyHexEditor(platformId);
        // The per-editor Apply methods set up platform formats; visibility comes from the layout alone.
        _spritesTab.Visibility = Show(layout.Sprites);
        _tilesTab.Visibility = Show(layout.Tiles);
        if (_paletteTab is not null) _paletteTab.Visibility = Show(layout.Palette);
        if (_dataTab is not null) _dataTab.Visibility = Show(layout.Data);
        if (_animTab is not null) _animTab.Visibility = Show(layout.Animation);
        if (_entitiesTab is not null) _entitiesTab.Visibility = Show(layout.Entities);
        if (_soundTab is not null) _soundTab.Visibility = Show(layout.Sound);
        if (_hexTab is not null) _hexTab.Visibility = Show(layout.Hex);
        ApplyGameEditorTabs(layout);
        ApplyGameTests(layout);
        if (!layout.Animation) _animTimer?.Stop();
        if (!layout.Entities && _entityPlay is not null) _entityPlay.IsChecked = false;

        // Widgets and forms are the application surface; a game can opt in for its menus and dialogs.
        DesignerToolGroup.Visibility = Show(layout.Designer);
        DesignerAddGroup.Visibility = Show(layout.Designer);
        DesignerTab.Visibility = Show(layout.Designer);
        ComponentsRibbonTab.Visibility = Show(layout.Designer);
        DesignRibbonTab.Visibility = Show(layout.Designer);
        if (_widgetsRibbonTab is not null)
        {
            _widgetsRibbonTab.Visibility = layout.Designer && _widgetRegistry.Definitions.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        if (!layout.Designer && PaletteTabs.SelectedItem is TabItem { Visibility: Visibility.Collapsed })
        {
            PaletteTabs.SelectedItem = PaletteTabs.Items.OfType<TabItem>().First(item => item.Header as string == "Project");
        }

        RefreshWorkspaceArtAfterLayout();
        FlowTab.Visibility = Show(layout.Flow);
        FlowRibbonTab.Visibility = Show(layout.Flow);
        if (RibbonTabs.SelectedItem is TabItem { Visibility: Visibility.Collapsed })
        {
            RibbonTabs.SelectedIndex = 0;
        }

        _gameMode = CurrentProjectKind == ProjectKind.Game;

        ApplyDockLayout();
        if (WorkspaceTabs.SelectedItem is not TabItem { Visibility: Visibility.Visible })
        {
            WorkspaceTabs.SelectedItem = WorkspaceTabs.Items.OfType<TabItem>().First(item => item.Header as string == "Code");
        }

        RefreshEditorsMenu();
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether the current project shows a designer with a standard button.</summary>
    internal bool HasWidgetDesigner => _editorLayout.Designer && _widgetRegistry.Definitions.Any(definition => definition.Id == "button");

    /// <summary>Smoke-test check: every platform shows only its own editors and formats.</summary>
    internal string? SelfTestEditors(string dataDirectory)
    {
        var original = _platform;
        var originalTab = WorkspaceTabs.SelectedItem;
        _editorsShowAll = true;
        try
        {
            foreach (var id in new[] { "c64", "c64u", "amiga", "apple2", "atari-st", "archimedes", "dos-x86", "cpm-z80", "mac", "msx", "nes", "sms", "gamegear", "lynx", "megadrive" })
            {
                ApplyPlatform(DesignerPlatforms.For(id));
                var set = EditorLayouts.Capabilities(id);
                if ((_spritesTab!.Visibility == Visibility.Visible) != set.Sprites || (_tilesTab!.Visibility == Visibility.Visible) != set.Tiles)
                {
                    return $"{id}: wrong editor tabs visible.";
                }

                if (_spriteFormatBox!.Items.Cast<SpriteFormat>().Any(format => format.PlatformId != AssetPlatformId && format.PlatformId != "portable")
                    || _tileFormatBox!.Items.Cast<TileFormat>().Any(format => format.PlatformId != AssetPlatformId && format.PlatformId != "portable"))
                {
                    return $"{id}: formats of another platform are offered.";
                }

                if (set.Sprites && _spriteFormatBox.Items.Count == 0 || set.Tiles && _tileFormatBox.Items.Count == 0)
                {
                    return $"{id}: an editor has no formats.";
                }

                if (set.Tiles)
                {
                    WorkspaceTabs.SelectedItem = _tilesTab;
                    UpdateLayout();
                    if (!_tileMapView!.IsVisible || _tileMapView.ActualWidth <= 0)
                    {
                        return $"{id}: the Tiles tab did not lay out its map.";
                    }

                    var before = RenderTileMapPixel(_tileMapView);
                    _tileSet[0].Set(0, 0, (byte)(_tileSet[0].Get(0, 0) == 1 ? 0 : 1));
                    RefreshTileViews();
                    if (RenderTileMapPixel(_tileMapView) == before)
                    {
                        return $"{id}: the Tiles tab did not redraw an edited tile.";
                    }

                    var path = Path.Combine(dataDirectory, $"{id}.tiles.json");
                    var map = new TileMap(3, 2);
                    map.Set(2, 1, 1);
                    File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new
                    {
                        Format = CurrentTileFormat.Name, Tiles = _tileSet.ToJson(), Map = map.ToJson(),
                    }));
                    LoadTiles(path);
                    if (_tileMap.Columns != 3 || _tileMap.Get(2, 1) != 1)
                    {
                        return $"{id}: loading the saved tile map failed.";
                    }
                }
            }

            return null;
        }
        finally
        {
            _editorsShowAll = false;
            ApplyPlatform(original);
            WorkspaceTabs.SelectedItem = originalTab;
        }
    }

    private static int RenderTileMapPixel(TileMapControl view)
    {
        view.UpdateLayout();
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            4, 4, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(view);
        var pixel = new int[1];
        bitmap.CopyPixels(new Int32Rect(1, 1, 1, 1), pixel, sizeof(int), 0);
        return pixel[0];
    }
}
