using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;
using ClassicMacIde.Core.Testing;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class HcmTemplateAssets
{
    public static void Add(Dictionary<string, string> files, string backend, bool graphics, string? hardwareId)
    {
        var compact = backend is "retro_gfx_c64.c" or "retro_gfx_apple2.c" or
            "retro_game_cc65.c" or "retro_game_cpm.c";
        var data = DataSet.FromJson(files["hcm.cmdata"]);
        if (compact)
        {
            var cases = data.FindTable("cases")!.Rows;
            var clues = data.FindTable("clues")!.Rows;
            cases.RemoveRange(1, cases.Count - 1);
            clues.RemoveRange(6, clues.Count - 6);
            files["hcm.cmdata"] = data.ToJson();
        }

        files["hcm_data.h"] = DataTableExporters.ToC(data);
        files["hcm_rooms.scene.h"] = SceneDocument.FromJson(files["hcm_rooms.cmscene"]).ToC(backend);
        files["hcm_rules.rules.h"] = RulesPack.FromJson(files["hcm_rules.cmrules"]).ToC(backend);
        var tune = CreateTune();
        files["hcm.cmsound"] = tune.ToJson();
        files["hcm_config.h"] = graphics ? "/* Graphical HCM. */\n" : "#define HCM_TEXT 1\n";

        if (graphics)
        {
            if (compact) files["hcm.cmsprites"] = files["hcm_small.cmsprites"];
            files.Remove("hcm_small.cmsprites");
            var sourceArt = SpriteDataset.FromJson(files["hcm.cmsprites"]);
            var colors = backend switch { "retro_gfx_dos.c" => 255, "retro_gfx_amiga.c" => 32, _ => 16 };
            var sprites = ReducePalette(sourceArt, colors);
            var monochrome = backend == "retro_gfx_apple2.c";
            files["hcm.cmsprites"] = sprites.ToJson();
            files["hcm_art.h"] = ExportArt(sprites, monochrome);
            var (platform, mode) = backend switch
            {
                "retro_gfx_amiga.c" => ("amiga", "amiga-ocs"),
                "retro_gfx_mac.c" => ("mac", "mac"),
                "retro_gfx_c64.c" => ("c64", "c64"),
                "retro_gfx_apple2.c" => ("apple2", "apple2"),
                _ => ("dos-x86", "vga"),
            };
            files["hcm.cmspal"] = new PaletteDocument(platform, mode, sprites.Palette).ToJson();
            if (backend == "retro_gfx_amiga.c")
            {
                files[backend] = "#define RETRO_HCM 1\n#define RETRO_GFX_AMIGA_DEPTH 5\n" + files[backend];
                files["hcm_config.h"] += "#define HCM_PAULA 1\n";
                files["hcm_palette.h"] = AssetExporters.ToCArray("hcm_rgb4", PaletteCapabilities.ToAmigaColorBytes(sprites.Palette));
            }
            if (backend == "retro_gfx_dos.c")
            {
                files[backend] = "#define RETRO_HCM 1\n" + files[backend];
                files["hcm_palette.h"] = "#if defined(GFX_VGA)\n" +
                    AssetExporters.ToCArray("hcm_dac", PaletteCapabilities.ToVgaDacBytes(sprites.Palette.Append(new(0, 0, 0)))) +
                    "#else\n" + AssetExporters.ToCArray("hcm_legacy_pens", PaletteMap(sprites.Palette, 16)) + "#endif\n";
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
        if (backend is "retro_game_cc65.c" or "retro_game_cpm.c")
        {
            files["hcm_config.h"] += "#define HCM_TERMINAL_ART 1\n";
            files[backend] = "#define RETRO_HCM 1\n" + files[backend];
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

    private static byte[] PaletteMap(IReadOnlyList<ClassicMacRgbColor> palette, int colors) =>
        palette.Select((color, i) => (byte)(i < colors ? i : Enumerable.Range(0, colors).MinBy(j => Distance(color, palette[j])))).ToArray();

    private static int Distance(ClassicMacRgbColor a, ClassicMacRgbColor b)
    {
        int r = a.Red - b.Red, g = a.Green - b.Green, blue = a.Blue - b.Blue;
        return r * r + g * g + blue * blue;
    }

    private static SpriteDataset ReducePalette(SpriteDataset source, int colors)
    {
        if (source.Palette.Count <= colors) return source;
        var map = PaletteMap(source.Palette, colors);
        var dataset = new SpriteDataset();
        dataset.Palette.AddRange(source.Palette.Take(colors));
        foreach (var sprite in source.Sprites)
        {
            var reduced = new DatasetSprite(sprite.Name, sprite.Width, sprite.Height, $"indexed-{colors}", colors);
            var frame = reduced.AddFrame();
            for (var y = 0; y < frame.Height; ++y)
            for (var x = 0; x < frame.Width; ++x)
                frame.Set(x, y, map[sprite.Frames[0].Get(x, y)]);
            dataset.Sprites.Add(reduced);
        }
        return dataset;
    }

    internal static string ExportArt(SpriteDataset sprites, bool monochrome)
    {
        var bits = monochrome ? 1 : sprites.Palette.Count > 16 ? 8 : 4;
        var text = new StringBuilder("/* HCM exhibit art in 8x8 tile order. */\n");
        text.AppendLine("#ifdef __WATCOMC__\n#define HCM_ART_STORAGE __far\n#else\n#define HCM_ART_STORAGE\n#endif");
        text.AppendLine($"#define HCM_ART_BITS {bits}");
        text.AppendLine("#define HCM_PICTURE_TITLE 3");
        text.AppendLine("#define HCM_PICTURE_MEDIA 4");
        foreach (var sprite in sprites.Sprites)
        {
            var pixels = AssetExporters.ToChunky(sprite.Frames[0]);
            var packed = new List<byte>();
            for (var y = 0; y < sprite.Height; y += 8)
            for (var x = 0; x < sprite.Width; x += 8)
            {
                if (monochrome)
                {
                    var tile = new IndexedBitmap(8, 8, 2);
                    for (var row = 0; row < 8; row++)
                    for (var col = 0; col < 8; col++)
                    {
                        var color = sprites.Palette[pixels[(y + row) * sprite.Width + x + col]];
                        var brightness = (30 * color.Red + 59 * color.Green + 11 * color.Blue) / 100;
                        var threshold = 26 + ((row & 1) * 2 + ((col ^ row) & 1)) * 60;
                        tile.Set(col, row, brightness >= threshold ? 1 : 0);
                    }
                    var planar = AssetExporters.ToPlanar(tile, 1);
                    packed.AddRange(planar.Where((_, i) => i % 2 == 0));
                    continue;
                }

                for (var row = 0; row < 8; row++)
                for (var col = 0; col < 8; col += 8 / bits)
                {
                    var at = (y + row) * sprite.Width + x + col;
                    packed.Add(bits == 8 ? pixels[at] : (byte)(pixels[at] << 4 | pixels[at + 1]));
                }
            }

            text.Append("static ").Append(AssetExporters.ToCArray("hcm_art_" + sprite.Name, packed)
                .Replace("const unsigned char ", "const unsigned char HCM_ART_STORAGE ", StringComparison.Ordinal));
        }

        text.AppendLine("static const struct { unsigned char width, height; const unsigned char HCM_ART_STORAGE *tiles; } hcm_pictures[] = {");
        foreach (var sprite in sprites.Sprites)
        {
            text.AppendLine($"    {{ {sprite.Width / 8}, {sprite.Height / 8}, hcm_art_{sprite.Name} }},");
        }

        return text.AppendLine("};").ToString();
    }

    private static SoundProject CreateTune()
    {
        var tune = new SoundProject { Name = "hcm", Tempo = 144, RowsPerBeat = 4, ChannelCount = 1 };
        tune.Instruments.Add(new SoundInstrument { Name = "Gallery bell", Waveform = SoundWaveform.Triangle });
        var phrase = SoundPattern.Create("Last admission", 16, 1);
        int[] pitches = [62, 65, 69, 72, 69, 65, 67, 62];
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
