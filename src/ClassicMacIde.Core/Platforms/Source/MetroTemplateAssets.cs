using System.Globalization;
using System.Text;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// The generated half of the Metro Planner template: the rule tables (<c>metro.cmdata</c>, starting terrain included),
/// the 8 x 8 art (<c>metro.cmsprites</c> and the <c>metro_art.h</c> the game reads), and the sound sheet
/// (<c>metro.cmsound</c> with the effects and the city tune, plus the tables <c>metro_snd.h</c> the game plays).
/// </summary>
internal static class MetroTemplateAssets
{
    internal const int MapWidth = 32;
    internal const int MapHeight = 18;

    /// <summary>Starting terrain: '.' open land, '~' water, 'T' forest. One row per map line, 32 columns.</summary>
    internal static readonly string[] Terrain =
    [
        "....~~.........TT.......TTT.....",
        "....~~........TTT........TT.....",
        ".....~~......TT.................",
        ".....~~...........T......TT.....",
        "....~~~..........TT......T......",
        "....~~...TT..................~~.",
        "....~~..TTT................~~~~~",
        ".....~~.....................~~~.",
        ".....~~~........................",
        "......~~~.......................",
        "......~~~......................T",
        ".......~~...TT................TT",
        "........~~~..TT.................",
        ".........~~~~..............TT...",
        "...........~~~~~~~.......TTT....",
        "..............~~~~~~~~~.........",
        ".....TT.........~~~~~~~~~~......",
        "....TTT..........~~~~~~~~~~~....",
    ];

    /// <summary>Harbor Bay: a wide eastern bay and wooded hills.</summary>
    internal static readonly string[] BayTerrain =
    [
        "TT......................~~~~~~~~",
        "TTT....................~~~~~~~~~",
        "TT.....................~~~~~~~~~",
        "T.....................~~~~~~~~~~",
        ".....................~~~~~~~~~~~",
        "....................~~~~~~~~~~~~",
        "..........TT.......~~~~~~~~~~~~~",
        "..........TTT......~~~~~~~~~~~~~",
        "...................~~~~~~~~~~~~~",
        "....................~~~~~~~~~~~~",
        ".....................~~~~~~~~~~~",
        "..TT..................~~~~~~~~~~",
        "..TTT..................~~~~~~~~~",
        "...TT...................~~~~~~~~",
        "..........................~~~~~~",
        "......TT..................~~~~~~",
        ".....TTTT..................~~~~~",
        "....TTTTT...................~~~~",
    ];

    /// <summary>Dry Plains: open ground with two water holes.</summary>
    internal static readonly string[] PlainsTerrain =
    [
        "................................",
        ".....TT.........................",
        ".....T...................~~.....",
        "........................~~~~....",
        ".........................~~.....",
        "................................",
        "................................",
        "..........................TT....",
        "...............................T",
        "................................",
        "..TT............................",
        "..T.............................",
        "................................",
        "...................TT...........",
        ".......~~.......................",
        "......~~~~......................",
        ".......~~.......................",
        "................................",
    ];

    /// <summary>Twin Rivers: two rivers meeting, with little room between.</summary>
    internal static readonly string[] RiversTerrain =
    [
        "TTT....~~..............~~....TTT",
        "TT.....~~..............~~.....TT",
        "T......~~...TT.........~~......T",
        ".......~~...TTT.......~~........",
        "........~~...T........~~........",
        "........~~............~~........",
        ".........~~..........~~.........",
        ".........~~...TT.....~~.........",
        "..........~~........~~..........",
        "..........~~........~~..........",
        "...........~~......~~...TT......",
        "...........~~~....~~~...TTT.....",
        ".............~~~~~~.............",
        ".....TT........~~...............",
        "....TTT........~~............TT.",
        "....TT.........~~...........TTT.",
        "...............~~............TT.",
        "TT.............~~...............",
    ];

