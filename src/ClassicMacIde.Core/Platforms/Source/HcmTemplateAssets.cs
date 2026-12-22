using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// Builds the generated half of the HCM template: the runtime headers from the data and scene assets, the artwork converted
/// to what the target can show (see <see cref="HcmArt"/>), the theme tune and the headless play-through scripts.
/// </summary>
internal static class HcmTemplateAssets
{
    /// <summary>Topics kept by the memory-tight editions (Commodore 64 graphics): the lead topics of every room (no filler).</summary>
    private static readonly int[] CompactTopics = [1, 2, 5, 8, 10, 11, 15, 16, 18, 19, 22, 24];

    public static void Add(Dictionary<string, string> files, string backend, bool graphics, string? hardwareId)
    {
        var compact = backend == "retro_gfx_c64.c";
        var data = DataSet.FromJson(files["hcm.cmdata"]);
        var scene = SceneDocument.FromJson(files["hcm_rooms.cmscene"]);
        if (compact)
        {
            Compact(data, scene, CompactTopics, 1);
            foreach (var spot in scene.Scenes.SelectMany(room => room.Hotspots).Where(spot => spot.Goto is { Length: > 0 })) spot.Look = "";
            files["hcm.cmdata"] = data.ToJson();
            files["hcm_rooms.cmscene"] = scene.ToJson();
        }

        files["hcm_data.h"] = DataTableExporters.ToC(data);
        files["hcm_rooms.scene.h"] = scene.ToC(backend);
        var tune = CreateTune();
        files["hcm.cmsound"] = tune.ToJson();
        files["hcm_config.h"] = graphics ? "/* Graphical HCM. */\n" : "#define HCM_TEXT 1\n";
        var wide = hardwareId == "c128-native-80" || backend == "retro_game_cpm.c";

        if (graphics)
        {
            var master = SpriteDataset.FromJson(files["hcm_art.cmsprites"]);
            files.Remove("hcm_art.cmsprites");
            var art = HcmArt.Convert(master, backend, compact ? [0, 1, 2, 3, 4, 5, 6, 7] : null);
            files["hcm.cmsprites"] = art.Sprites.ToJson();
            files["hcm_art.h"] = art.Header;
            files["hcm.cmspal"] = new PaletteDocument(art.PlatformId, art.ModeId, art.Sprites.Palette).ToJson();
            if (backend == "retro_gfx_amiga.c")
            {
                files[backend] = "#define RETRO_HCM 1\n#define RETRO_GFX_AMIGA_DEPTH 5\n" + files[backend];
                files["hcm_config.h"] += "#define HCM_PAULA 1\n";
                files["hcm_palette.h"] = AssetExporters.ToCArray("hcm_rgb4", PaletteCapabilities.ToAmigaColorBytes(art.Sprites.Palette));
            }
            if (backend == "retro_gfx_dos.c")
            {
                files[backend] = "#define RETRO_HCM 1\n" + files[backend];
                files["hcm_palette.h"] = "#if defined(GFX_VGA)\n" +
                    AssetExporters.ToCArray("hcm_dac", PaletteCapabilities.ToVgaDacBytes(art.Sprites.Palette)) +
                    "#else\n" + AssetExporters.ToCArray("hcm_legacy_pens", HcmArt.NearestLogical(art.Sprites.Palette)) + "#endif\n";
            }
            if (backend == "retro_gfx_c64.c")
            {
                files[backend] = "#define RETRO_HCM 1\n#define RETRO_C64_MAX_TILES 1\n" + files[backend];
                files["hcm_config.h"] += "#define HCM_SID 1\n";
            }
            else files.Remove("hcm_font.h");
            if (backend == "retro_gfx_apple2.c")
            {
                files[backend] = "#define RETRO_A2_MAX_TILES 1\n" + files[backend];
            }
            if (backend is "retro_gfx_amiga.c" or "retro_gfx_c64.c")
            {
                files["hcm_music.h"] = ExportTune(tune);
            }
        }
        else
        {
            var master = SpriteDataset.FromJson(files["hcm_art.cmsprites"]);
            files.Remove("hcm_art.cmsprites");
            if (backend is "retro_game_cc65.c" or "retro_game_cpm.c") files["hcm_ascii.h"] = HcmArt.AsciiHeader(master, wide);
        }

        if (backend is "retro_game_cc65.c" or "retro_game_cpm.c")
        {
            files["hcm_config.h"] += "#define HCM_TERMINAL_ART 1\n";
            files[backend] = "#define RETRO_HCM 1\n" + files[backend];
            if (wide) files["hcm_config.h"] += "#define HCM_WIDE 1\n";
        }
        if (hardwareId == "c128-native-80")
        {
            files[backend] = "#define HCM_C128_80 1\n" + files[backend];
            files["hcm_config.h"] += "#define HCM_C128_80 1\n";
        }

        foreach (var script in GameTestGenerator.ForGame(GameTestGames.Find(PortableGameTemplate.HcmId)!, files))
        {
            files[script.Name + GameTestScript.FileExtension] = script.ToJson();
        }
    }

