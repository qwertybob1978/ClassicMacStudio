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
using ClassicMacIde.Core.Platforms;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>Project files: new, open, save, project tree.</summary>
public partial class MainWindow
{
    private string ProjectSourceFolder => ProjectFolder is { } folder
        ? GameWorkspace.ResolveSourceFolder(folder, _platform.SourceFolderName) : _platform.SourceFolderName;

    private void NewProject_Click(object sender, RoutedEventArgs e) => RunNewProjectWizard();

    internal bool OpensSampleInExpectedEditor(string path, string? entryFile)
    {
        if (!OpenProjectFile(path) || !BuildRunButton.IsEnabled)
        {
            return false;
        }

        return entryFile is null
            ? WorkspaceTabs.SelectedItem == DesignerTab
            : WorkspaceTabs.SelectedItem == CodeTab && Path.GetFileName(_openCodeFilePath) == entryFile && CodeEditor.Document.TextLength > 0;
    }

    /// <summary>Runs the New Project wizard and creates the project. Returns whether a project was created.</summary>
    internal bool RunNewProjectWizard()
    {
        if (!ConfirmDiscardChanges())
        {
            return false;
        }

        var wizard = new NewProjectWindow(_settings.LastProjectLocation) { Owner = this };
        if (wizard.ShowDialog() == true && wizard.SelectedDesignerPlatform is null)
        {
            StatusText.Text = $"{wizard.Selection.Platform.DisplayName} projects cannot be created yet: " +
                "its toolchain module is still being built. Mac and DOS are available.";
            return false;
        }

        if (wizard.DialogResult != true ||
            wizard.SelectedTemplateId is not { } templateId ||
            wizard.SelectedDesignerPlatform is not { } newPlatform ||
            wizard.SelectedTargetProfile is not { } profile)
        {
            return false;
        }

        try
        {
            // A tracker project is the music tutorial project: the chosen song and the others beside it.
            var targetFile = wizard.SelectedSongId is { } song
                ? Core.Sound.SoundTutorialProject.CreateAt(wizard.ProjectFilePath, song, profile.Id)
                : GameWorkspace.CreateProject(newPlatform, templateId, profile, wizard.ProjectFilePath);
            if (!OpenProjectFile(targetFile))
            {
                return false;
            }

            StatusText.Text = $"Created {templateId} project {Path.GetFileName(targetFile)}.";
            _settings = _settings with { LastProjectLocation = Path.GetDirectoryName(Path.GetDirectoryName(targetFile)) };
            PersistSettings();
            return true;
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
        {
            StatusText.Text = $"Could not create project files: {error.Message}";
            return false;
        }
    }

    private void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "ClassicStudio Project (*.cmideproj;*.x86gui)|*.cmideproj;*.x86gui",
            Title = "Open a ClassicStudio project",
        };
        if (dialog.ShowDialog(this) != true || !ConfirmDiscardChanges())
        {
            return;
        }