    /// <summary>The art in tile order: name and eight rows of eight logical colours (see retro_art.h for the letters).</summary>
    internal static readonly (string Name, string[] Rows)[] Tiles =
    [
        ("grass", ["dddddddd", "dd5ddddd", "dddddddd", "ddddd5dd", "dddddddd", "5ddddddd", "dddddddd", "dddd5ddd"]),
        ("water", ["eeeeeeee", "e66eeeee", "eeeee66e", "eeeeeeee", "66eeeeee", "eeee66ee", "eeeeeeee", "ee66eeee"]),
        ("forest", ["dd55dd5d", "d5555555", "55555555", "d5599555", "dd99dd95", "d5555d9d", "55555555", "dd99dd5d"]),
        ("road", ["bccccccb", "cccccccc", "cccccccc", "cccccccc", "cccccccc", "cccccccc", "cccccccc", "bccccccb"]),
        ("road_h", ["bbbbbbbb", "cccccccc", "cccccccc", "c77cc77c", "cccccccc", "cccccccc", "cccccccc", "bbbbbbbb"]),
        ("road_v", ["bccccccb", "bcc77ccb", "bcc77ccb", "bccccccb", "bccccccb", "bcc77ccb", "bcc77ccb", "bccccccb"]),
        ("res0", ["5d5d5d5d", "dddddddd", "5dddddd5", "dddddddd", "5dddddd5", "dddddddd", "5dddddd5", "5d5d5d5d"]),
        ("res1", ["dddddddd", "ddd22ddd", "dd2222dd", "d222222d", "dd1111dd", "dd1b11dd", "dd1b11dd", "dddddddd"]),
        ("res2", ["dd2dd2dd", "d222d222", "22222222", "1b111b11", "11111111", "11b111b1", "11111111", "dddddddd"]),
        ("res3", ["bbbbbbbb", "bf7f7f7b", "bffffffb", "bf7f7f7b", "bffffffb", "bf7f7f7b", "bffffffb", "bbb11bbb"]),
        ("com0", ["6d6d6d6d", "dddddddd", "6dddddd6", "dddddddd", "6dddddd6", "dddddddd", "6dddddd6", "6d6d6d6d"]),
        ("com1", ["dddddddd", "d666666d", "d616161d", "d111111d", "d177771d", "d111111d", "d11bb11d", "dddddddd"]),
        ("com2", ["66666666", "61616161", "11111111", "17711771", "11111111", "1b1111b1", "11bbbb11", "dddddddd"]),
        ("com3", ["bbbbbbbb", "b3e3e3eb", "beeeeeeb", "b3e3e3eb", "beeeeeeb", "b3e3e3eb", "beeeeeeb", "bbb66bbb"]),
        ("ind0", ["8d8d8d8d", "dddddddd", "8dddddd8", "dddddddd", "8dddddd8", "dddddddd", "8dddddd8", "8d8d8d8d"]),
        ("ind1", ["dddddddd", "ddd9dddd", "ddd9dddd", "d888888d", "d8b88b8d", "d888888d", "d8b88b8d", "dddddddd"]),
        ("ind2", ["d9ddd9dd", "d9ddd9dd", "88888888", "8b88b88b", "88888888", "8b88b88b", "88888888", "bbbbbbbb"]),
        ("ind3", ["ddcddcdd", "dd9dd9dd", "dd9dd9dd", "88888888", "8b8b8b8b", "88888888", "8b8b8b8b", "bbbbbbbb"]),
        ("wire", ["dddd9ddd", "dddd9ddd", "00009000", "dddd9ddd", "dddd9ddd", "dddd9ddd", "dddd9ddd", "dddd9ddd"]),
        ("plant", ["db1ddb1d", "dbbddbbd", "cccccccc", "ccc77ccc", "cc77cccc", "ccc77ccc", "cc77cccc", "bbbbbbbb"]),
        ("park", ["d55dd55d", "55555555", "d55dd55d", "dd9dd9dd", "dddddddd", "dcccccdd", "dddddddd", "dddddddd"]),
        ("police", ["bbbbbbbb", "b666666b", "b66ee66b", "b6e11e6b", "b66ee66b", "b666666b", "b666666b", "bbb11bbb"]),
        ("fire", ["bbbbbbbb", "b222222b", "b217712b", "b217712b", "b222222b", "b222222b", "b222222b", "bbb11bbb"]),
        ("rubble", ["dddddddd", "d9dc9dcd", "dc9dd9dd", "d99dcd9d", "ddc9dd9d", "d9dd9cdd", "dcd9dd9d", "dddddddd"]),
        ("burn0", ["b0b8000b", "0b878b0b", "b87778b0", "08777780", "b877778b", "087ff780", "b87ff78b", "0b8888b0"]),
        ("burn1", ["0b0b8b0b", "b08780b0", "08777b8b", "b8777780", "0877778b", "b87ff780", "087ff78b", "b088880b"]),
        ("heat0", ["d5d5d5d5", "5d5d5d5d", "d5d5d5d5", "5d5d5d5d", "d5d5d5d5", "5d5d5d5d", "d5d5d5d5", "5d5d5d5d"]),
        ("heat1", ["77777777", "77777777", "77777777", "77777777", "77777777", "77777777", "77777777", "77777777"]),
        ("heat2", ["88888888", "88888888", "88888888", "88888888", "88888888", "88888888", "88888888", "88888888"]),
        ("heat3", ["22222222", "22222222", "22222222", "22222222", "22222222", "22222222", "22222222", "22222222"]),
        ("cursor", ["17171717", "7......7", "1......1", "7......7", "1......1", "7......7", "1......1", "17171717"]),
        ("icon_bull", ["dddddddd", "dd7777dd", "cc7b777d", "cc777777", "cc777777", "d0b0b0bd", "dbbbbbbd", "dddddddd"]),
    ];

