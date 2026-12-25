using System.Text;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.Core.Platforms;

/// <summary>
/// The folder layout of a project workspace: code under <c>src</c>, every kind of asset in its own
/// folder under <c>assets</c>, a manual under <c>docs</c> and build output under <c>build</c>.
/// Only the asset folders the platform's editors can produce are created.
/// </summary>
public static class GameWorkspace
{
    public const string AssetsFolder = "assets";
    public const string SourceFolder = "src";
    public const string DataFolder = "assets/data";

    /// <summary>Generated control scripts (.cmtest) that play the game to its endings.</summary>
    public const string TestsFolder = "assets/tests";

    /// <summary>The asset folders a game workspace gets: one per editor the game's platform and profile use.</summary>
    public static IReadOnlyList<string> AssetFolders(string platformId, GameProfile? profile = null)
    {
        var layout = EditorLayouts.Defaults(platformId, ProjectKind.Game, profile);
        var folders = new List<string> { "assets/data" };
        if (layout.Sprites) folders.Add("assets/sprites");
        if (layout.Tiles)
        {
            folders.Add("assets/tiles");
        }

        if (layout.Charset || (layout.Tiles && platformId != "dos-x86" && CharsetPlatforms.Supports(platformId))) folders.Add("assets/charsets");
        if (layout.Rules) folders.Add("assets/rules");
        if (layout.Scene) folders.Add("assets/scenes");
        if (layout.Level) folders.Add("assets/levels");
        if (layout.Track) folders.Add("assets/tracks");
        if (layout.Mesh) folders.Add("assets/meshes");
        if (layout.Generator) folders.Add("assets/generators");
        if (layout.Config) folders.Add("assets/config");
        if (layout.Unit) folders.Add("assets/units");
        if (layout.Terrain) folders.Add("assets/terrain");

        if (layout.Palette) folders.Add("assets/palettes");
        if (layout.Animation) folders.Add("assets/animations");
        if (layout.Entities) folders.Add("assets/entities");
        if (layout.Sound) folders.Add("assets/sound");
        if (layout.Hex) folders.Add("assets/maps");
        if (layout.Tests) folders.Add(TestsFolder);
        return folders;
    }

