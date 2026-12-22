using System.Globalization;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Platforms.Source;

internal static class WorkshopGameContent
{
    internal static DataSet Data(string game, bool compact)
    {
        static DataColumn Num(string name, int min = 0, int max = 99) =>
            new() { Name = name, Type = DataColumnType.UInt8, Min = min, Max = max };
        static DataColumn Label(string name) => new() { Name = name, Type = DataColumnType.String };
        static DataTable Table(string name, DataColumn[] columns, string[] rows, string? key = null) =>
            new()
            {
                Name = name, Columns = [.. columns], KeyColumn = key,
                Rows = rows.Select(row => row.Split('|').ToList()).ToList(),
            };

        return new DataSet
        {
            Tables = game switch
            {
                PortableGameTemplate.BellrootId =>
                [
                    Table("party", [Label("name"), Num("hp", 1), Num("attack", 1), Num("defence"), Num("speed"), Num("skill")],
                        ["Moss|24|6|2|6|4", "Tern|20|5|1|9|5", "Flint|31|4|4|4|6"]),
                    Table("enemies", [Label("id"), Label("name"), Num("hp", 1), Num("attack", 1), Num("defence"), Num("speed"), Num("xp"), Num("coins")],
                        ["mite|Reed Mite|9|5|1|4|4|2", "rook|Clay Rook|12|6|2|5|5|3",
                         "adder|Briar Adder|10|7|1|8|6|3", "warden|Root Warden|33|10|3|5|0|0"], "id"),
                    Table("levels", [Num("xp"), Num("health"), Num("power")], ["0|0|0", "7|5|2", "14|10|3"]),
                    Table("shop", [Num("purse"), Num("price", 1)], ["5|3"]),
                ],
                PortableGameTemplate.FloodplainId =>
                [
                    Table("classes", [Label("name"), Num("hp", 1), Num("move", 1, 8), Num("range", 1, 8), Num("power", 1)],
                        ["Courier|10|4|1|3", "Warden|13|2|1|5", "Slinger|8|2|4|4", "Ferrier|10|3|2|4"]),
                    Table("terrain_rules", [Num("cover", 0, 9)], ["0", "0", "2", "1", "0"]),
                    Table("scenarios", [Label("name"), Num("flag", 0, 1), Num("limit", 1)],
                        ["Reed Station|1|8", "Sunken Causeway|0|12", "Beacon Weir|1|10"]),
                    Table("deployments", [Num("scenario", 0, 2), Num("kind", 0, 3), Num("side", 0, 1), Num("x", 0, 15), Num("y", 0, 11)],
                        ["0|0|0|1|1", "0|1|0|1|4", "0|2|1|6|5", .. compact ? [] : new[] { "0|3|1|5|6" },
                         "1|2|0|1|1", "1|1|0|1|4", "1|0|1|4|1",
                         "2|0|0|1|1", "2|3|0|1|4", "2|1|1|6|5", .. compact ? [] : new[] { "2|2|1|5|6" }]),
                ],
                PortableGameTemplate.KilnId =>
                [
                    Table("competitors", [Label("name"), Num("hp", 1)], ["Ochre|70", "Basalt|70"]),
                    Table("moves", [Label("id"), Num("state", 1, 4), Num("power"), Num("guard")],
                        ["punch|1|3|0", "kick|2|4|0", "block|3|0|12", "special|4|7|0"], "id"),
                    Table("opponents", [Label("name"), Num("cadence", 1), Num("guard", 0, 100)],
                        ["Easy CPU|11|8", "Normal CPU|6|22", "Hard CPU|3|38"]),
                ],
                _ =>
                [
                    Table("floors", [Label("name"), Num("start_x", 0, 11), Num("start_y", 0, 7), Num("guards", 1, 15),
                                     Num("hearing", 0, 12), Num("alarm", 1)],
                        ["Intake|1|1|1|3|5", compact ? "Stacks|1|1|2|4|6" : "Stacks|1|1|3|4|6",
                         compact ? "Vault Gallery|1|1|4|4|7" : "Vault Gallery|1|1|12|4|7"]),
                ],
            },
        };
    }

