using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>
/// The Window drop-down of the Home ribbon: every editor and tool pane of the IDE, shown with a check mark when open.
/// Choosing an entry shows it (also when the project's default layout hid it) and brings it to the front. It shares
/// <see cref="SetEditorsVisible"/> and <see cref="ResetDockLayout"/> with the Window menu.
/// </summary>
public partial class MainWindow
{
    private IReadOnlyList<IdeWindowItem> CurrentIdeWindows() =>
        IdeWindows.For(_platform.Id, ProjectFolder is not null, AssetHardwareId, CurrentProjectKind == ProjectKind.Game);

    private void WindowRibbonButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = BuildWindowDropDown();
        menu.PlacementTarget = (UIElement)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>Builds the drop-down for the current project and platform (rebuilt on every open, so checks are current).</summary>
    internal ContextMenu BuildWindowDropDown()
    {
        var menu = new ContextMenu();
        var items = CurrentIdeWindows();
        foreach (var group in new[] { IdeWindowKind.Document, IdeWindowKind.Tool })
        {
            foreach (var window in items.Where(item => item.Kind == group))
            {
                var entry = new MenuItem
                {
                    Header = window.Title.Replace("_", "__"),
                    IsChecked = IsWindowShown(window.Id),
                    IsEnabled = window.Enabled,
                    ToolTip = window.Reason,
                    Tag = window.Id,
                };
                ToolTipService.SetShowOnDisabled(entry, true);
                var id = window.Id;
                entry.Click += (_, _) => ShowIdeWindow(id);
                menu.Items.Add(entry);
            }

            menu.Items.Add(new Separator());
        }

        var showAll = new MenuItem { Header = "Show all windows", Tag = "show-all" };
        showAll.Click += (_, _) => ShowAllWindows();
        menu.Items.Add(showAll);
        var reset = new MenuItem { Header = "Reset layout", Tag = "reset-layout" };
        reset.Click += (_, _) => ResetDockLayout();
        menu.Items.Add(reset);
        return menu;
    }

    /// <summary>Whether a window is open right now (a document in the arrangement, a pane visible).</summary>
    internal bool IsWindowShown(string id) => id switch
    {
        EditorIds.Tests => _editorLayout.Tests && WorkspaceTabs.IsShown(DockIds.Output) &&
                           ReferenceEquals(BuildPane.SelectedItem, _gameTestsTab),
        DockIds.Code or DockIds.Project or DockIds.Output or DockIds.Components or DockIds.Inspector
            or DockIds.MusicInspector or DockIds.Instruments or DockIds.Mixer => WorkspaceTabs.IsShown(id),
        _ when DockIds.AssetPanes.Contains(id) => WorkspaceTabs.IsShown(id),
        _ => _editorLayout.Has(id) && WorkspaceTabs.IsShown(id),
    };

    /// <summary>Shows a window (switching the editor on for this project if its layout hid it) and activates it.</summary>
    internal bool ShowIdeWindow(string id)
    {
        var window = CurrentIdeWindows().FirstOrDefault(item => item.Id == id);
        if (window is null || !window.Enabled)
        {
            StatusText.Text = window?.Reason ?? $"There is no window '{id}'.";
            return false;
        }

        switch (id)
        {
            case DockIds.Code:
                WorkspaceTabs.SelectedItem = CodeTab;
                break;
            case DockIds.Project:
            case DockIds.Output:
                WorkspaceTabs.ActivateTool(id);
                break;
            case DockIds.Components:
            case DockIds.Inspector:
                if (!_editorLayout.Designer)
                {
                    SetEditorsVisible([EditorIds.Designer], true);
                }

                WorkspaceTabs.ActivateTool(id);
                break;
            case DockIds.MusicInspector:
            case DockIds.Instruments:
            case DockIds.Mixer:
                // The music panes belong to the Music designer: bring the Sound document up first, then the pane.
                if (!_editorLayout.Has(EditorIds.Sound))
                {
                    SetEditorsVisible([EditorIds.Sound], true);
                }

                if (WorkspaceTabs.TabById(EditorIds.Sound) is { Visibility: Visibility.Visible } soundTab)
                {
                    WorkspaceTabs.SelectedItem = soundTab;
                }

                WorkspaceTabs.ActivateTool(id);
                break;
            case EditorIds.Tests:
                SetEditorsVisible([EditorIds.Tests], true);
                ShowGameTests();
                break;
            case var pane when DockIds.AssetPanes.Contains(pane):
                var editor = new[] { EditorIds.Mesh, EditorIds.Generator, EditorIds.Config, EditorIds.Level }.FirstOrDefault(candidate => PanelPlacement.Relevant(candidate, pane));
                if (editor is null)
                {
                    StatusText.Text = $"No editor owns the pane '{pane}'.";
                    return false;
                }

                ShowIdeWindow(editor);
                WorkspaceTabs.ActivateTool(pane);
                break;
            default:
                if (!_editorLayout.Has(id))
                {
                    SetEditorsVisible([id], true);
                }

                if (WorkspaceTabs.TabById(id) is { Visibility: Visibility.Visible } tab)
                {
                    WorkspaceTabs.SelectedItem = tab;
                }

                break;
        }

        RefreshPaneMenuChecks();
        StatusText.Text = $"Showing {window.Title}.";
        return true;
    }

