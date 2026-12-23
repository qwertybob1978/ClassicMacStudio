using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>The AvalonDock shell: default arrangement per project kind, remembered layouts, Window &gt; Layout.</summary>
public partial class MainWindow
{
    private readonly DockWorkspace WorkspaceTabs = new();
    private readonly DockLayoutStore _layoutStore = new(DockLayoutStore.DefaultFolder());
    private string? _dockKey;
    private string? _dockFolder;
    private string _dockKind = nameof(ProjectKind.Application);
    private string _dockBaseline = "";
    private bool _dockDesigner;

    /// <summary>Moves the staged controls into the docking manager; called once, right after InitializeComponent.</summary>
    private void InitializeDock()
    {
        WorkspaceTabs.Attach(DockHost);
        foreach (var tab in new[] { DesignerTab, CodeTab, FlowTab })
        {
            DockStaging.Children.Remove(tab);
            WorkspaceTabs.Items.Add(tab);
        }

        BuildPane.Visibility = Visibility.Visible;
        foreach (var (id, title, pane) in new (string, string, UIElement)[]
        {
            (DockIds.Project, "Project", ToolboxPane),
            (DockIds.Components, "Components", ComponentsPane),
            (DockIds.Inspector, "Inspector", InspectorPane),
            (DockIds.Output, "Output", BuildPane),
        })
        {
            DockStaging.Children.Remove(pane);
            WorkspaceTabs.RegisterTool(id, title, pane);
        }

        WorkspaceTabs.ToolVisibilityChanged += (_, _) => RefreshPaneMenuChecks();
        WorkspaceTabs.SelectionChanged += (_, _) =>
        {
            EnforceToolRules(force: false);
            if (WorkspaceTabs.SelectedId == EditorIds.Level) RefreshLevelEntities();
            RefreshWorkspaceDirty();
        };
        ThemeManager.ThemeChanged += (_, _) => ApplyDockTheme();
        ApplyDockTheme();
        WorkspaceTabs.Reset(DockLayouts.DefaultPlan(ProjectKind.Application, _editorLayout));
        _dockBaseline = WorkspaceTabs.Serialize();
    }

    private void ApplyDockTheme() =>
        DockHost.Theme = ThemeManager.Current.IsDark
            ? new AvalonDock.Themes.Vs2013DarkTheme()
            : new AvalonDock.Themes.Vs2013LightTheme();

    internal void SelectThemeById(string id) => SelectTheme(IdeThemeCatalog.Find(_themes, id));

    private ProjectKind CurrentProjectKind =>
        ProjectFolder is { } folder ? EditorLayouts.KindOf(folder, ProjectSourceFolder) : ProjectKind.Application;

    /// <summary>
    /// Called after every editor layout change. A new project, platform or game profile gets its remembered layout (or
    /// the default of its kind); otherwise the open arrangement is only brought in line with the editor layout.
    /// </summary>
    private void ApplyDockLayout()
    {
        if (!WorkspaceTabs.IsAttached)
        {
            return;
        }

        var kind = CurrentProjectKind;
        var profile = ProjectFolder is { } folder ? GameProfile.Detect(folder, ProjectSourceFolder)?.Id : null;
        var key = $"{(_editorsShowAll ? "*" : ProjectFolder)}|{_platform.Id}|{kind}|{profile}";
        if (key != _dockKey)
        {
            SaveProjectDockLayout();
            _dockKey = key;
            _dockKind = kind.ToString();
            _dockFolder = _editorsShowAll ? null : ProjectFolder;
            WorkspaceTabs.Reset(DockLayouts.DefaultPlan(kind, _editorLayout));
            WorkspaceTabs.SyncAll();
            if (_dockFolder is { } directory && ProjectDockLayout.Load(directory) is { IsCurrent: true } saved)
            {
                WorkspaceTabs.Deserialize(saved.Xml);
            }

            PaletteTabs.SelectedIndex = kind == ProjectKind.Game ? 3 : 2; // Project files for a game, the component tree for a form
            _dockDesigner = _editorLayout.Designer;
            EnforceToolRules(force: true);
            _dockBaseline = WorkspaceTabs.Serialize();
        }
        else
        {
            WorkspaceTabs.SyncAll();
            EnforceToolRules(force: false);
        }

        RefreshPaneMenuChecks();
    }

    /// <summary>
    /// Side panes follow the editor in front (<see cref="PanelPlacement.Relevant"/>): Components and Inspector with the
    /// widget designer, the Music panes with Sound; panes opened from the Window menu stay (see
    /// <see cref="DockWorkspace.ApplyRelevance"/>).
    /// </summary>
    private void EnforceToolRules(bool force)
    {
        WorkspaceTabs.ApplyRelevance(WorkspaceTabs.SelectedId, force);
        _dockDesigner = _editorLayout.Designer;
        ApplyMusicDesignerState(force: true);
    }

