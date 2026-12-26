
using System.Globalization;
using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Platforms.Source;

public static class MarsProjectAssets
{
    /// <summary>The C64 Ultimate edition with 16 x 16 pixel tiles (turbo, REU, cartridge).</summary>
    public const string LargeTemplateId = "mars-conquest-large" + PortableGameTemplate.GraphicsSuffix;

    internal const string LargeArtName = "mars_large.cmsprites";

    public static RetroProjectTemplate LargeTemplate { get; } = new(LargeTemplateId, "Mars Conquest (large tiles, U64 turbo)",
        "The Ultimate edition with 16 x 16 pixel tiles, 48 MHz turbo where there is a U64, tiles in a 16 MB REU and a cartridge image.",
        RetroSoftwareType.Game);

    /// <summary>Turns the files of the Ultimate edition into the large tile edition.</summary>
    internal static void MakeLarge(Dictionary<string, string> files)
    {
        var edition = MarsEdition.For("retro_gfx_c64.c", PlatformFamily.UltimateU64) with { Large = true };
        files["mars_edition.h"] = EditionHeader(edition);
        files["retro_gfx_c64.c"] = EditorAssetExport.RuntimeFile("mars_large.c");
        files[LargeArtName] = EditorAssetExport.RuntimeFile(LargeArtName);
        foreach (var (name, value) in Export(edition, files.GetValueOrDefault)) files[name] = value;
    }

    internal static void Add(Dictionary<string, string> files, string backend, string? hardware)
    {
        var edition = MarsEdition.For(backend, hardware);
        var tech = MarsContent.Tech(edition);
        var art = MarsArt.Create(edition, tech, out var units);
        files["mars.cmdata"] = MarsContent.Data(edition).ToJson();
        files["mars.cmtech"] = tech.ToJson();
        files["mars.cmunit"] = units.ToJson();
        files["mars.cmsprites"] = art.ToJson();
        if (!edition.Native) files["mars.cmspal"] = new PaletteDocument(edition.Platform, PaletteCapabilities.For(edition.Platform).ModeId, art.Palette).ToJson();
        files["mars.cmsound"] = GameSoundLibrary.Create(PortableGameTemplate.MarsId, edition.Platform).ToJson();
        files["mars.cmcfg"] = MarsContent.Controls(edition).ToJson();
        for (var i = 0; i < MarsContent.MapNames.Length; i++)
            files[MarsContent.MapNames[i] + ".cmlevel"] = MarsContent.Map(edition, i).ToJson();

        files["mars_target.h"] = EditorAssetExport.RuntimeFile(edition.Native ? "mars_mono.h" : $"mars_{(edition.Id == "c128" ? "vic" : edition.Id)}.h");
        if (edition.Native)
        {
            // The 1-bit editions draw natively (mars_mono.h): the project's graphics backend is the Mars specific Hercules or
            // Macintosh renderer, not the portable 256 x 192 canvas.
            files["mars_mono_font.h"] = EditorAssetExport.RuntimeFile("mars_mono_font.h");
            if (backend == "retro_gfx_dos.c") files[backend] = EditorAssetExport.RuntimeFile("mars_herc.c");
            else if (backend == "retro_gfx_mac.c") files[backend] = EditorAssetExport.RuntimeFile("mars_mac1.c");
            else if (backend == "retro_gfx_atarist.c") files[backend] = EditorAssetExport.RuntimeFile("mars_st1.c");
            files.Remove("retro_gfx_dirty.h");
            files.Remove("retro_mono_canvas.h");
            files.Remove("retro_gfx_fps.h");
        }

        files["mars_edition.h"] = EditionHeader(edition);
        if (edition.Id == "ultimate" && backend != "retro_gfx_host.c")
            files["main.c"] = "#ifdef __CC65__\n#include \"u64_reu.h\"\n#include \"u64_turbo.h\"\n#include \"u64_detect.h\"\n#endif\n" + files["main.c"];
        if (backend == "retro_gfx_c64.c")
        {
            files[backend] = EditorAssetExport.RuntimeFile("mars_vicii.c");
            files["retro_hgr_font.h"] = EditorAssetExport.RuntimeFile("retro_hgr_font.h");
        }
        if (backend == "retro_gfx_apple2.c")
        {
            files[backend] = EditorAssetExport.RuntimeFile("mars_hgr.c");
            files["retro_aux.h"] = EditorAssetExport.RuntimeFile("retro_aux.h");
        }
        if (backend is "retro_gfx_mac.c" or "retro_gfx_amiga.c" or "retro_gfx_atarist.c" && !edition.Native)
            files[backend] = "#define RETRO_MARS_POINTER 1\n" + files[backend];
        if (backend is "retro_gfx_mac.c" or "retro_gfx_amiga.c" or "retro_gfx_dos.c" or "retro_gfx_atarist.c" && !edition.Native)
            files[backend] = "#define RETRO_MARS_PALETTE 1\n" + files[backend];

        foreach (var (name, value) in Export(edition, files.GetValueOrDefault)) files[name] = value;
        foreach (var script in GameTestGenerator.ForGame(GameTestGames.Find(PortableGameTemplate.MarsId)!, files))
            files[script.Name + GameTestScript.FileExtension] = script.ToJson();
    }

