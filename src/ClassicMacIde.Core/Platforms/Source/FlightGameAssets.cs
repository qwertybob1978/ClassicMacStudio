using System.Globalization;
using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Lantern Reach (wireframe space trading) and Thistle Raid (diagonal bomber): their asset files, the headers exported from
/// them at build and the native 1-bit editions (Hercules, compact Macintosh and the Atari ST monochrome monitor).
/// </summary>
public static class FlightGameAssets
{
    internal const string LanternId = "lantern-reach";
    internal const string ThistleId = "thistle-raid";
    private const string EditionFile = "flight_edition.h";

    internal static bool Handles(string baseId) => baseId is LanternId or ThistleId;

    /// <summary>
    /// The platforms that draw these games fast and readably enough. The 8-bit machines are left out, and so is CGA: its
    /// cards sit in 8088 machines and the colours dither away in the 640 x 200 mode.
    /// </summary>
    internal static bool Runs(string platformId, string? hardwareId = null) =>
        PlatformFamily.Base(platformId) is "mac" or "dos-x86" or "amiga" && hardwareId?.Contains("-cga-", StringComparison.Ordinal) != true ||
        // The Atari ST plays them on its monochrome monitor, with the native 1-bit drawing at 640 x 400.
        platformId == AtariSt.Id && AtariSt.IsMono(hardwareId);

    private static bool Native(string backend, string? hardware) => backend switch
    {
        "retro_gfx_dos.c" or "retro_gfx_host.c" when hardware == "dos-8088-hercules" => true,
        "retro_gfx_mac.c" or "retro_gfx_host.c" when hardware is "mac-plus-68k" or "mac-se-68k" => true,
        "retro_gfx_atarist.c" or "retro_gfx_host.c" when AtariSt.IsMono(hardware) => true,
        _ => false,
    };

    private static string PlatformOf(string backend, string? hardware) => backend switch
    {
        "retro_gfx_amiga.c" => "amiga",
        "retro_gfx_dos.c" => "dos-x86",
        "retro_gfx_atarist.c" => AtariSt.Id,
        "retro_gfx_host.c" when AtariSt.IsMono(hardware) => AtariSt.Id,
        "retro_gfx_host.c" when hardware?.StartsWith("dos-", StringComparison.Ordinal) == true => "dos-x86",
        _ => "mac",
    };

    internal static void Add(Dictionary<string, string> files, string game, string backend, string? hardware)
    {
        if (!Handles(game)) return;
        var platform = PlatformOf(backend, hardware);
        var native = Native(backend, hardware);
        var mac = native && hardware?.StartsWith("mac-", StringComparison.Ordinal) == true;
        var st = native && AtariSt.IsMono(hardware);
        files[EditionFile] = Edition(game, native, mac, st);
        files["controls" + ConfigDocument.FileExtension] = FlightContent.Controls(platform, game == ThistleId).ToJson();
        if (game == LanternId)
        {
            files["lantern.cmdata"] = FlightContent.LanternData().ToJson();
            files["chart.cmlevel"] = FlightContent.LanternChart().ToJson();
            foreach (var mesh in FlightContent.LanternMeshes()) files[mesh.Name + MeshDocument.FileExtension] = mesh.ToJson();
            files["retro_mesh_tables.c"] = MeshExporters.TablesToC();
        }
        else
        {
            files["thistle.cmdata"] = FlightContent.ThistleData().ToJson();
            for (var mission = 0; mission < FlightContent.ThistleMissions; mission++)
                files[$"mission{mission + 1}.cmlevel"] = FlightContent.ThistleMap(mission).ToJson();
            files[ArtFile(native)] = FlightArt.Create(native, platform).ToJson();
        }

        if (native)
        {
            // The 1-bit editions draw straight into a screen sized bitmap; the platform file that shows it is shared
            // with Mars Conquest.
            files.Remove("retro_gfx_dirty.h");
            files.Remove("retro_mono_canvas.h");
            files.Remove("retro_gfx_fps.h");
            if (backend == "retro_gfx_dos.c")
                files[backend] = "#define MONO_NO_POINTER 1\n" + EditorAssetExport.RuntimeFile("mars_herc.c");
            else if (backend == "retro_gfx_mac.c")
                files[backend] = EditorAssetExport.RuntimeFile("mars_mac1.c");
            else if (backend == "retro_gfx_atarist.c")
                files[backend] = "#define MONO_NO_POINTER 1\n" + EditorAssetExport.RuntimeFile("mars_st1.c");
            foreach (var name in new[] { "flight_mono.c", "flight_mono.h", "mars_mono_font.h" })
                files[name] = EditorAssetExport.RuntimeFile(name);
        }

        var levels = game == LanternId ? ["chart"] : Enumerable.Range(1, FlightContent.ThistleMissions).Select(n => "mission" + n).ToArray();
        foreach (var name in levels)
            files[name + "_level.h"] = LevelExporters.ToC(LevelDocument.FromJson(files[name + ".cmlevel"]), platform).Header;
        foreach (var (name, code) in Export(game, platform, hardware, native, files.GetValueOrDefault)) files[name] = code;
        foreach (var script in GameTestGenerator.ForGame(GameTestGames.Find(game)!, files))
            files[script.Name + GameTestScript.FileExtension] = script.ToJson();
    }