    internal static IReadOnlyDictionary<string, string[]> Maps(string game, bool compact) => game switch
    {
        PortableGameTemplate.BellrootId => new Dictionary<string, string[]>
        {
            ["village"] = ["############", "#..3......5#", "#..4..2....#", "#....22....#", "#..........#", "#..##..##..#", "#..........#", "############"],
            ["moor"] = ["############", compact ? "#...6.6...5#" : "#...6.6.6.5#", "#..2..#....#", "#..2.......#", "#.....2....#", "#..##...#..#", "#..........#", "############"],
            ["cistern"] = ["############", "#..2..#....#", "#..2.....7.#", "#..###.....#", "#......2...#", "#...#..2...#", "#..........#", "############"],
        },
        PortableGameTemplate.FloodplainId => new Dictionary<string, string[]>
        {
            ["station"] = ["########", "#....4.#", "#..22..#", "#.#....#", "#.#..3.#", "#...3..#", "#......#", "########"],
            ["causeway"] = ["########", "#......#", "#.#....#", "#.23...#", "#.#.22.#", "#......#", "#.....2#", "########"],
            ["weir"] = ["########", "#..2.4.#", "#.#..#.#", "#...3..#", "#.2..3.#", "#...2..#", "#......#", "########"],
        },
        PortableGameTemplate.GlassId => new Dictionary<string, string[]>
        {
            ["intake"] = ["############", "#....2....3#", "#.#######..#", "#.4.5......#", "#...###....#", "#..........#", "#..4.......#", "############"],
            ["stacks"] = ["############", "#.2.......3#", "#.########.#", "#.....4....#", "#.5...##...#", "#..........#", "#...4......#", "############"],
            ["gallery"] = ["############", "#..2..#...3#", "#.....#....#", "#.###.#....#", "#...4.#..4.#", "#......5...#", "#..........#", "############"],
        },
        _ => new Dictionary<string, string[]>(),
    };

    internal static SceneDocument Story() => new()
    {
        Name = "bell_story", Start = "keeper",
        Scenes =
        [
            new() { Name = "keeper", Hotspots = [new() { Name = "errand", Use = "Clear two knots on the moor.", Goto = "moor" }] },
            new() { Name = "moor", Hotspots = [new() { Name = "return", Use = "The cistern gate is open.", Goto = "cistern" }] },
            new() { Name = "cistern", Hotspots = [new() { Name = "warden", Use = "Two knots gone. Onward!", Goto = "keeper" }] },
        ],
    };

    internal static EntityDocument Patrols() => new()
    {
        Name = "archive", LevelWidth = 96, LevelHeight = 64,
        Types = [new() { Name = "watch", Sprite = "guard_up", Behaviour = EntityBehaviour.PatrolPath, Speed = 1 }],
        Paths =
        [
            Path("intake_loop", (16, 24), (72, 24)),
            Path("stacks_loop", (24, 40), (72, 40), (72, 48), (24, 48)),
            Path("gallery_loop", (8, 40), (40, 40), (40, 48), (8, 48)),
            Path("lift_loop", (72, 24), (80, 24), (80, 48), (72, 48)),
        ],
        Patrols =
        [
            new() { Name = "lamp", Type = "watch", Path = "intake_loop", VisionRange = 24, VisionHalfAngle = 30 },
            new() { Name = "glass", Type = "watch", Path = "stacks_loop", VisionRange = 32, VisionHalfAngle = 45 },
            new() { Name = "bell", Type = "watch", Path = "gallery_loop", VisionRange = 32, VisionHalfAngle = 35 },
            new() { Name = "lift", Type = "watch", Path = "lift_loop", VisionRange = 24, VisionHalfAngle = 30 },
        ],
    };

    private static EntityPath Path(string name, params (int X, int Y)[] points) => new()
    {
        Name = name, Closed = true, Points = points.Select(p => new PathPoint { X = p.X, Y = p.Y }).ToList(),
    };

    internal static AnimationSet Animation() => new()
    {
        AuthoringHz = 60,
        SpriteDataset = "cast.cmsprites",
        Characters =
        [
            new()
            {
                Name = "rig", Sprite = "smelter",
                States =
                [
                    new() { Name = "idle", Loop = true, Frames = [Pose(0, 8)] },
                    Move("punch", 1, 3, 5, 6, 2, 8),
                    Move("kick", 2, 6, 7, 7, 5, 11),
                    new() { Name = "block", Frames = [Pose(3, 18)], Transitions = [new() { Target = "idle" }] },
                    Move("special", 4, 9, 8, 10, 1, 17),
                ],
            },
        ],
    };

    private static AnimFrame Pose(int sprite, int ticks) => new()
    {
        SpriteFrame = sprite, DurationTicks = ticks,
        Boxes = [new() { Kind = HitBoxKind.Hurt, X = 2, Y = 1, Width = 4, Height = 7 }],
    };

    private static AnimState Move(string name, int sprite, int windup, int recovery, int reach, int y, int damage)
    {
        var active = Pose(sprite, 3);
        active.Boxes.Add(new() { Kind = HitBoxKind.Attack, X = 5, Y = y, Width = reach, Height = 3 });
        active.Attack = new() { Damage = damage, HitStunTicks = 5 };
        return new()
        {
            Name = name, Frames = [Pose(0, windup), active, Pose(0, recovery)],
            Transitions = [new() { Target = "idle" }],
        };
    }

