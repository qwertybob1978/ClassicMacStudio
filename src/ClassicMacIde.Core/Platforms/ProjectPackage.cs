using System.IO.Compression;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Source.Gfxwin;

namespace ClassicMacIde.Core.Platforms;

/// <summary>Stores an editable project workspace as a reusable ZIP template.</summary>
public static class ProjectPackage
{
    public const string Extension = ".cmspkg";
    private const string ProjectEntry = "project.cmideproj";

    private static readonly string[] WorkspaceFolders =
        ["src", "generated", "include", "assets", "docs", "extended"];

    private static readonly string[] RootFiles =
        ["README.md", "LICENSE", "LICENSE-NOTICE.md", ".gitignore", "flow.graph.json", "user_sources.txt", EditorPrefs.FileName];

    private static readonly HashSet<string> ExcludedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "build", ".build", "bin", "obj", ".git", ".svn", ".local-tools", "roms", "node_modules",
    };

    private static readonly HashSet<string> ExcludedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".rom", ".dsk", ".hda", ".hfv", ".hdf", ".img", ".hdv", ".iso", ".dmg", ".adf", ".po", ".do", ".woz",
        ".2mg", ".d64", ".d71", ".d81", ".g64", ".nib", ".exe", ".dll", ".obj", ".o", ".pdb",
        ".cmspkg", ".cmideproj", ".pfx", ".p12", ".pem", ".key",
    };

    /// <summary>Writes a template from a saved project and its editable workspace files.</summary>
    public static void Save(string projectPath, string packagePath)
    {
        var source = Path.GetFullPath(projectPath);
        var workspace = Path.GetDirectoryName(source)!;
        var destination = Path.GetFullPath(packagePath);
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Choose a template file separate from the project file.", nameof(packagePath));
        }

        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(source, ProjectEntry);
                foreach (var file in WorkspaceFiles(workspace).Order(StringComparer.OrdinalIgnoreCase))
                {
                    var entry = Path.GetRelativePath(workspace, file).Replace(Path.DirectorySeparatorChar, '/');
                    archive.CreateEntryFromFile(file, entry);
                }
            }

            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>Creates a new workspace from a template and returns the project file path.</summary>
    public static string CreateProject(string packagePath, string projectPath)
    {
        var destination = Path.GetFullPath(projectPath);
        var workspace = Path.GetDirectoryName(destination)!;
        var parent = Path.GetDirectoryName(workspace)
            ?? throw new ArgumentException("Choose a project folder below an existing directory.", nameof(projectPath));
        if (Directory.Exists(workspace) || File.Exists(workspace))
        {
            throw new IOException($"The project folder already exists: {workspace}");
        }

        var staging = Path.Combine(parent, ".cms-template-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var stagedProject = Path.Combine(staging, Path.GetFileName(destination));
            using (var archive = ZipFile.OpenRead(packagePath))
            {
                Extract(archive, staging, stagedProject);
            }

            var json = File.ReadAllText(stagedProject);
            var platform = DesignerPlatforms.For(ClassicMacProjectSerializer.PeekPlatformId(json));
            var widgets = MacLvglForm.IsLvglProjectJson(json) ? MacLvglForm.CreateRegistry()
                : GfxWinForm.IsGfxWinProjectJson(json) ? GfxWinForm.CreateRegistry() : platform.CreateWidgetRegistry();
            var project = ClassicMacProjectSerializer.Load(stagedProject, widgets, platform.CreateComponentRegistry());
            var name = Path.GetFileNameWithoutExtension(destination);
            var renamed = new ClassicMacProject(name, project.TargetProfileId, project.FormTitle, project.Controls,
                project.FormTypeName, project.Components, project.FormProperties, project.ApplicationInfo, project.PlatformId);
            var sourceFolder = GameWorkspace.ResolveSourceFolder(staging, platform.SourceFolderName);
            GameWorkspace.Scaffold(staging, platform.Id, sourceFolder, name);
            platform.WriteGeneratedSources(renamed, staging);
            ClassicMacProjectSerializer.Save(stagedProject, renamed);
            Directory.Move(staging, workspace);
            return destination;
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static void Extract(ZipArchive archive, string workspace, string projectPath)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            var isProject = entry.FullName == ProjectEntry;
            if ((!isProject && !IsWorkspaceFile(entry.FullName)) || !paths.Add(entry.FullName))
            {
                throw new InvalidDataException($"Invalid template entry '{entry.FullName}'.");
            }

            var target = isProject ? projectPath : Path.Combine(workspace, entry.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target);
        }

        if (!File.Exists(projectPath))
        {
            throw new InvalidDataException("The template has no project file.");
        }
    }

    private static IEnumerable<string> WorkspaceFiles(string workspace)
    {
        foreach (var name in RootFiles)
        {
            var file = new FileInfo(Path.Combine(workspace, name));
            if (file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                yield return file.FullName;
            }
        }

        var pending = new Stack<DirectoryInfo>(WorkspaceFolders.Select(name => new DirectoryInfo(Path.Combine(workspace, name))));
        while (pending.TryPop(out var folder))
        {
            if (!folder.Exists || folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            foreach (var child in folder.EnumerateDirectories().Where(directory => !ExcludedFolders.Contains(directory.Name)))
            {
                pending.Push(child);
            }
            foreach (var file in folder.EnumerateFiles())
            {
                if (!file.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
                    IsWorkspaceFile(Path.GetRelativePath(workspace, file.FullName).Replace(Path.DirectorySeparatorChar, '/')))
                {
                    yield return file.FullName;
                }
            }
        }
    }

    private static bool IsWorkspaceFile(string path)
    {
        var parts = path.Split('/');
        if (parts.Any(part => part.Length == 0 || part == "." || part.EndsWith('.') || part.EndsWith(' ') ||
                part.IndexOfAny(['\\', ':', '<', '>', '|', '"', '*', '?']) >= 0 || part.Any(char.IsControl)))
        {
            return false;
        }

        return parts.Length == 1
            ? RootFiles.Contains(path, StringComparer.OrdinalIgnoreCase)
            : WorkspaceFolders.Contains(parts[0], StringComparer.OrdinalIgnoreCase) &&
              !parts.Take(parts.Length - 1).Any(ExcludedFolders.Contains) &&
              !ExcludedExtensions.Contains(Path.GetExtension(parts[^1])) &&
              !parts[^1].StartsWith(".env", StringComparison.OrdinalIgnoreCase);
    }
}
