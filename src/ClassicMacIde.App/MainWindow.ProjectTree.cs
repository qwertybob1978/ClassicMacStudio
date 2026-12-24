using System.IO;
using System.Windows;
using System.Windows.Controls;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>
/// Structured project tree: project root, form with its components, source files,
/// generated (read-only) files and resources (assets), instead of a raw folder listing.
/// </summary>
public partial class MainWindow
{
    private readonly HashSet<string> _expandedProjectNodes = new(StringComparer.Ordinal) { "root", "form", "source" };

    private sealed record ProjectTreeTarget(string Kind, string Id);

    private static readonly string[] ProjectTreeSourceExtensions =
        [".c", ".h", ".cc", ".cpp", ".hpp", ".r", ".rsrc", ".txt", ".md", ".asm", ".s", ".inc", ".bat", ".ps1", ".bas"];

    private void RefreshProjectTree()
    {
        if (ProjectFilesTree is null || _syncingTree)
        {
            return;
        }

        _syncingTree = true;
        try
        {
            BuildProjectTree();
        }
        finally
        {
            _syncingTree = false;
        }
    }

    private void BuildProjectTree()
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

        var name = Path.GetFileNameWithoutExtension(_projectFilePath);
        ProjectNameText.Text = name;
        var profile = (TargetProfileSelector.SelectedItem as MacTargetProfile)?.DisplayName;
        var root = ProjectNode(profile is null ? name : $"{name} ({profile})", "root");
        root.Tag = new ProjectTreeTarget("project", _projectFilePath);

        var form = ProjectNode($"Form [{_controls.Count} widgets]", "form");
        foreach (var control in _controls)
        {
            var node = new TreeViewItem
            {
                Header = $"{control.Model.Id} ({control.Model.WidgetTypeId})",
                Tag = new ProjectTreeTarget("control", control.Model.Id),
                IsSelected = _selectedControlIds.Contains(control.Model.Id),
            };
            form.Items.Add(node);
        }

        foreach (var component in _nonVisualComponents)
        {
            form.Items.Add(new TreeViewItem
            {
                Header = $"{component.Id} ({component.ComponentTypeId}) [component]",
                Tag = new ProjectTreeTarget("component", component.Id),
                IsSelected = component.Id == _selectedNonVisualComponentId,
            });
        }

        var source = ProjectNode("Source Files", "source");
        var generated = ProjectNode("Generated (read-only)", "generated");
        var resources = ProjectNode("Resources", "resources");
        var images = ProjectNode("Images and sprites", "resources-images");
        var other = ProjectNode("Other assets", "resources-other");
        var editorFolders = new Dictionary<string, TreeViewItem>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var path in EnumerateProjectFiles(rootPath))
            {
                var relative = Path.GetRelativePath(rootPath, path);
                var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var extension = Path.GetExtension(path).ToLowerInvariant();
                var file = new TreeViewItem { Header = relative, Tag = path };
                if (extension is ".cmideproj" or ".x86gui")
                {
                    continue;
                }

                if (extension is MeshDocument.FileExtension or GeneratorDocument.FileExtension or ConfigDocument.FileExtension or
                    LevelDocument.FileExtension or TechDocument.FileExtension or UnitDocument.FileExtension or ".cmmap" &&
                    GameWorkspace.AssetFolderFor(path) is { } folder)
                {
                    if (!editorFolders.TryGetValue(folder, out var group))
                    {
                        group = ProjectNode(folder, "resources-" + folder);
                        editorFolders.Add(folder, group);
                    }
                    file.Header = Path.GetFileName(path);
                    group.Items.Add(file);
                    resources.IsExpanded = true;
                }
                else if (extension == ".cmhex")
                {
                    other.Items.Add(file);
                    resources.IsExpanded = true;
                    other.IsExpanded = true;
                }
                else if (IsGeneratedProjectFile(parts, ProjectSourceFolder))
                {
                    generated.Items.Add(file);
                }
                else if (parts.Contains("assets", StringComparer.OrdinalIgnoreCase))
                {
                    var target = extension is ".png" or ".bmp" or ".gif" or ".jpg" or ".json" or ".h" ? images : other;
                    target.Items.Add(file);
                }
                else if (ProjectTreeSourceExtensions.Contains(extension))
                {
                    source.Items.Add(file);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            source.Items.Add(new TreeViewItem { Header = $"Could not read folder: {error.Message}", IsEnabled = false });
        }

        resources.Items.Add(images);
        foreach (var group in editorFolders.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value))
            resources.Items.Add(group);
        resources.Items.Add(other);
        if (CurrentProjectKind == ProjectKind.Application || form.Items.Count > 0)
        {
            root.Items.Add(form);
        }
        root.Items.Add(source);
        root.Items.Add(generated);
        root.Items.Add(resources);
        ProjectFilesTree.Items.Add(root);
    }

    private TreeViewItem ProjectNode(string header, string key)
    {
        var node = new TreeViewItem
        {
            Header = header,
            IsExpanded = _expandedProjectNodes.Contains(key),
            FontWeight = FontWeights.SemiBold,
        };
        node.Expanded += (s, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, node))
            {
                _expandedProjectNodes.Add(key);
            }
        };
        node.Collapsed += (s, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, node))
            {
                _expandedProjectNodes.Remove(key);
            }
        };
        return node;
    }

    private static IEnumerable<string> EnumerateProjectFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = new DirectoryInfo(pending.Pop());
            foreach (var child in directory.EnumerateDirectories()
                         .Where(child => !ShouldSkipProjectDirectory(child) &&
                                         !child.Name.Equals("build", StringComparison.OrdinalIgnoreCase)))
            {
                pending.Push(child.FullName);
            }

            foreach (var file in directory.EnumerateFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                yield return file.FullName;
            }
        }
    }

    private static bool IsGeneratedProjectFile(string[] relativeParts, string sourceFolder)
    {
        var fileName = relativeParts[^1];
        var start = relativeParts[0].Equals(sourceFolder, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        return relativeParts.Skip(start).Take(relativeParts.Length - 1 - start)
                   .Contains("generated", StringComparer.OrdinalIgnoreCase) ||
               IsGeneratedSourceFile(fileName) ||
               fileName.EndsWith("_level.h", StringComparison.OrdinalIgnoreCase) ||
               fileName.Equals("maze_art.h", StringComparison.OrdinalIgnoreCase);
    }

    private void ProjectFilesTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_syncingTree || e.NewValue is not TreeViewItem { Tag: ProjectTreeTarget target })
        {
            return;
        }

        switch (target.Kind)
        {
            case "control":
                WorkspaceTabs.SelectedIndex = 0;
                _selectedControlIds.Clear();
                _selectedControlId = null;
                SelectControl(target.Id);
                break;
            case "component":
                NonVisualComponentTray.SelectedItem = _nonVisualComponents.FirstOrDefault(item => item.Id == target.Id);
                break;
        }
    }
}