    /// <summary>Window &gt; Show all windows: every editor the platform supports and every tool pane.</summary>
    internal void ShowAllWindows()
    {
        var windows = CurrentIdeWindows().Where(item => item.Enabled).ToArray();
        SetEditorsVisible(windows.Where(item => item.Kind == IdeWindowKind.Document && item.Id != DockIds.Code).Select(item => item.Id)
            .Concat(windows.Where(item => item.Id == EditorIds.Tests).Select(item => item.Id)), true);
        foreach (var pane in windows.Where(item => item.Kind == IdeWindowKind.Tool && item.Id != EditorIds.Tests))
        {
            WorkspaceTabs.SetToolVisible(pane.Id, true);
        }

        RefreshPaneMenuChecks();
        StatusText.Text = "Showing all windows.";
    }

    /// <summary>Smoke-test check: the drop-down lists every window, opens a hidden pane and hides it again.</summary>
    internal string? SelfTestWindowDropDown(string? shot)
    {
        // The test changes which editors the project shows; leave the project's preferences as they were.
        var prefsPath = ProjectFolder is { } directory ? System.IO.Path.Combine(directory, EditorPrefs.FileName) : null;
        var savedPrefs = prefsPath is not null && System.IO.File.Exists(prefsPath) ? System.IO.File.ReadAllBytes(prefsPath) : null;
        try
        {
            return RunWindowDropDownSelfTest(shot);
        }
        finally
        {
            if (prefsPath is not null)
            {
                if (savedPrefs is not null) System.IO.File.WriteAllBytes(prefsPath, savedPrefs);
                else if (System.IO.File.Exists(prefsPath)) System.IO.File.Delete(prefsPath);
                ApplyPlatformEditors();
                ResetDockLayout();
            }
        }
    }

    private string? RunWindowDropDownSelfTest(string? shot)
    {
        ResetDockLayout();
        UpdateLayout();
        var menu = BuildWindowDropDown();
        var ids = menu.Items.OfType<MenuItem>().Select(item => item.Tag as string).ToHashSet();
        foreach (var id in CurrentIdeWindows().Select(item => item.Id))
        {
            if (!ids.Contains(id))
            {
                return $"the drop-down does not list '{id}'.";
            }
        }

        MenuItem Entry(ContextMenu from, string id) => from.Items.OfType<MenuItem>().First(item => (item.Tag as string) == id);
        WorkspaceTabs.SetToolVisible(DockIds.Output, false); // games show it by default
        if (Entry(BuildWindowDropDown(), DockIds.Output).IsChecked || WorkspaceTabs.IsShown(DockIds.Output))
        {
            return "the Output pane is shown by default (the test needs it hidden).";
        }

        Entry(menu, DockIds.Output).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UpdateLayout();
        if (!WorkspaceTabs.IsShown(DockIds.Output) || !Entry(BuildWindowDropDown(), DockIds.Output).IsChecked)
        {
            return "choosing Output did not open the hidden pane.";
        }

        WorkspaceTabs.SetToolVisible(DockIds.Project, false);
        Entry(BuildWindowDropDown(), DockIds.Project).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if (!WorkspaceTabs.IsShown(DockIds.Project))
        {
            return "choosing Project did not bring the hidden pane back.";
        }

        if (ProjectFolder is not null)
        {
            // An editor the platform supports but the project's default layout hides must open from the drop-down.
            var capable = EditorLayouts.Capabilities(_platform.Id);
            var hidden = new[] { EditorIds.Data, EditorIds.Sprites, EditorIds.Tiles, EditorIds.Palette, EditorIds.Sound }
                .FirstOrDefault(id => capable.Has(id) && !_editorLayout.Has(id));
            if (hidden is not null)
            {
                Entry(BuildWindowDropDown(), hidden).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                if (!_editorLayout.Has(hidden) || !WorkspaceTabs.IsShown(hidden))
                {
                    return $"choosing '{hidden}' did not open the hidden editor.";
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(shot))
        {
            var view = BuildWindowDropDown();
            view.PlacementTarget = this;
            view.IsOpen = true;
            UpdateLayout();
            if (view.Items.Count > 0 && System.Windows.Media.VisualTreeHelper.GetChildrenCount(view) >= 0)
            {
                view.UpdateLayout();
                var size = new Size(Math.Ceiling(view.ActualWidth), Math.Ceiling(view.ActualHeight));
                if (size.Width > 0 && size.Height > 0)
                {
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                        (int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(view);
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using var stream = System.IO.File.Create(shot);
                    encoder.Save(stream);
                }
            }

            view.IsOpen = false;
        }

        ResetDockLayout();
        return null;
    }
}