    /// <summary>Keeps the given topics (renumbering the notebook, the leads and the room menus) and the first cases.</summary>
    internal static void Compact(DataSet data, SceneDocument scene, IReadOnlyList<int> topics, int cases)
    {
        var caseRows = data.FindTable("cases")!.Rows;
        caseRows.RemoveRange(cases, caseRows.Count - cases);
        var leads = data.FindTable("leads")!.Rows;
        var map = topics.Select((old, index) => (old, index)).ToDictionary(pair => pair.old, pair => pair.index);
        var keptNames = topics.Select(old => scene.Items[old].Name).ToHashSet();
        leads.RemoveAll(row => int.Parse(row[0]) >= cases || !map.ContainsKey(int.Parse(row[1])));
        foreach (var row in leads) row[1] = map[int.Parse(row[1])].ToString();
        scene.Items = [.. topics.Select(old => scene.Items[old])];
        foreach (var room in scene.Scenes)
        {
            var number = 0;
            room.Hotspots.RemoveAll(spot => spot.Take is { Length: > 0 } && !keptNames.Contains(spot.Take));
            foreach (var spot in room.Hotspots)
            {
                if (spot.Needs is { Length: > 0 } && !keptNames.Contains(spot.Needs)) spot.Needs = "";
                if (spot.Take is { Length: > 0 }) spot.Name = ++number + spot.Name[1..];
            }
        }
    }

    private static SoundProject CreateTune()
    {
        var tune = new SoundProject { Name = "hcm", Tempo = 132, RowsPerBeat = 4, ChannelCount = 1 };
        tune.Instruments.Add(new SoundInstrument { Name = "Gallery bell", Waveform = SoundWaveform.Triangle });
        var phrase = SoundPattern.Create("Last admission", 32, 1);
        int[] pitches = [62, 65, 69, 72, 69, 65, 67, 62, 64, 67, 71, 74, 71, 67, 69, 65];
        for (var i = 0; i < pitches.Length; i++)
        {
            phrase.Channels[0][i * 2].Pitch = pitches[i];
            phrase.Channels[0][i * 2 + 1].Pitch = SoundNote.Off;
        }

        tune.Patterns.Add(phrase);
        tune.Order.Add(0);
        return tune;
    }

    private static string ExportTune(SoundProject tune)
    {
        var frames = SoundSequencer.TicksPerRow(tune, tune.Tempo);
        var text = new StringBuilder("/* HCM title motif from the first pattern in hcm.cmsound. */\n");
        text.AppendLine($"#define HCM_NOTE_FRAMES {frames}");
        text.AppendLine("static const struct { unsigned short sid, paula; } hcm_notes[] = {");
        foreach (var note in tune.Patterns[0].Channels[0].Where(note => note.Pitch >= 0))
        {
            var hz = 440 * Math.Pow(2, (note.Pitch - 69) / 12d);
            text.AppendLine($"    {{ {(int)Math.Round(hz * 16777216 / SoundTables.SidClockPal)}, {(int)Math.Round(3546895 / (16 * hz))} }},");
        }
        return text.AppendLine("};").ToString();
    }
}