    private static readonly string[] Palette =
    [
        "#000000", "#FFFFFF", "#68372B", "#70A4B2", "#6F3D86", "#588D43", "#352879", "#B8C76F",
        "#6F4F25", "#433900", "#9A6759", "#444444", "#6C6C6C", "#9AD284", "#6C5EB5", "#959595",
        "#FF00FF",
    ];

    internal static void Add(Dictionary<string, string> files, string backend)
    {
        var data = CreateData();
        files["metro.cmdata"] = data.ToJson();
        files["metro_data.h"] = DataTableExporters.ToC(data);
        files["metro_art.h"] = ArtHeader();
        files["metro.cmsprites"] = ArtDataset().ToJson();
        // The Commodore 64 keeps the tiles in the VIC bank: 33 tiles at 51 bytes fit the default 128-tile table.
        _ = backend;
    }

    private static DataColumn Column(string name, DataColumnType type, long? min = null, long? max = null, int length = 0) =>
        new() { Name = name, Type = type, Min = min, Max = max, StringLength = length };

    internal static DataSet CreateData()
    {
        var set = new DataSet();
        var tools = new DataTable
        {
            Name = "tools",
            Columns = [Column("name", DataColumnType.String, length: 11), Column("cost", DataColumnType.UInt16),
                       Column("upkeep", DataColumnType.UInt8), Column("radius", DataColumnType.UInt8)],
        };
        string[][] toolRows =
        [
            ["HOUSING", "20", "0", "0"], ["SHOPS", "25", "0", "0"], ["INDUSTRY", "25", "0", "0"], ["ROAD", "10", "1", "0"],
            ["POWER LINE", "5", "1", "0"], ["POWER PLANT", "1500", "30", "0"], ["PARK", "80", "2", "3"],
            ["POLICE", "400", "30", "6"], ["FIRE DEPT", "400", "30", "6"], ["CLEAR", "5", "0", "0"],
        ];
        tools.Rows = [.. toolRows.Select(row => row.ToList())];
        set.Tables.Add(tools);

        var tuning = new DataTable
        {
            Name = "tuning",
            Columns =
            [
                Column("power_cap", DataColumnType.UInt16), Column("res1", DataColumnType.UInt8), Column("res2", DataColumnType.UInt8),
                Column("res3", DataColumnType.UInt8), Column("com1", DataColumnType.UInt8), Column("com2", DataColumnType.UInt8),
                Column("com3", DataColumnType.UInt8), Column("ind1", DataColumnType.UInt8), Column("ind2", DataColumnType.UInt8),
                Column("ind3", DataColumnType.UInt8), Column("tax_default", DataColumnType.UInt8, 0, 20), Column("tax_max", DataColumnType.UInt8, 1, 40),
                Column("tax_div", DataColumnType.UInt8, 1, 100), Column("tax_res", DataColumnType.UInt8), Column("tax_job", DataColumnType.UInt8),
                Column("land_base", DataColumnType.UInt8), Column("park_bonus", DataColumnType.UInt8), Column("water_bonus", DataColumnType.UInt8),
                Column("need2", DataColumnType.UInt8), Column("need3", DataColumnType.UInt8), Column("res_pollution", DataColumnType.UInt8),
                Column("road_cap", DataColumnType.UInt8, 1, 100), Column("debt_limit", DataColumnType.UInt16),
                Column("approval_floor", DataColumnType.UInt8, 0, 100), Column("dismiss_months", DataColumnType.UInt8, 1, 24),
                Column("month_frames", DataColumnType.UInt16, 10, 600),
            ],
            Rows = [new List<string> { "120", "8", "20", "40", "4", "10", "20", "6", "14", "26", "7", "20", "20", "3", "4", "70", "40", "24", "50", "80", "120", "4", "500", "25", "3", "90" }],
        };
        set.Tables.Add(tuning);

        var scenarios = new DataTable
        {
            Name = "scenarios",
            Columns = [Column("name", DataColumnType.String, length: 15), Column("funds", DataColumnType.Int32), Column("goal", DataColumnType.UInt16),
                       Column("disaster", DataColumnType.UInt8, 0, 100), Column("seed", DataColumnType.UInt16), Column("growth", DataColumnType.UInt8, 1, 30)],
            Rows =
            [
                new List<string> { "GREEN VALLEY", "20000", "400", "2", "1977", "4" },
                new List<string> { "HARBOR BAY", "15000", "700", "4", "4242", "5" },
                new List<string> { "DRY PLAINS", "12000", "1000", "6", "31337", "6" },
                new List<string> { "TWIN RIVERS", "11000", "1200", "8", "8086", "6" },
            ],
        };
        set.Tables.Add(scenarios);

        set.Tables.Add(new DataTable
        {
            Name = "terrain",
            Columns = [Column("row", DataColumnType.String, length: MapWidth)],
            // 18 rows for each scenario, in the order of the scenarios table.
            Rows = [.. Terrain.Concat(BayTerrain).Concat(PlainsTerrain).Concat(RiversTerrain).Select(row => new List<string> { row })],
        });
        var issues = set.Validate();
        if (issues.Count > 0) throw new InvalidDataException("Metro Planner data: " + issues[0]);
        return set;
    }

