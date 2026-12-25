using System.IO;
using System.Windows;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms.Toolchains;
using Microsoft.Win32;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private bool _preparingDiskImage;

    private async void SaveDiskImage_Click(object sender, RoutedEventArgs e)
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
            var platform = _platform.Id;
            var extension = format.Medium.Extension;
            var dialog = new SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = extension,
                FileName = Path.GetFileNameWithoutExtension(projectPath),
                Filter = $"{format.Medium.Name} (*{extension})|*{extension}",
                InitialDirectory = Path.GetDirectoryName(compiled),
                Title = "Save Compiled Project to Disk Image",
            };
            if (dialog.ShowDialog(this) == true)
            {
                var image = await PrepareDiskImageAsync(platform, compiled, format);
                image.Save(dialog.FileName);
                StatusText.Text = $"Saved {Path.GetFileName(dialog.FileName)}.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or
                                      System.ComponentModel.Win32Exception)
        {
            StatusText.Text = $"Could not save disk image: {error.Message}";
        }
    }

    private void FloppySetup_Click(object sender, RoutedEventArgs e) =>
        ShowFloppySetup(ProjectDiskImage.ForPlatform(_platform.Id) ?? ProjectDiskImage.Dos);

    private void ShowFloppySetup(FloppyMedium medium)
    {
        var wizard = new FloppySetupWindow(medium, _settings.FloppyHardware, _settings.ToolPaths, FindRepositoryRoot(),
            () => InstallTools_Click(this, new RoutedEventArgs())) { Owner = this };
        if (wizard.ShowDialog() != true) return;

        _settings = _settings with { FloppyHardware = wizard.Settings, ToolPaths = new Dictionary<string, string>(wizard.ToolPaths) };
        ToolDirectories.Configure(_settings.ToolPaths);
        PersistSettings();
        UpdateBuildRunAvailability();
        StatusText.Text = "Floppy setup saved.";
    }

    private void UpdateDiskExportAvailability()
    {
        UpdateRecordVideoAvailability();
        var supported = _projectFilePath is not null && ProjectDiskImage.ForPlatform(_platform.Id) is not null;
        var canExport = supported && !_preparingDiskImage && ProjectDiskImage.FindBuild(_projectFilePath!, _platform.Id) is not null;
        SaveDiskImageButton.Visibility = SaveDiskImageMenuItem.Visibility =
            WriteDiskButton.Visibility = WriteDiskMenuItem.Visibility = supported ? Visibility.Visible : Visibility.Collapsed;
        SaveDiskImageButton.IsEnabled = SaveDiskImageMenuItem.IsEnabled =
            WriteDiskButton.IsEnabled = WriteDiskMenuItem.IsEnabled = canExport;
        var disabledReason = _preparingDiskImage ? "Preparing the disk image." : "Build the project first.";
        SaveDiskImageButton.ToolTip = canExport ? "Save the compiled program in a disk image." : disabledReason;
        WriteDiskButton.ToolTip = canExport ? "Write the compiled program to a physical floppy." : disabledReason;
    }

    private async void WriteDisk_Click(object sender, RoutedEventArgs e)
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
            // A drive writes sectors: an MSA choice writes the same disk from its raw image.
            if (format.Medium == ProjectDiskImage.AtariStMsa) format = (ProjectDiskImage.AtariSt, format.Label);
            var builtAt = File.GetLastWriteTimeUtc(compiled);
            var root = Path.GetDirectoryName(projectPath)!;
            var stale = _projectDirty || _codeFileDirty || HasWorkspaceChanges() ||
                File.GetLastWriteTimeUtc(projectPath) > builtAt ||
                new[] { Path.Combine(root, ProjectSourceFolder), Path.Combine(root, "assets") }
                    .Where(Directory.Exists).SelectMany(path => Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    .Any(path => File.GetLastWriteTimeUtc(path) > builtAt);
            var image = await PrepareDiskImageAsync(_platform.Id, compiled, format);
            if (!string.Equals(_projectFilePath, projectPath, StringComparison.OrdinalIgnoreCase)) return;
            var resolver = ToolDirectories.CreateResolver(FindRepositoryRoot());
            if (FloppyHardware.LocateControl(FloppyWriter.Greaseweazle, resolver) is null &&
                (!image.Medium.SupportsXum1541 || FloppyHardware.LocateControl(FloppyWriter.Xum1541, resolver) is null))
            {
                // Nothing is set up yet. Cancelling still opens the write dialog, which can prepare an image.
                ShowFloppySetup(image.Medium);
            }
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
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or
                                      System.ComponentModel.Win32Exception)
        {
            StatusText.Text = $"Could not prepare the floppy: {error.Message}";
        }
    }

    private async Task<ProjectDiskImage> PrepareDiskImageAsync(string platformId, string compiled,
        (FloppyMedium Medium, CommodoreDiskLabel? Label) format)
    {
        _preparingDiskImage = true;
        UpdateDiskExportAvailability();
        StatusText.Text = $"Preparing {format.Medium.Name} image…";
        try
        {
            return await ProjectDiskImage.CreateFromBuildAsync(platformId, compiled, format.Medium, format.Label);
        }
        finally
        {
            _preparingDiskImage = false;
            UpdateDiskExportAvailability();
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
