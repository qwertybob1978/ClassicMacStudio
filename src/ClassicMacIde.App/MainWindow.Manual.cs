using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.App;

/// <summary>
/// The Manual tab: the pages a dual screen program shows on its second screen, edited as text with a preview laid out
/// exactly as the 40 or 80 column screen shows them.
/// </summary>
public partial class MainWindow
{
    private ManualDocument _manual = ManualDocument.Parse("Manual\n\nWrite the instructions here.");
    private TabItem? _manualTab;
    private ListBox? _manualPages;
    private TextBox? _manualName, _manualFooter, _manualText, _manualPreview;
    private ComboBox? _manualColumns;
    private TextBlock? _manualStatus, _manualProblems, _manualPreviewTitle;
    private int _manualPreviewPage;
    private CheckBox? _manualBitmap;
    private Image? _manualImage;
    private bool _manualUpdating;

    private void InitializeManualEditor()
    {
        var mono = new FontFamily("Consolas");
        _manualName = new TextBox { Text = "manual", Width = 110, Margin = new Thickness(4) };
        _manualStatus = GameStatus();
        _manualColumns = new ComboBox { ItemsSource = new[] { 40, 80 }, SelectedItem = 40, Width = 60, Margin = new Thickness(4) };
        _manualColumns.SelectionChanged += (_, _) => ManualPreview();

        _manualBitmap = new CheckBox { Content = "Bitmap pages (C128DCR)", Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center };
        _manualBitmap.Click += (_, _) => ManualPreview();
        _manualImage = new Image
        {
            Width = 640, Height = 400, Stretch = Stretch.Fill, Margin = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed,
        };
        RenderOptions.SetBitmapScalingMode(_manualImage, BitmapScalingMode.NearestNeighbor);

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _manualName,
            GameButton("Load", (_, _) => ManualLoad()),
            GameButton("Save", (_, _) => ManualSave()),
            GameButton("Add page", (_, _) => ManualEdit(at => { _manual.Pages.Insert(at + 1, "New page\n\n"); return at + 1; })),
            GameButton("Delete page", (_, _) => ManualEdit(at => { if (_manual.Pages.Count > 1) _manual.Pages.RemoveAt(at); return at; })),
            GameButton("Move up", (_, _) => ManualEdit(at => ManualMove(at, at - 1))),
            GameButton("Move down", (_, _) => ManualEdit(at => ManualMove(at, at + 1))),
            SplitLabel("Columns"), _manualColumns,
            _manualBitmap,
            _manualStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        _manualPages = new ListBox { Width = 180, Margin = new Thickness(4) };
        _manualPages.SelectionChanged += (_, _) => ManualShowPage();
        _manualFooter = new TextBox { Margin = new Thickness(4) };
        _manualFooter.TextChanged += (_, _) =>
        {
            if (_manualUpdating) return;
            _manual.Footer = _manualFooter.Text;
            ManualPreview();
            RefreshWorkspaceDirty();
        };
        _manualText = new TextBox
        {
            AcceptsReturn = true, FontFamily = mono, Width = 420, Margin = new Thickness(4), TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        _manualText.TextChanged += (_, _) =>
        {
            var at = _manualPages.SelectedIndex;
            if (_manualUpdating || at < 0 || at >= _manual.Pages.Count) return;
            _manual.Pages[at] = _manualText.Text.Replace("\r\n", "\n");
            _manualUpdating = true;
            _manualPages.Items[at] = ManualPageTitle(at);
            _manualPages.SelectedIndex = at;
            _manualUpdating = false;
            ManualPreview();
            RefreshWorkspaceDirty();
        };
        _manualPreview = new TextBox
        {
            IsReadOnly = true, FontFamily = mono, FontSize = 12, Background = Brushes.Black, Foreground = Brushes.LightGray,
            Margin = new Thickness(4), Padding = new Thickness(6), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        _manualPreviewTitle = new TextBlock { Margin = new Thickness(4) };
        _manualProblems = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };

        var previewButtons = new WrapPanel();
        previewButtons.Children.Add(GameButton("Previous screen", (_, _) => { _manualPreviewPage--; ManualPreview(); }));
        previewButtons.Children.Add(GameButton("Next screen", (_, _) => { _manualPreviewPage++; ManualPreview(); }));
        var preview = new StackPanel { Margin = new Thickness(4) };
        preview.Children.Add(_manualPreviewTitle);
        preview.Children.Add(previewButtons);
        preview.Children.Add(_manualPreview);
        preview.Children.Add(_manualImage);
        preview.Children.Add(_manualProblems);

        var editor = new DockPanel();
        var footer = new DockPanel();
        footer.Children.Add(SplitLabel("Footer"));
        footer.Children.Add(_manualFooter);
        DockPanel.SetDock(footer, Dock.Bottom);
        editor.Children.Add(footer);
        editor.Children.Add(_manualText);

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        DockPanel.SetDock(_manualPages, Dock.Left);
        layout.Children.Add(_manualPages);
        DockPanel.SetDock(editor, Dock.Left);
        layout.Children.Add(editor);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = preview,
        });

