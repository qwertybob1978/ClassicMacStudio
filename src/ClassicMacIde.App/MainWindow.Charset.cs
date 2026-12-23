using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Charset tab (Commodore 64/128, Apple II, Amiga): an 8x8 character set sheet with a pixel editor, flip, roll,
/// invert and copy tools, and C table and raw binary export in the platform's own bit order.
/// </summary>
public partial class MainWindow
{
    private CharsetDocument _charset = CharsetDocument.Sample("c64");
    private TabItem? _charsetTab;
    private CharsetCanvasControl? _charsetCanvas;
    private TextBox? _charsetName;
    private ComboBox? _charsetMode;
    private TextBlock? _charsetStatus;
    private byte[]? _charsetClipboard;
    private bool _charsetUpdating;

    private void InitializeCharsetEditor()
    {
        _charsetCanvas = new CharsetCanvasControl { Document = _charset };
        _charsetName = new TextBox { Text = _charset.Name, Width = 100, Margin = new Thickness(4) };
        _charsetMode = new ComboBox { ItemsSource = Enum.GetValues<CharsetMode>(), SelectedItem = CharsetMode.Hires, Margin = new Thickness(4), MinWidth = 100 };
        _charsetStatus = GameStatus();

        void Change(Action<CharsetDocument, int> action, string label)
        {
            action(_charset, _charsetCanvas!.Glyph);
            _charsetCanvas.InvalidateVisual();
            _charsetStatus!.Text = $"{label} character {_charset.First + _charsetCanvas.Glyph}.";
        }

        var ink = new ComboBox { ItemsSource = new[] { 1, 2, 3 }, SelectedIndex = 0, Width = 44, Margin = new Thickness(4) };
        ink.SelectionChanged += (_, _) => _charsetCanvas!.Ink = (int)ink.SelectedItem;
        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _charsetName, _charsetMode, new TextBlock { Text = "Ink", VerticalAlignment = VerticalAlignment.Center }, ink,
            GameButton("Clear", (_, _) => Change((c, g) => c.Clear(g), "Cleared")),
            GameButton("Invert", (_, _) => Change((c, g) => c.Invert(g), "Inverted")),
            GameButton("Flip H", (_, _) => Change((c, g) => c.FlipHorizontal(g), "Flipped")),
            GameButton("Flip V", (_, _) => Change((c, g) => c.FlipVertical(g), "Flipped")),
            GameButton("Left", (_, _) => Change((c, g) => c.Roll(g, -1, 0), "Rolled")),
            GameButton("Right", (_, _) => Change((c, g) => c.Roll(g, 1, 0), "Rolled")),
            GameButton("Up", (_, _) => Change((c, g) => c.Roll(g, 0, -1), "Rolled")),
            GameButton("Down", (_, _) => Change((c, g) => c.Roll(g, 0, 1), "Rolled")),
            GameButton("Copy", (_, _) => { _charsetClipboard = _charset.GetGlyph(_charsetCanvas!.Glyph); _charsetStatus!.Text = "Copied."; }),
            GameButton("Paste", (_, _) => { if (_charsetClipboard is { } glyph) Change((c, g) => c.SetGlyph(g, glyph), "Pasted into"); }),
            GameButton("Sample set", (_, _) => LoadCharset(CharsetDocument.Sample(AssetPlatformId))),
            GameButton("Save", (_, _) => CharsetSave()),
            GameButton("Load", (_, _) => CharsetLoad()),
            GameButton("Export C", (_, _) => CharsetExport()),
            _charsetStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _charsetMode.SelectionChanged += (_, _) =>
        {
            if (_charsetUpdating || _charsetMode.SelectedItem is not CharsetMode mode) return;
            if (mode == CharsetMode.Multicolor && !CharsetPlatforms.SupportsMulticolor(_charset.Platform))
            {
                _charsetStatus!.Text = "Multicolour characters exist only on the Commodore platforms.";
                _charsetUpdating = true;
                _charsetMode.SelectedItem = CharsetMode.Hires;
                _charsetUpdating = false;
                return;
            }

            _charset.Mode = mode;
            _charsetCanvas!.InvalidateMeasure();
            _charsetCanvas.InvalidateVisual();
        };
        _charsetCanvas.SelectionChanged += (_, _) => _charsetStatus!.Text = $"Character {_charset.First + _charsetCanvas.Glyph}";

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _charsetCanvas },
        });

        _charsetTab = new TabItem { Header = "Charset", Content = layout };
        WorkspaceTabs.Items.Add(_charsetTab);
    }

    private void LoadCharset(CharsetDocument document)
    {
        _charset = document;
        _charsetUpdating = true;
        _charsetName!.Text = document.Name;
        _charsetMode!.SelectedItem = document.Mode;
        _charsetUpdating = false;
        _charsetCanvas!.Document = document;
    }

    /// <summary>Follows the project's platform: the charset's range, cell width and bit order are the platform's.</summary>
    private void ApplyCharsetEditor()
    {
        if (_charsetTab is null || !CharsetPlatforms.Supports(AssetPlatformId) || _charset.Platform == AssetPlatformId)
        {
            return;
        }

        LoadCharset(CharsetDocument.Sample(AssetPlatformId));
    }

    private string? CharsetPath(string extension)
    {
        _charset.Name = GameAssetName(_charsetName!.Text, "font1");
        return GameAssetPath(_charset.Name + extension, _charsetStatus!);
    }

    private void CharsetSave()
    {
        if (CharsetPath(CharsetDocument.FileExtension) is { } path)
        {
            _charset.Save(path);
            _charsetStatus!.Text = "Saved " + Path.GetFileName(path);
            RefreshProjectTree();
        }
    }

    private void CharsetLoad()
    {
        if (CharsetPath(CharsetDocument.FileExtension) is { } path)
        {
            OpenCharset(path);
        }
    }

    private void OpenCharset(string path)
    {
        var document = CharsetDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Charset));
        if (!CharsetPlatforms.Supports(document.Platform))
        {
            throw new InvalidDataException($"The charset is for '{document.Platform}', which has no charset editor.");
        }

        LoadCharset(document);
        TrackWorkspaceAsset(path, EditorIds.Charset, () => _charset.ToJson());
        WorkspaceTabs.SelectedItem = _charsetTab;
        _charsetStatus!.Text = "Loaded " + Path.GetFileName(path);
    }

    private void CharsetExport()
    {
        if (CharsetPath(".charset.h") is not { } path)
        {
            return;
        }

        try
        {
            _charset.Platform = CharsetPlatforms.Supports(AssetPlatformId) ? AssetPlatformId : _charset.Platform;
            File.WriteAllText(path, _charset.ToC());
            File.WriteAllBytes(Path.ChangeExtension(path, ".chr").Replace(".charset.chr", ".chr"), _charset.ToBinary());
            _charsetStatus!.Text = "Exported " + Path.GetFileName(path) + " and the raw .chr file.";
            RefreshProjectTree();
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            _charsetStatus!.Text = error.Message;
        }
    }
}
