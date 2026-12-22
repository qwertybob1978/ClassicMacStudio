using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ClassicMacIde.App;

/// <summary>Smoke-test check: every surface follows a runtime theme switch.</summary>
public partial class MainWindow
{
    private static double Luminance(Color c) => ((0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B)) / 255.0;

    private static Color? SolidOf(Brush? brush) => (brush as SolidColorBrush)?.Color is { A: > 200 } color ? color : null;

    /// <summary>Chrome surfaces (panels, borders, controls) whose background contradicts the active theme.</summary>
    private static void FindStaleSurfaces(DependencyObject root, bool dark, string where, List<string> found)
    {
        if (root is FrameworkElement { Tag: "art" })
        {
            return;
        }

        if (root is FrameworkElement { ActualWidth: > 60, ActualHeight: > 14 } element
            && root is Panel or Border or Control && root is not ScrollBar && root is not ProgressBar
            && !(root is Control and not (TextBox or ComboBox or ListBox or DataGrid or TabControl or ListView or TreeView or Button or GroupBox)))
        {
            var brush = root switch
            {
                Panel panel => panel.Background,
                Border border => border.Background,
                Control control => control.Background,
                _ => null,
            };
            if (SolidOf(brush) is { } color)
            {
                var luminance = Luminance(color);
                if (dark ? luminance > 0.75 : luminance < 0.25)
                {
                    found.Add($"{where}: {root.GetType().Name} {element.Name} #{color.R:X2}{color.G:X2}{color.B:X2}");
                }
            }
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            FindStaleSurfaces(VisualTreeHelper.GetChild(root, index), dark, where, found);
        }
    }

    internal string? SelfTestTheme(string? lightShot, string? darkShot)
    {
        var original = ThemeManager.Current;
        var originalPlatform = _platform;
        var originalTab = WorkspaceTabs.SelectedItem;
        _editorsShowAll = true;
        try
        {
            ApplyPlatform(DesignerPlatforms.For("c64"));
            foreach (var (id, shot) in new[] { ("dark", darkShot), ("light", lightShot), ("dark", null) })
            {
                var theme = IdeThemeCatalog.Find(_themes, id);
                var dark = theme.IsDark;
                SelectThemeById(id);
                UpdateLayout();
                Application.Current.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => { });
                if (ThemeManager.Current.Id != id)
                {
                    return $"{id}: ThemeManager did not switch.";
                }

                if (dark != (DockHost.Theme is AvalonDock.Themes.Vs2013DarkTheme))
                {
                    return $"{id}: the docking manager kept the wrong theme.";
                }

                if (SolidOf(Background) != ((SolidColorBrush)Application.Current.Resources["Theme.Window"]).Color)
                {
                    return $"{id}: the window background does not follow the theme.";
                }

                if (SolidOf(CodeEditor.Background) != ((SolidColorBrush)Application.Current.Resources["Theme.EditorBackground"]).Color)
                {
                    return $"{id}: the code editor background does not follow the theme.";
                }

                if (SolidOf(StatusText.Foreground) is { } statusColor && (Luminance(statusColor) > 0.5) != dark)
                {
                    return $"{id}: the status text is unreadable on the theme.";
                }

                var stale = new List<string>();
                foreach (var tab in WorkspaceTabs.Items.Where(item => item.Visibility == Visibility.Visible).ToList())
                {
                    WorkspaceTabs.SelectedItem = tab;
                    UpdateLayout();
                    Application.Current.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => { });
                    if (tab.Content is DependencyObject content)
                    {
                        FindStaleSurfaces(content, dark, $"{tab.Header}", stale);
                    }
                }

                FindStaleSurfaces(this, dark, "window", stale);
                if (stale.Count > 0)
                {
                    return $"{id}: stale surfaces: " + string.Join("; ", stale.Distinct().Take(12));
                }

                foreach (var secondary in new Window[] { new ToolOptionsWindow(new Dictionary<string, string>(), null), new HelpWindow() })
                {
                    secondary.WindowStartupLocation = WindowStartupLocation.Manual;
                    secondary.Left = -32000;
                    secondary.ShowInTaskbar = false;
                    secondary.Show();
                    secondary.UpdateLayout();
                    var windowColor = SolidOf(secondary.Background);
                    var secondaryStale = new List<string>();
                    FindStaleSurfaces(secondary, dark, secondary.GetType().Name, secondaryStale);
                    secondary.Close();
                    if (windowColor is not { } c || (Luminance(c) < 0.5) != dark)
                    {
                        return $"{id}: {secondary.GetType().Name} does not follow the theme background.";
                    }

                    if (secondaryStale.Count > 0)
                    {
                        return $"{id}: stale surfaces: " + string.Join("; ", secondaryStale.Take(8));
                    }
                }

                if (shot is not null)
                {
                    WorkspaceTabs.SelectedItem = originalTab;
                    UpdateLayout();
                    SmokeTest.SaveScreenshot(this, shot);
                }
            }

            return null;
        }
        finally
        {
            _editorsShowAll = false;
            SelectTheme(original);
            ApplyPlatform(originalPlatform);
            WorkspaceTabs.SelectedItem = originalTab;
        }
    }
}