    internal static ConfigDocument Controls(string game, string platform)
    {
        var fighting = game == PortableGameTemplate.KilnId;
        var cfg = new ConfigDocument
        {
            Name = "controls",
            Players = new() { Min = 1, Max = fighting ? 2 : 1 },
            Settings = [new() { Id = "sound", Label = "Sound", Type = "bool", Values = [], Default = true }],
        };
        void Bind(string action, string key, int player = 1) =>
            cfg.Bindings.Add(new() { Player = player, Action = action, Key = key });

        var keys = fighting
            ? new[] { ("left", "A"), ("right", "D"), ("act", "E"), ("kick", "F"), ("block", "G"),
                      ("special", "R"), ("mode", "M"), ("harder", "H"), ("quit", "Q") }
            : new[] { ("up", "W"), ("down", "S"), ("left", "A"), ("right", "D"), ("act", "E"), ("quit", "Q") };
        foreach (var (action, key) in keys)
        {
            cfg.Actions.Add(new() { Id = action });
            Bind(action, key);
        }
        Bind("left", "LEFT");
        Bind("right", "RIGHT");
        Bind("act", "SPACE");
        if (!fighting)
        {
            Bind("up", "UP");
            Bind("down", "DOWN");
        }
        if (game == PortableGameTemplate.BellrootId)
        {
            foreach (var (action, key) in new[] { ("skill", "K"), ("item", "I"), ("flee", "F"), ("select", "N") })
            {
                cfg.Actions.Add(new() { Id = action });
                Bind(action, key);
            }
        }
        if (game == PortableGameTemplate.FloodplainId)
        {
            cfg.Actions.Add(new() { Id = "end" });
            Bind("end", "N");
        }
        if (fighting)
        {
            Bind("left", "J", 2);
            Bind("right", "L", 2);
            Bind("act", "U", 2);
            Bind("kick", "I", 2);
            Bind("block", "O", 2);
            Bind("special", "P", 2);
            Bind("mode", "B", 2);
            Bind("harder", "Y", 2);
            Bind("quit", "X", 2);
            cfg.Settings.Add(new() { Id = "difficulty", Label = "Difficulty", Default = 0 });
            cfg.Settings.Add(new() { Id = "opponent", Label = "Opponent", Values = ["CPU", "Player 2"], Default = 0 });
        }
        var device = platform == "apple2" ? "paddle" : "joystick1";
        if (ConfigDocument.SupportsDevice(platform, device))
        {
            cfg.Bindings.Add(new() { Device = device, Action = "left", Button = 7 });
            cfg.Bindings.Add(new() { Device = device, Action = "right", Button = 8 });
            cfg.Bindings.Add(new() { Device = device, Action = "act", Button = 1 });
            if (!fighting)
            {
                cfg.Bindings.Add(new() { Device = device, Action = "up", Button = 5 });
                cfg.Bindings.Add(new() { Device = device, Action = "down", Button = 6 });
            }
        }
        return cfg;
    }

    internal static SoundProject Sound(string game)
    {
        var (name, tempo, notes) = game switch
        {
            PortableGameTemplate.BellrootId => ("Bell Road", 100, new[] { 57, -1, 60, 64, 67, -1, 64, 62, 55, 59, -1, 62, 64, 62, 60, -1 }),
            PortableGameTemplate.FloodplainId => ("Reed Signals", 124, new[] { 48, 48, -1, 55, 50, 50, -1, 57, 48, 55, 60, -1, 58, 55, -1, -1 }),
            PortableGameTemplate.KilnId => ("Firing Line", 152, new[] { 45, 50, 45, -1, 53, 50, -1, 55, 43, 48, 51, 48, -1, 50, 45, -1 }),
            _ => ("Glass Footsteps", 82, new[] { 52, -1, -1, 59, 55, -1, 54, -1, 50, -1, 57, -1, -1, 53, 52, -1 }),
        };
        var sound = new SoundProject { Name = "score", Tempo = tempo, RowsPerBeat = 2, ChannelCount = 1, LoopIndex = 0 };
        sound.Instruments.Add(new() { Name = name, Waveform = SoundWaveform.Triangle, DecayMs = 85, ReleaseMs = 45 });
        var phrase = SoundPattern.Create(name, notes.Length * 2, 1);
        for (var i = 0; i < notes.Length; ++i)
        {
            phrase.Channels[0][i * 2].Pitch = notes[i];
            phrase.Channels[0][i * 2 + 1].Pitch = SoundNote.Off;
        }
        sound.Patterns.Add(phrase);
        sound.Order.Add(0);
        sound.Effects =
        [
            Cue("UI", 660, 760, 80),
            Cue("Hit", 180, 90, 130),
            Cue("Pickup", 500, 930, 180),
            Cue("Alarm", 900, 420, 270),
            Cue("Victory", 420, 1250, 360),
            Cue("Defeat", 370, 75, 440),
        ];
        return sound;
    }

    private static SoundEffect Cue(string name, int start, int end, int time) =>
        new() { Name = name, StartHz = start, EndHz = end, DurationMs = time };

    internal static string Digits(IEnumerable<byte> values) =>
        string.Join(", ", values.Select(value => value.ToString(CultureInfo.InvariantCulture)));
}