    private static string ArtFile(bool native) => native ? "thistle_mono.cmsprites" : "thistle.cmsprites";

    private static string Edition(string game, bool native, bool mac, bool st)
    {
        var (width, height) = !native ? (256, 192) : mac ? (512, 342) : st ? (640, 400) : (720, 348);
        var hud = !native ? 24 : game == ThistleId ? 48 : 40;
        return FormattableString.Invariant($"""
            /* {game}: the screen of this edition. */
            #ifndef CMS_FLIGHT_EDITION_H
            #define CMS_FLIGHT_EDITION_H
            #define FLIGHT_MONO {(native ? 1 : 0)}
            #define FLIGHT_W {width}
            #define FLIGHT_H {height}
            #define FLIGHT_INVERT {(mac || st ? 1 : 0)}
            #define FLIGHT_CLIP_TOP 8
            #define FLIGHT_CLIP_BOTTOM {height - hud}
            #endif
            """) + "\n";
    }

    /// <summary>Re-exports the headers of an open project from its asset files (the build calls this).</summary>
    public static IReadOnlyList<string> Refresh(string projectDirectory, string sourceFolder, string platform)
    {
        var source = Path.Combine(projectDirectory, sourceFolder);
        var game = File.Exists(Path.Combine(source, "lantern_engine.h")) ? LanternId
            : File.Exists(Path.Combine(source, "thistle_engine.h")) ? ThistleId : null;
        var edition = Path.Combine(source, EditionFile);
        if (game is null || !File.Exists(edition)) return [];
        var native = File.ReadAllText(edition).Contains("#define FLIGHT_MONO 1", StringComparison.Ordinal);
        var exports = Export(game, PlatformFamily.Base(platform), null, native,
            name => GameWorkspace.FindData(projectDirectory, sourceFolder, name) is { } path ? File.ReadAllText(path) : null);
        return exports.Where(file => MacProjectSourceWriter.WriteIfChanged(Path.Combine(source, file.Key), file.Value))
            .Select(file => file.Key).ToArray();
    }

    /// <summary>The headers that come from asset files (levels are exported by <see cref="LevelProjectAssets"/>).</summary>
    private static Dictionary<string, string> Export(string game, string platform, string? hardware, bool native, Func<string, string?> read)
    {
        string Read(string name) => read(name) ?? throw new InvalidDataException($"Missing game asset {name}.");
        var files = new Dictionary<string, string>();
        void Header(string name, string code) => files[name] = LicenseHeader.Apply(name, EditorAssetExport.Normalize(code));

        var controls = ConfigDocument.FromJson(Read("controls" + ConfigDocument.FileExtension));
        var expected = FlightContent.Controls(platform, game == ThistleId);
        if (controls.Name != "controls" || !controls.Actions.Select(a => a.Id).SequenceEqual(expected.Actions.Select(a => a.Id)))
            throw new InvalidDataException("Keep the control actions and their order; change the keys bound to them.");
        var cfg = ConfigExporters.ToC(controls, platform);
        files["cfg_controls.h"] = cfg.Header;
        files["cfg_controls.c"] = cfg.Source;

        if (game == LanternId)
        {
            var data = DataSet.FromJson(Read("lantern.cmdata"));
            Require(data, FlightContent.LanternData(), fixedRows: ["rules", "goods", "foes", "text"]);
            var ports = data.FindTable("ports")!;
            var chart = LevelDocument.FromJson(Read("chart.cmlevel"));
            var marks = chart.Cells.Select(cell => (char)chart.Tiles[cell].Value).Where(char.IsAsciiDigit).Order().ToArray();
            if (chart.Name != "chart" || ports.Rows.Count is < 2 or > 9 ||
                !marks.SequenceEqual(Enumerable.Range(1, ports.Rows.Count).Select(i => (char)('0' + i))))
                throw new InvalidDataException("Put each port (2 to 9 of them) on the chart exactly once.");
            Header("lantern_data.h", DataTableExporters.ToC(data));
            foreach (var mesh in FlightContent.LanternMeshes().Select(m => m.Name))
            {
                var document = MeshDocument.FromJson(Read(mesh + MeshDocument.FileExtension));
                if (document.Name != mesh) throw new InvalidDataException($"Keep the mesh name {mesh}.");
                var pair = MeshExporters.ToC(document, platform, hardware);
                files[$"mesh_{mesh}.h"] = pair.Header;
                files[$"mesh_{mesh}.c"] = pair.Source;
            }
        }
        else
        {
            var data = DataSet.FromJson(Read("thistle.cmdata"));
            Require(data, FlightContent.ThistleData(), fixedRows: ["rules", "text"]);
            Header("thistle_data.h", DataTableExporters.ToC(data));
            var art = SpriteDataset.FromJson(Read(ArtFile(native)));
            Header("thistle_art.h", native ? MonoArt(art) : ColourArt(art));
        }

        return files;
    }

