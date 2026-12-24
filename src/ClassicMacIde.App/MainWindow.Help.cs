using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core.Help;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>Help window and F1 context help.</summary>
public partial class MainWindow
{
    private HelpWindow? _helpWindow;

    /// <summary>Opens the help (or brings it to the front) on a topic; null opens the user manual.</summary>
    internal HelpWindow OpenHelp(string? topicId)
    {
        if (_helpWindow is { IsLoaded: true } open)
        {
            if (topicId is not null)
            {
                open.ShowTopic(topicId);
            }

            open.Activate();
            return open;
        }

        _helpWindow = new HelpWindow(topicId) { Owner = this };
        _helpWindow.Closed += (_, _) => _helpWindow = null;
        _helpWindow.Show();
        return _helpWindow;
    }

    /// <summary>The topic of the pane that has the keyboard focus, else of the selected editor.</summary>
    internal string? ContextHelpTopic()
    {
        var panes = new (FrameworkElement Pane, string Id)[]
        {
            (ToolboxPane, DockIds.Project),
            (ComponentsPane, DockIds.Components),
            (InspectorPane, DockIds.Inspector),
            (BuildPane, DockIds.Output),
        };
        for (var element = Keyboard.FocusedElement as DependencyObject; element is not null; element = Parent(element))
        {
            if (element is GameTestPane)
            {
                return HelpIndex.EditorTopics[EditorIds.Tests];
            }

            foreach (var (pane, id) in panes)
            {
                if (ReferenceEquals(element, pane))
                {
                    return HelpIndex.EditorTopics[id];
                }
            }
        }

        if (BasicHelpTopic() is { } keyword)
        {
            return keyword;
        }

        var editor = DockWorkspace.EditorIdOf(WorkspaceTabs.SelectedItem?.Header as string);
        return editor is not null && HelpIndex.EditorTopics.TryGetValue(editor, out var topic) ? topic : null;
    }

    private static DependencyObject? Parent(DependencyObject element) =>
        element is Visual or System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element)
            : LogicalTreeHelper.GetParent(element);

    private void ContextHelp_Executed() => OpenHelp(ContextHelpTopic());

    /// <summary>Smoke-test check: the help opens on every editor topic, searches, follows links and F1 finds the editor topic.</summary>
    internal string? SelfTestHelp(string? shot)
    {
        var window = new HelpWindow("user-manual/sprites")
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000,
            Top = -32000,
            ShowInTaskbar = false,
        };
        try
        {
            window.Show();
            window.UpdateLayout();
            foreach (var id in HelpIndex.EditorTopics.Values)
            {
                window.ShowTopic(id);
                if (window.CurrentTopicId != id || window.Viewer.Document is null || window.Viewer.Document.Blocks.Count < 2)
                {
                    return $"help topic '{id}' did not render.";
                }
            }

            window.SearchBox.Text = "palette";
            window.UpdateLayout();
            if (window.Contents.Items.Count == 0 || window.Contents.Items[0] is not System.Windows.Controls.TreeViewItem { Tag: string })
            {
                return "help search found nothing for 'palette'.";
            }

            window.SearchBox.Text = string.Empty;
            window.ShowTopic("user-manual/charset");
            window.ShowTopic("user-manual/rules");
            window.BackButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            if (window.CurrentTopicId != "user-manual/charset")
            {
                return "help Back did not return to the previous topic.";
            }

            var saved = WorkspaceTabs.SelectedItem;
            var tab = WorkspaceTabs.Items.FirstOrDefault(item => item.Visibility == Visibility.Visible && DockWorkspace.EditorIdOf(item.Header as string) is not null);
            if (tab is not null)
            {
                WorkspaceTabs.SelectedItem = tab;
                var expected = HelpIndex.EditorTopics[DockWorkspace.EditorIdOf(tab.Header as string)!];
                if (ContextHelpTopic() != expected)
                {
                    return $"F1 on '{tab.Header}' would open '{ContextHelpTopic()}', expected '{expected}'.";
                }

                WorkspaceTabs.SelectedItem = saved;
            }

            window.ShowTopic("user-manual/widget-designer");
            window.UpdateLayout();
            if (shot is not null)
            {
                window.Left = 40;
                window.Top = 40;
                window.UpdateLayout();
                SmokeTest.SaveScreenshot(window, shot);
            }

            return null;
        }
        finally
        {
            window.Close();
        }
    }
}
