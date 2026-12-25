using System.Text;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Assets;

/// <summary>Build-time level headers shared by the workspaces, game templates and game tests.</summary>
public static class LevelProjectAssets
{
    public static IReadOnlyDictionary<string, string> Headers(string project, string sourceFolder, string platform)
    {
        var source = Path.Combine(project, sourceFolder);
        var assets = Path.Combine(project, GameWorkspace.AssetsFolder);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var paths = new[] { Path.Combine(assets, "levels"), assets, source }.Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*" + LevelDocument.FileExtension))
            .DistinctBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            var level = LevelDocument.Load(path);
            var maze = level.Name is "maze" or "maze2" or "maze3" && File.Exists(Path.Combine(source, "maze_engine.h"));
            var header = maze ? MazeLevelHeader(level, platform) : LevelExporters.ToC(level, platform).Header;
            if (!headers.TryAdd(level.Name + "_level.h", header))
                throw new InvalidDataException($"Duplicate level name '{level.Name}'.");
            if (level.Name == "maze" && maze && File.Exists(Path.Combine(source, "maze_gfx.h")) &&
                File.ReadAllText(Path.Combine(source, "maze_gfx.h")).Contains("\"maze_art.h\"", StringComparison.Ordinal))
            {
                var sprites = GameWorkspace.FindData(project, sourceFolder, "maze.cmsprites")
                    ?? throw new InvalidDataException("Missing the Cellar Chase sprite dataset.");
                headers["maze_art.h"] = MazeArtHeader(level, SpriteDataset.FromJson(File.ReadAllText(sprites)));
            }
        }
        return headers;
    }

    public static IReadOnlyList<string> Refresh(string project, string sourceFolder, string platform) =>
        Headers(project, sourceFolder, platform)
            .Where(item => MacProjectSourceWriter.WriteIfChanged(Path.Combine(project, sourceFolder, item.Key), item.Value))
            .Select(item => item.Key).ToArray();

    internal static string MazeLevelHeader(LevelDocument level, string platform)
    {
        if (level.Name is not ("maze" or "maze2" or "maze3") || level.Width != 27 || level.Height != 17 || level.ArrayName != level.Name + "_rows" || level.Encoding != LevelEncoding.StringRows ||
            !level.GridValidation || !level.Objects.Select(obj => obj.Symbol).Order().SequenceEqual(new byte?[] { (byte)'A', (byte)'B', (byte)'P' }) ||
            !level.Tiles.Select(tile => tile.Value).Order().SequenceEqual(" #.o".Select(c => (byte)c).Order()))
            throw new InvalidDataException("Cellar Chase needs its 27 x 17 string map, four maze tiles and one P, A and B start.");
        return LevelExporters.ToC(level, platform, includeLayers: false).Header;
    }

    internal static string MazeArtHeader(LevelDocument level, SpriteDataset dataset)
    {
        const string digits = "0123456789abcdef.";
        string[] actors = ["player_open", "player_closed", "ghost_a0", "ghost_a1", "ghost_b0", "ghost_b1", "fright0", "fright1"];
        var tiles = DatasetTiles.Items(dataset);
        if (dataset.Palette.Count < 16) throw new InvalidDataException("Cellar Chase needs 16 logical palette entries.");
        var remap = WorkshopGameArt.Remap(dataset.Palette.Take(16).ToArray());
        var art = " #.o".Select(symbol =>
        {
            var id = level.Tiles.First(tile => tile.Value == symbol).Art;
            if (id < 0 || id >= tiles.Length) throw new InvalidDataException("Assign art to every Cellar Chase maze tile.");
            return tiles[id];
        }).Concat(actors.Select(name => dataset.Sprites.FirstOrDefault(sprite => sprite.Name == name)
            ?? throw new InvalidDataException($"Missing Cellar Chase sprite '{name}'.")));
        var text = new StringBuilder("""
            #ifndef CMS_MAZE_ART_H
            #define CMS_MAZE_ART_H

            enum { MAZE_FLOOR, MAZE_WALL, MAZE_DOT, MAZE_PELLET, MAZE_PLAYER_OPEN, MAZE_PLAYER_CLOSED, MAZE_GHOST_A0, MAZE_GHOST_A1,
                   MAZE_GHOST_B0, MAZE_GHOST_B1, MAZE_FRIGHT0, MAZE_FRIGHT1, MAZE_ART_COUNT };
            static const char *const art_maze[MAZE_ART_COUNT][8] = {
            """).AppendLine();
        foreach (var sprite in art)
        {
            if (sprite.Width != 8 || sprite.Height != 8 || sprite.Frames.Count == 0 || sprite.ColorCount > 17)
                throw new InvalidDataException($"Cellar Chase art '{sprite.Name}' needs an 8 x 8 indexed frame.");
            var bitmap = sprite.Frames[0];
            text.Append("    {");
            for (var y = 0; y < 8; y++)
            {
                if (y != 0) text.Append(", ");
                text.Append('"');
                for (var x = 0; x < 8; x++)
                {
                    var color = bitmap.Get(x, y);
                    text.Append(color == 16 ? '.' : digits[remap[color]]);
                }
                text.Append('"');
            }
            text.AppendLine("},");
        }
        text.AppendLine("};").AppendLine("#endif");
        return LicenseHeader.Apply("maze_art.h", EditorAssetExport.Normalize(text.ToString()));
    }
}