    private static string EditionHeader(MarsEdition edition) => FormattableString.Invariant($"""
        #define MARS_SIZE {edition.Size}
        #define MARS_CAP {edition.Cap}
        #define MARS_SLICE {edition.Slice}
        #define MARS_COMPACT {(edition.Compact ? 1 : 0)}
        #define MARS_MONO {(edition.Mono ? 1 : 0)}
        #define MARS_MISSIONS {MarsContent.Missions}
        {NativeLines(edition)}
        #define MARS_EDITION_{edition.Id.ToUpperInvariant()} 1
        {(edition.Large ? "#define MARS_LARGE 1\n#define MARS_CELL 16" : "")}
        #if defined(__CC65__) && (defined(MARS_EDITION_VIC) || defined(MARS_EDITION_C128) || defined(MARS_EDITION_ULTIMATE))
        #define MARS_NATIVE_VIC 1
        #endif
        """) + "\n";

    private static string NativeLines(MarsEdition edition) => !edition.Native ? "" : FormattableString.Invariant($"""
        #define MARS_NATIVE_MONO 1
        #define MARS_SCREEN_W {edition.ScreenWidth}
        #define MARS_SCREEN_H {edition.ScreenHeight}
        #define MARS_VIEW_COLS {edition.ViewColumns}
        #define MARS_VIEW_ROWS {edition.ViewRows}
        """);

    public static IReadOnlyList<string> Refresh(string project, string sourceFolder)
    {
        var source = Path.Combine(project, sourceFolder);
        if (!File.Exists(Path.Combine(source, "mars_engine.h"))) return [];
        var exports = ExportProject(project, sourceFolder);
        return exports.Where(file => MacProjectSourceWriter.WriteIfChanged(Path.Combine(source, file.Key), file.Value))
            .Select(file => file.Key).ToArray();
    }

    internal static Dictionary<string, string> ExportProject(string project, string sourceFolder)
    {
        var source = Path.Combine(project, sourceFolder);
        var target = File.ReadAllText(Path.Combine(source, "mars_edition.h"));
        var backend = Directory.EnumerateFiles(source, "retro_gfx_*.c").Select(Path.GetFileName).Single();
        var profile = target.Contains("#define MARS_EDITION_ULTIMATE 1", StringComparison.Ordinal) ? PlatformFamily.UltimateU64 :
            target.Contains("#define MARS_EDITION_C128 1", StringComparison.Ordinal) ? "c128-native-40" :
            target.Contains("MARS_MONO 1", StringComparison.Ordinal) ? "mac-plus-68k" : "dos-80386-vga";
        if (backend == "retro_gfx_desk.c") backend = "retro_gfx_atarist.c";   // the windowed edition of the ST colour game
        if (backend == "retro_gfx_dos.c" && profile == "mac-plus-68k")
            profile = target.Contains("MARS_NATIVE_MONO 1", StringComparison.Ordinal) ? "dos-8088-hercules" : "dos-8088-cga-640";
        else if (backend == "retro_gfx_dos.c" && target.Contains("MARS_SIZE 48", StringComparison.Ordinal))
            profile = "dos-8088-cga-320-palette1";
        if (backend == "retro_gfx_atarist.c")
            profile = target.Contains("MARS_NATIVE_MONO 1", StringComparison.Ordinal) ? "atari-st-mono" : "atari-st-color";
        var edition = MarsEdition.For(backend!, profile);
        if (target.Contains("#define MARS_LARGE 1", StringComparison.Ordinal)) edition = edition with { Large = true };
        return Export(edition, file => GameWorkspace.FindData(project, sourceFolder, file) is { } path ? File.ReadAllText(path) : null);
    }