    /// <summary>Writes the layout beside the project's editor preferences when the user changed it.</summary>
    private void SaveProjectDockLayout()
    {
        if (_dockFolder is not { } directory || _editorsShowAll || !Directory.Exists(directory) || !WorkspaceTabs.IsAttached)
        {
            return;
        }

        try
        {
            var xml = WorkspaceTabs.Serialize();
            if (xml.Length > 0 && DockWorkspace.Fingerprint(xml) != DockWorkspace.Fingerprint(_dockBaseline))
            {
                ProjectDockLayout.Save(directory, new DockLayoutFile("project", _dockKind, xml, DockLayouts.LayoutVersion));
                _dockBaseline = xml;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Could not remember the layout: " + error.Message;
        }
    }

    private void RefreshPaneMenuChecks()
    {
        ToolboxPaneMenuItem.IsChecked = WorkspaceTabs.IsShown(DockIds.Project);
        ComponentsPaneMenuItem.IsChecked = WorkspaceTabs.IsShown(DockIds.Components);
        InspectorPaneMenuItem.IsChecked = WorkspaceTabs.IsShown(DockIds.Inspector);
        BuildOutputMenuItem.IsChecked = WorkspaceTabs.IsShown(DockIds.Output);
        RefreshMusicPaneMenu();
    }

    private void RestoreDefaultLayout_Click(object sender, RoutedEventArgs e) => ResetDockLayout();

    /// <summary>Window &gt; Layout &gt; Reset to default: forgets the project's remembered layout and rebuilds the default.</summary>
    internal void ResetDockLayout()
    {
        if (ProjectFolder is { } folder)
        {
            try
            {
                ProjectDockLayout.Delete(folder);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                StatusText.Text = "Could not delete the remembered layout: " + error.Message;
            }
        }

        _dockFolder = null; // do not write the arrangement being discarded
        _dockKey = null;
        ApplyDockLayout();
        _dockFolder = ProjectFolder;
        StatusText.Text = "Layout reset to the default.";
    }

    private void LayoutMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, LayoutMenuItem))
        {
            return;
        }

        LoadLayoutMenuItem.Items.Clear();
        DeleteLayoutMenuItem.Items.Clear();
        var names = _layoutStore.List();
        foreach (var name in names)
        {
            var load = new MenuItem { Header = name.Replace("_", "__") };
            var captured = name;
            load.Click += (_, _) => LoadNamedLayout(captured);
            LoadLayoutMenuItem.Items.Add(load);
            var delete = new MenuItem { Header = name.Replace("_", "__") };
            delete.Click += (_, _) =>
            {
                _layoutStore.Delete(captured);
                StatusText.Text = $"Deleted layout '{captured}'.";
            };
            DeleteLayoutMenuItem.Items.Add(delete);
        }

        LoadLayoutMenuItem.IsEnabled = names.Count > 0;
        DeleteLayoutMenuItem.IsEnabled = names.Count > 0;
    }

    private void SaveLayoutAs_Click(object sender, RoutedEventArgs e)
    {
        var name = PromptForText("Save layout as", "Layout name:", "My layout");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        SaveNamedLayout(name);
    }

    internal void SaveNamedLayout(string name)
    {
        try
        {
            _layoutStore.Save(name, CurrentProjectKind.ToString(), WorkspaceTabs.Serialize());
            StatusText.Text = $"Saved layout '{name.Trim()}' in {_layoutStore.Folder}.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Could not save the layout: " + error.Message;
        }
    }

    internal bool LoadNamedLayout(string name)
    {
        var file = _layoutStore.Load(name);
        if (file is null || !WorkspaceTabs.Deserialize(file.Xml))
        {
            StatusText.Text = $"Layout '{name}' could not be loaded.";
            return false;
        }

        EnforceToolRules(force: true);
        RefreshPaneMenuChecks();
        StatusText.Text = $"Loaded layout '{name}'.";
        return true;
    }

    private string? PromptForText(string title, string label, string initial)
    {
        var box = new TextBox { Text = initial, MinWidth = 260, Margin = new Thickness(0, 6, 0, 12) };
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 72, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 72 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = label });
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        var dialog = new Window
        {
            Title = title,
            Content = panel,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ShowInTaskbar = false,
        };
        dialog.SetResourceReference(BackgroundProperty, "Theme.Window");
        dialog.SetResourceReference(ForegroundProperty, "Theme.WindowText");
        ok.Click += (_, _) => dialog.DialogResult = true;
        dialog.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return dialog.ShowDialog() == true ? box.Text : null;
    }

    // --- pane toggles of the Window menu -------------------------------------------------------------------------

    private void ToolboxPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        WorkspaceTabs.SetToolVisible(DockIds.Project, ToolboxPaneMenuItem.IsChecked, byUser: true);

    private void ComponentsPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        WorkspaceTabs.SetToolVisible(DockIds.Components, ComponentsPaneMenuItem.IsChecked, byUser: true);

    private void InspectorPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        WorkspaceTabs.SetToolVisible(DockIds.Inspector, InspectorPaneMenuItem.IsChecked, byUser: true);

    private void BuildOutputMenuItem_Click(object sender, RoutedEventArgs e) =>
        SetBuildOutputVisible(BuildOutputMenuItem.IsChecked);

    private void SetBuildOutputVisible(bool visible)
    {
        WorkspaceTabs.SetToolVisible(DockIds.Output, visible);
        BuildOutputMenuItem.IsChecked = visible;
    }

    /// <summary>
    /// Smoke-test and screenshot helper: selects an editor by title (for CLASSICSTUDIO_SMOKE_TAB). The editor is
    /// shown first when the project's layout hides it.
    /// </summary>
    internal bool SelectEditorByName(string name)
    {
        var tab = WorkspaceTabs.Items.FirstOrDefault(item =>
            string.Equals(item.Header as string, name, StringComparison.OrdinalIgnoreCase));
        if (tab is null)
        {
            return false;
        }

        if (tab.Visibility != Visibility.Visible)
        {
            return false;
        }

        WorkspaceTabs.SelectedItem = tab;
        return true;
    }

    /// <summary>Smoke-test check: reset, drag-like changes, save, load and reset again leave the arrangement consistent.</summary>
    internal string? SelfTestDockLayout()
    {
        ResetDockLayout();
        UpdateLayout();
        var baseline = WorkspaceTabs.Serialize();
        if (!WorkspaceTabs.IsShown(DockIds.Project))
        {
            return "the Project pane is not shown by default.";
        }

        var front = WorkspaceTabs.SelectedId;
        foreach (var pane in PanelPlacement.Panes.Where(pane => !PanelPlacement.AlwaysVisible.Contains(pane.Id)))
        {
            var expectedShown = PanelPlacement.Relevant(front, pane.Id) && (_editorLayout.Designer || !PanelPlacement.Relevant(EditorIds.Designer, pane.Id));
            if (WorkspaceTabs.IsShown(pane.Id) != expectedShown)
            {
                return $"the {pane.Title} pane does not follow the front editor ({front}).";
            }
        }

        foreach (var tab in WorkspaceTabs.Items)
        {
            var expected = tab.Visibility == Visibility.Visible;
            var id = EditorTabId(tab);
            if (WorkspaceTabs.IsShown(id) != expected)
            {
                return $"the {tab.Header} document does not follow its editor visibility.";
            }
        }

        // "Drag": hide a pane and show the output, then save under a name.
        SetBuildOutputVisible(true);
        WorkspaceTabs.SetToolVisible(DockIds.Project, false);
        if (WorkspaceTabs.IsShown(DockIds.Project) || !WorkspaceTabs.IsShown(DockIds.Output))
        {
            return "panes could not be shown and hidden.";
        }

        var name = "selftest-layout";
        SaveNamedLayout(name);
        ResetDockLayout();
        if (Difference(baseline, WorkspaceTabs.Serialize()) is { } difference)
        {
            return "reset did not restore the default arrangement: " + difference;
        }

        if (!LoadNamedLayout(name) || WorkspaceTabs.IsShown(DockIds.Project) || !WorkspaceTabs.IsShown(DockIds.Output))
        {
            return "the saved layout did not load back.";
        }

        _layoutStore.Delete(name);

        // The project remembers what the user changed and comes back with it.
        if (ProjectFolder is { } folder)
        {
            WorkspaceTabs.SetToolVisible(DockIds.Project, false);
            SaveProjectDockLayout();
            if (!File.Exists(Path.Combine(folder, ProjectDockLayout.FileName)))
            {
                return "the changed layout was not remembered beside the project.";
            }

            _dockKey = null;
            ApplyDockLayout();
            if (WorkspaceTabs.IsShown(DockIds.Project))
            {
                return "the remembered layout was not restored when the project came back.";
            }
        }

        ResetDockLayout();
        if (ProjectFolder is { } cleaned && File.Exists(Path.Combine(cleaned, ProjectDockLayout.FileName)))
        {
            return "reset left the remembered layout behind.";
        }

        return Difference(baseline, WorkspaceTabs.Serialize()) is { } last
            ? "the default arrangement changed after a load: " + last
            : null;
    }

    private static string? Difference(string expected, string actual)
    {
        expected = DockWorkspace.Fingerprint(expected);
        actual = DockWorkspace.Fingerprint(actual);
        if (expected == actual)
        {
            return null;
        }

        var at = 0;
        while (at < expected.Length && at < actual.Length && expected[at] == actual[at])
        {
            at++;
        }

        string Around(string text) => text.Substring(Math.Max(0, at - 60), Math.Min(160, text.Length - Math.Max(0, at - 60)));
        return $"at {at}: expected ...{Around(expected)}... got ...{Around(actual)}...";
    }

    private static string EditorTabId(TabItem tab) => (tab.Header as string) switch
    {
        "Map strategy" => EditorIds.Hex,
        "Scenes" => EditorIds.Scene,
        "Generator" => EditorIds.Generator,
        "Config" => EditorIds.Config,
        { } header => header.ToLowerInvariant(),
        _ => "",
    };
}
