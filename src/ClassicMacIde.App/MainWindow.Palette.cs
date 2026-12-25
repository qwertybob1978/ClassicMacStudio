using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>
/// The Palette tab: edits colour entries quantised to the hardware depth of the platform's graphics mode.
/// Shown only for platforms whose palette can be customised (EGA/VGA, Amiga, Macintosh).
/// </summary>
public partial class MainWindow
{
    private TabItem? _paletteTab;
    private ComboBox? _paletteModeBox;
    private WrapPanel? _paletteSwatches;
    private Slider? _paletteRed;
    private Slider? _paletteGreen;
    private Slider? _paletteBlue;
    private TextBlock? _paletteStatus;
    private List<ClassicMacRgbColor> _paletteColors = [];
    private int _paletteSelected;
    private bool _paletteUpdating;

    private void InitializePaletteEditor()
    {
        _paletteModeBox = new ComboBox { MinWidth = 200, Margin = new Thickness(4), DisplayMemberPath = nameof(PaletteCapabilities.DisplayName) };
        _paletteSwatches = new WrapPanel { Margin = new Thickness(8) };
        _paletteStatus = new TextBlock { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _paletteStatus.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");

        Slider MakeSlider()
        {
            var slider = new Slider { Width = 220, Minimum = 0, TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(4) };
            slider.PreviewMouseDown += (_, _) => RecordArt();
            slider.PreviewKeyDown += (_, _) => RecordArt();
            slider.ValueChanged += (_, _) => PaletteSliderChanged();
            return slider;
        }

        _paletteRed = MakeSlider();
        _paletteGreen = MakeSlider();
        _paletteBlue = MakeSlider();

        Button Make(string text, RoutedEventHandler handler)
        {
            var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(8, 2, 8, 2) };
            button.Click += handler;
            return button;
        }

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _paletteModeBox,
            Make("Save art", (_, _) => AssetEditorAction(_paletteStatus, () => SaveWorkspaceAssets())),
            Make("Export .cmspal", SavePalette_Click),
            Make("Undo art", (_, _) => UndoArt()),
            Make("Redo art", (_, _) => RedoArt()),
            Make("Import .cmspal", LoadPalette_Click),
            Make("Export native", ExportPaletteNative_Click),
            Make("Import native", ImportPaletteNative_Click),
            _paletteStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        var channels = new StackPanel { Margin = new Thickness(8), Orientation = Orientation.Horizontal };
        foreach (var (label, slider) in new[] { ("R", _paletteRed), ("G", _paletteGreen), ("B", _paletteBlue) })
        {
            channels.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            channels.Children.Add(slider);
        }

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(channels, Dock.Top);
        layout.Children.Add(toolbar);
        layout.Children.Add(channels);
        layout.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _paletteSwatches });

        _paletteModeBox.SelectionChanged += (_, _) => ApplyPaletteMode();
        _paletteTab = new TabItem { Header = "Palette", Content = layout, Visibility = Visibility.Collapsed };
        WorkspaceTabs.Items.Add(_paletteTab);
    }

    private PaletteCapabilities? CurrentPaletteMode => _paletteModeBox?.SelectedItem as PaletteCapabilities;

    /// <summary>Shows the Palette tab with the modes of the current platform, or hides it when colours are not customisable.</summary>
    private void ApplyPaletteEditor(bool visible)
    {
        if (_paletteTab is null)
        {
            return;
        }

        _paletteTab.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        var modes = AssetPlatformId switch
        {
            // An ST has 3 bits per gun; the STE modes are offered for the STE profiles only, and first.
            "atari-st" => PaletteCapabilities.All.Where(c => c.ModeId == "atari-st" ||
                (c.ModeId == "atari-ste" && ClassicMacIde.Core.Platforms.Source.AtariSt.IsSte(AssetHardwareId))).OrderByDescending(c => c.ModeId),
            "amiga" => PaletteCapabilities.All.Where(c => c.ModeId.StartsWith("amiga", StringComparison.Ordinal)),
            "dos-x86" => PaletteCapabilities.All.Where(c => c.ModeId is "ega" or "vga"),
            "mac" => PaletteCapabilities.All.Where(c => c.ModeId == "mac"),
            "sms" or "gamegear" => PaletteCapabilities.All.Where(c => c.ModeId == AssetPlatformId),
            "gameboy" => PaletteCapabilities.All.Where(c => c.ModeId == "gbc" && ClassicMacIde.Core.Platforms.Source.GameBoy.IsColor(AssetHardwareId)),
            _ => [],
        };
        _paletteModeBox!.ItemsSource = modes.ToArray();
        _paletteModeBox.SelectedIndex = _paletteModeBox.Items.Count > 0 ? (AssetPlatformId == "dos-x86" ? 1 : 0) : -1;
    }

    private void ApplyPaletteMode()
    {
        if (CurrentPaletteMode is not { } mode)
        {
            return;
        }

        _paletteColors = _spriteDataset.Palette.Count >= 2 ? _spriteDataset.Palette : Enumerable.Range(0, mode.EntryCount)
            .Select(i => mode.Snap(RetroPalette.GrayRamp(Math.Min(mode.EntryCount, 256)).Colors[i]))
            .ToList();
        _paletteSelected = 0;
        _paletteUpdating = true;
        foreach (var slider in new[] { _paletteRed!, _paletteGreen!, _paletteBlue! })
        {
            slider.Maximum = mode.MaxLevel;
        }

        _paletteUpdating = false;
        RebuildPaletteSwatches();
        SelectPaletteEntry(0);
        _paletteStatus!.Text = $"{mode.EntryCount} entries, {mode.BitsPerChannel} bits per channel" + (mode.PerScanline ? " (can change per scanline)." : ".");
    }

    private void RebuildPaletteSwatches()
    {
        _paletteSwatches!.Children.Clear();
        for (var index = 0; index < _paletteColors.Count; index++)
        {
            var color = _paletteColors[index];
            var swatch = new Button
            {
                Width = 28,
                Height = 28,
                Margin = new Thickness(2),
                Background = new SolidColorBrush(Color.FromRgb(color.Red, color.Green, color.Blue)),
                ToolTip = $"Entry {index}",
                Tag = index,
                BorderThickness = new Thickness(index == _paletteSelected ? 3 : 1),
            };
            swatch.Click += (_, _) => SelectPaletteEntry((int)swatch.Tag);
            _paletteSwatches.Children.Add(swatch);
        }
    }

    private void SelectPaletteEntry(int index)
    {
        if (CurrentPaletteMode is not { } mode || index < 0 || index >= _paletteColors.Count)
        {
            return;
        }

        _paletteSelected = index;
        var color = _paletteColors[index];
        _paletteUpdating = true;
        _paletteRed!.Value = mode.Quantize(color.Red);
        _paletteGreen!.Value = mode.Quantize(color.Green);
        _paletteBlue!.Value = mode.Quantize(color.Blue);
        _paletteUpdating = false;
        RebuildPaletteSwatches();
    }

    private void PaletteSliderChanged()
    {
        if (_paletteUpdating || CurrentPaletteMode is not { } mode || _paletteSelected >= _paletteColors.Count)
        {
            return;
        }

        if (!ReferenceEquals(_paletteColors, _spriteDataset.Palette) && AssetsDirectory is not null)
        {
            _spriteDataset.Palette.AddRange(_paletteColors);
            _paletteColors = _spriteDataset.Palette;
        }
        _spriteDataset.PaletteOverridesLegacy = true;
        _paletteColors[_paletteSelected] = new ClassicMacRgbColor(mode.Expand((int)_paletteRed!.Value), mode.Expand((int)_paletteGreen!.Value), mode.Expand((int)_paletteBlue!.Value));
        RebuildPaletteSwatches();
        _pixelEditor!.Palette = WorkspaceArtPalette;
        BindDatasetTiles();
        RefreshWorkspaceDirty();
    }

    private bool TryGetPalettePath(string extension, out string path)
    {
        path = string.Empty;
        if (AssetsDirectory is not { } directory)
        {
            _paletteStatus!.Text = "Open or save a project first; assets are stored beside it.";
            return false;
        }

        Directory.CreateDirectory(directory);
        path = GameWorkspace.ResolveAssetPath(directory, "palette" + extension);
        return true;
    }

    private void SavePalette_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentPaletteMode is { } mode && TryGetPalettePath(PaletteDocument.FileExtension, out var path))
        {
            File.WriteAllText(path, new PaletteDocument(AssetPlatformId, mode.ModeId, _paletteColors).ToJson());
            _paletteStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void LoadPalette_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetPalettePath(PaletteDocument.FileExtension, out var path))
        {
            return;
        }

        OpenPaletteAsset(path);
    }

    private void OpenPaletteAsset(string path)
    {
        if (!File.Exists(path))
        {
            _paletteStatus!.Text = "No saved palette.";
            return;
        }

        try
        {
            var document = PaletteDocument.FromJson(File.ReadAllText(path));
            var modes = _paletteModeBox!.Items.Cast<PaletteCapabilities>().ToList();
            var index = modes.FindIndex(m => m.ModeId == document.ModeId);
            if (index >= 0)
            {
                _paletteModeBox.SelectedIndex = index;
            }

            SetImportedPalette(document.Colors, overrideLegacy: !_readingWorkspace);
            SelectPaletteEntry(0);
            WorkspaceTabs.SelectedItem = _paletteTab;
            _paletteStatus!.Text = "Loaded " + Path.GetFileName(path);
        }
        catch (InvalidDataException error)
        {
            if (_readingWorkspace) throw;
            _paletteStatus!.Text = "Could not load: " + error.Message;
        }
    }

    private string PaletteNativeExtension => CurrentPaletteMode?.ModeId switch
    {
        "vga" or "ega" => ".dac",
        "mac" => ".clut",
        "sms" or "gamegear" => ".cram",
        _ => ".colors",
    };

    private void ExportPaletteNative_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentPaletteMode is not { } mode || !TryGetPalettePath(PaletteNativeExtension, out var path))
        {
            return;
        }

        var bytes = mode.ModeId switch
        {
            "vga" or "ega" => PaletteCapabilities.ToVgaDacBytes(_paletteColors),
            "mac" => PaletteCapabilities.ToMacClut(_paletteColors),
            "sms" or "gamegear" => PaletteCapabilities.ToSegaCramBytes(_paletteColors, mode.ModeId),
            "gbc" => PaletteCapabilities.ToGbcColorBytes(_paletteColors),
            _ => PaletteCapabilities.ToAmigaColorBytes(_paletteColors),
        };
        File.WriteAllBytes(path, bytes);
        _paletteStatus!.Text = "Exported " + Path.GetFileName(path);
        RefreshProjectTree();
    }

    private void ImportPaletteNative_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentPaletteMode is not { } mode || !TryGetPalettePath(PaletteNativeExtension, out var path))
        {
            return;
        }

        if (!File.Exists(path))
        {
            _paletteStatus!.Text = "No native palette file " + Path.GetFileName(path) + " in assets.";
            return;
        }

        try
        {
            var bytes = File.ReadAllBytes(path);
            var colors = mode.ModeId switch
            {
                "vga" or "ega" => PaletteCapabilities.FromVgaDacBytes(bytes),
                "mac" => PaletteCapabilities.FromMacClut(bytes),
                "sms" or "gamegear" => PaletteCapabilities.FromSegaCramBytes(bytes, mode.ModeId),
                "gbc" => PaletteCapabilities.FromGbcColorBytes(bytes),
                _ => PaletteCapabilities.FromAmigaColorBytes(bytes),
            };
            SetImportedPalette(colors.Take(mode.EntryCount));
            SelectPaletteEntry(0);
            _paletteStatus!.Text = $"Imported {_paletteColors.Count} entries from {Path.GetFileName(path)}";
        }
        catch (InvalidDataException error)
        {
            _paletteStatus!.Text = "Could not import: " + error.Message;
        }
    }
}