    internal static Dictionary<string, string> Export(MarsEdition edition, Func<string, string?> read)
    {
        string Read(string name) => read(name) ?? throw new InvalidDataException($"Missing Mars Conquest asset '{name}'.");
        var tech = TechDocument.FromJson(Read("mars.cmtech"));
        var unit = UnitDocument.FromJson(Read("mars.cmunit"));
        var data = DataSet.FromJson(Read("mars.cmdata"));
        var sprites = SpriteDataset.FromJson(Read("mars.cmsprites"));
        var controls = ConfigDocument.FromJson(Read("mars.cmcfg"));
        var expected = MarsContent.Data(edition);
        EditorAssetExport.RequireValid(data.Validate().Select(issue => issue.ToString()).ToArray());
        EditorAssetExport.RequireValid(unit.Validate(sprites));
        foreach (var table in expected.Tables)
        {
            var actual = data.FindTable(table.Name);
            if (actual is null || !actual.Columns.Select(c => (c.Name, c.Type)).SequenceEqual(table.Columns.Select(c => (c.Name, c.Type))) ||
                actual.Rows.Count != table.Rows.Count || table.KeyColumn is not null &&
                !table.Rows.Select(row => row[0]).ToHashSet(StringComparer.Ordinal).SetEquals(actual.Rows.Select(row => row[0])))
                throw new InvalidDataException($"Keep the columns and row IDs of '{table.Name}'.");
            foreach (var row in actual.Rows)
            for (var i = 0; i < row.Count; i++)
                if (table.Columns[i].IsInteger && (!DataSet.TryParseInteger(row[i], out var value) || value < table.Columns[i].Min || value > table.Columns[i].Max))
                    throw new InvalidDataException($"{table.Name}: '{table.Columns[i].Name}' is out of range.");
        }

        var expectedIds = MarsContent.Tech(edition).Nodes.Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
        if (!expectedIds.SetEquals(tech.Nodes.Select(n => n.Id)) || !expectedIds.SetEquals(unit.Units.Select(u => u.Id)))
            throw new InvalidDataException("Keep the edition's unit and tech identifiers. Edit their properties in the corresponding asset.");
        if (controls.Name != "mars" || !MarsContent.Controls(edition).Actions.Select(a => a.Id).ToHashSet().SetEquals(controls.Actions.Select(a => a.Id)) ||
            controls.Players.Max != 1)
            throw new InvalidDataException("Keep the Mars action IDs and one player in the controls document.");

        var refs = data.Tables.Where(t => t.Name is "structures" or "units")
            .SelectMany(t => t.Rows.Select(r => (Key: t.Name + "." + r[0], Row: r))).ToDictionary(t => t.Key, t => t.Row);
        var ids = tech.Nodes.Select((n, i) => (n.Id, i)).ToDictionary(t => t.Id, t => t.i);
        var blueprints = unit.Units.ToDictionary(u => u.Id, StringComparer.Ordinal);
        var result = new Dictionary<string, string> { ["tech_table.h"] = TechExporters.ToHeader(tech, refs.Keys.ToHashSet(), "castrum") };
        var settings = ConfigExporters.ToC(controls, edition.Platform);
        result["cfg_mars.h"] = settings.Header;
        result["cfg_mars.c"] = settings.Source;

        var tableText = new StringBuilder("#ifndef CMS_MARS_DATA_H\n#define CMS_MARS_DATA_H\n#include \"tech_table.h\"\n");
        void Line(FormattableString text) => tableText.Append(text.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var id in MarsContent.EntryIds) Line($"#define MARS_{id.ToUpperInvariant()} {ids.GetValueOrDefault(id, 255)}");
        for (var i = 0; i < MarsContent.Objectives.Length; i++) Line($"#define MARS_GOAL_{MarsContent.Objectives[i].ToUpperInvariant()} {i}");
        Line($"typedef struct MarsStat {{ const char *name; unsigned short cost, time, hp; unsigned char damage, range, speed; signed char power; unsigned char w, h, members, structure; }} MarsStat;");
        Line($"static const MarsStat mars_stats[TECH_COUNT] = {{");
        foreach (var node in tech.Nodes)
        {
            if (node.DataRef != (node.Kind == "structure" ? "structures." : "units.") + node.Id)
                throw new InvalidDataException($"{node.Id}: the data reference must point to the matching stats row.");
            var row = refs[node.DataRef];
            var bp = blueprints[node.Id];
            if (bp.DataRef != node.DataRef) throw new InvalidDataException($"{node.Id}: the unit and tech data links must agree.");
            Line($"    {{ {GameAssetJson.CString(row[1])}, {row[2]}, {Parse(row[3]) * 10}, {row[4]}, {row[5]}, {row[6]}, {row[7]}, {row[8]}, {bp.Width}, {bp.Height}, {bp.Members}, {(node.Kind == "structure" ? 1 : 0)} }},");
        }
        Line($"}};");
        Line($"typedef struct MarsEconomy {{ unsigned char objective; unsigned short start, goal, trial; unsigned char load, harvest, unload, repair; unsigned short upgrade; }} MarsEconomy;");
        Line($"static const MarsEconomy mars_economy[] = {{");
        var objectives = new List<int>();
        foreach (var row in data.FindTable("economy")!.Rows)
        {
            var objective = Array.IndexOf(MarsContent.Objectives, row[0]);
            if (objective < 0) throw new InvalidDataException($"economy: the objective '{row[0]}' is not one of {string.Join(", ", MarsContent.Objectives)}.");
            objectives.Add(objective);
            Line($"    {{ {objective}, {Numbers(row.Skip(1).Select(Parse))} }},");
        }
        Line($"}};");
        Line($"typedef struct MarsAi {{ unsigned short first, interval, start; unsigned char size, growth, retreat, harvesters, difficulty; unsigned char order[8], wave[8]; }} MarsAi;");
        Line($"static const MarsAi mars_ai[] = {{");
        foreach (var row in data.FindTable("ai")!.Rows)
        {
            var order = Sequence(row[8], "AI build order");
            var wave = Sequence(row[9], "AI army");
            Line($"    {{ {Parse(row[0]) * 10}, {Parse(row[1]) * 10}, {row[4]}, {row[2]}, {row[3]}, {row[5]}, {row[6]}, {row[7]}, {{ {order} }}, {{ {wave} }} }},");
        }
        Line($"}};");
        foreach (var row in data.FindTable("story")!.Rows)
        {
            if (row[1].Length > 600 || row[1].Any(c => c is < ' ' or > '~'))
                throw new InvalidDataException($"Story line '{row[0]}' needs up to 600 printable ASCII characters.");
            tableText.Append(GameAssetJson.Strings("mars_story_" + row[0], Wrap(row[1], edition.Native ? (edition.Id is "mac" or "stmono" ? 56 : 76) : 29).Append("").ToArray()));
        }
        tableText.Append("static const char *const *const mars_story_briefs[] = { " +
            string.Join(", ", Enumerable.Range(1, MarsContent.Missions).Select(i => "mars_story_brief" + i)) + " };\n");
        Line($"#endif");
        Header("mars_data.h", tableText.ToString());

        var mapText = new StringBuilder("""
            typedef struct MarsSpawn { unsigned char type, team, x, y; } MarsSpawn;
            typedef struct MarsOreSetup { unsigned char x, y; unsigned short amount; } MarsOreSetup;
            typedef struct MarsMap {
                unsigned char size, spawns, ores, beacon_x, beacon_y;
                const unsigned char *terrain; /* Run length encoded rows: (length - 1) * 16 + tile. */
                const MarsSpawn *spawn;
                const MarsOreSetup *ore;
            } MarsMap;
            """ + "\n");
        var maps = new StringBuilder();
        var staticBytes = 0;
        for (var i = 0; i < MarsContent.MapNames.Length; i++)
        {
            var level = LevelDocument.FromJson(Read(MarsContent.MapNames[i] + ".cmlevel"));
            if (level.Name != MarsContent.MapNames[i] || level.Width != (i == MarsContent.Missions ? 16 : edition.Size) || level.Height != level.Width ||
                level.Tiles.Count != 16 || !level.Tiles.Select(t => t.Name).SequenceEqual(MarsContent.TileNames))
                throw new InvalidDataException($"{MarsContent.MapNames[i]}: keep the edition's map dimensions and terrain IDs.");
            EditorAssetExport.RequireValid(level.Validate(edition.Platform));
            var terrain = Enumerable.Range(0, level.Cells.Length).Select(cell =>
                level.Tiles[level.Cells[cell]].Solid || level.Collision.Length != 0 && (level.Collision[cell] & 1) != 0
                    ? (byte)(level.Cells[cell] == 5 ? 5 : 6) : level.Cells[cell]).ToArray();
            var ore = level.Objects.Where(o => o.Kind == "ferrite").ToArray();
            var beacons = level.Objects.Where(o => o.Kind == "beacon").ToArray();
            var spawns = level.Objects.Where(o => o.Kind is not ("ferrite" or "beacon")).ToArray();
            var reach = i < MarsContent.Missions && objectives[i] == Array.IndexOf(MarsContent.Objectives, "reach");
            if (beacons.Length > 1 || reach && beacons.Length == 0)
                throw new InvalidDataException($"{level.Name}: place one beacon for a 'reach' mission.");
            if (ore.Length is < 1 or > 16 || spawns.Length > edition.Cap - 4)
                throw new InvalidDataException($"{level.Name}: use 1 to 16 ore objects and leave four free actor slots.");
            var occupied = new HashSet<int>();
            var starts = new int[] { -1, -1 };
            mapText.Append(GameAssetJson.Bytes(level.Name + "_tiles", RunLengths(terrain, level.Width)));
            mapText.Append($"static const MarsSpawn {level.Name}_spawns[] = {{\n");
            foreach (var o in spawns)
            {
                if (!ids.TryGetValue(o.Kind, out var id)) throw new InvalidDataException($"{level.Name}: unknown actor '{o.Kind}'.");
                var team = Property(o, "side", 0, 1);
                var bp = blueprints[o.Kind];
                if (o.Kind == "castrum")
                {
                    if (starts[team] >= 0) throw new InvalidDataException($"{level.Name}: place one Castrum for each side.");
                    starts[team] = o.Y * level.Width + o.X;
                }
                for (var y = o.Y; y < o.Y + bp.Height; y++)
                for (var x = o.X; x < o.X + bp.Width; x++)
                    if (x >= level.Width || y >= level.Height || terrain[y * level.Width + x] is 5 or 6 ||
                        !occupied.Add(y * level.Width + x))
                        throw new InvalidDataException($"{level.Name}: {o.Kind} at {o.X},{o.Y} has an obstructed footprint.");
                mapText.Append(CultureInfo.InvariantCulture, $"    {{ {id}, {team}, {o.X}, {o.Y} }},\n");
            }
            mapText.Append($"}};\nstatic const MarsOreSetup {level.Name}_ore[] = {{\n");
            var deposits = new HashSet<int>();
            foreach (var o in ore)
            {
                var cell = o.Y * level.Width + o.X;
                if (terrain[cell] != 7 || occupied.Contains(cell) || !deposits.Add(cell))
                    throw new InvalidDataException($"{level.Name}: put each ferrite object on a free ferrite tile.");
                mapText.Append(CultureInfo.InvariantCulture, $"    {{ {o.X}, {o.Y}, {Property(o, "amount", 100, 16000)} }},\n");
            }
            mapText.Append("};\n");
            if (starts.Any(start => start < 0))
                throw new InvalidDataException($"{level.Name}: place one Castrum for each side.");
            foreach (var start in starts)
                if (!Reachable(start, level.Width, terrain, occupied).Overlaps(deposits))
                    throw new InvalidDataException($"{level.Name}: each Castrum needs a route to ferrite.");
            // Both camps and the beacon must be connected, or no army could ever finish the mission.
            var fromHome = Reachable(starts[0], level.Width, terrain, occupied);
            var enemy = starts[1];
            if (!new[] { enemy - 1, enemy + 2, enemy - level.Width, enemy + 2 * level.Width }.Any(fromHome.Contains) ||
                beacons.Any(b => !fromHome.Contains(b.Y * level.Width + b.X)))
                throw new InvalidDataException($"{level.Name}: the camps and the beacon need a route between them.");

            var beacon = beacons.FirstOrDefault();
            if (i == MarsContent.Missions) maps.AppendLine("#ifdef RETRO_TEST_HOOKS");
            maps.Append(CultureInfo.InvariantCulture,
                $"    {{ {level.Width}, {spawns.Length}, {ore.Length}, {beacon?.X ?? 255}, {beacon?.Y ?? 255}, {level.Name}_tiles, {level.Name}_spawns, {level.Name}_ore }},\n");
            if (i == MarsContent.Missions) maps.AppendLine("#endif");
            staticBytes += RunLengths(terrain, level.Width).Length + spawns.Length * 4 + ore.Length * 4;
        }
        var exportedMaps = mapText.ToString();
        var testOffset = exportedMaps.IndexOf("static const unsigned char test_map_tiles", StringComparison.Ordinal);
        Header("mars_maps.h", exportedMaps[..testOffset] + "#ifdef RETRO_TEST_HOOKS\n" + exportedMaps[testOffset..] + "#endif\n" +
            "static const MarsMap mars_maps[] = {\n" + maps + "};\n");

        var artRows = new List<byte[]>();
        var artText = new StringBuilder();
        var unitCell = edition.Native ? MarsMonoArt.Cell : 8;
        if (edition.Native && unit.CellSize != unitCell) throw new InvalidDataException("The 1-bit unit set uses 16 pixel cells.");
        var palette = edition.Native ? [] : PaletteDocument.FromJson(Read("mars.cmspal")).Colors;
        if (!edition.Native && palette.Count != 16) throw new InvalidDataException("Mars needs a 16-entry palette.");
        if (!edition.Native)
            Header("mars_palette.h", "static const unsigned char mars_rgb[16][3] = {\n" +
                string.Join("\n", palette.Select(c => FormattableString.Invariant($"    {{ {c.Red}, {c.Green}, {c.Blue} }},"))) + "\n};\n");
        // Map the edited RGB palette to the logical pens before C64/IIe convert their native tiles.
        var remap = edition.Native ? new int[16] : LogicalPens(palette, sprites.Palette, edition);
        var large = edition.Large ? new LargeAtlas(SpriteDataset.FromJson(Read(LargeArtName))) : null;
        foreach (var name in MarsContent.TileNames)
        {
            artRows.Add(Cell(FindSprite(name).Frames[0], 0, 0, enemy: false));
            large?.Add(name, 0, 0, 0, enemy: false);
        }

        foreach (var extra in new[] { "heading_eagle", "effect_smoke", "effect_blast", "selection" })
        {
            artText.Append(CultureInfo.InvariantCulture, $"#define MARS_ART_{extra.ToUpperInvariant()} {artRows.Count}\n");
            artRows.Add(Cell(FindSprite(extra).Frames[0], 0, 0, enemy: false));
            large?.Add(extra, 0, 0, 0, enemy: false);
        }
        artText.Append(CultureInfo.InvariantCulture, $"#define MARS_ART_DUST {artRows.Count}\n");
        for (var i = 0; i < 4; i++)
        {
            var frames = FindSprite("ferrite").Frames;
            artRows.Add(Cell(frames[i % frames.Count], 0, 0, enemy: false));
            large?.Add("ferrite", i, 0, 0, enemy: false);
        }
        artText.Append("static const unsigned char mars_stamp[TECH_COUNT][2] = {\n");
        foreach (var node in tech.Nodes)
        {
            var bp = blueprints[node.Id];
            var first = artRows.Count;
            var centered = unit.Compose(bp, sprites, edition.Native ? 0 : 2);
            var hostile = edition.Native ? unit.Compose(bp, sprites, 1) : centered;
            var extent = bp.Width * bp.Height;
            var compactStamp = edition.Compact || edition.Id == "ultimate" && !edition.Large;
            for (var team = 0; team < (compactStamp ? 1 : 2); team++)
            for (var tile = 0; tile < (compactStamp ? 1 : extent); tile++)
            {
                var mini = compactStamp && extent > 1 ? Downsample(centered) : centered;
                artRows.Add(Cell(team != 0 ? hostile : mini, tile % bp.Width * unitCell, tile / bp.Width * unitCell, team != 0));
                large?.Add(node.Id, 0, tile % bp.Width, tile / bp.Width, team != 0, bp.Width, bp.Height);
            }
            artText.Append(CultureInfo.InvariantCulture, $"    {{ {first}, {(compactStamp ? first : first + extent)} }},\n");
        }
        artText.Append("};\n");
        if (large is not null)
        {
            // Further frames of the large "rock" sprite are variants of open rock; the view picks one by map position.
            var variants = Math.Min(large.Frames("rock"), LargeAtlas.RockVariants) - 1;
            artText.Append(CultureInfo.InvariantCulture, $"#define MARS_ART_ROCKS {artRows.Count}\n#define MARS_ART_ROCK_COUNT {variants + 1}\n");
            for (var frame = 1; frame <= variants; frame++)
            {
                artRows.Add(Cell(FindSprite("rock").Frames[0], 0, 0, enemy: false));
                large.Add("rock", frame, 0, 0, enemy: false);
            }
        }
        if (artRows.Count >= 128) throw new InvalidDataException("The tile atlas must fit 127 tile IDs.");
        if (large is not null) result[LargeAtlas.FileName] = large.Assembly();
        Header("mars_art_count.h", FormattableString.Invariant($"#define MARS_ART_COUNT {artRows.Count}\n"));
        artText.Append("#include \"mars_art_count.h\"\n#ifndef MARS_NATIVE_VIC\n");
        if (edition.Native) artText.Append("/* 1-bit 16 x 16 cells: 16 rows of two bytes, bit 7 is the leftmost pixel, 1 = ink. */\n");
        artText.Append("static const unsigned char mars_pixels[MARS_ART_COUNT][32] = {\n");
        foreach (var row in artRows) artText.Append($"    {{ {Numbers((edition.Native ? row : Pack(row)).Select(b => (int)b))} }},\n");
        Header("mars_art.h", artText.Append("};\n#endif\n").ToString());
        if (edition.Platform == "c64")
        {
            var vic = artRows.Select((pixels, tile) => EncodeVicCharacter(pixels, tile is 3 or >= 8 and <= 15)).ToArray();
            Header("mars_vic_art.h", GameAssetJson.Bytes("mars_vic_glyphs", vic.SelectMany(tile => tile.Glyph).ToArray()) +
                GameAssetJson.Bytes("mars_vic_colors", vic.Select(tile => tile.Color).ToArray()));
        }

        var sound = SoundProject.FromJson(Read("mars.cmsound"));
        EditorAssetExport.RequireValid(GameSoundExporter.Problems(sound));
        var soundText = new StringBuilder();
        var effects = GameSoundExporter.Effects(sound);
        foreach (var (cue, i) in effects.Select((cue, i) => (cue, i)))
        {
            soundText.Append($"#define MARS_SFX_{cue.Name.ToUpperInvariant().Replace(' ', '_')} {i}\n");
            soundText.Append(GameAssetJson.Bytes("mars_cue_" + i, cue.Data));
        }
        foreach (var cue in new[] { "Harvest", "Complete", "Ready", "Placed", "Shot", "Explosion", "Under attack", "Jingle Victory", "Jingle Defeat" })
            if (!effects.Any(e => e.Name == cue)) throw new InvalidDataException($"Keep the sound cue '{cue}'.");
        soundText.Append("static const unsigned char *const mars_cues[] = { " +
            string.Join(", ", Enumerable.Range(0, effects.Count).Select(i => "mars_cue_" + i)) + " };\n");
        if (edition.Id != "iie")
        {
            for (var mission = 0; mission < 2; mission++)
            {
                var copy = SoundProject.FromJson(sound.ToJson());
                var phrase = copy.Patterns.FindIndex(p => p.Name == (mission == 0 ? "Red Plain" : "Valley of Winds"));
                if (phrase < 0) throw new InvalidDataException("Keep both named mission themes.");
                copy.Order.Clear();
                copy.Order.Add(phrase);
                soundText.Append(GameAssetJson.Bytes("mars_song_" + mission, GameSoundExporter.Song(copy)));
            }
        }
        Header("mars_sound.h", soundText.ToString());
        var bytes = staticBytes + artRows.Count * 32 + tech.Nodes.Count * 32 + controls.StaticBytes() +
            effects.Sum(e => e.Data.Length) + data.FindTable("story")!.Rows.Sum(r => r[1].Length + 100);
        var errors = new List<string>();
        EditorAssetExport.CheckBudget(errors, bytes, edition.Platform);
        EditorAssetExport.RequireValid(errors);
        result["mars_data.h"] += "/* " + EditorAssetExport.SizeLine(bytes, edition.Platform) + ". */\n";
        return result;

        void Header(string name, string text) => result[name] = LicenseHeader.Apply(name, EditorAssetExport.Normalize(text));
        DatasetSprite FindSprite(string name) => sprites.Sprites.FirstOrDefault(sprite => sprite.Name == name && sprite.Width == unitCell && sprite.Height == unitCell &&
            sprite.Frames.Count != 0) ?? throw new InvalidDataException($"Missing {unitCell} by {unitCell} sprite '{name}'.");
        byte[] Cell(IndexedBitmap image, int left, int top, bool enemy) => edition.Native ? Pixels1(image, left, top) : Pixels(image, left, top, enemy, remap);
        string Sequence(string input, string name)
        {
            var actors = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (actors.Length is < 1 or > 7 || actors.Any(id => !ids.ContainsKey(id))) throw new InvalidDataException($"{name}: use 1 to 7 known IDs.");
            return Numbers(actors.Select(id => ids[id]).Concat(Enumerable.Repeat(255, 8 - actors.Length)));
        }
    }

