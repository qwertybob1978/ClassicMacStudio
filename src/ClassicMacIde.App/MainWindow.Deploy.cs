using System.IO;
using System.Windows;
using ClassicMacIde.Core;
using Microsoft.Win32;

namespace ClassicMacIde.App;

/// <summary>Run &gt; Deploy to Disk Image: copy the last build into an HFS image (W2 D8).</summary>
public partial class MainWindow
{
    private async void DeployImage_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null)
        {
            StatusText.Text = "Save and build the project first.";
            return;
        }

        var bin = HfsImageDeployer.FindMacBinary(MacBuildCleaner.BuildDirectoryFor(_projectFilePath)) ??
            HfsImageDeployer.FindMacBinary(Path.Combine(Path.GetDirectoryName(_projectFilePath)!, ".build"));
        if (bin is null)
        {
            StatusText.Text = "There is no build to deploy. Use Build & Run first.";
            return;
        }

        var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "HFS disk images (*.dsk;*.hda;*.img)|*.dsk;*.hda;*.img|All files (*.*)|*.*",
            Title = "Choose the disk image to copy the application into",
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var answer = MessageBox.Show(
            this,
            $"Copy {Path.GetFileName(bin)} into the root folder of{Environment.NewLine}{dialog.FileName}?" +
            $"{Environment.NewLine}{Environment.NewLine}The image is modified in place. A file with the same " +
            "name on the image is replaced. Close any emulator that has the image open first.",
            "Deploy to disk image",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);
        if (answer != MessageBoxResult.OK)
        {
            return;
        }

        StatusText.Text = "Copying into the disk image...";
        DeployImageMenuItem.IsEnabled = false;
        try
        {
            await HfsImageDeployer.DeployAsync(dialog.FileName, bin);
            var files = await HfsImageDeployer.ListAsync(dialog.FileName);
            StatusText.Text =
                $"Copied {Path.GetFileNameWithoutExtension(bin)} into {Path.GetFileName(dialog.FileName)} " +
                $"({files.Count} item{(files.Count == 1 ? string.Empty : "s")} in the root folder).";
        }
        catch (Exception error) when (
            error is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            StatusText.Text = $"Deploy failed: {error.Message}";
        }
        finally
        {
            DeployImageMenuItem.IsEnabled = true;
        }
    }
}
