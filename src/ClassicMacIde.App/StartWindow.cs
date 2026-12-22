using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>What the user chose in the <see cref="StartWindow"/>.</summary>
public enum StartChoice
{
    None,
    OpenProject,
    CreateProject,
}

/// <summary>
/// The start wizard shown when the IDE starts without a project: open one of the last 20 projects (or browse for one),
/// or create a new project with the New Project wizard.
/// </summary>
public sealed class StartWindow : Window
{
    private sealed record Row(RecentProjectEntry Entry, string PlatformName)
    {
        public string Name => Entry.Exists ? Entry.Name : Entry.Name + " (missing)";

        public string Platform => PlatformName;

        public string Path => Entry.Path;

        public string LastOpened => Entry.LastOpened is { } when ? when.LocalDateTime.ToString("g") : string.Empty;
    }

    private readonly List<string> _removed = [];
    private readonly ListView _list = new() { SelectionMode = SelectionMode.Single };
    private readonly Button _open = new() { Content = "Open", Width = 90, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
    private readonly CheckBox _showAtStartup = new() { Content = "Show this window at startup", VerticalAlignment = VerticalAlignment.Center };

    public StartWindow(IReadOnlyList<RecentProjectEntry> recent, bool showAtStartup)
    {
        Title = "ClassicMacStudio - Start";
        Width = 900;
        Height = 520;
        MinWidth = 640;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "Theme.Window");
        SetResourceReference(ForegroundProperty, "Theme.WindowText");
        _showAtStartup.IsChecked = showAtStartup;

        var catalog = RetroPlatformCatalog.CreateDefault();
        string PlatformName(string? id) =>
            id is null ? string.Empty : catalog.All.FirstOrDefault(platform => platform.Id == id)?.DisplayName ?? id;

        var picture = new Image { Source = AppIcon.Picture, Width = 48, Height = 48, Margin = new Thickness(0, 0, 12, 0) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 12),
            Children =
            {
                picture,
                new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = "ClassicMacStudio", FontSize = 20, FontWeight = FontWeights.SemiBold },
                        new TextBlock { Text = "Open a recent project, or create a new one.", Opacity = 0.7 },
                    },
                },
            },
        };

        var create = new Button { Content = "Create a new project...", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 0, 8), HorizontalContentAlignment = HorizontalAlignment.Left };
        create.Click += (_, _) => Finish(StartChoice.CreateProject);
        var browse = new Button { Content = "Browse for a project...", Padding = new Thickness(12, 6, 12, 6), HorizontalContentAlignment = HorizontalAlignment.Left };
        browse.Click += (_, _) => Browse();
        var left = new StackPanel { Width = 210, Margin = new Thickness(0, 0, 16, 0), Children = { create, browse } };

        var grid = new GridView();
        grid.Columns.Add(new GridViewColumn { Header = "Name", Width = 150, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Name)) });
        grid.Columns.Add(new GridViewColumn { Header = "Platform", Width = 170, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Platform)) });
        grid.Columns.Add(new GridViewColumn { Header = "Last opened", Width = 120, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.LastOpened)) });
        grid.Columns.Add(new GridViewColumn { Header = "Path", Width = 260, DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Path)) });
        _list.View = grid;
        foreach (var entry in recent)
        {
            _list.Items.Add(new Row(entry, PlatformName(entry.PlatformId)));
        }

        _list.ItemContainerStyle = CreateRowStyle();
        _list.SelectionChanged += (_, _) => _open.IsEnabled = SelectedOpenable() is not null;
        _list.MouseDoubleClick += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(_list, source) is ListViewItem)
            {
                OpenSelected();
            }
        };
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { OpenSelected(); e.Handled = true; }
            else if (e.Key == Key.Delete) { RemoveSelected(); e.Handled = true; }
        };
        var remove = new MenuItem { Header = "Remove from list" };
        remove.Click += (_, _) => RemoveSelected();
        var removeMissing = new MenuItem { Header = "Remove all missing projects" };
        removeMissing.Click += (_, _) => RemoveMissing();
        _list.ContextMenu = new ContextMenu { Items = { remove, removeMissing } };
        var recentTitle = new TextBlock { Text = recent.Count == 0 ? "Recent projects (none yet)" : $"Recent projects ({recent.Count})", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
        var right = new DockPanel();
        DockPanel.SetDock(recentTitle, Dock.Top);
        right.Children.Add(recentTitle);
        right.Children.Add(_list);

        var cancel = new Button { Content = "Close", IsCancel = true, Width = 90 };
        _open.IsEnabled = false;
        _open.Click += (_, _) => OpenSelected();
        var buttons = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var buttonRow = new StackPanel { Orientation = Orientation.Horizontal, Children = { _open, cancel } };
        DockPanel.SetDock(buttonRow, Dock.Right);
        buttons.Children.Add(buttonRow);
        buttons.Children.Add(_showAtStartup);

        var body = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        body.Children.Add(left);
        body.Children.Add(right);
        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(buttons);
        root.Children.Add(body);
        Content = root;
        Loaded += (_, _) => { if (_list.Items.Count > 0) { _list.SelectedIndex = FirstOpenableIndex(); _list.Focus(); } };
    }

    /// <summary>Gets what the user chose.</summary>
    public StartChoice Choice { get; private set; }

    /// <summary>Gets the project to open when <see cref="Choice"/> is <see cref="StartChoice.OpenProject"/>.</summary>
    public string? ProjectPath { get; private set; }

    /// <summary>Gets whether the window should appear at the next start.</summary>
    public bool ShowAtStartup => _showAtStartup.IsChecked == true;

    /// <summary>Gets the paths the user removed from the list.</summary>
    public IReadOnlyList<string> RemovedPaths => _removed;

    /// <summary>Gets the number of rows (for the smoke test).</summary>
    public int RecentCount => _list.Items.Count;

    private static Style CreateRowStyle()
    {
        var style = new Style(typeof(ListViewItem));
        style.Setters.Add(new Setter(ToolTipProperty, new System.Windows.Data.Binding(nameof(Row.Path))));
        var missing = new DataTrigger { Binding = new System.Windows.Data.Binding("Entry.Exists"), Value = false };
        missing.Setters.Add(new Setter(ForegroundProperty, SystemColors.GrayTextBrush));
        missing.Setters.Add(new Setter(FontStyleProperty, FontStyles.Italic));
        style.Triggers.Add(missing);
        return style;
    }

    private int FirstOpenableIndex()
    {
        for (var i = 0; i < _list.Items.Count; i++)
        {
            if (((Row)_list.Items[i]!).Entry.Exists) return i;
        }

        return 0;
    }

    private string? SelectedOpenable() =>
        _list.SelectedItem is Row { Entry.Exists: true } row ? row.Entry.Path : null;

    private void OpenSelected()
    {
        if (SelectedOpenable() is { } path)
        {
            ProjectPath = path;
            Finish(StartChoice.OpenProject);
        }
    }

    private void RemoveSelected()
    {
        if (_list.SelectedItem is Row row)
        {
            _removed.Add(row.Entry.Path);
            _list.Items.Remove(row);
        }
    }

    private void RemoveMissing()
    {
        foreach (var row in _list.Items.OfType<Row>().Where(row => !row.Entry.Exists).ToArray())
        {
            _removed.Add(row.Entry.Path);
            _list.Items.Remove(row);
        }
    }

    private void Browse()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "ClassicMacStudio Project (*.cmideproj;*.x86gui)|*.cmideproj;*.x86gui",
            Title = "Open a ClassicMacStudio project",
        };
        if (dialog.ShowDialog(this) == true)
        {
            ProjectPath = dialog.FileName;
            Finish(StartChoice.OpenProject);
        }
    }

    private void Finish(StartChoice choice)
    {
        Choice = choice;
        DialogResult = true;
    }
}
