using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The editable assets of the Atari 8-bit, ZX Spectrum and VIC-20 games. Their art is reduced to what the machine can
/// show when the project is made, so the Sprites and Tiles editors show the real picture; saving regenerates the headers
/// the program compiles and rejects art that breaks the machine's limits:
/// <list type="bullet">
/// <item>ZX Spectrum: one ink and one paper in every 8 x 8 screen cell.</item>
/// <item>Atari 8-bit (ANTIC mode E): pixels are two wide, so each pair of an 8 x 8 tile has one colour. Art drawn at
/// twice the size (each art pixel is 2 x 2 on screen) has no such limit.</item>
/// </list>
/// </summary>
public static partial class ClassicGameAssets
{
    private const int Key = 16; // the transparent palette entry of the game art datasets

    /// <summary>Logical colour to Spectrum colour (GRB bits, 64 = bright); the same table as retro_gfx_spectrum.c.</summary>
    private static readonly int[] Spectrum = [0, 71, 66, 69, 67, 4, 65, 70, 6, 2, 67, 1, 7, 68, 5, 7];

    /// <summary>Logical colour to Atari pixel value on even and on odd lines; the same tables as retro_gfx_atari.c.</summary>
    private static readonly int[] AtariEven = [0, 3, 1, 2, 1, 2, 2, 1, 1, 1, 1, 0, 3, 2, 2, 3];
    private static readonly int[] AtariOdd = [0, 3, 1, 3, 2, 2, 0, 3, 1, 0, 3, 2, 0, 3, 2, 3];
    private static readonly int[] AtariWeight = [0, 15, 9, 11, 7, 8, 4, 14, 10, 3, 12, 1, 5, 13, 6, 2];

    /// <summary>The logical colour that draws each Atari pixel value without dithering: black, orange, teal, white.</summary>
    private static readonly int[] AtariPure = [0, 8, 5, 1];

    private static readonly ClassicMacRgbColor[] AtariColors =
        [new(0, 0, 0), new(200, 120, 60), new(46, 158, 122), new(236, 236, 236)];

    /// <remarks>The NES uses the same pipeline; its limits come from the palettes of <see cref="NesArt"/>.</remarks>
    public static bool Handles(string? platformId) => platformId is ClassicComputers.Atari8Id or ClassicComputers.SpectrumId or Nes.Id or Lynx.Id || Sega.Includes(platformId);

    /// <summary>How the machine shows each of the 16 logical colours.</summary>
    public static IReadOnlyList<ClassicMacRgbColor> Palette(string platformId) => [.. Enumerable.Range(0, 16).Select(colour =>
    {
        // The Lynx shows every logical colour as it is (16 of 4096).
        if (platformId == Lynx.Id) return LynxArt.DefaultColors[colour];
        if (platformId == ClassicComputers.SpectrumId)
        {
            var value = Spectrum[colour];
            var level = (byte)((value & 64) != 0 ? 255 : 215);
            return new ClassicMacRgbColor((value & 2) != 0 ? level : (byte)0, (value & 4) != 0 ? level : (byte)0, (value & 1) != 0 ? level : (byte)0);
        }

        var (a, b) = (AtariColors[AtariEven[colour]], AtariColors[AtariOdd[colour]]);
        return new ClassicMacRgbColor((byte)((a.Red + b.Red) / 2), (byte)((a.Green + b.Green) / 2), (byte)((a.Blue + b.Blue) / 2));
    })];

    internal static bool IsMachinePalette(IReadOnlyList<ClassicMacRgbColor> palette) => palette.Count >= 16 &&
        new[] { ClassicComputers.SpectrumId, ClassicComputers.Atari8Id }.Any(id => palette.Take(16).SequenceEqual(Palette(id)));

    /// <summary>Art pixels per screen pixel of each sprite of a dataset (2 for the pictures the game shows doubled).</summary>
    private static int ScaleOf(string stem, int sprite) => stem switch
    {
        "depot" or "flip" or "reels" => 2,
        "touchline" => sprite >= 4 ? 2 : 1,
        "harbor" => sprite == 0 ? 2 : 1,
        "watershed" => sprite >= 6 ? 2 : 1,
        _ => 1,
    };

