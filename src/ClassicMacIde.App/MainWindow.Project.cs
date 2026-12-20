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

/// <summary>Project files: new, open, save, project tree.</summary>
public partial class MainWindow
{
    private void NewProject_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscardChanges())
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            AddExtension = true,
            DefaultExt = ".cmideproj",
            FileName = "ClassicMacStudioProject.cmideproj",
            Filter = "ClassicMacStudio Project (*.cmideproj)|*.cmideproj",
            OverwritePrompt = true,
            Title = "Create a ClassicMacStudio project",
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var project = new ClassicMacProject(
            Path.GetFileNameWithoutExtension(dialog.FileName),
            "mac-se-68k",
            "Untitled Window",
            []);
        try
        {
            ApplyProject(dialog.FileName, project);
            _projectDirty = true;
            UpdateWindowTitle();
            SaveCurrentProject();
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = $"Could not create project files: {error.Message}";
        }
    }

    private void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "ClassicMacStudio Project (*.cmideproj)|*.cmideproj",
            Title = "Open a ClassicMacStudio project",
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
            ApplyProject(
                fileName,
                ClassicMacProjectSerializer.Load(fileName, _widgetRegistry));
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
                ? "ClassicMacStudioProject.cmideproj"
                : Path.GetFileName(_projectFilePath),
            Filter = "ClassicMacStudio Project (*.cmideproj)|*.cmideproj",
            OverwritePrompt = true,
            Title = "Save ClassicMacStudio project",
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
                _formProperties);
            EnsureUserSourceFiles(
                Path.Combine(Path.GetDirectoryName(_projectFilePath)!, "src"));
            ClassicMacProjectSerializer.Save(_projectFilePath, project);
            _projectDirty = false;
            SaveProjectMenuItem.IsEnabled = true;
            AddRecentProject(_projectFilePath);
            RefreshProjectTree();
            UpdateWindowTitle();
            StatusText.Text = $"Saved project: {Path.GetFileName(_projectFilePath)}";
            return true;
        }
        catch (Exception error) when (
            error is IOException or
                UnauthorizedAccessException or
                ArgumentException or
                InvalidOperationException)
        {
            StatusText.Text = $"Could not save project: {error.Message}";
            return false;
        }
    }

    private bool ConfirmDiscardChanges()
    {
        if (!_projectDirty && !_codeFileDirty)
        {
            return true;
        }

        var choice = MessageBox.Show(
            this,
            "Save your project and code-file changes before continuing?",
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

        return !_projectDirty || SaveCurrentProject();
    }

    private void ApplyProject(string path, ClassicMacProject project)
    {
        var fullPath = Path.GetFullPath(path);
        EnsureUserSourceFiles(
            Path.Combine(Path.GetDirectoryName(fullPath)!, "src"));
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
            TargetProfileSelector.SelectedItem = MacTargetProfiles.All.Single(
                profile => profile.Id == project.TargetProfileId);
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
        ResetHistory();
        AddRecentProject(fullPath);
        ProjectNameText.Text = Path.GetFileNameWithoutExtension(path);
        SaveProjectMenuItem.IsEnabled = true;
        RefreshProjectTree();
        UpdateWindowTitle();
        StatusText.Text = $"Opened project: {Path.GetFileName(path)}";
    }

    private static void EnsureUserSourceFiles(
        string sourceDirectory,
        string? mainSource = null)
    {
        Directory.CreateDirectory(sourceDirectory);
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        var mainSourcePath = Path.Combine(sourceDirectory, "main.c");
        if (!File.Exists(mainSourcePath))
        {
            File.WriteAllText(
                mainSourcePath,
                mainSource ?? MacFormCodeGenerator.CreateMainSource(),
                encoding);
        }

        var userEventsPath = Path.Combine(sourceDirectory, "user_events.c");
        if (!File.Exists(userEventsPath))
        {
            File.WriteAllText(
                userEventsPath,
                """
                #include "designer_form.h"

                void MacStudioUserControlClicked(DialogPtr dialog, const char *controlId, short item)
                {
                    /* Add application behavior for the selected control here. */
                    (void)dialog;
                    (void)controlId;
                    (void)item;
                }
                """,
                encoding);
        }
    }

    private void RefreshProjectTree()
    {
        ProjectFilesTree.Items.Clear();
        if (_projectFilePath is null)
        {
            ProjectNameText.Text = "No project open";
            return;
        }

        var rootPath = Path.GetDirectoryName(_projectFilePath);
        if (rootPath is null || !Directory.Exists(rootPath))
        {
            StatusText.Text = "The project folder no longer exists.";
            return;
        }

        ProjectNameText.Text = Path.GetFileNameWithoutExtension(_projectFilePath);
        var root = CreateProjectDirectoryNode(new DirectoryInfo(rootPath));
        ProjectFilesTree.Items.Add(root);
        root.IsExpanded = true;
    }

    private static TreeViewItem CreateProjectDirectoryNode(DirectoryInfo directory)
    {
        var node = new TreeViewItem
        {
            Header = directory.Name,
            Tag = directory.FullName,
        };
        node.Items.Add(new TreeViewItem());
        node.Expanded += ProjectDirectory_Expanded;
        return node;
    }

    private static void ProjectDirectory_Expanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != sender ||
            sender is not TreeViewItem { Tag: string path } node ||
            node.Items.Count != 1 ||
            node.Items[0] is not TreeViewItem { Tag: null })
        {
            return;
        }

        node.Items.Clear();
        try
        {
            foreach (var directory in new DirectoryInfo(path)
                         .EnumerateDirectories()
                         .Where(directory => !ShouldSkipProjectDirectory(directory))
                         .OrderBy(directory => directory.Name, StringComparer.OrdinalIgnoreCase))
            {
                node.Items.Add(CreateProjectDirectoryNode(directory));
            }

            foreach (var file in new DirectoryInfo(path)
                         .EnumerateFiles()
                         .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase))
            {
                node.Items.Add(new TreeViewItem
                {
                    Header = file.Name,
                    Tag = file.FullName,
                });
            }
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            node.Items.Add(new TreeViewItem
            {
                Header = $"Could not read folder: {error.Message}",
                IsEnabled = false,
            });
        }
    }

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

        OpenCodeFile(path);
    }
}
