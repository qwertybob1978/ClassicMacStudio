using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>Pane visibility and layout.</summary>
public partial class MainWindow
{
    private void ToolboxPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        SetToolboxPaneVisible(ToolboxPaneMenuItem.IsChecked);

    private void InspectorPaneMenuItem_Click(object sender, RoutedEventArgs e) =>
        SetInspectorPaneVisible(InspectorPaneMenuItem.IsChecked);

    private void BuildOutputMenuItem_Click(object sender, RoutedEventArgs e) =>
        SetBuildOutputVisible(BuildOutputMenuItem.IsChecked);

    private void RestoreDefaultLayout_Click(object sender, RoutedEventArgs e)
    {
        SetToolboxPaneVisible(true);
        SetInspectorPaneVisible(true);
        SetBuildOutputVisible(false);
    }

    private void SetToolboxPaneVisible(bool visible)
    {
        ToolboxPaneMenuItem.IsChecked = visible;
        ToolboxPane.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        ToolboxColumn.Width = visible ? new GridLength(205) : new GridLength(0);
    }

    private void SetInspectorPaneVisible(bool visible)
    {
        InspectorPaneMenuItem.IsChecked = visible;
        InspectorPane.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        InspectorColumn.Width = visible ? new GridLength(240) : new GridLength(0);
    }

    private void SetBuildOutputVisible(bool visible)
    {
        BuildOutputMenuItem.IsChecked = visible;
        BuildOutput.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }
}
