using System.Globalization;
using System.Text;
using System.Text.Json;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>Builds the compact runtime tables from the saved editor documents of the four workshop games.</summary>
public static class WorkshopGameAssets
{
    public const string TileFormat = "Portable tiles 8x8 (16 colors)";
    private const int TileCount = 8;
    private const int ArtLimit = 16;

    internal static IReadOnlyList<RetroProjectTemplate> TextTemplates { get; } =
        [PortableGameTemplate.Bellroot, PortableGameTemplate.Floodplain];

    internal static string? Stem(string id) => id switch
    {
        PortableGameTemplate.BellrootId => "bellroot",
        PortableGameTemplate.FloodplainId => "floodplain",
        PortableGameTemplate.KilnId => "kiln_circuit",
        PortableGameTemplate.GlassId => "glass_archive",
        _ => null,
    };

    internal static bool IsTextGame(string id) => id is PortableGameTemplate.BellrootId or PortableGameTemplate.FloodplainId;

    private static bool Compact(string platform) => platform is "c64" or "apple2" or "cpm-z80" or "msx" or "atari8" or "zx-spectrum" or "nes" or "sms" or "gamegear" or "lynx";

    internal static string PlatformFor(string backend, string? hardware) => backend switch
    {
        "retro_gfx_apple2.c" => "apple2",
        "retro_game_cc65.c" when hardware?.StartsWith("apple-", StringComparison.Ordinal) == true => "apple2",
        "retro_gfx_c64.c" or "retro_game_cc65.c" => "c64",
        "retro_gfx_amiga.c" or "retro_game_amiga.c" => "amiga",
        "retro_gfx_dos.c" or "retro_game_dos.c" => "dos-x86",
        "retro_gfx_atarist.c" or "retro_game_atarist.c" => "atari-st",
        "retro_game_cpm.c" or "retro_game_mcc65.c" or "retro_game_z88dk.c" or "retro_game_bbc.c" or "retro_game_cpc.c" or "retro_game_trs80.c" or "retro_game_sorcerer.c" or "retro_game_osborne.c" => "cpm-z80",
        "retro_gfx_atari.c" or "retro_game_atari.c" => "atari8",
        "retro_gfx_spectrum.c" or "retro_game_spectrum.c" => "zx-spectrum",
        "retro_game_vic20.c" => "vic20",
        "retro_gfx_riscos.c" or "retro_game_riscos.c" => AcornComputers.ArchimedesId,
        "retro_gfx_msx.c" or "retro_game_msx.c" => "msx",
        "retro_gfx_nes.c" => Nes.Id,
        // One Sega backend serves both consoles; the profile says which.
        "retro_gfx_sega.c" => hardware == Sega.GameGearProfile ? Sega.GameGearId : Sega.SmsId,
        "retro_gfx_lynx.c" => Lynx.Id,
        MegaDrive.Backend => MegaDrive.Id,
        _ => "mac",
    };

    internal static void Add(Dictionary<string, string> files, string game, string backend, string? hardware)
    {
        if (Stem(game) is null) return;
        var platform = PlatformFor(backend, hardware);
        var compact = Compact(platform);
        if (backend == "retro_gfx_c64.c") files[backend] = $"#define RETRO_C64_MAX_TILES {ArtLimit}\n#define SAVE_POOL 4\n" + files[backend];
        if (backend == "retro_gfx_apple2.c") files[backend] = $"#define RETRO_A2_MAX_TILES {ArtLimit}\n" + files[backend];
        files["game.cmdata"] = WorkshopGameContent.Data(game, compact).ToJson();
        files["controls.cmcfg"] = WorkshopGameContent.Controls(game, platform).ToJson();
        var palette = RetroPalette.Commodore64.Colors;
        if (PaletteCapabilities.For(platform).CanEditColors)
            files["palette.cmspal"] = new PaletteDocument(platform, PaletteCapabilities.For(platform).ModeId, palette).ToJson();
        foreach (var (name, rows) in WorkshopGameContent.Maps(game, compact))
        {
            var map = new TileMap(rows[0].Length, rows.Length);
            for (var y = 0; y < map.Rows; ++y)
            for (var x = 0; x < map.Columns; ++x)
                map.Set(x, y, rows[y][x] == '#' ? 1 : rows[y][x] == '.' ? 0 : rows[y][x] - '0');
            files[name + ".tiles.json"] = JsonSerializer.Serialize(new
            {
                Format = TileFormat, Tiles = WorkshopGameArt.Tiles(game).ToJson(), Map = map.ToJson(),
            });
        }
        if (platform != "cpm-z80") files["cast.cmsprites"] = WorkshopGameArt.Cast(game).ToJson();
        if (game == PortableGameTemplate.BellrootId) files["bell_story.cmscene"] = WorkshopGameContent.Story().ToJson();
        if (game == PortableGameTemplate.KilnId) files["rig.cmanim"] = WorkshopGameContent.Animation().ToJson();
        if (game == PortableGameTemplate.GlassId) files["guards.cments"] = WorkshopGameContent.Patrols().ToJson();

        foreach (var (name, code) in Export(game, platform, files.GetValueOrDefault)) files[name] = code;
        foreach (var script in GameTestGenerator.ForGame(GameTestGames.Find(game)!, files))
            files[script.Name + GameTestScript.FileExtension] = script.ToJson();
    }

