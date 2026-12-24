using System.IO;
using System.Windows;
using ClassicMacIde.Core.Platforms.Dos;

namespace ClassicMacIde.App;

/// <summary>Run menu: the opt-in "Extended PC" package (PicoMEM and EMS API) of a DOS project.</summary>
public partial class MainWindow
{
    private void UpdateExtendedPcMenu(string? platformId)
    {
        var shown = platformId == DosRetroPlatform.PlatformId;
        ExtendedPcMenuItem.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        ExtendedPcMenuItem.IsChecked = shown && DosExtendedPackage.IsEnabled(Path.GetDirectoryName(_projectFilePath!)!);
    }

    private void ExtendedPcMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null) return;
        var directory = Path.GetDirectoryName(_projectFilePath)!;
        try
        {
            if (ExtendedPcMenuItem.IsChecked)
            {
                DosExtendedPackage.Enable(directory);
                AppendBuildOutput("Extended PC support added: #include \"xpc.h\" in your code (see the extended folder).");
            }
            else
            {
                var modified = DosExtendedPackage.ModifiedFiles(directory);
                if (modified.Count > 0 && MessageBox.Show(this,
                        "These files were changed and will be deleted:\n\n" + string.Join('\n', modified) + "\n\nRemove Extended PC support?",
                        "Extended PC support", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                {
                    ExtendedPcMenuItem.IsChecked = true;
                    return;
                }

                DosExtendedPackage.Disable(directory);
                AppendBuildOutput("Extended PC support removed. Code that includes xpc.h no longer builds.");
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, error.Message, "Extended PC support", MessageBoxButton.OK, MessageBoxImage.Error);
            ExtendedPcMenuItem.IsChecked = DosExtendedPackage.IsEnabled(directory);
        }

        RefreshProjectTree();
    }
}
