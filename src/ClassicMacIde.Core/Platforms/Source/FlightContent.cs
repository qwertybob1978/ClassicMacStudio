using System.Globalization;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>The starting content of the two flight games: tables, maps, meshes and key bindings. All of it is our own.</summary>
internal static class FlightContent
{
    private static DataColumn Text(string name, int length) => new() { Name = name, Type = DataColumnType.String, StringLength = length };

    private static DataColumn Number(string name, int min, int max, DataColumnType type = DataColumnType.Int16) =>
        new() { Name = name, Type = type, Min = min, Max = max };

    private static DataTable Table(string name, string? key, DataColumn[] columns, params string[] rows) => new()
    {
        Name = name, KeyColumn = key, Columns = [.. columns], Rows = [.. rows.Select(row => row.Split('|').ToList())],
    };

    private static DataTable Rules(params (string Id, int Value)[] values) => Table("rules", "id", [Text("id", 16), Number("value", 0, 30000)],
        [.. values.Select(v => v.Id + "|" + v.Value.ToString(CultureInfo.InvariantCulture))]);

    private static DataTable Messages(params (string Id, string Line)[] lines) =>
        Table("text", "id", [Text("id", 16), Text("line", 30)], [.. lines.Select(l => l.Id + "|" + l.Line)]);

    internal static DataSet LanternData() => new()
    {
        Tables =
        [
            Rules(("start_credits", 200), ("goal_credits", 1600), ("hull", 100), ("cargo", 20), ("laser", 34),
                ("laser_range", 3500), ("thrust", 10), ("leg_start", 3500), ("leg_step", 450), ("dock_range", 450), ("rock", 12),
                ("repair_price", 20)),
            Table("goods", "id", [Text("id", 8), Text("name", 8), Number("price", 1, 500)],
                "salt|Salt|10", "glass|Glass|30", "seed|Seed|18", "ore|Ore|40"),
            Table("ports", "id",
                [Text("id", 8), Text("name", 14), Number("danger", 0, 3), Number("salt", 1, 400), Number("glass", 1, 400),
                 Number("seed", 1, 400), Number("ore", 1, 400)],
                "ember|Ember Quay|0|60|140|100|120", "gannet|Gannet Light|1|150|100|70|110", "tallow|Tallow Hold|1|100|60|140|100",
                "myrrh|Myrrh Deep|2|120|150|90|60", "spur|Cobalt Spur|2|90|80|160|130", "last|Lastlamp|3|175|170|120|80",
                "rime|Rime Anchor|3|55|185|150|140", "ashen|Ashen Gate|3|190|60|185|175"),
            Table("foes", "id",
                [Text("id", 8), Number("hull", 1, 500), Number("speed", 1, 100), Number("damage", 1, 100), Number("aim", 0, 100),
                 Number("delay", 4, 250), Number("bounty", 0, 500)],
                "raider|60|22|6|35|28|60", "lancer|100|18|9|30|36|120"),
            Messages(("tagline", "Carry goods. Keep your lamp."), ("start", "PRESS SPACE"), ("docked", "Docked. Trade, then chart."),
                ("launched", "Cast off. Find the lantern."), ("hit", "Hull struck!"), ("strike", "Beam on target."),
                ("kill", "Raider broken up. Bounty paid."), ("rock", "Rock split."), ("pod", "Drift pod taken aboard."),
                ("nofunds", "No credit or no room."), ("repaired", "Hull patched."), ("won", "THE DEBT IS PAID"),
                ("lost", "YOUR LAMP WENT OUT"), ("quit", "YOU LEFT THE REACH")),
        ],
    };

    internal static LevelDocument LanternChart()
    {
        const int width = 16, height = 10;
        var level = new LevelDocument
        {
            Name = "chart", ArrayName = "chart_rows", Width = width, Height = height, Cells = new byte[width * height],
            Tiles = [new("space", (byte)'.', 0)],
        };
        var places = new (int X, int Y)[] { (2, 7), (5, 3), (7, 8), (10, 2), (11, 7), (14, 4), (1, 1), (15, 9) };
        for (var i = 0; i < places.Length; i++)
        {
            level.Tiles.Add(new LevelTile("port " + (i + 1), (byte)('1' + i), 0));
            level.Cells[places[i].Y * width + places[i].X] = (byte)(i + 1);
        }

        return level;
    }