    /// <summary>Refreshes generated game tables in the source directory after the user saves editor documents.</summary>
    public static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder, string platform)
    {
        var source = Path.Combine(projectDirectory, sourceFolder);
        if (GameTestGames.Detect(projectDirectory, sourceFolder) is not { } entry || Stem(entry.Id) is null)
            return [];
        var exports = ExportProject(entry.Id, projectDirectory, sourceFolder, platform);
        return exports.Where(file => MacProjectSourceWriter.WriteIfChanged(Path.Combine(source, file.Key), file.Value))
            .Select(file => file.Key).ToArray();
    }

    internal static Dictionary<string, string> ExportProject(string game, string projectDirectory, string sourceFolder, string platform) =>
        Export(game, platform, name => GameWorkspace.FindData(projectDirectory, sourceFolder, name) is { } path ? File.ReadAllText(path) : null);

    internal static Dictionary<string, string> Export(string game, string platform, Func<string, string?> read)
    {
        string Read(string name) => read(name) ?? throw new InvalidDataException($"Missing game asset {name}.");
        var files = new Dictionary<string, string>();
        void Header(string name, string code) => files.Add(name, LicenseHeader.Apply(name, EditorAssetExport.Normalize(code)));
        var data = DataSet.FromJson(Read("game.cmdata"));
        var schema = WorkshopGameContent.Data(game, Compact(platform));
        foreach (var expected in schema.Tables)
        {
            var table = data.FindTable(expected.Name);
            if (table is null || table.Rows.Count != expected.Rows.Count ||
                !table.Columns.Select(c => (c.Name, c.Type)).SequenceEqual(expected.Columns.Select(c => (c.Name, c.Type))) ||
                table.KeyColumn != expected.KeyColumn || (table.KeyColumn is not null &&
                    !table.Rows.Select(row => row[0]).SequenceEqual(expected.Rows.Select(row => row[0]))))
                throw new InvalidDataException($"Keep the game schema and row IDs of {expected.Name}.");
            for (var row = 0; row < table.Rows.Count; ++row)
            for (var col = 0; col < expected.Columns.Count; ++col)
            {
                var cell = table.Rows[row].ElementAtOrDefault(col);
                var rule = expected.Columns[col];
                if (cell is null || (rule.IsInteger && (!DataSet.TryParseInteger(cell, out var value) || value < rule.Min || value > rule.Max)) ||
                    (!rule.IsInteger && (cell.Length > 29 || cell.Any(ch => ch is < ' ' or > '~'))))
                    throw new InvalidDataException($"{table.Name} row {row + 1}: invalid {rule.Name}.");
            }
        }
        var config = ConfigDocument.FromJson(Read("controls.cmcfg"));
        var defaults = WorkshopGameContent.Controls(game, platform);
        if (config.Name != defaults.Name || !config.Actions.Select(a => a.Id).ToHashSet().SetEquals(defaults.Actions.Select(a => a.Id)) ||
            !config.Settings.Select(s => (s.Id, s.Type)).ToHashSet().SetEquals(defaults.Settings.Select(s => (s.Id, s.Type))) ||
            config.Settings.Any(s => s.Type == "choice" && s.Values.Count != defaults.Settings.Single(d => d.Id == s.Id).Values.Count))
            throw new InvalidDataException("Keep the control action IDs and option types used by the game.");
        var cfg = ConfigExporters.ToC(config, platform);
        files.Add("cfg_controls.h", cfg.Header);
        files.Add("cfg_controls.c", cfg.Source);
        Header("expedition_data.h", DataTableExporters.ToC(data));

        var sound = SoundProject.FromJson(Read(GameSoundLibrary.Stem(game) + ".cmsound"));
        EditorAssetExport.RequireValid(GameSoundExporter.Problems(sound));
        var effects = GameSoundExporter.Effects(sound);
        var requiredCues = new[] { "UI", "Hit", "Pickup", "Alarm", "Jingle Victory", "Jingle Defeat", "Jingle Quit" };
        if (requiredCues.Except(effects.Select(effect => effect.Name), StringComparer.Ordinal).Any())
            throw new InvalidDataException("Keep the four named game effects and the Victory, Defeat and Quit jingles.");
        var backend = PortableGameTemplate.GraphicsBackend(platform);
        var silent = backend is null ? null : GameSoundLibrary.SilentBecause(game, backend);
        Header(GameSoundExporter.FileName, GameSoundExporter.Header(sound, silent));
        var sprites = read("cast.cmsprites") is { } art ? SpriteDataset.FromJson(art) : WorkshopGameArt.Cast(game);
        var palette = !sprites.PaletteOverridesLegacy && read("palette.cmspal") is { } ink
            ? PaletteDocument.FromJson(ink).Colors : sprites.Palette;
        if (palette.Count != 16) throw new InvalidDataException("The game palette needs 16 entries.");
        var remap = WorkshopGameArt.Remap(palette);
        var maps = new StringBuilder("typedef struct { unsigned char width, height; const unsigned char *cells;\n" +
            "#if RETRO_GRAPHICS\nconst unsigned char (*pixels)[64];\n#endif\n} ExpeditionMap;\n");
        var mapRows = new StringBuilder();
        var bytes = config.StaticBytes() + GameSoundExporter.Song(sound).Length + effects.Sum(effect => effect.Data.Length + 2) +
            data.Tables.Sum(t => t.Rows.Count * DataTableExporters.RowSize(data, t) +
                t.Rows.Sum(row => row.Where((_, col) => t.Columns[col].Type == DataColumnType.String).Sum(s => s.Length + 1)));
        foreach (var (name, rows) in WorkshopGameContent.Maps(game, Compact(platform)))
        {
            using var json = JsonDocument.Parse(Read(name + ".tiles.json"));
            var map = TileMap.FromJson(json.RootElement.GetProperty("Map").GetString()!);
            var tiles = TileSet.FromJson(json.RootElement.GetProperty("Tiles").GetString()!);
            var minimum = game == PortableGameTemplate.FloodplainId ? 8 : rows[0].Length;
            // The Game Gear keeps the unit panel beside the map, so its Floodplain maps are narrower.
            var maximum = game == PortableGameTemplate.FloodplainId ? platform == Sega.GameGearId ? 8 : 16 : rows[0].Length;
            var maxRows = game == PortableGameTemplate.FloodplainId ? platform == Sega.GameGearId ? 10 : 12 : rows.Length;
            if (map.Columns < minimum || map.Columns > maximum || map.Rows < rows.Length || map.Rows > maxRows ||
                map.MaxTile() > (game == PortableGameTemplate.FloodplainId ? 4 : game == PortableGameTemplate.GlassId ? 5 : 7) ||
                tiles.Count != TileCount || tiles.TileWidth != 8 || tiles.TileHeight != 8 || tiles.ColorCount != 16)
                throw new InvalidDataException($"{name}: use the game's map dimensions and existing tile IDs.");
            maps.AppendLine($"static const unsigned char {name}_cells[] = {{ {WorkshopGameContent.Digits(TileExporters.ToScreenBytes(map))} }};");
            maps.AppendLine("#if RETRO_GRAPHICS");
            maps.Append(WorkshopGameArt.ExportPixels(name + "_pixels", Enumerable.Range(0, TileCount).Select(i => tiles[i]), remap));
            maps.AppendLine("#endif");
            mapRows.AppendLine($"    {{ {map.Columns}, {map.Rows}, {name}_cells");
            mapRows.AppendLine($"#if RETRO_GRAPHICS\n        , {name}_pixels\n#endif\n    }},");
            bytes += map.Columns * map.Rows + TileCount * 64;
        }
        if (mapRows.Length > 0) Header("expedition_maps.h", maps.AppendLine("static const ExpeditionMap expedition_maps[] = {").Append(mapRows).AppendLine("};").ToString());
        var frames = WorkshopGameArt.Frames(sprites, game);
        var terrainSlots = game == PortableGameTemplate.KilnId ? 0 : TileCount;
        var allArt = Enumerable.Range(0, terrainSlots).Select(_ => new IndexedBitmap(8, 8, 16)).Concat(frames).ToArray();
        Header("expedition_art.h", $"#define ART_COUNT {allArt.Length}\n" + WorkshopGameArt.ExportPixels("art_pixels", allArt, remap));
        bytes += allArt.Length * 64;
        if (game == PortableGameTemplate.BellrootId)
        {
            var story = SceneDocument.FromJson(Read("bell_story.cmscene"));
            EditorAssetExport.RequireValid(story.Validate());
            var spots = story.Scenes.SelectMany(scene => scene.Hotspots).ToArray();
            if (story.Name != "bell_story" || spots.Length != 3 || spots.Any(s => s.Use.Length > 30 || s.Use.Any(c => c is < ' ' or > '~')))
                throw new InvalidDataException("The quest needs three ASCII dialogue lines of up to 30 characters.");
            Header("expedition_story.h", story.ToC(platform == "cpm-z80" ? "mac" : platform));
            bytes += 512;
        }
        if (game == PortableGameTemplate.KilnId)
        {
            var animation = AnimationSet.FromJson(Read("rig.cmanim"));
            animation.Validate(sprites);
            var rig = animation.Characters.SingleOrDefault(c => c.Name == "rig")
                ?? throw new InvalidDataException("Keep the rig animation character.");
            if (rig.Sprite != "smelter" || !rig.States.Select(s => s.Name).SequenceEqual(new[] { "idle", "punch", "kick", "block", "special" }) ||
                rig.States.Any(s => s.Frames.Count is < 1 or > 8 || s.Frames.Any(f => f.Boxes.Count > 8)))
                throw new InvalidDataException("Keep the five rig states with up to eight frames and eight boxes per frame.");
            Header("expedition_fight.h", AnimationExporters.ToC(animation, rig, platform, 60));
            bytes += rig.States.Sum(s => 16 + s.Frames.Sum(f => 16 + f.Boxes.Count * 10));
        }
        if (game == PortableGameTemplate.GlassId)
        {
            var entities = EntityDocument.FromJson(Read("guards.cments"));
            Header("expedition_patrols.h", ExportPatrols(entities));
            bytes += 160;
        }
        var errors = new List<string>();
        EditorAssetExport.CheckBudget(errors, bytes, platform);
        EditorAssetExport.RequireValid(errors);
        files["expedition_data.h"] += $"\n/* {EditorAssetExport.SizeLine(bytes, platform)}. */\n";
        return files;
    }

    private static string ExportPatrols(EntityDocument entities)
    {
        EditorAssetExport.RequireValid(entities.Validate());
        if (entities.Patrols.Count is < 3 or > 4)
            throw new InvalidDataException("Keep three to four guard routes for the floor masks.");
        var text = new StringBuilder("typedef struct { const unsigned char *points; unsigned char count, loop, range, slope; } PatrolSpec;\n");
        var specs = new StringBuilder();
        for (var i = 0; i < entities.Patrols.Count; ++i)
        {
            var patrol = entities.Patrols[i];
            var path = entities.FindPath(patrol.Path)!;
            if (path.Kind != PathKind.Polyline || path.Points.Count is < 2 or > 12)
                throw new InvalidDataException("A guard uses two to twelve polyline waypoints.");
            var coords = path.Points.SelectMany(p => new[] { (byte)Math.Clamp((int)p.X / 8, 0, 11), (byte)Math.Clamp((int)p.Y / 8, 0, 7) });
            var slope = Math.Clamp((int)Math.Round(16 * Math.Tan(Math.PI * Math.Min(75, patrol.VisionHalfAngle) / 180)), 0, 60);
            text.AppendLine($"static const unsigned char waypoints_{i}[] = {{ {WorkshopGameContent.Digits(coords)} }};");
            specs.Append(CultureInfo.InvariantCulture,
                $"    {{ waypoints_{i}, {path.Points.Count}, {(path.Closed ? 1 : 0)}, {Math.Clamp((int)patrol.VisionRange / 8, 1, 12)}, {slope} }},\n");
        }
        return text.AppendLine($"#define PATROL_COUNT {entities.Patrols.Count}").AppendLine("static const PatrolSpec patrols[] = {")
            .Append(specs).AppendLine("};").ToString();
    }
}