    /// <summary>Redraws a picture the way the machine's backend would show it.</summary>
    public static void Reduce(string platformId, IndexedBitmap bitmap, int scale = 1)
    {
        if (platformId == Lynx.Id) return;
        if (platformId == ClassicComputers.SpectrumId)
        {
            foreach (var cell in Cells(bitmap, 8 / scale, 8 / scale))
            {
                var colours = cell.Select(p => (int)bitmap.Get(p.X, p.Y)).Where(c => c < Key).ToArray();
                if (colours.Length == 0) continue;
                var paper = colours.Contains(0) ? 0 : Most(colours);
                var others = colours.Where(c => Spectrum[c] != Spectrum[paper]).ToArray();
                var ink = others.Length == 0 ? paper : Most(others);
                foreach (var (x, y) in cell)
                {
                    var colour = bitmap.Get(x, y);
                    if (colour < Key) bitmap.Set(x, y, Spectrum[colour] == Spectrum[paper] ? paper : ink);
                }
            }

            return;
        }

        var wide = scale == 2 ? 1 : 2;
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x + wide <= bitmap.Width; x += wide)
        {
            var pair = Enumerable.Range(x, wide).Select(i => (int)bitmap.Get(i, y)).Where(c => c < Key).ToArray();
            var value = Key;
            if (pair.Length > 0)
            {
                var pick = pair.MaxBy(c => AtariWeight[c]);
                value = AtariPure[(y & 1) == 0 ? AtariEven[pick] : AtariOdd[pick]];
            }

            for (var i = 0; i < wide; i++) bitmap.Set(x + i, y, value);
        }
    }

    /// <summary>What of the picture the machine cannot show; empty when it can.</summary>
    public static IReadOnlyList<string> Problems(string platformId, string name, IndexedBitmap bitmap, int scale = 1)
    {
        if (platformId == Lynx.Id) return [];
        if (platformId == ClassicComputers.SpectrumId)
        {
            var size = 8 / scale;
            return Cells(bitmap, size, size)
                .Where(cell => cell.Select(p => (int)bitmap.Get(p.X, p.Y)).Where(c => c < Key).Select(c => Spectrum[c]).Distinct().Count() > 2)
                .Select(cell => $"{name}: the {size} x {size} cell at {cell[0].X},{cell[0].Y} uses more than two colours " +
                    "(a Spectrum screen cell has one ink and one paper).")
                .ToArray();
        }

        if (scale == 2) return [];
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x + 1 < bitmap.Width; x += 2)
            if (bitmap.Get(x, y) != bitmap.Get(x + 1, y))
                return [$"{name}: the pixels at {x},{y} and {x + 1},{y} differ (an Atari pixel in this mode is two wide)."];
        return [];
    }

    private static int Most(int[] colours) => colours.GroupBy(c => c).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;

    private static IEnumerable<(int X, int Y)[]> Cells(IndexedBitmap bitmap, int width, int height)
    {
        for (var top = 0; top < bitmap.Height; top += height)
        for (var left = 0; left < bitmap.Width; left += width)
            yield return [.. from y in Enumerable.Range(top, Math.Min(height, bitmap.Height - top))
                             from x in Enumerable.Range(left, Math.Min(width, bitmap.Width - left))
                             select (x, y)];
    }

    /// <summary>Reduces the art of a new game project to the machine and writes the headers from it.</summary>
    internal static void Convert(Dictionary<string, string> files, string platformId)
    {
        var nes = platformId == Nes.Id ? DataSet.FromJson(files[NesArt.PaletteFile]) : null;
        // A Sega tile has all 16 colours, so the art is kept and only shown in the project's palette.
        var sega = Sega.Includes(platformId) ? PaletteDocument.FromJson(files[SegaArt.PaletteFile]).Colors : null;
        foreach (var name in files.Keys.Where(n => n.EndsWith(SpriteDataset.FileExtension, StringComparison.Ordinal)).ToArray())
        {
            var stem = Path.GetFileNameWithoutExtension(name);
            var set = SpriteDataset.FromJson(files[name]);
            for (var i = 0; i < set.Sprites.Count; i++)
                foreach (var frame in set.Sprites[i].Frames)
                    if (nes is not null) NesArt.Reduce(nes, frame);
                    else if (sega is null) Reduce(platformId, frame, ScaleOf(stem, i));
            var palette = sega ?? (nes is null ? Palette(platformId) : NesArt.Shown(NesArt.Parse(nes).Colours));
            for (var i = 0; i < Math.Min(palette.Count, set.Palette.Count); i++) set.Palette[i] = palette[i];
            set.PlatformId = platformId;
            files[name] = set.ToJson();
            WriteArtHeader(stem, set, header => files.GetValueOrDefault(header), (header, text) => files[header] = text);
        }

        foreach (var name in files.Keys.Where(n => n.EndsWith(".tiles.json", StringComparison.Ordinal)).ToArray())
        {
            var document = System.Text.Json.Nodes.JsonNode.Parse(files[name])!;
            var tiles = TileSet.FromJson(document["Tiles"]!.GetValue<string>());
            for (var i = 0; i < tiles.Count; i++)
                if (nes is not null) NesArt.Reduce(nes, tiles[i]);
                else if (sega is null) Reduce(platformId, tiles[i]);
            document["Tiles"] = tiles.ToJson();
            files[name] = document.ToJsonString();
        }
    }

    /// <summary>The same limits for the cast and the map tiles of the workshop games.</summary>
    private static IReadOnlyList<string> WorkshopProblems(string platformId, string projectDirectory, string sourceFolder)
    {
        var problems = new List<string>();
        if (GameWorkspace.FindData(projectDirectory, sourceFolder, "cast.cmsprites") is { } cast)
            foreach (var sprite in SpriteDataset.FromJson(File.ReadAllText(cast)).Sprites)
                problems.AddRange(sprite.Frames.SelectMany(frame => Problems(platformId, sprite.Name, frame)));
        var assets = Path.Combine(projectDirectory, GameWorkspace.AssetsFolder);
        if (!Directory.Exists(assets)) return problems;
        foreach (var path in Directory.EnumerateFiles(assets, "*.tiles.json", SearchOption.AllDirectories))
        {
            var tiles = TileSet.FromJson(System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!["Tiles"]!.GetValue<string>());
            for (var i = 0; i < tiles.Count; i++)
                problems.AddRange(Problems(platformId, Path.GetFileName(path) + " tile " + i, tiles[i]));
        }

        return problems;
    }

    [GeneratedRegex("\\{\\s*\"[^\"]{8}\"(?:\\s*,\\s*\"[^\"]{8}\"){7}\\s*\\}")]
    private static partial Regex ArtRows();

    /// <summary>Rewrites the tiles of <c>art_&lt;game&gt;</c> in the game's art header from its sprite dataset.</summary>
    private static void WriteArtHeader(string stem, SpriteDataset set, Func<string, string?> read, Action<string, string> write)
    {
        var header = stem switch { "flip" => "flip_art.h", "twentyone" => "cards_art.h", "reels" => "reels_art.h", _ => "retro_art.h" };
        var array = "art_" + (stem == "twentyone" ? "cards" : stem) + "[";
        if (read(header) is not { } text) return;
        var start = text.IndexOf(array, StringComparison.Ordinal);
        if (start < 0) return; // the maze and HCM art have their own exporters
        var end = text.IndexOf("};", start, StringComparison.Ordinal);
        var block = text[start..end];
        if (ArtRows().Count(block) != set.Sprites.Count)
            throw new InvalidDataException($"{stem}{SpriteDataset.FileExtension}: keep the {ArtRows().Count(block)} tiles of the game, in order.");
        var next = 0;
        block = ArtRows().Replace(block, _ =>
        {
            var sprite = set.Sprites[next++];
            if (sprite.Width != 8 || sprite.Height != 8 || sprite.Frames.Count == 0)
                throw new InvalidDataException($"{sprite.Name}: game art tiles are 8 x 8.");
            var rows = Enumerable.Range(0, 8).Select(y => "\"" + string.Concat(Enumerable.Range(0, 8).Select(x =>
                sprite.Frames[0].Get(x, y) is var c && c < Key ? c.ToString("x", CultureInfo.InvariantCulture) : ".")) + "\"");
            return "{" + string.Join(", ", rows) + "}";
        });
        write(header, text[..start] + block + text[end..]);
    }

    /// <summary>
    /// The editors of an Atari 8-bit, Spectrum or VIC-20 game workspace (recognised by its backend source): one for each
    /// document that reaches the program. Null for any other project.
    /// </summary>
    public static IReadOnlyList<string>? CompiledEditors(string projectDirectory, string sourceFolder)
    {
        var source = Path.Combine(projectDirectory, sourceFolder);
        bool Has(string file) => File.Exists(Path.Combine(source, file));
        var graphics = Has("retro_gfx_atari.c") || Has("retro_gfx_spectrum.c") || Has("retro_gfx_nes.c") || Has("retro_gfx_sega.c") || Has("retro_gfx_lynx.c") || Has(MegaDrive.Backend);
        if (!graphics && !Has("retro_game_atari.c") && !Has("retro_game_spectrum.c") && !Has("retro_game_vic20.c")) return null;
        bool Asset(string file) => GameWorkspace.FindData(projectDirectory, sourceFolder, file) is not null;
        bool Any(string extension) => new[] { GameWorkspace.AssetsFolder, sourceFolder }.Any(folder =>
            Directory.Exists(Path.Combine(projectDirectory, folder)) &&
            Directory.EnumerateFiles(Path.Combine(projectDirectory, folder), "*" + extension, SearchOption.AllDirectories).Any());

        string[] art = ["depot", "touchline", "harbor", "watershed", "maze", "arcade", "ledge", "canyon", "crypt", "comet", "race", "pinball", "flip", "twentyone", "reels"];
        var editors = new List<string>();
        void Add(string editor, bool when)
        {
            if (when) editors.Add(editor);
        }

        Add(EditorIds.Sprites, graphics && (art.Any(stem => Asset(stem + SpriteDataset.FileExtension)) || Has("expedition_art.h")));
        Add(EditorIds.Tiles, graphics && Has("expedition_maps.h"));
        Add(EditorIds.Data, Has("expedition_data.h") || art.Any(stem => Has(stem + "_data.h") && Asset(stem + ".cmdata")) ||
            Has("nes_palette.h") && Asset("nes.cmdata") ||
            Has(MegaDrivePalette.HeaderFile) && Asset(MegaDrivePalette.PaletteFile));
        Add(EditorIds.Palette, Has(SegaArt.HeaderFile) && Asset(SegaArt.PaletteFile));
        Add(EditorIds.Level, Has("maze_level.h") && Any(LevelDocument.FileExtension));
        Add(EditorIds.Rules, Has("flip_rules.h") || Has("twentyone_rules.h"));
        Add(EditorIds.Hex, Has("watershed_map.h"));
        Add(EditorIds.Sound, graphics && Has(GameSoundExporter.FileName) && Any(".cmsound"));
        Add(EditorIds.Track, Has(RaceTrackExporter.HeaderName));
        Add(EditorIds.Scene, Has("expedition_story.h"));
        Add(EditorIds.Entities, Has("expedition_patrols.h"));
        Add(EditorIds.Animation, Has("expedition_fight.h"));
        Add(EditorIds.Config, Has("cfg_controls.c") || Has("cfg_options.c"));
        Add(EditorIds.Mesh, Has("retro_mesh_tables.c"));
        Add(EditorIds.Generator, Has("gen_crypt.c"));
        Add(EditorIds.Palette, Has(LynxArt.HeaderFile) && Asset(LynxArt.PaletteFile));
        return editors;
    }

    /// <summary>
    /// Writes the headers of a saved project from its editor documents (art, data tables, rules, map, sound and track).
    /// Throws <see cref="InvalidDataException"/> when the art breaks the machine's limits.
    /// </summary>
    public static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder, string platformId)
    {
        if (!ClassicComputers.Includes(platformId) && platformId != Nes.Id && !Sega.Includes(platformId) && platformId != Lynx.Id && platformId != MegaDrive.Id) return [];
        var source = Path.Combine(projectDirectory, sourceFolder);
        var written = new List<string>();
        string? Asset(string name) => GameWorkspace.FindData(projectDirectory, sourceFolder, name) is { } path ? File.ReadAllText(path) : null;
        bool Has(string name) => File.Exists(Path.Combine(source, name));
        void Write(string name, string text)
        {
            if (MacProjectSourceWriter.WriteIfChanged(Path.Combine(source, name), text)) written.Add(name);
        }

        foreach (var stem in new[] { "depot", "touchline", "harbor", "watershed", "maze", "arcade", "ledge", "canyon", "crypt", "comet", "race", "pinball", "flip", "twentyone", "reels" })
        {
            if ((Handles(platformId) || platformId == MegaDrive.Id) && Has("retro_gfx.h") && Asset(stem + SpriteDataset.FileExtension) is { } art)
            {
                var set = SpriteDataset.FromJson(art);
                var problems = Sega.Includes(platformId) ? [] : platformId == MegaDrive.Id ? [] : set.Sprites.SelectMany((sprite, i) => sprite.Frames.SelectMany(frame => platformId == Nes.Id
                    ? NesArt.Problems(DataSet.FromJson(Asset(NesArt.PaletteFile) ?? throw new InvalidDataException($"Missing {NesArt.PaletteFile}.")), sprite.Name, frame)
                    : Problems(platformId, sprite.Name, frame, ScaleOf(stem, i)))).ToArray();
                if (platformId != MegaDrive.Id) EditorAssetExport.RequireValid(problems); // the Mega Drive shows all 16 colours
                WriteArtHeader(stem, set, name => Has(name) ? File.ReadAllText(Path.Combine(source, name)) : null, Write);
            }

            if (Has(stem + "_data.h") && Asset(stem + ".cmdata") is { } data)
                Write(stem + "_data.h", stem == "depot" ? DepotLevelPack.Export(DataSet.FromJson(data)) : DataTableExporters.ToC(DataSet.FromJson(data)));
        }

        if (platformId == MegaDrive.Id && Asset(MegaDrivePalette.PaletteFile) is { } mdColours)
            Write(MegaDrivePalette.HeaderFile, MegaDrivePalette.Header(DataSet.FromJson(mdColours)));

        // The NES palette header follows its data set; art drawn outside the palettes is reported above.
        if (platformId == Nes.Id && Asset(NesArt.PaletteFile) is { } nesColours) Write(NesArt.HeaderFile, NesArt.Header(DataSet.FromJson(nesColours)));

        if (Sega.Includes(platformId) && Asset(SegaArt.PaletteFile) is { } segaColours)
            Write(SegaArt.HeaderFile, SegaArt.Header(platformId, PaletteDocument.FromJson(segaColours)));

        if (Handles(platformId) && platformId != Nes.Id && !Sega.Includes(platformId) && Has("retro_gfx.h") && Has("expedition_data.h"))
            EditorAssetExport.RequireValid(WorkshopProblems(platformId, projectDirectory, sourceFolder));

        if (platformId == Lynx.Id && Asset(LynxArt.PaletteFile) is { } colours)
            Write(LynxArt.HeaderFile, LynxArt.Header(PaletteDocument.FromJson(colours)));

        foreach (var stem in new[] { "flip", "twentyone" })
            if (Has(stem + "_rules.h") && Asset(stem + ".cmrules") is { } rules)
                Write(stem + "_rules.h", RulesPack.FromJson(rules).ToC("mac"));
        if (Has("watershed_map.h") && Asset("watershed.cmhex") is { } map) Write("watershed_map.h", HexMapExporters.ToC(HexMap.FromJson(map), "mac"));
        if (Has(RaceTrackExporter.HeaderName) && Asset("race.cmtrack") is { } track)
            Write(RaceTrackExporter.HeaderName, RaceTrackExporter.ToHeader(TrackDocument.FromJson(track), "generic"));
        // The workshop games export their sound with the rest of their tables (WorkshopGameAssets.Refresh).
        if (Has(GameSoundExporter.FileName) && !Has("expedition_data.h"))
            foreach (var game in GameSoundLibrary.Games)
                if (Asset(GameSoundLibrary.Stem(game) + ".cmsound") is { } sound)
                {
                    var project = SoundProject.FromJson(sound);
                    EditorAssetExport.RequireValid(GameSoundExporter.Problems(project));
                    Write(GameSoundExporter.FileName, GameSoundExporter.Header(project, null));
                    break;
                }

        return written;
    }
}
