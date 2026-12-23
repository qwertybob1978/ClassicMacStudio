using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>
/// The Sprites tab: a pixel editor for sprites and tiles of the retro platforms (C64, Amiga, generic).
/// Assets live in an <c>assets</c> folder beside the project and export as C arrays.
/// </summary>
public partial class MainWindow
{
    private sealed record SpriteFormat(string PlatformId, string Name, int Width, int Height, int Colors, RetroPalette Palette)
    {
        public override string ToString() => Name;
    }

    private static readonly SpriteFormat[] SpriteFormats =
    [
        new("c64", "C64 sprite, hires 24x21", 24, 21, 2, RetroPalette.Commodore64),
        new("c64", "C64 sprite, multicolor 12x21", 12, 21, 4, RetroPalette.Commodore64),
        new("amiga", "Amiga sprite 16x16 (4 colors)", 16, 16, 4, RetroPalette.GrayRamp(4)),
        new("amiga", "Amiga attached sprite 16x16 (15 colors)", 16, 16, 16, RetroPalette.GrayRamp(16)),
        new("amiga", "Amiga BOB 32x32 interleaved + mask (16 colors)", 32, 32, 16, RetroPalette.GrayRamp(16)),
        new("amiga", "Amiga BOB 32x32 planar + mask (16 colors)", 32, 32, 16, RetroPalette.GrayRamp(16)),
        new("amiga", "Amiga tile 16x16 (16 colors)", 16, 16, 16, RetroPalette.GrayRamp(16)),
        new("apple2", "Apple II Hi-Res shape table 16x16 (mono)", 16, 16, 2, RetroPalette.GrayRamp(2)),
        new("apple2", "Apple II Hi-Res shifted sprite + mask 14x16 (mono)", 14, 16, 2, RetroPalette.GrayRamp(2)),
        new("apple2", "Apple II Double Hi-Res sprite 14x16 (16 colors)", 14, 16, 16, RetroPalette.Commodore64),
        new("dos-x86", "VGA tile 8x8 (16 colors)", 8, 8, 16, RetroPalette.Commodore64),
        new("dos-x86", "VGA sprite 16x16 (16 colors)", 16, 16, 16, RetroPalette.GrayRamp(16)),
        new("mac", "Mac game tile 8x8 (16 logical colors)", 8, 8, 16, RetroPalette.Commodore64),
        new("mac", "Mac game sprite 16x16 (16 logical colors)", 16, 16, 16, RetroPalette.Commodore64),
        new("portable", "Portable game tile 8x8 (16 colors)", 8, 8, 16, RetroPalette.Commodore64),
    ];

    private TabItem? _spritesTab;
    private PixelEditorControl? _pixelEditor;
    private ComboBox? _spriteFormatBox;
    private TextBox? _spriteNameBox;
    private ComboBox? _datasetSpriteBox;
    private ComboBox? _datasetFrameBox;
    private DatasetSprite? _editingSprite;
    private int _editingFrame;
    private bool _changingDatasetFrame;
    private TextBlock? _spriteStatus;
    private WrapPanel? _spriteSwatches;