    internal static IReadOnlyList<MeshDocument> LanternMeshes()
    {
        static MeshDocument Mesh(string name, int color, (int X, int Y, int Z)[] points, params (int A, int B)[] edges) => new()
        {
            Name = name,
            Vertices = [.. points.Select(p => new MeshVertex(p.X, p.Y, p.Z))],
            Edges = [.. edges.Select(e => new MeshEdge(e.A, e.B, color))],
        };

        // Raider: a three-pronged fork, the middle prong short.
        var raider = Mesh("raider", 2,
            [(0, 0, 40), (-90, 0, 110), (90, 0, 110), (-40, 0, -10), (40, 0, -10), (0, 30, -40), (0, -22, -40), (0, 0, -90)],
            (1, 3), (3, 0), (0, 4), (4, 2), (1, 5), (2, 5), (3, 5), (4, 5), (3, 6), (4, 6), (0, 5), (0, 6), (5, 7), (6, 7), (3, 7), (4, 7));
        // Lancer: a long needle with a square collar and two vanes.
        var lancer = Mesh("lancer", 8,
            [(0, 0, 170), (-32, 0, 20), (0, 32, 20), (32, 0, 20), (0, -32, 20), (0, 0, -100), (-100, 0, -80), (100, 0, -80)],
            (0, 1), (0, 2), (0, 3), (0, 4), (1, 2), (2, 3), (3, 4), (4, 1), (5, 1), (5, 2), (5, 3), (5, 4), (1, 6), (6, 5), (3, 7), (7, 5));
        // The port's lantern: an eight sided cage between two caps, with a ring at the middle.
        var points = new List<(int, int, int)>();
        var edges = new List<(int, int)>();
        foreach (var (y, radius) in new[] { (150, 110), (0, 190), (-150, 110) })
            for (var i = 0; i < 8; i++)
                points.Add((MeshProjection.Sin(i * 32 + 64) * radius / 256, y, MeshProjection.Sin(i * 32) * radius / 256));
        points.Add((0, 260, 0));
        points.Add((0, -230, 0));
        for (var ring = 0; ring < 3; ring++)
            for (var i = 0; i < 8; i++)
                edges.Add((ring * 8 + i, ring * 8 + (i + 1) % 8));
        for (var i = 0; i < 8; i++)
        {
            edges.Add((i, 8 + i));
            edges.Add((8 + i, 16 + i));
            if (i % 2 == 0)
            {
                edges.Add((i, 24));
                edges.Add((16 + i, 25));
            }
        }

        var lamp = Mesh("lamp", 7, [.. points], [.. edges]);
        var pod = Mesh("pod", 7,
            [(-24, -24, -24), (24, -24, -24), (24, 24, -24), (-24, 24, -24), (0, 0, 44)],
            (0, 1), (1, 2), (2, 3), (3, 0), (0, 4), (1, 4), (2, 4), (3, 4), (0, 2));
        var rock = Mesh("rock", 12,
            [(0, 74, 6), (58, 20, 34), (22, 6, -66), (-56, 26, -22), (-40, -4, 54), (10, -66, 8), (52, -26, -30)],
            (0, 1), (0, 2), (0, 3), (0, 4), (1, 2), (2, 3), (3, 4), (4, 1), (5, 6), (5, 2), (5, 3), (5, 4), (6, 1), (6, 2), (5, 1));
        // The player's skiff, shown on the title and dock screens: a flat manta with a lamp post astern.
        var skiff = Mesh("skiff", 3,
            [(0, 0, 100), (-110, 0, -30), (-45, 8, -60), (45, 8, -60), (110, 0, -30), (0, 28, -10), (0, -18, -20), (0, 62, -70), (0, 8, -60)],
            (0, 1), (1, 2), (2, 8), (8, 3), (3, 4), (4, 0), (0, 5), (5, 2), (5, 3), (1, 5), (4, 5), (0, 6), (6, 2), (6, 3), (5, 7), (7, 8));
        skiff.Camera.Far = 32000;
        return [raider, lancer, lamp, pod, rock, skiff];
    }

