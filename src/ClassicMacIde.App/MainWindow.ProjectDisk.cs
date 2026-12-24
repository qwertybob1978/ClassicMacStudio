using System.IO;
using System.Windows;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Toolchains;
using Microsoft.Win32;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private void SaveDiskImage_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is not { } projectPath ||
            ProjectDiskImage.FindBuild(projectPath, _platform.Id) is not { } compiled)
        {
            StatusText.Text = "Build the project before saving a disk image.";
            return;
        }

        try
        {
            if (SelectFloppyFormat(projectPath) is not { } format) return;
            var image = ProjectDiskImage.Create(_platform.Id, compiled, format.Medium, format.Label);
            var extension = image.Medium.Extension;
            var dialog = new SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = extension,
                FileName = Path.GetFileNameWithoutExtension(projectPath),
                Filter = $"{image.Medium.Name} (*{extension})|*{extension}",
                InitialDirectory = Path.GetDirectoryName(compiled),
                Title = "Save Compiled Project to Disk Image",
            };
            if (dialog.ShowDialog(this) == true)
            {
                image.Save(dialog.FileName);
                StatusText.Text = $"Saved {Path.GetFileName(dialog.FileName)}.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            StatusText.Text = $"Could not save disk image: {error.Message}";
        }
    }

    private void UpdateDiskExportAvailability()
    {
        var supported = _projectFilePath is not null && ProjectDiskImage.ForPlatform(_platform.Id) is not null;
        var canExport = supported && ProjectDiskImage.FindBuild(_projectFilePath!, _platform.Id) is not null;
        SaveDiskImageButton.Visibility = SaveDiskImageMenuItem.Visibility =
            WriteDiskButton.Visibility = WriteDiskMenuItem.Visibility = supported ? Visibility.Visible : Visibility.Collapsed;
        SaveDiskImageButton.IsEnabled = SaveDiskImageMenuItem.IsEnabled =
            WriteDiskButton.IsEnabled = WriteDiskMenuItem.IsEnabled = canExport;
        SaveDiskImageButton.ToolTip = canExport ? "Save the compiled program in a disk image." : "Build the project first.";
        WriteDiskButton.ToolTip = canExport ? "Write the compiled program to a physical floppy." : "Build the project first.";
    }

    private void WriteDisk_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is not { } projectPath ||
            ProjectDiskImage.FindBuild(projectPath, _platform.Id) is not { } compiled)
        {
            StatusText.Text = "Build the project before writing a floppy.";
            return;
        }

        try
        {
            if (SelectFloppyFormat(projectPath) is not { } format) return;
            var image = ProjectDiskImage.Create(_platform.Id, compiled, format.Medium, format.Label);
            var builtAt = File.GetLastWriteTimeUtc(compiled);
            var root = Path.GetDirectoryName(projectPath)!;
            var stale = _projectDirty || _codeFileDirty || HasWorkspaceChanges() ||
                File.GetLastWriteTimeUtc(projectPath) > builtAt ||
                new[] { Path.Combine(root, ProjectSourceFolder), Path.Combine(root, "assets") }
                    .Where(Directory.Exists).SelectMany(path => Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    .Any(path => File.GetLastWriteTimeUtc(path) > builtAt);
            var window = new FloppyWriteWindow(image, Path.GetFileNameWithoutExtension(projectPath), stale,
                _settings.FloppyHardware, ToolDirectories.CreateResolver(FindRepositoryRoot()), (owner, writer) =>
                {
                    ShowToolOptions(owner, writer);
                    return (_settings.FloppyHardware, ToolDirectories.CreateResolver(FindRepositoryRoot()));
                }) { Owner = this };
            window.ShowDialog();
            if (window.Result is { } result)
            {
                StatusText.Text = result;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            StatusText.Text = $"Could not prepare the floppy: {error.Message}";
        }
    }

    private (FloppyMedium Medium, CommodoreDiskLabel? Label)? SelectFloppyFormat(string projectPath)
    {
        var formats = ProjectDiskImage.ChoicesForPlatform(_platform.Id);
        if (formats.Count == 0) return null;
        if (formats.Count == 1) return (formats[0], null);
        var choose = new FloppyFormatWindow(formats, Path.GetFileNameWithoutExtension(projectPath)) { Owner = this };
        return choose.ShowDialog() == true ? (choose.Format, choose.DiskLabel) : null;
    }

    internal bool HasBuildableProjectForSmoke()
    {
        if (_projectFilePath is not { } path || !BuildRunButton.IsEnabled ||
            SaveDiskImageButton.Visibility != Visibility.Visible || WriteDiskButton.Visibility != Visibility.Visible)
        {
            return false;
        }

        var built = ProjectDiskImage.FindBuild(path, _platform.Id) is not null;
        return SaveDiskImageButton.IsEnabled == built && WriteDiskButton.IsEnabled == built &&
            (WorkspaceTabs.SelectedItem != CodeTab || CodeEditor.Document.TextLength > 0);
    }
}