    private static int Parse(string value) => (int)(DataSet.TryParseInteger(value, out var n) ? n : throw new InvalidDataException($"Invalid integer '{value}'."));
    private static string Numbers(IEnumerable<int> values) => string.Join(", ", values.Select(i => i.ToString(CultureInfo.InvariantCulture)));
    private static byte[] Pack(byte[] values) => values.Chunk(2).Select(pair => (byte)(pair[0] | (pair[1] << 4))).ToArray();

    private static int Property(LevelObject o, string key, int low, int high)
    {
        if (o.Properties?.TryGetValue(key, out var text) == true && DataSet.TryParseInteger(text, out var number) && number >= low && number <= high)
            return (int)number;
        throw new InvalidDataException($"{o.Kind} at {o.X},{o.Y}: set '{key}' between {low} and {high}.");
    }

    /// <summary>One byte per run of equal tiles, (length - 1) in the high half; a run never crosses a row.</summary>
    internal static byte[] RunLengths(byte[] tiles, int width)
    {
        var runs = new List<byte>();
        for (var row = 0; row < tiles.Length; row += width)
        for (var x = 0; x < width;)
        {
            var length = 1;
            while (length < 16 && x + length < width && tiles[row + x + length] == tiles[row + x]) length++;
            runs.Add((byte)((length - 1) << 4 | tiles[row + x]));
            x += length;
        }

        return [.. runs];
    }