    internal static DataSet ThistleData()
    {
        var data = new DataSet
        {
            Enums = [new DataEnum { Name = "picture", Members = [.. FlightArt.Names.Select(name => "ART_" + name)] }],
        };
        data.Tables.Add(Rules(("lives", 3), ("armor", 3), ("fuel", 600), ("bombs", 12), ("ammo", 150), ("top_speed", 6),
            ("lift_speed", 4), ("landing_speed", 3), ("ceiling", 48), ("bomb_fall", 4), ("strafe_height", 20),
            ("flak_delay", 48), ("quota_one", 5), ("quota_two", 7), ("quota_three", 7), ("quota_four", 8)));
        data.Tables.Add(Table("kinds", "id",
            [Text("id", 8), Text("symbol", 1), new() { Name = "art", Type = DataColumnType.Enum, EnumName = "picture" },
             Number("height", 0, 48), Number("score", 0, 1000), Number("soft", 0, 1)],
            "water|~|ART_water|0|0|0", "road|=|ART_road|0|0|0", "runway|R|ART_runway|0|0|0", "field|F|ART_field|0|0|0",
            "crater|x|ART_crater|0|0|0", "bridge|B|ART_bridge|0|150|0", "forest|T|ART_forest|10|0|0", "house|H|ART_house|12|0|0",
            "depot|D|ART_depot|10|200|0", "hangar|A|ART_hangar|12|250|0", "gun|G|ART_gun|6|100|1", "truck|V|ART_truck|4|80|1"));
        data.Tables.Add(Messages(("tagline", "An old crate against a valley"), ("start", "PRESS SPACE"),
            ("brief_one", "Stop their trucks and fuel."), ("brief_two", "Cut the bridges upriver."),
            ("brief_three", "Silence the gorge guns."), ("brief_four", "Raze the yards by the dam."), ("takeoff", "Open the throttle."),
            ("airborne", "Airborne."), ("target", "Target destroyed."), ("quota", "Quota met. Go home and land."),
            ("flak", "Flak hit!"), ("crash", "Crate lost. Another is ready."), ("ran_off", "Off the strip!"),
            ("landed", "Down. Brake to a stop."), ("rearmed", "Refuelled and rearmed."), ("dry", "Out of fuel!"),
            ("won", "THE VALLEY IS FREE"), ("lost", "NO CRATES LEFT"), ("quit", "SORTIE CALLED OFF")));
        return data;
    }

    internal const int ThistleMissions = 4;

    private static readonly (char Symbol, string Name)[] ThistleTiles =
    [
        ('.', "grass"), ('~', "water"), ('=', "road"), ('R', "runway"), ('F', "field"), ('x', "crater"), ('B', "bridge"),
        ('T', "forest"), ('H', "house"), ('D', "depot"), ('A', "hangar"), ('G', "gun pit"), ('V', "truck"),
    ];

    /// <summary>The left bank of the river at a point of one of the valleys.</summary>
    private static int River(int mission, int along) =>
        4 + (int)Math.Round(2.4 * Math.Sin(along * mission switch { 0 => 0.11, 1 => 0.17, 2 => 0.23, _ => 0.08 }));

