using System.IO;
using System.Windows;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;
using Microsoft.Win32;

namespace ClassicMacIde.App;

public partial class MainWindow
{
    private const string TemplateFilter = "ClassicStudio Template (*.cmspkg)|*.cmspkg";

    private static string TemplateFolder =>
        Path.Combine(Path.GetDirectoryName(ClassicMacIdeSettingsStore.DefaultPath())!, "Templates");

    private void SaveTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is not { } projectPath)
        {
            return;
        }

        try
        {
            var directory = Directory.CreateDirectory(TemplateFolder).FullName;
            var dialog = new SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = ProjectPackage.Extension,
                FileName = Path.GetFileNameWithoutExtension(projectPath),
                Filter = TemplateFilter,
                InitialDirectory = directory,
                Title = "Save Project as Template",
            };
            if (dialog.ShowDialog(this) != true || !SaveDirtyChanges())
            {
                return;
            }

            ProjectPackage.Save(projectPath, dialog.FileName);
            StatusText.Text = $"Saved template {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusText.Text = $"Could not save template: {error.Message}";
        }
    }

    private void NewFromTemplate_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = TemplateFilter,
            InitialDirectory = TemplateFolder,
            Title = "Choose a Project Template",
        };
        if (open.ShowDialog(this) != true)
        {
            return;
        }

        var target = new SaveFileDialog
        {
            AddExtension = true,
            DefaultExt = ".cmideproj",
            FileName = Path.GetFileNameWithoutExtension(open.FileName),
            Filter = "ClassicStudio Project (*.cmideproj)|*.cmideproj",
            InitialDirectory = _settings.LastProjectLocation ?? "",
            OverwritePrompt = false,
            Title = "Name and Location for the New Project",
        };
        if (target.ShowDialog(this) != true || !ConfirmDiscardChanges())
        {
            return;
        }

        try
        {
            var location = Path.GetDirectoryName(target.FileName)!;
            var destination = Path.Combine(location, Path.GetFileNameWithoutExtension(target.FileName), Path.GetFileName(target.FileName));
            var path = ProjectPackage.CreateProject(open.FileName, destination);
            if (OpenProjectFile(path))
            {
                _settings = _settings with { LastProjectLocation = location };
                PersistSettings();
                StatusText.Text = $"Created {Path.GetFileName(path)} from template.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
            ArgumentException or NotSupportedException or KeyNotFoundException or System.Text.Json.JsonException)
        {
            StatusText.Text = $"Could not open template: {error.Message}";
        }
    }
}
