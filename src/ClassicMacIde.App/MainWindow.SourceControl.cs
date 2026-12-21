using System.IO;
using System.Windows;

namespace ClassicMacIde.App;

/// <summary>Window &gt; Source Control (W2 D6).</summary>
public partial class MainWindow
{
    private SourceControlWindow? _sourceControlWindow;

    private void SourceControl_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null)
        {
            StatusText.Text = "Open or create a project to use source control.";
            return;
        }

        if (_sourceControlWindow is { IsLoaded: true } existing)
        {
            existing.Activate();
            return;
        }

        var window = new SourceControlWindow(Path.GetDirectoryName(_projectFilePath)!) { Owner = this };
        window.Closed += (_, _) => _sourceControlWindow = null;
        _sourceControlWindow = window;
        window.Show();
    }
}
