using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Split screen tab: set the line where the screen is cut, the mode and colours of both parts, paint the picture and
/// type the text, as the C64 or C128 shows it.
/// </summary>
public partial class MainWindow
{
    private enum SplitTool { Pen, Fill, Text }

    private SplitScreenDocument _split = new();
    private TabItem? _splitTab;
    private SplitScreenCanvas? _splitCanvas;
    private TextBox? _splitName;
    private TextBlock? _splitStatus, _splitProblems;
    private ComboBox? _splitTool;
    private Slider? _splitRowSlider;
    private ComboBox? _topMode, _bottomMode, _topBorder, _bottomBorder, _topBackground, _bottomBackground;
    private int _splitColor = 1;
    private readonly List<Border> _splitSwatches = [];
    private readonly Stack<string> _splitUndo = new(), _splitRedo = new();
    private bool _splitUpdating;

    private void InitializeSplitScreenEditor()
    {
        _splitCanvas = new SplitScreenCanvas();
        _splitName = new TextBox { Text = "screen", Width = 110, Margin = new Thickness(4) };
        _splitStatus = GameStatus();
        _splitProblems = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4), Width = 220 };
        _splitTool = new ComboBox { ItemsSource = Enum.GetValues<SplitTool>(), SelectedIndex = 0, Width = 70, Margin = new Thickness(4) };
        _splitTool.SelectionChanged += (_, _) =>
        {
            _splitCanvas.ShowCursor = (SplitTool)_splitTool.SelectedItem == SplitTool.Text;
            _splitCanvas.InvalidateVisual();
        };
        var grid = new CheckBox { Content = "Cells", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4) };
        grid.Click += (_, _) => { _splitCanvas.ShowGrid = grid.IsChecked == true; _splitCanvas.InvalidateVisual(); };

        var toolbar = new WrapPanel { Margin = new Thickness(4) };
        foreach (UIElement element in new UIElement[]
        {
            _splitName,
            GameButton("New", (_, _) => SplitChange(() => _split = new SplitScreenDocument())),
            GameButton("Load", (_, _) => SplitLoad()),
            GameButton("Save", (_, _) => SplitSave()),
            GameButton("Export C", (_, _) => SplitExport()),
            GameButton("Undo", (_, _) => SplitHistory(_splitUndo, _splitRedo)),
            GameButton("Redo", (_, _) => SplitHistory(_splitRedo, _splitUndo)),
            SplitLabel("Tool"), _splitTool, grid,
            GameButton("Zoom -", (_, _) => _splitCanvas.SetZoom(_splitCanvas.Zoom - 1)),
            GameButton("Zoom +", (_, _) => _splitCanvas.SetZoom(_splitCanvas.Zoom + 1)),
            _splitStatus,
        })
        {
            toolbar.Children.Add(element);
        }

        var side = new StackPanel { Margin = new Thickness(4), Width = 240 };
        void Row(string label, UIElement element)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var text = SplitLabel(label);
            text.Width = 90;
            row.Children.Add(text);
            row.Children.Add(element);
            side.Children.Add(row);
        }

        _splitRowSlider = new Slider { Minimum = 1, Maximum = 24, IsSnapToTickEnabled = true, TickFrequency = 1, Width = 140, Value = _split.SplitRow };
        _splitRowSlider.ValueChanged += (_, _) =>
        {
            if (_splitUpdating || (int)_splitRowSlider.Value == _split.SplitRow) return;
            if (!_splitRowSlider.IsMouseCaptureWithin) SplitRemember();
            _split.SplitRow = (int)_splitRowSlider.Value;
            SplitRefresh();
        };
        _splitRowSlider.PreviewMouseLeftButtonDown += (_, _) => SplitRemember();
        Row("Split row", _splitRowSlider);

        ComboBox Choice(string label, System.Collections.IEnumerable items, Action<int> write)
        {
            var box = new ComboBox { ItemsSource = items, Width = 120 };
            box.SelectionChanged += (_, _) =>
            {
                if (_splitUpdating || box.SelectedIndex < 0) return;
                SplitChange(() => write(box.SelectedIndex));
            };
            Row(label, box);
            return box;
        }

        var colors = Enumerable.Range(0, 16).Select(c => $"{c} {SplitColorNames[c]}").ToArray();
        _topMode = Choice("Top mode", Enum.GetNames<SplitMode>(), i => _split.Top.Mode = (SplitMode)i);
        _topBorder = Choice("Top border", colors, i => _split.Top.Border = i);
        _topBackground = Choice("Top paper", colors, i => _split.Top.Background = i);
        _bottomMode = Choice("Bottom mode", Enum.GetNames<SplitMode>(), i => _split.Bottom.Mode = (SplitMode)i);
        _bottomBorder = Choice("Bottom border", colors, i => _split.Bottom.Border = i);
        _bottomBackground = Choice("Bottom paper", colors, i => _split.Bottom.Background = i);

        side.Children.Add(SplitLabel("Ink (right click picks from the picture)"));
        var swatches = new WrapPanel { Width = 224, HorizontalAlignment = HorizontalAlignment.Left };
        for (var i = 0; i < 16; i++)
        {
            var color = i;
            var swatch = new Border
            {
                Width = 24, Height = 24, Margin = new Thickness(2), BorderThickness = new Thickness(2),
                Background = new SolidColorBrush(SplitScreenCanvas.Vic(i)), ToolTip = colors[i],
            };
            swatch.MouseLeftButtonDown += (_, _) => SelectSplitColor(color);
            _splitSwatches.Add(swatch);
            swatches.Children.Add(swatch);
        }

        side.Children.Add(swatches);
        side.Children.Add(_splitProblems);
        side.Children.Add(new TextBlock
        {
            Margin = new Thickness(4), TextWrapping = TextWrapping.Wrap,
            Text = "Drag the dashed line to move the split. A hi-res cell holds two colours; a multicolour cell the paper and three more.",
        });

        _splitCanvas.PixelInput += SplitInput;
        _splitCanvas.PixelHover += (x, y) =>
            _splitStatus.Text = $"pixel {x},{y}  cell {x / 8},{y / 8}  {_split.PartAt(y / 8).Mode}";
        _splitCanvas.SplitDragStarted += SplitRemember;
        _splitCanvas.SplitDragged += row =>
        {
            if (row == _split.SplitRow) return;
            _split.SplitRow = row;
            SplitRefresh();
        };
        _splitCanvas.CharacterTyped += character =>
        {
            if ((SplitTool)_splitTool.SelectedItem != SplitTool.Text) return;
            var (column, row) = _splitCanvas.TextCursor;
            if (_split.PartAt(row).Mode != SplitMode.Text) return;
            SplitRemember();
            _split.Type(column, row, character, _splitColor);
            MoveSplitCursor(1, 0);
            SplitRefresh();
        };
        _splitCanvas.CursorKey += SplitKey;

        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Dock.Top);
        layout.Children.Add(toolbar);
        var scroll = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(scroll, Dock.Left);
        layout.Children.Add(scroll);
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _splitCanvas },
        });
        layout.PreviewKeyDown += (_, e) =>
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || e.Key is not (Key.Z or Key.Y)) return;
            if (e.Key == Key.Z) SplitHistory(_splitUndo, _splitRedo); else SplitHistory(_splitRedo, _splitUndo);
            e.Handled = true;
        };

        _splitTab = new TabItem { Header = "Split screen", Content = layout, Visibility = Visibility.Collapsed };
        WorkspaceTabs.Items.Add(_splitTab);
        SelectSplitColor(_splitColor);
        SplitRefresh();
    }

    private static readonly string[] SplitColorNames =
    [
        "black", "white", "red", "cyan", "purple", "green", "blue", "yellow",
        "orange", "brown", "light red", "dark grey", "grey", "light green", "light blue", "light grey",
    ];

    private static TextBlock SplitLabel(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };

    private void SelectSplitColor(int color)
    {
        _splitColor = color;
        for (var i = 0; i < _splitSwatches.Count; i++)
        {
            _splitSwatches[i].BorderBrush = i == color ? Brushes.OrangeRed : Brushes.Gray;
        }
    }

    private void SplitInput(int x, int y, bool first, bool eyedropper)
    {
        var part = _split.PartAt(y / 8);
        var tool = (SplitTool)_splitTool!.SelectedItem;
        if (tool == SplitTool.Text)
        {
            _splitCanvas!.TextCursor = (x / 8, y / 8);
            if (eyedropper) SelectSplitColor(_split.TextColor(x / 8, y / 8));
            _splitCanvas.InvalidateVisual();
            return;
        }

        if (eyedropper)
        {
            SelectSplitColor(part.Mode == SplitMode.Text ? _split.TextColor(x / 8, y / 8) : _split.Pixel(x, y));
            return;
        }

        if (part.Mode == SplitMode.Text)
        {
            _splitStatus!.Text = "This part is text: choose the Text tool.";
            return;
        }

        if (first) SplitRemember();
        if (tool == SplitTool.Fill)
        {
            if (first) SplitFill(x, y);
        }
        else
        {
            _split.Paint(x, y, _splitColor);
        }

        _splitCanvas!.Refresh();
        RefreshWorkspaceDirty();
    }

    /// <summary>Flood fill inside the part of the clicked pixel.</summary>
    private void SplitFill(int x, int y)
    {
        var part = _split.PartAt(y / 8);
        var width = part.Mode == SplitMode.Multicolor ? 2 : 1;
        x -= x % width;
        var from = _split.Pixel(x, y);
        if (from == _splitColor) return;
        var seen = new bool[SplitScreenDocument.Width, SplitScreenDocument.Height];
        var area = new List<(int X, int Y)>();
        var open = new Stack<(int X, int Y)>();
        open.Push((x, y));
        while (open.Count > 0)
        {
            var (px, py) = open.Pop();
            if (px < 0 || py < 0 || px >= SplitScreenDocument.Width || py >= SplitScreenDocument.Height || seen[px, py] ||
                _split.PartAt(py / 8) != part || _split.Pixel(px, py) != from) continue;
            seen[px, py] = true;
            area.Add((px, py));
            open.Push((px + width, py));
            open.Push((px - width, py));
            open.Push((px, py + 1));
            open.Push((px, py - 1));
        }

        foreach (var (px, py) in area) _split.Paint(px, py, _splitColor);
    }

    private void MoveSplitCursor(int dx, int dy)
    {
        var (column, row) = _splitCanvas!.TextCursor;
        var at = Math.Clamp(row * SplitScreenDocument.Columns + column + dx + dy * SplitScreenDocument.Columns,
            0, SplitScreenDocument.Columns * SplitScreenDocument.Rows - 1);
        _splitCanvas.TextCursor = (at % SplitScreenDocument.Columns, at / SplitScreenDocument.Columns);
        _splitCanvas.InvalidateVisual();
    }

    private void SplitKey(Key key)
    {
        if ((SplitTool)_splitTool!.SelectedItem != SplitTool.Text) return;
        switch (key)
        {
            case Key.Left: MoveSplitCursor(-1, 0); break;
            case Key.Right: MoveSplitCursor(1, 0); break;
            case Key.Up: MoveSplitCursor(0, -1); break;
            case Key.Down: MoveSplitCursor(0, 1); break;
            case Key.Return: MoveSplitCursor(-_splitCanvas!.TextCursor.Column, 1); break;
            default:
                if (key == Key.Back) MoveSplitCursor(-1, 0);
                var (column, row) = _splitCanvas!.TextCursor;
                if (_split.PartAt(row).Mode != SplitMode.Text) return;
                SplitRemember();
                _split.Type(column, row, ' ', _splitColor);
                if (key == Key.Space) MoveSplitCursor(1, 0);
                SplitRefresh();
                break;
        }
    }

    private void SplitRemember()
    {
        var state = _split.ToJson();
        if (_splitUndo.TryPeek(out var last) && last == state) return;
        _splitUndo.Push(state);
        _splitRedo.Clear();
    }

    private void SplitChange(Action change)
    {
        SplitRemember();
        change();
        SplitRefresh();
    }

    private void SplitHistory(Stack<string> from, Stack<string> to)
    {
        if (from.Count == 0) return;
        to.Push(_split.ToJson());
        _split = SplitScreenDocument.FromJson(from.Pop());
        SplitRefresh();
    }

    private void SplitRefresh()
    {
        if (_splitCanvas is null) return;
        _splitUpdating = true;
        _splitRowSlider!.Value = _split.SplitRow;
        _topMode!.SelectedIndex = (int)_split.Top.Mode;
        _bottomMode!.SelectedIndex = (int)_split.Bottom.Mode;
        _topBorder!.SelectedIndex = _split.Top.Border;
        _bottomBorder!.SelectedIndex = _split.Bottom.Border;
        _topBackground!.SelectedIndex = _split.Top.Background;
        _bottomBackground!.SelectedIndex = _split.Bottom.Background;
        _splitUpdating = false;
        _splitCanvas.Show(_split);
        _splitProblems!.Text = string.Join("\n", _split.Validate());
        RefreshWorkspaceDirty();
    }

    private string? SplitPath()
    {
        var name = GameAssetName(_splitName!.Text, "screen");
        _splitName.Text = name;
        return GameAssetPath(name + SplitScreenDocument.FileExtension, _splitStatus!);
    }

    private void SplitSave()
    {
        if (SplitPath() is not { } path) return;
        File.WriteAllText(path, _split.ToJson());
        TrackWorkspaceAsset(path, EditorIds.Split, () => _split.ToJson());
        _splitStatus!.Text = "Saved " + Path.GetFileName(path);
        RefreshProjectTree();
    }

    private void SplitLoad()
    {
        if (SplitPath() is not { } path) return;
        try { OpenSplitScreen(path); }
        catch (Exception error) when (AssetFileError(error)) { _splitStatus!.Text = error.Message; }
    }

    private void OpenSplitScreen(string path)
    {
        var document = SplitScreenDocument.FromJson(ReadWorkspaceAsset(path, EditorIds.Split));
        _split = document;
        _splitName!.Text = Path.GetFileNameWithoutExtension(path);
        _splitUndo.Clear();
        _splitRedo.Clear();
        TrackWorkspaceAsset(path, EditorIds.Split, () => _split.ToJson());
        SplitRefresh();
        if (!_readingWorkspace) ShowIdeWindow(EditorIds.Split);
        _splitStatus!.Text = "Loaded " + Path.GetFileName(path);
    }

    private void SplitExport()
    {
        if (GameAssetPath(Core.Platforms.Source.SplitScreenProject.HeaderName, _splitStatus!) is not { } fallback) return;
        try
        {
            // A split screen program takes the header in its sources; other projects get it beside the asset.
            var source = ProjectFolder is { } folder ? Path.Combine(folder, ProjectSourceFolder) : null;
            var path = source is not null && File.Exists(Path.Combine(source, Core.Platforms.Source.SplitScreenProject.InterruptFile))
                ? Path.Combine(source, Core.Platforms.Source.SplitScreenProject.HeaderName)
                : fallback;
            File.WriteAllText(path, _split.ToHeader());
            _splitStatus!.Text = "Exported " + Path.GetFileName(path);
            RefreshProjectTree();
        }
        catch (Exception error) when (AssetFileError(error))
        {
            _splitStatus!.Text = error.Message;
        }
    }
}