    private static void Require(DataSet data, DataSet schema, string[] fixedRows)
    {
        var issues = data.Validate();
        if (issues.Count > 0) throw new InvalidDataException(issues[0].ToString());
        foreach (var table in schema.Tables)
        {
            var actual = data.FindTable(table.Name);
            if (actual is null || !actual.Columns.Select(c => (c.Name, c.Type)).SequenceEqual(table.Columns.Select(c => (c.Name, c.Type))) ||
                fixedRows.Contains(table.Name) && !actual.Rows.Select(r => r[0]).SequenceEqual(table.Rows.Select(r => r[0])))
                throw new InvalidDataException($"Keep the columns and row names of the {table.Name} table.");
        }
    }

    private static DatasetSprite[] ArtSprites(SpriteDataset art, bool native) => FlightArt.Names.Select(name =>
    {
        var sprite = art.Sprites.FirstOrDefault(s => s.Name == name)
            ?? throw new InvalidDataException($"Missing sprite '{name}'.");
        var (width, height) = FlightArt.Size(name, native);
        if (sprite.Width != width || sprite.Height != height || sprite.Frames.Count == 0)
            throw new InvalidDataException($"Sprite '{name}' must stay {width} x {height}.");
        return sprite;
    }).ToArray();

    /// <summary>Colour art as runs of one colour (column, row, length, colour); palette entry 0 is transparent.</summary>
    private static string ColourArt(SpriteDataset art)
    {
        var sprites = ArtSprites(art, false);
        if (art.Palette.Count < 16) throw new InvalidDataException("The colour art needs 16 palette entries.");
        var remap = WorkshopGameArt.Remap(art.Palette.Take(16).ToArray());
        var runs = new List<byte>();
        var table = new StringBuilder();
        for (var i = 0; i < sprites.Length; i++)
        {
            var image = sprites[i].Frames[0];
            var first = runs.Count / 4;
            for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width;)
            {
                var color = image.Get(x, y);
                var end = x + 1;
                while (end < image.Width && image.Get(end, y) == color) end++;
                if (color != 0) runs.AddRange([(byte)x, (byte)y, (byte)(end - x), remap[color]]);
                x = end;
            }

            table.Append(CultureInfo.InvariantCulture, $"    {{ {image.Width}, {image.Height}, {first}, {runs.Count / 4 - first} }},\n");
        }

        return ArtHeader("typedef struct { unsigned char w, h; unsigned short first, count; } ArtPicture;\n" +
            GameAssetJson.Bytes("art_runs", runs.ToArray(), 16) +
            "static const ArtPicture art_table[] = {\n" + table + "};\n");
    }

    /// <summary>1-bit art as an image and a mask, one bit per pixel; colour 1 is light, any other colour but 0 is dark.</summary>
    private static string MonoArt(SpriteDataset art)
    {
        var sprites = ArtSprites(art, true);
        var images = new List<byte>();
        var masks = new List<byte>();
        var table = new StringBuilder();
        foreach (var sprite in sprites)
        {
            var image = sprite.Frames[0];
            var wide = image.Width / 8;
            table.Append(CultureInfo.InvariantCulture, $"    {{ {wide}, {image.Height}, {images.Count}, {image.Width} }},\n");
            for (var y = 0; y < image.Height; y++)
            for (var b = 0; b < wide; b++)
            {
                int bits = 0, mask = 0;
                for (var i = 0; i < 8; i++)
                {
                    var color = image.Get(b * 8 + i, y);
                    if (color == 1) bits |= 128 >> i;
                    if (color != 0) mask |= 128 >> i;
                }

                images.Add((byte)bits);
                masks.Add((byte)mask);
            }
        }

        return ArtHeader("typedef struct { unsigned char wbytes, h; unsigned short first; unsigned char w; } ArtPicture;\n" +
            GameAssetJson.Bytes("art_image", images.ToArray(), 16) + GameAssetJson.Bytes("art_mask", masks.ToArray(), 16) +
            "static const ArtPicture art_table[] = {\n" + table + "};\n");
    }

    private static string ArtHeader(string body)
    {
        var text = new StringBuilder("#ifndef CMS_THISTLE_ART_H\n#define CMS_THISTLE_ART_H\n");
        for (var i = 0; i < FlightArt.Names.Length; i++)
            text.Append(CultureInfo.InvariantCulture, $"#define ART_{FlightArt.Names[i]} {i}\n");
        return text.Append(body).Append("#endif\n").ToString();
    }
}