        OpenProjectFile(dialog.FileName);
    }

    private bool OpenProjectFile(string fileName)
    {
        try
        {
            var json = File.ReadAllText(fileName);
            var platform = DesignerPlatforms.For(ClassicMacProjectSerializer.PeekPlatformId(json));
            var lvglForm = ClassicMacIde.Core.Platforms.Source.MacLvglForm.IsLvglProjectJson(json);
            var gfxForm = ClassicMacIde.Core.Platforms.Source.Gfxwin.GfxWinForm.IsGfxWinProjectJson(json);
            var widgets = lvglForm
                ? ClassicMacIde.Core.Platforms.Source.MacLvglForm.CreateRegistry()
                : gfxForm ? ClassicMacIde.Core.Platforms.Source.Gfxwin.GfxWinForm.CreateRegistry()
                : platform.CreateWidgetRegistry();
            var components = platform.CreateComponentRegistry();
            var project = ClassicMacProjectSerializer.Load(fileName, widgets, components);
            if (platform.Id != _platform.Id || lvglForm != CurrentProjectIsLvglForm || gfxForm != CurrentProjectIsGfxWinForm)
            {
                ApplyPlatform(platform, lvglForm || gfxForm ? widgets : null);
            }

            ApplyProject(fileName, project);
            return true;
        }
        catch (Exception error) when (
            error is IOException or
                UnauthorizedAccessException or
                InvalidDataException or
                NotSupportedException or
                ArgumentException or
                KeyNotFoundException or
                System.Text.Json.JsonException)
        {
            StatusText.Text = $"Could not open project: {error.Message}";
            return false;
        }
    }

    private void SaveProject_Click(object sender, RoutedEventArgs e)
    {
        if (_projectFilePath is null)
        {
            SaveProjectAs_Click(sender, e);
            return;
        }

        SaveCurrentProject();
    }

    private void SaveProjectAs_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            AddExtension = true,
            DefaultExt = ".cmideproj",
            FileName = _projectFilePath is null
                ? "ClassicStudioProject.cmideproj"
                : Path.GetFileName(_projectFilePath),
            Filter = "ClassicStudio Project (*.cmideproj)|*.cmideproj",
            OverwritePrompt = true,
            Title = "Save ClassicStudio project",
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        _projectFilePath = dialog.FileName;
        _projectDirty = true;
        UpdateWindowTitle();
        SaveCurrentProject();
    }

    private bool SaveCurrentProject()
    {
        if (_projectFilePath is null ||
            TargetProfileSelector.SelectedItem is not MacTargetProfile profile)
        {
            StatusText.Text = "Create or open a project before saving.";
            return false;
        }

        try
        {
            var project = new ClassicMacProject(
                Path.GetFileNameWithoutExtension(_projectFilePath),
                profile.Id,
                FormTitle.Text,
                _controls.Select(control => control.Model),
                _formTypeName,
                _nonVisualComponents,
                _formProperties,
                _applicationInfo,
                _platform.Id)
            {
                Language = _projectLanguage,
            };
            if (_platform.Id == "mac" && !CurrentProjectIsLvglForm &&
                MacProjectSourceWriter.FindStandaloneBackend(Path.Combine(ProjectFolder!, ProjectSourceFolder)) is null)
            {
                EnsureUserSourceFiles(
                    Path.Combine(Path.GetDirectoryName(_projectFilePath)!, "src"));
            }

            var assetWarning = SaveWorkspaceAssets();
            ClassicMacProjectSerializer.Save(_projectFilePath, project);
            _projectDirty = false;
            NoteProjectSaved();
            SaveProjectMenuItem.IsEnabled = true;
            AddRecentProject(_projectFilePath);
            RefreshProjectTree();
            UpdateWindowTitle();
            StatusText.Text = assetWarning ?? $"Saved project: {Path.GetFileName(_projectFilePath)}";
            return true;
        }
        catch (Exception error) when (AssetFileError(error))
        {
            StatusText.Text = $"Could not save project: {error.Message}";
            return false;
        }
    }

    private bool ConfirmDiscardChanges()
    {
        if (!_projectDirty && !_codeFileDirty && !HasWorkspaceChanges())
        {
            return true;
        }

        var choice = MessageBox.Show(
            this,
            "Save project, code and asset changes before continuing?",
            "Unsaved changes",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);
        if (choice == MessageBoxResult.No)
        {
            return true;
        }
        if (choice != MessageBoxResult.Yes)
        {
            return false;
        }
        if (_projectDirty && _projectFilePath is null)
        {
            SaveProjectAs_Click(this, new RoutedEventArgs());
            if (_projectDirty)
            {
                return false;
            }
        }

        return SaveDirtyChanges();
    }

    private bool SaveDirtyChanges()
    {
        if (_codeFileDirty && !SaveCurrentCodeFile())
        {
            return false;
        }

        return (!_projectDirty && !HasWorkspaceChanges()) || SaveCurrentProject();
    }

    private void ApplyProject(string path, ClassicMacProject project)
    {
        var fullPath = Path.GetFullPath(path);
        var projectDirectory = Path.GetDirectoryName(fullPath)!;
        var sourceFolder = GameWorkspace.ResolveSourceFolder(projectDirectory, _platform.SourceFolderName);
        var sourceDirectory = Path.Combine(projectDirectory, sourceFolder);
        if (_platform.Id == "mac" && !ClassicMacIde.Core.Platforms.Source.MacLvglForm.IsLvglProject(project) &&
            MacProjectSourceWriter.FindStandaloneBackend(sourceDirectory) is null)
        {
            EnsureUserSourceFiles(sourceDirectory);
        }
        _loadingProject = true;
        try
        {
            _controls.Clear();
            _nonVisualComponents.Clear();
            FormCanvas.Children.Clear();
            _resizeHandles.Clear();
            _gripCanvases.Clear();
            _resizeGrips.Clear();
            _lineEndpointGrips.Clear();
            _graphicLinePaths.Clear();
            _selectedControlIds.Clear();
            _selectedControlId = null;
            _selectedNonVisualComponentId = null;
            _resizingControlId = null;
            _dragOrigins.Clear();
            _openCodeFilePath = null;
            _codeFileDirty = false;
            CodeEditor.Clear();
            CodeEditor.IsReadOnly = true;
            CodeEditor.SyntaxHighlighting = null;
            ActiveCodeFileText.Text = "Open a file from Project Explorer";
            SaveCodeFileMenuItem.IsEnabled = false;

            FormTitle.Text = project.FormTitle;
            FormTitleEditor.Text = project.FormTitle;
            _formTypeName = project.FormTypeName;
            FormTypeNameEditor.Text = project.FormTypeName;
            _formProperties = project.FormProperties;
            _applicationInfo = project.ApplicationInfo;
            _projectLanguage = project.Language;
            TargetProfileSelector.SelectedItem = _platform.TargetProfiles.Single(
                profile => profile.Id == project.TargetProfileId);
            if (_platform.Id == "mac" && TargetProfileSelector.SelectedItem is MacTargetProfile target &&
                !MacBuildRunCommand.IsSupportedCombination(target, _selectedEmulator))
            {
                var compatible = _selectedEmulator == MacEmulator.MiniVmac ? MacEmulator.BasiliskII : MacEmulator.MiniVmac;
                if (MacBuildRunCommand.IsSupportedCombination(target, compatible))
                {
                    _selectedEmulator = compatible;
                    MiniVmacMenuItem.IsChecked = compatible == MacEmulator.MiniVmac;
                    BasiliskIIMenuItem.IsChecked = compatible == MacEmulator.BasiliskII;
                }
            }
            foreach (var model in project.Controls)
            {
                var view = CreateWidgetView(
                    model,
                    _widgetRegistry.GetRequired(model.WidgetTypeId));
                AttachWidgetInput(model.Id, view);
                Canvas.SetLeft(view, model.X);
                Canvas.SetTop(view, model.Y);
                _controls.Add((model, view));
                FormCanvas.Children.Add(view);
            }
            _nonVisualComponents.AddRange(project.Components);
            RefreshNonVisualComponentTray();
            if (TargetProfileSelector.SelectedItem is MacTargetProfile profile)
            {
                UpdateFormPreview(profile);
            }

            _projectFilePath = fullPath;
            _projectDirty = false;
        }
        finally
        {
            _loadingProject = false;
        }

        RefreshPropertyInspector(null);
        RefreshMenuBarPreview();
        UpdateSelectionVisuals();
        UpdateBuildRunAvailability();
        RefreshApplicationInfoInspector();
        ResetHistory();
        WatchProjectFile();
        AddRecentProject(fullPath);
        ProjectNameText.Text = Path.GetFileNameWithoutExtension(path);
        SaveProjectMenuItem.IsEnabled = true;
        RefreshProjectTree();
        UpdateWindowTitle();
        StatusText.Text = $"Opened project: {Path.GetFileName(path)}";
        ApplyPlatformEditors();
        LoadWorkspaceAssets();
        if (CurrentProjectKind != ProjectKind.Application)
        {
            var entry = new[] { MacProjectSourceWriter.SpreadsheetBackend, MacProjectSourceWriter.WordProcessorBackend,
                    "ss_dos.c", "wp_dos_text.c", "main.c" }
                .Select(file => Path.Combine(sourceDirectory, file)).FirstOrDefault(File.Exists);
            if (entry is not null)
            {
                OpenCodeFile(entry);
            }
        }
        else if (_editorLayout.Designer && (WorkspaceTabs.SelectedItem is null || WorkspaceTabs.SelectedItem == CodeTab))
        {
            WorkspaceTabs.SelectedItem = DesignerTab;
        }

        _openStrategyMapPath = null;
        var strategyMap = GameWorkspace.FindData(projectDirectory, sourceFolder, "watershed.cmhex") ?? Path.Combine(sourceDirectory, "watershed.cmhex");
        if (File.Exists(strategyMap))
        {
            OpenStrategyMap(strategyMap);
        }
    }

    private static void EnsureUserSourceFiles(
        string sourceDirectory,
        string? mainSource = null) =>
        MacProjectSourceWriter.EnsureUserSourceFiles(sourceDirectory, mainSource);

    private static bool ShouldSkipProjectDirectory(DirectoryInfo directory) =>
        (directory.Attributes & FileAttributes.ReparsePoint) != 0 ||
        directory.Name is "bin" or "obj" or ".build" or ".git" or ".local-tools" or
            "node_modules" or ".vs";

    private void ProjectFilesTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ProjectFilesTree.SelectedItem is not TreeViewItem { Tag: string path } ||
            !File.Exists(path) ||
            !ConfirmCodeFileSwitch(path))
        {
            return;
        }

        if (Path.GetExtension(path).Equals(".cmhex", StringComparison.OrdinalIgnoreCase))
        {
            OpenStrategyMap(path);
        }
        else if (!OpenGameAsset(path))
        {
            OpenCodeFile(path);
        }
    }
}