    /// <summary>The assets folder an asset file belongs in, or null when it is code.</summary>
    public static string? AssetFolderFor(string fileName) => fileName.EndsWith(".tiles.json", StringComparison.OrdinalIgnoreCase)
        ? "assets/tiles"
        : Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".cmdata" or ".cmhex" or TechDocument.FileExtension => DataFolder,
        UnitDocument.FileExtension => "assets/units",
        ".cmsprites" => "assets/sprites",
        ".cmanim" => "assets/animations",
        ".cments" => "assets/entities",
        ".cmsound" => "assets/sound",
        ".cmspal" => "assets/palettes",
        ".cmrules" => "assets/rules",
        ".cmscene" => "assets/scenes",
        LevelDocument.FileExtension => "assets/levels",
        ".cmtrack" => "assets/tracks",
        ".cmmesh" => "assets/meshes",
        ".cmgen" => "assets/generators",
        ".cmcfg" => "assets/config",
        TerrainDocument.FileExtension => "assets/terrain",
        SplitScreenDocument.FileExtension => "assets/split",
        ManualDocument.FileExtension => "assets/manual",
        ".cmmap" => "assets/tiles",
        ".cmchars" => "assets/charsets",
        ".cmtest" => TestsFolder,
        _ => null,
    };

    public static bool IsDataFile(string fileName) => AssetFolderFor(fileName) is not null;

    public static bool IsGameTemplate(string templateId) => Source.PortableGameTemplate.IsGame(templateId);

    /// <summary>Creates a template workspace and publishes its project file after the sources are ready.</summary>
    public static string CreateProject(
        IDesignerPlatform platform, string templateId, MacTargetProfile profile, string projectFilePath)
    {
        var path = Path.GetFullPath(projectFilePath);
        var directory = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var output = platform.CreateProject(templateId, name, profile);
        var source = Path.Combine(directory, SourceFolder);
        Directory.CreateDirectory(source);
        foreach (var (fileName, content) in output.SourceFiles)
        {
            var target = Path.Combine(source, fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);     // a template may have subfolders (apps/<id>/)
            WriteIfMissing(target, content);
        }

        Scaffold(directory, platform.Id, SourceFolder, name);
        platform.WriteGeneratedSources(output.Project, directory);
        ClassicMacProjectSerializer.Save(path, output.Project);
        return path;
    }

    /// <summary>New workspaces use src. Existing DOS projects can still use their original generated folder.</summary>
    public static string ResolveSourceFolder(string projectDirectory, string legacySourceFolder)
    {
        var source = Path.Combine(projectDirectory, SourceFolder);
        var legacy = Path.Combine(projectDirectory, legacySourceFolder);
        return HasGameLayer(projectDirectory, SourceFolder) || !Directory.Exists(legacy) && Directory.Exists(source)
            ? SourceFolder : legacySourceFolder;
    }

    /// <summary>Creates the folders and the README/.gitignore, and moves asset files out of the source folder.</summary>
    public static void Scaffold(string projectDirectory, string platformId, string sourceFolder, string projectName)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectDirectory);
        var profile = GameProfile.Detect(projectDirectory, sourceFolder);
        // A sound project has no game content: it gets the sound folder, and on DOS the folder of the tracker's font.
        var sourcePath = Path.Combine(projectDirectory, sourceFolder);
        IReadOnlyList<string> assetFolders = Sound.DosTrackerProject.IsSoundProject(sourcePath) ? ["assets/sound", "assets/charsets"]
            : Sound.SidTrackerProject.IsSoundProject(sourcePath) || Sound.ModTrackerProject.IsSoundProject(sourcePath) ? ["assets/sound"]
            : AssetFolders(platformId, profile);
        foreach (var folder in assetFolders.Concat(["docs", "build", sourceFolder]))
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
        if (Directory.Exists(source))
        {
            foreach (var file in Directory.GetFiles(source).Where(IsDataFile))
            {
                var folder = Path.Combine(projectDirectory, AssetFolderFor(file)!.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(folder);
                var target = Path.Combine(folder, Path.GetFileName(file));
                if (!File.Exists(target)) File.Move(file, target);
                else File.Delete(file);
            }
        }

        WriteIfMissing(Path.Combine(projectDirectory, ".gitignore"), "build/\n*.o\n*.obj\n*.exe\n");
        WriteIfMissing(Path.Combine(projectDirectory, "README.md"), Readme(projectName, sourceFolder, assetFolders));
        LicenseHeader.WriteNotice(projectDirectory);
    }

    /// <summary>True when the project folder holds a game (the portable game layer is in its source folder).</summary>
    public static bool IsGameProject(string projectDirectory, string sourceFolder) =>
        HasGameLayer(projectDirectory, ResolveSourceFolder(projectDirectory, sourceFolder));

    private static bool HasGameLayer(string projectDirectory, string sourceFolder) =>
        File.Exists(Path.Combine(projectDirectory, sourceFolder, "retro_game.h")) ||
        File.Exists(Path.Combine(projectDirectory, sourceFolder, "retro_gfx.h")) ||
        File.Exists(Path.Combine(projectDirectory, sourceFolder, Source.RidgefallProject.EngineFile)) ||
        Source.MegaDriveSgdk.IsProject(projectDirectory, sourceFolder);

    /// <summary>
    /// The path of an asset file under the assets folder: inside its kind's subfolder when the workspace has one,
    /// otherwise (older projects) flat in the assets folder.
    /// </summary>
    public static string ResolveAssetPath(string assetsDirectory, string fileName)
    {
        var flat = Path.Combine(assetsDirectory, fileName);
        if (AssetFolderFor(fileName) is not { } folder)
        {
            return flat;
        }

        var subfolder = Path.Combine(assetsDirectory, folder[(AssetsFolder.Length + 1)..]);
        if (!Directory.Exists(subfolder))
        {
            return flat;
        }

        var inside = Path.Combine(subfolder, fileName);
        return !File.Exists(inside) && File.Exists(flat) ? flat : inside;
    }

    /// <summary>
    /// The path to save an asset file to: like <see cref="ResolveAssetPath"/>, but a scaffolded workspace (one that has
    /// the data folder) gets the asset kind's folder created on demand, so an editor added later still files its assets properly.
    /// </summary>
    public static string EnsureAssetPath(string assetsDirectory, string fileName)
    {
        if (AssetFolderFor(fileName) is { } folder && Directory.Exists(Path.Combine(assetsDirectory, DataFolder[(AssetsFolder.Length + 1)..])))
        {
            Directory.CreateDirectory(Path.Combine(assetsDirectory, folder[(AssetsFolder.Length + 1)..]));
        }

        return ResolveAssetPath(assetsDirectory, fileName);
    }

    /// <summary>Finds an asset file by name: its assets folder first, then the source folder (older projects).</summary>
    public static string? FindData(string projectDirectory, string sourceFolder, string fileName)
    {
        var folder = (AssetFolderFor(fileName) ?? DataFolder).Replace('/', Path.DirectorySeparatorChar);
        var candidates = new[]
        {
            Path.Combine(projectDirectory, folder, fileName),
            Path.Combine(projectDirectory, AssetsFolder, fileName),
            Path.Combine(projectDirectory, ResolveSourceFolder(projectDirectory, sourceFolder), fileName),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>Replaces an authored asset as a whole, leaving the previous file available until the write succeeds.</summary>
    public static void WriteAsset(string path, string contents)
    {
        if (File.Exists(path) && File.ReadAllText(path) == contents) return;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, contents);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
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
        text.AppendLine().AppendLine("Built using ClassicStudio and licensed under the GNU General Public License v3 (GPLv3); see `LICENSE-NOTICE.md`.");
        return text.ToString();
    }
}
