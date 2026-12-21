using System.IO;
using System.Windows;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Run &gt; Clean Build Output (W2 D4).</summary>
public partial class MainWindow
{
    private void CleanBuild_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null)
        {
            StatusText.Text = "Save the project first; there is no build output to clean.";
            return;
        }

        try
        {
            var freed = MacBuildCleaner.Clean(_projectFilePath);
            RefreshProjectTree();
            StatusText.Text = freed == 0
                ? "No build output to clean."
                : $"Cleaned build output ({freed / 1024.0:0.#} KB freed). The next build compiles everything.";
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusText.Text = $"Could not clean the build output: {error.Message}";
        }
    }
}