    internal static string ArtHeader()
    {
        var text = new StringBuilder("/* Generated from metro.cmsprites: the 8 x 8 art of Metro Planner (colour letters as in retro_art.h). */\r\n");
        text.Append("enum {\r\n");
        text.Append(string.Join(",\r\n", Tiles.Select(tile => "    MA_" + tile.Name.ToUpperInvariant())));
        text.Append(",\r\n    MA_COUNT\r\n};\r\n");
        text.Append("static const char *const art_metro[MA_COUNT][8] = {\r\n");
        text.Append(string.Join(",\r\n", Tiles.Select(tile => "    /* " + tile.Name.ToUpperInvariant() + " */ {" + string.Join(", ", tile.Rows.Select(row => "\"" + row + "\"")) + "}")));
        text.Append("\r\n};\r\n");
        return text.ToString();
    }

    internal static SpriteDataset ArtDataset()
    {
        var dataset = new SpriteDataset { PlatformId = "generic" };
        foreach (var text in Palette)
        {
            ClassicMacRgbColor.TryParse(text, out var color);
            dataset.Palette.Add(color);
        }

        foreach (var (name, rows) in Tiles)
        {
            var sprite = new DatasetSprite(name, 8, 8, "indexed-16+key", 17);
            var frame = sprite.AddFrame();
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var c = rows[y][x];
                    frame.Set(x, y, c == '.' ? 16 : Convert.ToInt32(c.ToString(), 16));
                }
            }