        _manualTab = new TabItem { Header = "Manual", Content = layout, Visibility = Visibility.Collapsed };
        WorkspaceTabs.Items.Add(_manualTab);
        ManualRefresh(0);
    }

    private string ManualPageTitle(int index)
    {
        var heading = _manual.Pages[index].Split('\n')[0].Trim();
        return $"{index + 1}. {(heading.Length == 0 ? "(no heading)" : heading)}";
    }

    private int ManualMove(int from, int to)
    {
        if (to < 0 || to >= _manual.Pages.Count) return from;
        (_manual.Pages[from], _manual.Pages[to]) = (_manual.Pages[to], _manual.Pages[from]);
        return to;
    }

    private void ManualEdit(Func<int, int> change)
    {
        var at = Math.Max(0, _manualPages!.SelectedIndex);
        if (_manual.Pages.Count == 0) _manual.Pages.Add("New page\n\n");
        ManualRefresh(change(at));
        RefreshWorkspaceDirty();
    }

    private void ManualRefresh(int select)
    {
        if (_manualPages is null) return;
        _manualUpdating = true;
        _manualPages.Items.Clear();
        for (var i = 0; i < _manual.Pages.Count; i++) _manualPages.Items.Add(ManualPageTitle(i));
        _manualFooter!.Text = _manual.Footer;
        _manualUpdating = false;
        _manualPages.SelectedIndex = Math.Clamp(select, 0, Math.Max(0, _manual.Pages.Count - 1));
        ManualShowPage();
    }

    private void ManualShowPage()
    {
        var at = _manualPages!.SelectedIndex;
        if (_manualUpdating || at < 0 || at >= _manual.Pages.Count) return;
        _manualUpdating = true;
        _manualText!.Text = _manual.Pages[at];
        _manualUpdating = false;

        // Show the first screen page of the selected manual page.
        var before = new ManualDocument { Footer = _manual.Footer };
        before.Pages.AddRange(_manual.Pages.Take(at));
        _manualPreviewPage = before.Pages.Count == 0 ? 0 : before.Layout((int)_manualColumns!.SelectedItem).Count;
        ManualPreview();
    }

    private void ManualPreview()
    {
        if (_manualPreview is null) return;
        var bitmap = _manualBitmap!.IsChecked == true;
        _manualPreview.Visibility = bitmap ? Visibility.Collapsed : Visibility.Visible;
        _manualImage!.Visibility = bitmap ? Visibility.Visible : Visibility.Collapsed;
        if (bitmap)
        {
            ManualBitmapPreview();
            return;
        }

        var columns = (int)_manualColumns!.SelectedItem;
        var pages = _manual.Layout(columns);
        _manualPreviewPage = Math.Clamp(_manualPreviewPage, 0, Math.Max(0, pages.Count - 1));
        _manualPreview.Text = pages.Count == 0 ? "" : string.Join("\n", pages[_manualPreviewPage].Lines.Select(line => line.PadRight(columns)));
        _manualPreviewTitle!.Text = pages.Count == 0 ? "No pages." : $"Screen {_manualPreviewPage + 1} of {pages.Count} at {columns} columns";
        _manualProblems!.Text = string.Join("\n", _manual.Validate(columns));
    }

    /// <summary>The page as the C128DCR's VDC draws it, with the pictures of the project's manual art.</summary>
    private void ManualBitmapPreview()
    {
        SpriteDataset? art = null;
        try
        {
            if (ProjectFolder is { } folder && GameWorkspace.FindData(folder, ProjectSourceFolder, ManualBitmap.PictureFileName) is { } path)
            {
                art = SpriteDataset.FromJson(File.ReadAllText(path));
            }
        }
        catch (Exception error) when (AssetFileError(error))
        {
            _manualStatus!.Text = error.Message;
        }

        var pages = ManualBitmap.Render(_manual, art);
        _manualPreviewPage = Math.Clamp(_manualPreviewPage, 0, Math.Max(0, pages.Count - 1));
        _manualPreviewTitle!.Text = pages.Count == 0 ? "No pages." : $"Bitmap page {_manualPreviewPage + 1} of {pages.Count}, 640 x 200";
        _manualProblems!.Text = string.Join("\n", ManualBitmap.Validate(_manual, art));
        if (pages.Count == 0)
        {
            _manualImage!.Source = null;
            return;
        }

        var pixels = new byte[ManualBitmap.Width * ManualBitmap.Height * 4];
        for (var y = 0; y < ManualBitmap.Height; y++)
        for (var x = 0; x < ManualBitmap.Width; x++)
        {
            var (r, g, b) = ManualBitmap.Palette[pages[_manualPreviewPage].Color(x, y)];
            var at = ((y * ManualBitmap.Width) + x) * 4;
            (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (b, g, r, 255);
        }

        _manualImage!.Source = BitmapSource.Create(ManualBitmap.Width, ManualBitmap.Height, 96, 96, PixelFormats.Bgra32, null, pixels, ManualBitmap.Width * 4);
    }

    private string? ManualPath()
    {
        var name = GameAssetName(_manualName!.Text, "manual");
        _manualName.Text = name;
        return GameAssetPath(name + ManualDocument.FileExtension, _manualStatus!);
    }

    private void ManualSave()
    {
        if (ManualPath() is not { } path) return;
        File.WriteAllText(path, _manual.ToText());
        TrackWorkspaceAsset(path, EditorIds.Manual, () => _manual.ToText());
        _manualStatus!.Text = "Saved " + Path.GetFileName(path);
        RefreshProjectTree();
    }

    private void ManualLoad()
    {
        if (ManualPath() is not { } path) return;
        try { OpenManual(path); }
        catch (Exception error) when (AssetFileError(error)) { _manualStatus!.Text = error.Message; }
    }

    private void OpenManual(string path)
    {
        _manual = ManualDocument.Parse(ReadWorkspaceAsset(path, EditorIds.Manual));
        _manualName!.Text = Path.GetFileNameWithoutExtension(path);
        // The preview starts at the width of the project's second screen.
        if (ProjectFolder is { } folder &&
            Path.Combine(folder, ProjectSourceFolder, DualScreenEditions.ConfigName) is var config && File.Exists(config))
        {
            _manualColumns!.SelectedItem = DualScreenEditions.ManualColumnsOfConfig(File.ReadAllText(config));
        }

        TrackWorkspaceAsset(path, EditorIds.Manual, () => _manual.ToText());
        ManualRefresh(0);
        if (!_readingWorkspace) ShowIdeWindow(EditorIds.Manual);
        _manualStatus!.Text = "Loaded " + Path.GetFileName(path);
    }
}