    private void InitializeSpriteEditor()
    {
        _pixelEditor = new PixelEditorControl();
        _spriteFormatBox = new ComboBox { ItemsSource = SpriteFormats.Where(f => f.PlatformId == "c64").ToArray(), SelectedIndex = 0, MinWidth = 230, Margin = new Thickness(4) };
        _spriteNameBox = new TextBox { Text = "sprite1", Width = 120, Margin = new Thickness(4) };
        _datasetSpriteBox = new ComboBox { MinWidth = 105, Margin = new Thickness(4), DisplayMemberPath = "Name", ToolTip = "Dataset sprite" };
        _datasetFrameBox = new ComboBox { MinWidth = 55, Margin = new Thickness(4), ToolTip = "Dataset frame" };
        _datasetSpriteBox.SelectionChanged += (_, _) => SelectDatasetFrame(true);
        _datasetFrameBox.SelectionChanged += (_, _) => SelectDatasetFrame(false);
        _spriteStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _spriteStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _spriteSwatches = new WrapPanel { Margin = new Thickness(4) };

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        var fill = new CheckBox { Content = "Fill", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        fill.Checked += (_, _) => _pixelEditor.FillMode = true;
        fill.Unchecked += (_, _) => _pixelEditor.FillMode = false;
        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _spriteFormatBox, _spriteNameBox, fill,
            Make("Clear", (_, _) => { _pixelEditor.Bitmap.Fill(0); _pixelEditor.InvalidateVisual(); }),
            Make("Flip", (_, _) => { _pixelEditor.Bitmap = _pixelEditor.Bitmap.FlipHorizontal(); }),
            Make("Save", SaveSprite_Click),
            Make("Load", LoadSprite_Click),
            Make("Export C", ExportSprite_Click),
            Make("Save dataset", SaveSpriteDataset_Click),
            Make("Add frame", AddSpriteFrame_Click),
            Make("Load dataset", LoadSpriteDataset_Click),
            _datasetSpriteBox, _datasetFrameBox,
            _spriteStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _spriteFormatBox.SelectionChanged += (_, _) => ApplySpriteFormat();
        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(_spriteSwatches, Dock.Top);
        layout.Children.Add(toolbar);
        layout.Children.Add(_spriteSwatches);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _pixelEditor },
        });

        _spritesTab = new TabItem { Header = "Sprites", Content = layout };
        WorkspaceTabs.Items.Add(_spritesTab);
        ApplySpriteFormat();
    }

    private SpriteFormat CurrentSpriteFormat => (SpriteFormat)_spriteFormatBox!.SelectedItem;

    private void ApplySpriteFormat()
    {
        if (_spriteFormatBox!.SelectedItem is null)
        {
            return;
        }

        ApplySelectedSpriteFormat();
    }

    private string? AssetsDirectory =>
        _projectFilePath is null ? null : Path.Combine(Path.GetDirectoryName(_projectFilePath)!, "assets");

    private string SpriteName => System.Text.RegularExpressions.Regex.IsMatch(_spriteNameBox!.Text, "^[A-Za-z_][A-Za-z0-9_]*$") ? _spriteNameBox.Text : "sprite1";

    private void ApplySelectedSpriteFormat()
    {
        var format = CurrentSpriteFormat;
        _pixelEditor!.Bitmap = new IndexedBitmap(format.Width, format.Height, format.Colors);
        _pixelEditor.Palette = format.Palette;
        _pixelEditor.CurrentColor = 1;
        _spriteSwatches!.Children.Clear();
        for (var index = 0; index < Math.Min(format.Colors, format.Palette.Colors.Count); index++)
        {
            var color = format.Palette.Colors[index];
            var swatch = new Button
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(2),
                Background = new SolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue)),
                ToolTip = $"Color {index}",
                Tag = index,
            };
            swatch.Click += (_, _) => _pixelEditor.CurrentColor = (int)swatch.Tag;
            _spriteSwatches.Children.Add(swatch);
        }

        _spriteStatus!.Text = "Left button paints, right button erases.";
    }

    private bool TryGetAssetPath(string extension, out string path)
    {
        path = string.Empty;
        var directory = AssetsDirectory;
        if (directory is null)
        {
            _spriteStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return false;
        }

        Directory.CreateDirectory(directory);
        path = GameWorkspace.ResolveAssetPath(directory, SpriteName + extension);
        return true;
    }

    private void SaveSprite_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetAssetPath(".sprite.json", out var path))
        {
            File.WriteAllText(path, _pixelEditor!.Bitmap.ToJson());
            _spriteStatus!.Text = "Saved " + Path.GetFileName(path);
        }
    }

    private void LoadSprite_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetAssetPath(".sprite.json", out var path))
        {
            return;
        }

        if (!File.Exists(path))
        {
            _spriteStatus!.Text = "No saved sprite with that name.";
            return;
        }

        try
        {
            _pixelEditor!.Bitmap = IndexedBitmap.FromJson(File.ReadAllText(path));
            _spriteStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException or FormatException)
        {
            _spriteStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private SpriteDataset _spriteDataset = new();

    private string ColorModeLabel => CurrentSpriteFormat.Colors <= 2 ? "hires" : CurrentSpriteFormat.Name.Contains("multicolor", StringComparison.OrdinalIgnoreCase) ? "multicolor" : $"indexed-{CurrentSpriteFormat.Colors}";

    private DatasetSprite UpsertDatasetSprite()
    {
        var bitmap = _pixelEditor!.Bitmap;
        _spriteDataset.PlatformId = AssetPlatformId;
        _spriteDataset.Palette.Clear();
        _spriteDataset.Palette.AddRange(CurrentSpriteFormat.Palette.Colors.Take(CurrentSpriteFormat.Colors));
        var sprite = _spriteDataset.Sprites.FirstOrDefault(item => item.Name == SpriteName && item.Width == bitmap.Width && item.Height == bitmap.Height && item.ColorCount == bitmap.ColorCount);
        if (sprite is null)
        {
            _spriteDataset.Sprites.RemoveAll(item => item.Name == SpriteName);
            sprite = new DatasetSprite(SpriteName, bitmap.Width, bitmap.Height, ColorModeLabel, bitmap.ColorCount);
            _spriteDataset.Sprites.Add(sprite);
        }

        return sprite;
    }

    /// <summary>Loads the project's own sprite dataset (assets/sprites/*.cmsprites, e.g. a game template's art) into the editor.</summary>
    private void LoadProjectSprites()
    {
        if (_spritesTab is null || _spritesTab.Visibility != Visibility.Visible || AssetsDirectory is not { } assets)
        {
            return;
        }

        var folder = Path.Combine(assets, "sprites");
        var file = Directory.Exists(folder) ? Directory.GetFiles(folder, "*" + SpriteDataset.FileExtension).OrderBy(path => path).FirstOrDefault() : null;
        if (file is null || string.Equals(file, _loadedSpritesPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            LoadSpriteDataset(file);
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            _spriteStatus!.Text = "Could not load the project sprites: " + error.Message;
        }
    }

    private void OpenSpriteDataset(string path)
    {
        LoadSpriteDataset(path);
        WorkspaceTabs.SelectedItem = _spritesTab;
    }

    private void LoadSpriteDataset(string path)
    {
        var dataset = SpriteDataset.FromJson(File.ReadAllText(path));
        var sprite = dataset.Sprites.FirstOrDefault(item => item.Frames.Count > 0)
            ?? throw new InvalidDataException("The dataset has no sprite with frames.");
        _spriteDataset = dataset;
        _loadedSpritesPath = path;
        _editingSprite = null;
        _changingDatasetFrame = true;
        _datasetSpriteBox!.ItemsSource = dataset.Sprites.Where(item => item.Frames.Count > 0).ToArray();
        _datasetSpriteBox.SelectedItem = sprite;
        _changingDatasetFrame = false;
        SelectDatasetFrame(true);
        _spriteStatus!.Text = $"Loaded {Path.GetFileName(path)}: {dataset.Sprites.Count} sprites.";
    }

    private void SelectDatasetFrame(bool selectFirstFrame)
    {
        if (_changingDatasetFrame || _datasetSpriteBox!.SelectedItem is not DatasetSprite sprite) return;
        StoreDatasetFrame();
        _changingDatasetFrame = true;
        if (selectFirstFrame)
        {
            _datasetFrameBox!.ItemsSource = Enumerable.Range(1, sprite.Frames.Count);
            _datasetFrameBox.SelectedIndex = 0;
        }

        _editingSprite = sprite;
        _editingFrame = Math.Max(0, _datasetFrameBox!.SelectedIndex);
        var format = _spriteFormatBox!.Items.OfType<SpriteFormat>()
            .FirstOrDefault(f => f.Width == sprite.Width && f.Height == sprite.Height && f.Colors == sprite.ColorCount);
        if (format is not null) _spriteFormatBox.SelectedItem = format;
        _pixelEditor!.Bitmap = sprite.Frames[_editingFrame].Clone();
        _spriteNameBox!.Text = sprite.Name;
        _changingDatasetFrame = false;
    }

    private void StoreDatasetFrame()
    {
        if (_editingSprite is not { } sprite || SpriteName != sprite.Name) return;
        var bitmap = _pixelEditor!.Bitmap;
        if (bitmap.Width == sprite.Width && bitmap.Height == sprite.Height && bitmap.ColorCount == sprite.ColorCount)
            sprite.Frames[_editingFrame] = bitmap.Clone();
    }

    private string? _loadedSpritesPath;

    private void SaveSpriteDataset_Click(object sender, RoutedEventArgs e)
    {
        if (AssetsDirectory is not { } directory) return;
        var path = _loadedSpritesPath is { } loaded && Path.GetFullPath(loaded).StartsWith(
            Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? loaded : GameWorkspace.EnsureAssetPath(directory, SpriteName + SpriteDataset.FileExtension);

        try
        {
            StoreDatasetFrame();
            var sprite = UpsertDatasetSprite();
            if (sprite.Frames.Count == 0)
            {
                sprite.Frames.Add(_pixelEditor!.Bitmap.Clone());
            }
            else if (!ReferenceEquals(sprite, _editingSprite))
            {
                sprite.Frames[0] = _pixelEditor!.Bitmap.Clone();
            }

            File.WriteAllText(path, _spriteDataset.ToJson());
            _spriteStatus!.Text = $"Saved {Path.GetFileName(path)} ({_spriteDataset.Sprites.Count} sprites, {sprite.Frames.Count} frames of {sprite.Name})";
            RefreshProjectTree();
        }
        catch (InvalidDataException error)
        {
            _spriteStatus!.Text = error.Message;
        }
    }

    private void AddSpriteFrame_Click(object sender, RoutedEventArgs e)
    {
        var sprite = UpsertDatasetSprite();
        sprite.Frames.Add(_pixelEditor!.Bitmap.Clone());
        if (ReferenceEquals(sprite, _editingSprite))
        {
            _changingDatasetFrame = true;
            _datasetFrameBox!.ItemsSource = Enumerable.Range(1, sprite.Frames.Count);
            _datasetFrameBox.SelectedIndex = _editingFrame;
            _changingDatasetFrame = false;
        }
        _spriteStatus!.Text = $"{sprite.Name} now has {sprite.Frames.Count} frames; use Save dataset to write them.";
    }

    private void LoadSpriteDataset_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetAssetPath(SpriteDataset.FileExtension, out var path))
        {
            return;
        }

        if (!File.Exists(path))
        {
            _spriteStatus!.Text = "No saved sprite dataset with that name.";
            return;
        }

        try
        {
            LoadSpriteDataset(path);
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            _spriteStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private void ExportSprite_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetAssetPath(".h", out var path))
        {
            return;
        }

        try
        {
            var bitmap = _pixelEditor!.Bitmap;
            var name = SpriteName;
            string text;
            if (CurrentSpriteFormat.Name.StartsWith("C64", StringComparison.Ordinal))
            {
                text = AssetExporters.ToCArray(name, AssetExporters.ToCommodore64Sprite(bitmap), 3);
            }
            else if (CurrentSpriteFormat.Name.StartsWith("Amiga attached", StringComparison.Ordinal))
            {
                text = RetroSpriteExporters.AmigaSpriteC(name, bitmap, 0x2C, 0x80, attached: true);
            }
            else if (CurrentSpriteFormat.Name.StartsWith("Amiga BOB", StringComparison.Ordinal))
            {
                text = RetroSpriteExporters.AmigaBobC(name, bitmap, 4, CurrentSpriteFormat.Name.Contains("interleaved", StringComparison.Ordinal), withMask: true, shiftWord: true);
            }
            else if (CurrentSpriteFormat.Name.Contains("shape table", StringComparison.Ordinal))
            {
                text = RetroSpriteExporters.AppleHiResShapeTableC(name, [bitmap]);
            }
            else if (CurrentSpriteFormat.Name.Contains("shifted", StringComparison.Ordinal))
            {
                text = RetroSpriteExporters.AppleHiResShiftedC(name, bitmap);
            }
            else if (CurrentSpriteFormat.Name.Contains("Double Hi-Res", StringComparison.Ordinal))
            {
                text = RetroSpriteExporters.AppleDoubleHiResC(name, bitmap);
            }
            else if (CurrentSpriteFormat.Name.StartsWith("Amiga sprite", StringComparison.Ordinal))
            {
                var words = AssetExporters.ToAmigaSprite(bitmap, 0x2C, 0x80);
                text = AssetExporters.ToCArray(name, words.SelectMany(w => new[] { (byte)(w >> 8), (byte)w }).ToArray(), 4);
            }
            else if (CurrentSpriteFormat.Name.StartsWith("Mac game", StringComparison.Ordinal))
            {
                text = RetroSpriteExporters.GameArtC(name, bitmap);
            }
            else
            {
                text = AssetExporters.ToCArray(name, AssetExporters.ToChunky(bitmap), bitmap.Width);
            }

            File.WriteAllText(path, text);
            _spriteStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (ArgumentException error)
        {
            _spriteStatus!.Text = error.Message;
        }
    }
}