    /// <summary>A valley 24 cells wide and 128 long; the bottom row of the level is where the flight starts.</summary>
    internal static LevelDocument ThistleMap(int mission)
    {
        const int width = 24, height = 128;
        var map = new char[height, width];
        void Put(int along, int across, char symbol)
        {
            if (across >= 0 && across < width && along >= 0 && along < height) map[along, across] = symbol;
        }

        for (var a = 0; a < height; a++)
        for (var c = 0; c < width; c++)
            map[a, c] = '.';

        // The river wanders, the road runs beside it and crosses on bridges.
        for (var a = 0; a < height; a++)
        {
            var river = River(mission, a);
            for (var c = river; c < river + 3; c++) Put(a, c, '~');
            var road = 18 + (int)Math.Round(1.6 * Math.Sin(a * 0.07 + mission * 2));
            Put(a, road, '=');
        }

        int[] bridges = mission switch { 0 => [66], 1 => [40, 70, 104], 2 => [34, 92], _ => [28, 52, 76, 100] };
        foreach (var a in bridges)
        {
            var river = River(mission, a);
            for (var c = 0; c < width - 6; c++) Put(a, c, c >= river && c < river + 3 ? 'B' : '=');
        }

        for (var a = 1; a < 18; a++)
        for (var c = 11; c < 13; c++)
            Put(a, c, 'R');
        Put(3, 9, 'H');
        Put(6, 9, 'H');

        // Woods, fields and villages, the same every time.
        var seed = 91 + mission * 57;
        int Roll(int range)
        {
            seed = (seed * 75 + 74) % 65537;
            return seed % range;
        }

        // The gorge is thickly wooded; the dam country is built up.
        var patches = mission == 2 ? 110 : mission == 3 ? 90 : 70;
        for (var patch = 0; patch < patches; patch++)
        {
            var a = 22 + Roll(height - 24);
            var c = Roll(width - 2);
            var symbol = Roll(5) switch { 0 => 'F', 1 => 'H', 2 when mission == 3 => 'H', _ => 'T' };
            for (var da = 0; da < (symbol == 'H' ? 1 : 2); da++)
            for (var dc = 0; dc < 2; dc++)
                if (c + dc is < 10 or > 13 && map[a + da, c + dc] == '.') Put(a + da, c + dc, symbol);
        }

        (int, int, char)[] targets = mission switch
        {
            0 => [(30, 11, 'D'), (38, 15, 'V'), (41, 15, 'V'), (52, 10, 'G'), (58, 13, 'D'), (78, 17, 'V'), (86, 12, 'A'), (100, 9, 'D'), (112, 14, 'G')],
            1 => [(26, 14, 'V'), (33, 9, 'G'), (48, 12, 'D'), (56, 16, 'A'), (62, 11, 'G'), (80, 13, 'D'), (90, 15, 'V'), (94, 10, 'G'), (114, 12, 'A'), (118, 16, 'D')],
            2 => [(24, 12, 'G'), (32, 14, 'D'), (44, 11, 'V'), (50, 15, 'V'), (60, 12, 'G'), (68, 14, 'D'), (74, 10, 'D'), (84, 16, 'A'), (96, 12, 'G'), (106, 14, 'V'), (116, 11, 'D')],
            _ => [(24, 14, 'V'), (27, 14, 'V'), (36, 11, 'D'), (44, 16, 'G'), (48, 13, 'A'), (60, 10, 'D'), (64, 15, 'V'), (72, 12, 'D'), (84, 14, 'A'), (88, 10, 'G'), (96, 16, 'D'), (108, 12, 'A'), (116, 15, 'G')],
        };
        foreach (var (a, c, symbol) in targets)
        {
            // A clearing before each target, so a low strafing run has room.
            for (var da = -3; da <= 1; da++)
            for (var dc = -1; dc <= 1; dc++)
                if (map[a + da, c + dc] is 'T' or 'H') Put(a + da, c + dc, '.');
            Put(a, c, symbol);
        }

        var level = new LevelDocument
        {
            Name = "mission" + (mission + 1), ArrayName = $"mission{mission + 1}_rows", Width = width, Height = height,
            Tiles = [.. ThistleTiles.Select((tile, i) => new LevelTile(tile.Name, (byte)tile.Symbol, i))],
            Cells = new byte[width * height],
        };
        for (var row = 0; row < height; row++)
        for (var c = 0; c < width; c++)
            level.Cells[row * width + c] = (byte)Array.FindIndex(ThistleTiles, tile => tile.Symbol == map[height - 1 - row, c]);
        return level;
    }

