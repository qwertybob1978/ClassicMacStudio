using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private DatasetSprite[] _matrixTiles = [];
    private TileMapControl? _tileTest;
    private ComboBox? _testPattern;
    private TextBox? _testWidth;
    private TextBox? _testHeight;
    private int _previousTestTile;

    private RetroPalette WorkspaceArtPalette => _spriteDataset.Palette.Count >= 2
        ? new RetroPalette(_spriteDataset.Palette, false)
        : (_tileFormatBox?.SelectedItem as TileFormat)?.Palette ?? RetroPalette.Commodore64;

    private string TileDisplayName(int index) => !_editingLegacyTiles && index < _matrixTiles.Length
        ? _matrixTiles[index].Tile?.Name ?? _matrixTiles[index].Name : "";

    private string TileUsage(int index)
    {
        var count = 0;
        for (var y = 0; y < _tileMap.Rows; y++)
        for (var x = 0; x < _tileMap.Columns; x++)
            if (_tileMap.Get(x, y) == index) count++;
        AddLevelTileUsage(index, ref count);
        return count == 0 ? "Unused in open maps" : $"{count} map cells";
    }

    partial void AddLevelTileUsage(int index, ref int count);
    partial void RemapLevelTiles(int[] map);
    partial void RefreshLevelArt();

    private void BindDatasetTiles()
    {
        if (_tileStrip is null) return;
        _matrixTiles = DatasetTiles.Items(_spriteDataset);
        if (_editingLegacyTiles && _legacyTileSet is { } legacy)
            _tileSet = legacy;
        else if (_matrixTiles.Length != 0)
            _tileSet = new TileSet(_matrixTiles.Select(tile => tile.Frames[0]));
        else
            ApplyTileFormat();
        BindTileModel();
        var palette = _editingLegacyTiles && _tileFormatBox?.SelectedItem is TileFormat format ? format.Palette : WorkspaceArtPalette;
        _tileSwatches!.Children.Clear();
        for (var index = 0; index < Math.Min(palette.Colors.Count, _tileSet.ColorCount); index++)
        {
            var color = palette.Colors[index];
            var swatch = new Button
            {
                Width = 24, Height = 24, Margin = new Thickness(2), Tag = index, ToolTip = $"Colour {index}",
                Background = new SolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue)),
            };
            swatch.Click += (_, _) => _tileEditor!.CurrentColor = (int)swatch.Tag;
            _tileSwatches.Children.Add(swatch);
        }
        var mono = IsMacMonoArt;
        _tileStatus!.Text = $"{_tileSet.Count} tiles, {DatasetTiles.NativeBytes(_tileSet, _platform.Id, mono)} native bytes";
        RefreshLevelArt();
    }

    private void AddDatasetTile(bool duplicate, IndexedBitmap? image = null)
    {
        if (_editingLegacyTiles) { _tileStatus!.Text = "Use Game tiles to add artwork to the sprite dataset."; return; }
        RecordArt();
        var tile = _tileSet[_tileStrip!.Selected];
        if (_spriteDataset.Palette.Count == 0)
            _spriteDataset.Palette.AddRange(WorkspaceArtPalette.Colors);
        DatasetTiles.Add(_spriteDataset, image ?? (duplicate ? tile : new IndexedBitmap(tile.Width, tile.Height, tile.ColorCount)));
        RefreshArtEditors();
        _tileStrip.Select(_matrixTiles.Length - 1);
    }

    private void MoveDatasetTile(int from, int to)
    {
        if (_editingLegacyTiles || from == to || from >= _matrixTiles.Length || to >= _matrixTiles.Length) return;
        RecordArt();
        var selected = _tileStrip!.SelectedTiles.ToArray();
        RemapTileMaps(DatasetTiles.Move(_spriteDataset, selected, to));
        RefreshArtEditors();
        _tileStrip!.Select(to);
    }

    private void RemoveDatasetTile()
    {
        if (_editingLegacyTiles || _matrixTiles.Length <= 1) return;
        var selected = _tileStrip!.SelectedTiles.ToArray();
        var targets = _matrixTiles.Select((_, i) => i).Except(selected).ToArray();
        if (targets.Length == 0) { _tileStatus!.Text = "Keep at least one tile."; return; }
        var box = new ComboBox { ItemsSource = targets.Select(i => $"{i} {TileDisplayName(i)}"), SelectedIndex = 0 };
        var body = AssetPane();
        var lines = selected.Select(index => $"{TileDisplayName(index)}. {TileUsage(index)}.");
        body.Children.Add(new TextBlock { Text = string.Join("\n", lines) + "\nReplace references with:" });
        body.Children.Add(box);
        if (!TileDialog("Remove tile", body)) return;
        RecordArt();
        RemapTileMaps(DatasetTiles.Remove(_spriteDataset, selected, targets[box.SelectedIndex]));
        RefreshArtEditors();
    }

    private IndexedBitmap[] _tileClipboard = [];

    private void CopyDatasetTiles() =>
        _tileClipboard = _tileStrip!.SelectedTiles.Order().Select(index => _tileSet[index].Clone()).ToArray();

    private void PasteDatasetTiles()
    {
        if (_editingLegacyTiles || _tileClipboard.Length == 0) return;
        if (_tileClipboard.Any(tile => tile.Width != _tileSet.TileWidth || tile.Height != _tileSet.TileHeight ||
            tile.ColorCount != _tileSet.ColorCount))
        {
            _tileStatus!.Text = "The copied tiles have a different size or colour count.";
            return;
        }
        RecordArt();
        if (_spriteDataset.Palette.Count == 0) _spriteDataset.Palette.AddRange(WorkspaceArtPalette.Colors);
        foreach (var tile in _tileClipboard) DatasetTiles.Add(_spriteDataset, tile);
        RefreshArtEditors();
        _tileStrip!.Select(_matrixTiles.Length - 1);
    }

    private void CopyLegacyTilesToArt()
    {
        if (_legacyTileSet is not { } legacy) return;
        _editingLegacyTiles = false;
        BindDatasetTiles();
        _tileClipboard = Enumerable.Range(0, legacy.Count).Select(index => legacy[index]).ToArray();
        PasteDatasetTiles();
    }

    private void SwapDatasetTiles()
    {
        if (_editingLegacyTiles || _tileStrip!.SelectedTiles.Count != 2) return;
        var selected = _tileStrip.SelectedTiles.ToArray();
        RecordArt();
        RemapTileMaps(DatasetTiles.Swap(_spriteDataset, selected[0], selected[1]));
        RefreshArtEditors();
    }

    private void RemapTileMaps(int[] indexes)
    {
        RemapLevelTiles(indexes);
        if (_legacyTileSet is not null) return;
        for (var y = 0; y < _tileMap.Rows; y++)
        for (var x = 0; x < _tileMap.Columns; x++)
        {
            var old = _tileMap.Get(x, y);
            if (old < indexes.Length) _tileMap.Set(x, y, indexes[old]);
        }
    }

    private void EditTileProperties()
    {
        if (_editingLegacyTiles || _matrixTiles.Length == 0) return;
        var tile = _matrixTiles[_tileStrip!.Selected];
        var properties = tile.Tile ?? new TileProperties(tile.Name);
        var body = AssetPane();
        var name = new TextBox { Text = properties.Name };
        var group = new TextBox { Text = properties.Group };
        var solid = new CheckBox { Content = "Solid", IsChecked = properties.Solid };
        var hazard = new CheckBox { Content = "Hazard", IsChecked = properties.Hazard };
        var animated = new CheckBox { Content = "Animated", IsChecked = properties.Animated };
        AssetHeading(body, "Name");
        body.Children.Add(name);
        AssetHeading(body, "Group");
        body.Children.Add(group);
        body.Children.Add(solid);
        body.Children.Add(hazard);
        body.Children.Add(animated);
        if (!TileDialog("Tile properties", body) || string.IsNullOrWhiteSpace(name.Text)) return;
        RecordArt();
        tile.Tile = new TileProperties(name.Text.Trim(), solid.IsChecked == true, hazard.IsChecked == true,
            animated.IsChecked == true, group.Text.Trim());
        RefreshArtEditors();
    }

    private bool TileDialog(string title, Panel body)
    {
        var dialog = new Window
        {
            Title = title, Owner = this, Content = body, SizeToContent = SizeToContent.WidthAndHeight,
            MinWidth = 250, WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var buttons = new WrapPanel();
        var apply = GameButton("Apply", (_, _) => dialog.DialogResult = true);
        var cancel = GameButton("Cancel", (_, _) => dialog.DialogResult = false);
        apply.IsDefault = true;
        cancel.IsCancel = true;
        buttons.Children.Add(apply);
        buttons.Children.Add(cancel);
        body.Children.Add(buttons);
        return dialog.ShowDialog() == true;
    }

    private void ImportDatasetTile()
    {
        if (PickAsset("Tile image", ".png") is not { } path) return;
        AssetEditorAction(_tileStatus!, () =>
        {
            var source = BitmapFrame.Create(new Uri(path), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var image = new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);
            var tile = new IndexedBitmap(_tileSet.TileWidth, _tileSet.TileHeight, _tileSet.ColorCount);
            if (image.PixelWidth != tile.Width || image.PixelHeight != tile.Height)
                throw new InvalidDataException($"Choose a {tile.Width} x {tile.Height} image.");
            var pixels = new int[tile.Width * tile.Height];
            image.CopyPixels(pixels, tile.Width * sizeof(int), 0);
            var colors = WorkspaceArtPalette.Colors.Take(tile.ColorCount).ToArray();
            for (var i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                int Distance(ClassicMacRgbColor color)
                {
                    var r = color.Red - ((pixel >> 16) & 255);
                    var g = color.Green - ((pixel >> 8) & 255);
                    var b = color.Blue - (pixel & 255);
                    return r * r + g * g + b * b;
                }
                tile.Set(i % tile.Width, i / tile.Width, Enumerable.Range(0, colors.Length).MinBy(j => Distance(colors[j])));
            }
            AddDatasetTile(false, tile);
        });
    }

    private FrameworkElement CreateTileTest()
    {
        _tileTest = new TileMapControl { Scale = 3, Grid = true, HighlightSeams = true };
        _testPattern = new ComboBox
        {
            ItemsSource = new[] { "Repeat", "Checkerboard", "Horizontal pair", "Vertical pair", "2 x 2 quad", "Paint" },
            SelectedIndex = 0,
        };
        _testWidth = new TextBox { Text = "8", Width = 34, ToolTip = "Columns" };
        _testHeight = new TextBox { Text = "6", Width = 34, ToolTip = "Rows" };
        var dock = new DockPanel { Margin = new Thickness(6), Width = 270 };
        var tools = AssetPane();
        AssetHeading(tools, "Tile test matrix");
        tools.Children.Add(_testPattern);
        var dimensions = new WrapPanel();
        dimensions.Children.Add(_testWidth);
        dimensions.Children.Add(_testHeight);
        dimensions.Children.Add(GameButton("Resize", (_, _) => RefreshTileTest()));
        tools.Children.Add(dimensions);
        foreach (var (title, initial, setter) in new (string, bool, Action<bool>)[]
        {
            ("Grid", true, value => _tileTest.Grid = value),
            ("Highlight seams", true, value => _tileTest.HighlightSeams = value),
            ("Wrap edges", false, value => _tileTest.WrapSeams = value),
        })
        {
            var toggle = new CheckBox { Content = title, IsChecked = initial };
            toggle.Click += (_, _) => { setter(toggle.IsChecked == true); _tileTest.InvalidateVisual(); };
            tools.Children.Add(toggle);
        }
        DockPanel.SetDock(tools, Dock.Top);
        dock.Children.Add(tools);
        dock.Children.Add(new ScrollViewer { Content = _tileTest, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
        _testPattern.SelectionChanged += (_, _) => RefreshTileTest();
        return dock;
    }

    private bool IsMacMonoArt => _platform.Id == "mac" &&
        TargetProfileSelector.SelectedItem is MacTargetProfile { IsColor: false };

    private Func<byte, int, int, bool>? TileDither(RetroPalette palette)
    {
        if (!IsMacMonoArt) return null;
        var colors = palette.Colors;
        var logical = ClosestLogicalColors(colors);
        return (value, x, y) => MacTileDither.IsWhite(logical[Math.Min(value, logical.Length - 1)], x, y);
    }

    private static byte[] ClosestLogicalColors(IReadOnlyList<ClassicMacRgbColor> colors) =>
        colors.Select((color, index) => index == 0 ? (byte)0 : (byte)Enumerable.Range(1, 15).MinBy(ink =>
        {
            var reference = RetroPalette.Commodore64.Colors[ink];
            var r = reference.Red - color.Red;
            var g = reference.Green - color.Green;
            var b = reference.Blue - color.Blue;
            return r * r + g * g + b * b;
        })).ToArray();

    private void RefreshTileTest()
    {
        if (_tileTest is null || _testPattern is null) return;
        var selected = _tileStrip!.Selected;
        var previous = Math.Clamp(_tileTest.SelectedTile == selected ? _previousTestTile : _tileTest.SelectedTile, 0, _tileSet.Count - 1);
        _previousTestTile = previous;
        _tileTest.SelectedTile = selected;
        _tileTest.Tiles = _tileSet;
        _tileTest.Dither = _editingLegacyTiles ? null : TileDither(WorkspaceArtPalette);
        _tileTest.Palette = _editingLegacyTiles && _tileFormatBox?.SelectedItem is TileFormat format ? format.Palette : WorkspaceArtPalette;
        _tileTest.CanPaint = _testPattern.SelectedIndex == 5;
        var width = int.TryParse(_testWidth!.Text, out var w) ? Math.Clamp(w, 1, 64) : 8;
        var height = int.TryParse(_testHeight!.Text, out var h) ? Math.Clamp(h, 1, 64) : 6;
        if (_tileTest.CanPaint)
        {
            if (_tileTest.Map.Columns != width || _tileTest.Map.Rows != height)
                _tileTest.Map = _tileTest.Map.Window(0, 0, width, height);
            return;
        }
        var map = new TileMap(width, height);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var tile = _testPattern.SelectedIndex switch
            {
                1 => (x + y) % 2 == 0 ? selected : previous,
                2 => x % 2 == 0 ? selected : previous,
                3 => y % 2 == 0 ? selected : previous,
                4 => (selected + x % 2 + 2 * (y % 2)) % _tileSet.Count,
                _ => selected,
            };
            map.Set(x, y, tile);
        }
        _tileTest.Map = map;
    }
}