            dataset.Sprites.Add(sprite);
        }

        return dataset;
    }

    /// <summary>The sound sheet: four effects (click, build, alarm, error) and a calm two-channel city tune.</summary>
    internal static SoundProject CreateSound()
    {
        var sound = new SoundProject { Name = "metro", Tempo = 80, RowsPerBeat = 4, ChannelCount = 2, FrameHz = 50 };
        sound.Instruments.Add(new SoundInstrument { Name = "Glass bell", Waveform = SoundWaveform.Triangle, AttackMs = 4, DecayMs = 260, Sustain = 6, ReleaseMs = 220 });
        sound.Instruments.Add(new SoundInstrument { Name = "Soft bass", Waveform = SoundWaveform.Pulse, PulseWidth = 0.25, AttackMs = 8, DecayMs = 200, Sustain = 8, ReleaseMs = 160 });
        sound.Effects.Add(new SoundEffect { Name = "click", Waveform = SoundWaveform.Pulse, StartHz = 1200, EndHz = 800, DurationMs = 40, DecayMs = 20, Sustain = 6, ReleaseMs = 10 });
        sound.Effects.Add(new SoundEffect { Name = "build", Waveform = SoundWaveform.Triangle, StartHz = 440, EndHz = 880, DurationMs = 120, DecayMs = 60, Sustain = 8, ReleaseMs = 40 });
        sound.Effects.Add(new SoundEffect { Name = "alarm", Waveform = SoundWaveform.Saw, StartHz = 880, EndHz = 440, DurationMs = 300, DecayMs = 120, Sustain = 10, ReleaseMs = 80 });
        sound.Effects.Add(new SoundEffect { Name = "error", Waveform = SoundWaveform.Pulse, StartHz = 200, EndHz = 160, DurationMs = 120, DecayMs = 60, Sustain = 8, ReleaseMs = 30 });
        var tune = SoundPattern.Create("City morning", 32, 2);
        // C major pentatonic, one note every second row so each one is a separate, soft event on a single-voice chip.
        int[] melody = [64, 67, 69, 67, 72, 69, 67, 64, 62, 64, 67, 64, 60, 62, 64, 62];
        int[] bass = [48, 0, 0, 0, 43, 0, 0, 0, 45, 0, 0, 0, 41, 0, 0, 0];
        for (var i = 0; i < melody.Length; i++)
        {
            tune.Channels[0][i * 2].Pitch = melody[i];
            tune.Channels[0][i * 2 + 1].Pitch = SoundNote.Off;
        }

        for (var i = 0; i < bass.Length; i++)
        {
            if (bass[i] == 0) continue;
            tune.Channels[1][i * 2].Pitch = bass[i];
            tune.Channels[1][i * 2].Instrument = 1;
            tune.Channels[1][i * 2].Volume = 9;
        }

        sound.Patterns.Add(tune);
        sound.Order.Add(0);
        sound.LoopIndex = 0;
        return sound;
    }
}