    internal static ConfigDocument Controls(string platform, bool bomber)
    {
        var config = new ConfigDocument { Name = "controls", Players = new ConfigPlayers { Min = 1, Max = 1 } };
        var actions = new List<(string Id, string[] Keys, int? Button)>
        {
            ("up", ["W", "UP"], 5), ("down", ["S", "DOWN"], 6), ("left", ["A", "LEFT"], 7), ("right", ["D", "RIGHT"], 8),
            ("fire", ["SPACE"], 1), ("faster", ["R"], null), ("slower", ["F"], null), ("quit", ["Q"], null),
        };
        if (bomber) actions.Insert(5, ("bomb", ["E"], 2));
        foreach (var (id, keys, button) in actions)
        {
            config.Actions.Add(new ConfigAction { Id = id });
            config.Bindings.AddRange(keys.Select(key => new ConfigBinding { Action = id, Key = key }));
            // The Amiga stick; a second button is the bomb.
            if (button is { } code && platform == "amiga")
                config.Bindings.Add(new ConfigBinding { Action = id, Device = "joystick2", Button = code });
        }

        return config;
    }

    internal static SoundProject LanternSound() => Score(92, "Reed",
        [
            "D4:4 A4:2 F4:2 E4:4 r:2 D4:2 | C4:4 G4:2 E4:2 D4:6 r:2",
            "F4:2 A4:2 D5:4 C5:2 A4:2 G4:4 | E4:2 G4:2 A4:4 D4:6 r:2",
        ],
        [("Shot", SoundWaveform.Pulse, 1200, 240, 90), ("Hit", SoundWaveform.Noise, 260, 70, 260), ("Explode", SoundWaveform.Noise, 500, 60, 300)],
        [("Docked", "A4:2 D5:2 F5:6"), ("Contract paid", "D4:2 F4:2 A4:2 D5:2 F5:2 A5:8"), ("Skiff lost", "D4:4 Bb3:4 G3:4 D3:10")]);

    internal static SoundProject ThistleSound() => Score(116, "Fife",
        [
            "G4:2 G4:2 D5:4 B4:2 G4:2 A4:4 | C5:2 B4:2 A4:2 F#4:2 G4:6 r:2",
            "E5:4 D5:2 B4:2 C5:4 A4:4 | B4:2 D5:2 G5:4 F#5:2 D5:2 G5:4",
        ],
        [("Guns", SoundWaveform.Noise, 700, 300, 50), ("Bomb", SoundWaveform.Triangle, 900, 220, 280), ("Hit", SoundWaveform.Noise, 300, 90, 240), ("Explode", SoundWaveform.Noise, 420, 50, 320)],
        [("Home again", "G4:2 B4:2 D5:2 G5:4 D5:2 G5:8"), ("Downed", "B4:4 G4:4 E4:4 B3:10")]);

    private static SoundProject Score(int tempo, string voice, string[] phrases,
        (string Name, SoundWaveform Wave, int From, int To, int Ms)[] effects, (string Name, string Notes)[] jingles)
    {
        var project = new SoundProject { Tempo = tempo, RowsPerBeat = 4, ChannelCount = 1, FrameHz = 50 };
        project.Instruments.Add(new SoundInstrument
        {
            Name = voice, Waveform = SoundWaveform.Pulse, AttackMs = 4, DecayMs = 120, Sustain = 10, ReleaseMs = 80, PulseWidth = 0.4,
        });
        for (var i = 0; i < phrases.Length; i++) project.Patterns.Add(GameSoundLibrary.Phrase("Phrase " + (char)('A' + i), phrases[i]));
        project.Order.AddRange([0, 1]);
        project.LoopIndex = 0;
        foreach (var (name, wave, from, to, ms) in effects)
            project.Effects.Add(new SoundEffect { Name = name, Waveform = wave, StartHz = from, EndHz = to, DurationMs = ms, Volume = 15, DecayMs = Math.Max(10, ms / 2), ReleaseMs = 20 });
        foreach (var (name, notes) in jingles) project.Patterns.Add(GameSoundLibrary.Phrase("Jingle " + name, notes, project.ChannelCount));
        return project;
    }
}