    /// <summary>The cells a unit can walk to from a Castrum, leaving its initially occupied footprint.</summary>
    private static HashSet<int> Reachable(int start, int size, byte[] tiles, HashSet<int> occupied)
    {
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>();
        foreach (var cell in new[] { start, start + 1, start + size, start + size + 1 })
            if (cell < tiles.Length) queue.Enqueue(cell);
        while (queue.TryDequeue(out var cell))
        {
            if (cell % size > 0) Visit(cell - 1);
            if (cell % size + 1 < size) Visit(cell + 1);
            if (cell >= size) Visit(cell - size);
            if (cell + size < tiles.Length) Visit(cell + size);
        }

        return seen;

        void Visit(int cell)
        {
            // Mobile units move out of each other's way, so only rock and buildings block.
            if (!occupied.Contains(cell) && tiles[cell] is not (5 or 6) && seen.Add(cell)) queue.Enqueue(cell);
        }
    }

    private static IEnumerable<string> Wrap(string text, int width)
    {
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.Length > width) throw new InvalidDataException($"Story word '{word}' exceeds {width} characters.");
            if (line.Length + word.Length + 1 > width) { yield return line; line = ""; }
            line += (line.Length == 0 ? "" : " ") + word;
        }
        if (line.Length != 0) yield return line;
    }

    private static IndexedBitmap Downsample(IndexedBitmap source)
    {
        var result = new IndexedBitmap(8, 8, 16);
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
        {
            var ink = 0;
            for (var dy = 0; dy < source.Height / 8 && ink == 0; dy++)
            for (var dx = 0; dx < source.Width / 8 && ink == 0; dx++)
                ink = source.Get(x * source.Width / 8 + dx, y * source.Height / 8 + dy);
            result.Set(x, y, ink);
        }
        return result;
    }

    /// <summary>
    /// The 16 x 16 tiles of the large edition in the order of the tile IDs, encoded as multicolour bitmap cells. The palette
    /// index of the art is the C64 colour number; index 0 is the black of the screen.
    /// </summary>
    private sealed class LargeAtlas(SpriteDataset art)
    {
        /// <summary>40 bytes a tile: 32 bitmap bytes (top cells, bottom cells), 4 screen bytes, 4 colour bytes.</summary>
        internal const int TileBytes = 40;

        /// <summary>The cartridge loader includes this; it copies the data to REU bank 3 before the program starts.</summary>
        internal const string FileName = "mars_large_art.inc";

        /// <summary>The number of open rock tiles the view can choose between, the first one included.</summary>
        internal const int RockVariants = 4;

        private readonly List<byte> _data = [];

        internal int Frames(string name) => art.Sprites.First(s => s.Name == name).Frames.Count;

        internal void Add(string name, int frame, int column, int row, bool enemy, int width = 1, int height = 1)
        {
            var sprite = art.Sprites.FirstOrDefault(s => s.Name == name)
                ?? throw new InvalidDataException($"The large tile set needs a sprite named '{name}'.");
            if (sprite.Width != width * 16 || sprite.Height != height * 16)
                throw new InvalidDataException($"Large sprite '{name}' must be {width * 16} x {height * 16} pixels.");
            var image = sprite.Frames[frame % sprite.Frames.Count];
            var bitmap = new byte[32];
            var screen = new byte[4];
            var color = new byte[4];
            for (var cell = 0; cell < 4; cell++)
            {
                var pixels = new int[32];
                for (var y = 0; y < 8; y++)
                for (var x = 0; x < 4; x++)
                {
                    int ink = image.Get(column * 16 + (cell & 1) * 8 + x * 2, row * 16 + (cell >> 1) * 8 + y) & 15;
                    if (enemy) ink = ink switch { 13 => 2, 5 => 9, 14 => 10, _ => ink };
                    pixels[y * 4 + x] = ink;
                }

                // Three colours and black per cell: the most used win, the others take the nearest of them.
                var chosen = pixels.Where(p => p != 0).GroupBy(p => p).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                    .Take(3).Select(g => g.Key).ToList();
                while (chosen.Count < 3) chosen.Add(0);
                screen[cell] = (byte)(chosen[0] << 4 | chosen[1]);
                color[cell] = (byte)chosen[2];
                for (var y = 0; y < 8; y++)
                for (var x = 0; x < 4; x++)
                {
                    var ink = pixels[y * 4 + x];
                    var code = ink == 0 ? 0 : chosen.IndexOf(ink) + 1;
                    if (code == 0 && ink != 0) code = Enumerable.Range(0, 3).MinBy(i => Distance(chosen[i], ink)) + 1;
                    bitmap[cell * 8 + y] |= (byte)(code << (6 - x * 2));
                }
            }

            _data.AddRange(bitmap);
            _data.AddRange(screen);
            _data.AddRange(color);
        }

        private static int Distance(int a, int b)
        {
            var left = RetroPalette.Commodore64.Colors[a];
            var right = RetroPalette.Commodore64.Colors[b];
            int r = left.Red - right.Red, g = left.Green - right.Green, u = left.Blue - right.Blue;
            return r * r + g * g + u * u;
        }

        /// <summary>A 16 byte header starting "MLT1", then the tiles in ID order, as ca65 data.</summary>
        internal string Assembly()
        {
            var bytes = "MLT1"u8.ToArray().Concat(new byte[12]).Concat(_data).ToArray();
            var text = new StringBuilder("; Generated from mars_large.cmsprites: edit the sprites, not this file.\n");
            foreach (var line in bytes.Chunk(32))
                text.Append("    .byte ").AppendJoin(',', line.Select(b => b.ToString(CultureInfo.InvariantCulture))).Append('\n');
            return text.ToString();
        }
    }

    private static (byte[] Glyph, byte Color) EncodeVicCharacter(byte[] pixels, bool rock)
    {
        int[] foreground = [0, 1, 2, 3, 4, 5, 6, 7, 2, 2, 2, 6, 6, 5, 3, 1];
        var counts = new int[8];
        foreach (var ink in pixels)
            if (ink is not (0 or 8 or 9)) counts[foreground[ink]]++;
        var color = Enumerable.Range(1, 7).MaxBy(ink => counts[ink]);
        var glyph = new byte[8];
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x += 2)
        {
            var first = pixels[y * 8 + x];
            var second = pixels[y * 8 + x + 1];
            var ink = first == 0 ? second : first;
            if (rock && ink == 12 && (x / 2 + y * 2) % 3 == 0) ink = 9;
            glyph[y] = (byte)((glyph[y] << 2) | (ink switch { 0 => 0, 9 => 1, 8 => 2, _ => 3 }));
        }
        return (glyph, (byte)(color | 8));
    }

    /// <summary>One 16 x 16 cell of the 1-bit art: two bytes per row, bit 7 leftmost, 1 = ink.</summary>
    private static byte[] Pixels1(IndexedBitmap image, int left, int top)
    {
        var rows = new byte[32];
        for (var y = 0; y < MarsMonoArt.Cell; y++)
        for (var x = 0; x < MarsMonoArt.Cell; x++)
            if (image.Get(left + x, top + y) != 0) rows[y * 2 + x / 8] |= (byte)(0x80 >> (x % 8));
        return rows;
    }

    private static byte[] Pixels(IndexedBitmap image, int left, int top, bool enemy, int[] remap)
    {
        var row = new byte[64];
        for (var i = 0; i < row.Length; i++)
        {
            var ink = image.Get(left + i % 8, top + i / 8);
            if (enemy) ink = ink switch { 7 or 8 => 3, 12 => 6, 15 => 14, _ => ink };
            row[i] = (byte)remap[ink];
        }
        return row;
    }

    private static int[] LogicalPens(IReadOnlyList<ClassicMacRgbColor> palette, IReadOnlyList<ClassicMacRgbColor> original, MarsEdition edition)
    {
        if (edition.Mono) return [0, 1, .. Enumerable.Repeat(1, 14)];
        if (edition.Id is "dos" or "mac" or "amiga" or "st") return Enumerable.Range(0, 16).ToArray();
        return palette.Select((color, i) => i == 0 ? 0 : Enumerable.Range(1, 15).MinBy(j =>
        {
            var c = original.Count == 16 ? original[j] : RetroPalette.Commodore64.Colors[j];
            return (color.Red - c.Red) * (color.Red - c.Red) + (color.Green - c.Green) * (color.Green - c.Green) +
                (color.Blue - c.Blue) * (color.Blue - c.Blue);
        })).ToArray();
    }
}
