using System.Text;

namespace ClassicMacIde.Core.Platforms;

/// <summary>
/// The folder layout of a project workspace: code under <c>src</c>, every kind of asset in its own
/// folder under <c>assets</c>, a manual under <c>docs</c> and build output under <c>build</c>.
/// Only the asset folders the platform's editors can produce are created.
/// </summary>
public static class GameWorkspace
{
    public const string AssetsFolder = "assets";
    public const string DataFolder = "assets/data";

    /// <summary>The asset folders for a platform (relative to the project directory).</summary>
    public static IReadOnlyList<string> AssetFolders(string platformId)
    {
        var editors = PlatformEditors.For(platformId);
        var folders = new List<string> { "assets/data", "assets/levels", "assets/entities", "assets/animations", "assets/sound" };
        if (editors.Sprites) folders.Add("assets/sprites");
        if (editors.Tiles) folders.Add("assets/tiles");
        if (platformId is "c64" or "apple2" or "amiga") folders.Add("assets/charsets");
        if (editors.Palette) folders.Add("assets/palettes");
        return folders;
    }

    public static bool IsGameTemplate(string templateId) => Source.PortableGameTemplate.IsGame(templateId);

    /// <summary>True when the project folder holds a game (the portable game layer is in its source folder).</summary>
    public static bool IsGameProject(string projectDirectory, string sourceFolder) =>
        File.Exists(Path.Combine(projectDirectory, sourceFolder, "retro_game.h")) ||
        File.Exists(Path.Combine(projectDirectory, sourceFolder, "retro_gfx.h"));

    /// <summary>Where a game data file lives inside the workspace (data tables and strategy maps go to assets/data).</summary>
    public static bool IsDataFile(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() is ".cmdata" or ".cmhex";

    /// <summary>Creates the folders and the README/.gitignore, and moves data files out of the source folder.</summary>
    public static void Scaffold(string projectDirectory, string platformId, string sourceFolder, string projectName)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectDirectory);
        foreach (var folder in AssetFolders(platformId).Concat(["docs", "build", sourceFolder]))
        {
            var path = Path.Combine(projectDirectory, folder);
            Directory.CreateDirectory(path);
            if (folder.StartsWith(AssetsFolder, StringComparison.Ordinal))
            {
                var keep = Path.Combine(path, ".gitkeep");
                if (!File.Exists(keep)) File.WriteAllText(keep, "");
            }
        }

        var source = Path.Combine(projectDirectory, sourceFolder);
        var data = Path.Combine(projectDirectory, DataFolder);
        if (Directory.Exists(source))
        {
            foreach (var file in Directory.GetFiles(source).Where(file => IsDataFile(file)))
            {
                var target = Path.Combine(data, Path.GetFileName(file));
                if (!File.Exists(target)) File.Move(file, target);
                else File.Delete(file);
            }
        }

        WriteIfMissing(Path.Combine(projectDirectory, ".gitignore"), "build/\n*.o\n*.obj\n*.exe\n");
        WriteIfMissing(Path.Combine(projectDirectory, "README.md"), Readme(projectName, sourceFolder, AssetFolders(platformId)));
    }

    /// <summary>Finds an asset file by name: assets/data first, then the source folder (older projects).</summary>
    public static string? FindData(string projectDirectory, string sourceFolder, string fileName)
    {
        var candidates = new[]
        {
            Path.Combine(projectDirectory, "assets", "data", fileName),
            Path.Combine(projectDirectory, sourceFolder, fileName),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private static void WriteIfMissing(string path, string content)
    {
        if (!File.Exists(path)) File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    private static string Readme(string name, string sourceFolder, IReadOnlyList<string> folders)
    {
        var text = new StringBuilder();
        text.Append("# ").AppendLine(name).AppendLine();
        text.Append("- `").Append(sourceFolder).AppendLine("/` code and generated headers");
        foreach (var folder in folders) text.Append("- `").Append(folder).AppendLine("/` assets");
        text.AppendLine("- `docs/` manual").AppendLine("- `build/` build output (ignored)");
        return text.ToString();
    }
}
