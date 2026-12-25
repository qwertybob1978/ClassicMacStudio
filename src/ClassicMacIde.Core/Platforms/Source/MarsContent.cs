
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// One Mars Conquest edition. <c>Mono</c> marks every 1-bit screen; <c>Native</c> marks the ones that get dedicated 1-bit art and
/// a full-screen native renderer (repository rule 6): the Hercules card (720 x 348) and the compact Macintosh (512 x 342).
/// </summary>
internal sealed record MarsEdition(string Id, int Size, int Cap, int Slice, bool Compact, bool Mono, bool Native = false,
    bool Large = false)
{
    internal int ScreenWidth => Id switch { "mac" => 512, "stmono" => 640, _ => 720 };
    internal int ScreenHeight => Id switch { "mac" => 342, "stmono" => 400, _ => 348 };

    /// <summary>Visible map cells of the native layouts (16 x 16 pixel cells).</summary>
    internal int ViewColumns => Id switch { "mac" => 23, "stmono" => 30, _ => 35 };
    internal int ViewRows => Id switch { "mac" => 20, "stmono" => 24, _ => 21 };

    internal static MarsEdition For(string backend, string? hardware)
    {
        if (backend == "retro_gfx_host.c" && hardware is not null)
        {
            if (hardware.StartsWith("dos-")) backend = "retro_gfx_dos.c";
            else if (hardware.StartsWith("mac-")) backend = "retro_gfx_mac.c";
            else if (hardware.StartsWith("amiga-")) backend = "retro_gfx_amiga.c";
            else if (hardware.StartsWith("apple-")) backend = "retro_gfx_apple2.c";
            else if (hardware.StartsWith("atari-st")) backend = "retro_gfx_atarist.c";
            else if (hardware.StartsWith("c64") || hardware.StartsWith("c128")) backend = "retro_gfx_c64.c";
        }

        return backend switch
        {
            "retro_gfx_mac.c" when hardware is null || hardware.Contains("plus") || hardware.Contains("-se-") ||
                hardware.Contains("classic-") && !hardware.Contains("color") => new("mac", 64, 48, 12, false, true, true),
            "retro_gfx_mac.c" => new("mac", 64, 48, 12, false, false),
            "retro_gfx_amiga.c" => new("amiga", 64, 48, 12, false, false),
            "retro_gfx_atarist.c" when hardware?.Contains("mono") == true => new("stmono", 64, 48, 12, false, true, true),
            "retro_gfx_atarist.c" => new("st", 64, 48, 12, false, false),
            "retro_gfx_c64.c" when hardware is PlatformFamily.UltimateU64 or PlatformFamily.UltimateElite2 => new("ultimate", 48, 48, 12, false, false),
            "retro_gfx_c64.c" when hardware?.StartsWith("c128-native-", StringComparison.Ordinal) == true => new("c128", 32, 20, 4, true, false),
            "retro_gfx_c64.c" => new("vic", 32, 20, 4, true, false),
            "retro_gfx_apple2.c" => new("iie", 32, 20, 4, true, false),
            "retro_gfx_dos.c" when hardware is "dos-8088-cga-320-palette0" or "dos-8088-cga-320-palette1" =>
                new("dos", 48, 32, 12, false, false),
            "retro_gfx_dos.c" when hardware == "dos-8088-hercules" => new("dos", 48, 32, 12, false, true, true),
            "retro_gfx_dos.c" when hardware != "dos-80386-vga" => new("dos", 48, 32, 12, false, true),
            _ => new("dos", 64, 48, 12, false, false),
        };
    }

    internal string Platform => Id switch { "vic" or "c128" or "ultimate" => "c64", "iie" => "apple2", "dos" => "dos-x86", "st" or "stmono" => "atari-st", _ => Id };
}

internal static class MarsContent
{
    internal static readonly string[] MapNames = ["red_plain", "valley_of_winds", "glass_dunes", "iron_gorge", "relay_ridge", "olympus_gate", "test_map"];
    /// <summary>Campaign missions; the last map is the test hooks' small battlefield.</summary>
    internal static readonly int Missions = MapNames.Length - 1;
    /// <summary>Mission objectives of the <c>economy</c> table, in the order of the engine's MARS_GOAL_* values.</summary>
    internal static readonly string[] Objectives = ["outpost", "annihilate", "survive", "harvest", "reach", "headquarters"];
    internal static readonly string[] TileNames = ["fog", "sand", "rust", "rock", "dune", "crater", "cliff", "ferrite",
        "rock_n", "rock_ne", "rock_e", "rock_se", "rock_s", "rock_sw", "rock_w", "rock_nw"];
    internal static readonly string[] EntryIds =
    [
        "castrum", "solar", "fornax", "castra", "fabrica", "specula", "collegium", "turris", "murus",
        "legionary", "sagittarius", "fossor", "cursor", "testudo", "ballista", "aquila", "drill_rig", "raider",
    ];
    private static readonly string[] Names =
    [
        "Castrum", "Solar Array", "Fornax", "Castra", "Fabrica", "Specula", "Collegium", "Turris", "Murus",
        "Legionary", "Sagittarius", "Fossor", "Cursor", "Testudo", "Ballista", "Aquila", "Drill Rig", "Raider",
    ];
    internal static readonly string[] CompactIds = ["castrum", "solar", "fornax", "castra", "turris", "murus", "legionary", "fossor"];
    private static readonly int[][] Stats =
    [
        [0,0,800,0,0,0,0], [150,10,150,0,0,0,6], [400,20,300,0,0,0,-2], [250,15,250,0,0,0,-2],
        [500,25,400,0,0,0,-3], [300,15,200,0,0,0,-2], [700,30,350,0,0,0,-3], [250,12,250,12,6,0,-1],
        [20,2,100,0,0,0,0], [60,5,50,6,3,8,0], [90,6,40,8,5,8,0], [300,12,150,0,0,7,0],
        [120,8,70,4,4,16,0], [350,15,300,14,4,9,0], [450,20,140,22,8,6,0], [800,30,600,26,5,7,0],
        [300,12,150,0,0,7,0], [120,8,70,4,4,16,0],
    ];
    private static readonly string[][] Prerequisites =
    [
        [], ["castrum"], ["solar"], ["solar"], ["fornax"], ["fornax"], ["specula","fabrica"], ["castra"], ["castrum"],
        [], [], [], [], [], [], [], [], [],
    ];
    private static readonly string[] Producers = ["","","","","","","","","","castra","castra","fornax","fabrica","fabrica","collegium","collegium","fornax","fabrica"];

    private static bool Includes(MarsEdition edition, string id) => !edition.Compact || CompactIds.Contains(id);

    internal static TechDocument Tech(MarsEdition edition)
    {
        var doc = new TechDocument();
        for (var i = 0; i < EntryIds.Length; i++)
        {
            var id = EntryIds[i];
            if (!Includes(edition, id)) continue;
            var kind = i < 9 ? "structure" : "unit";
            doc.Nodes.Add(new()
            {
                Id = id, Name = Names[i], Kind = kind, DataRef = kind + "s." + id, Producer = Producers[i],
                Requires = new() { All = [.. Prerequisites[i]] }, AvailableIn = [.. Enumerable.Range(i is 6 or 14 or 15 ? 2 : 1, i is 6 or 14 or 15 ? Missions - 1 : Missions)],
            });
        }
        doc.Arrange();
        return doc;
    }

    internal static DataSet Data(MarsEdition edition)
    {
        var content = new DataSet();
        foreach (var group in new[] { "structures", "units" })
        {
            var table = new DataTable { Name = group, KeyColumn = "id",
                Columns = [Text("id"), Text("name"), Number("cost", 0, 10000), Number("seconds", 0, 120), Number("hp", 1, 6000),
                    Number("damage", 0, 250), Number("range", 0, 12), Number("speed", 0, 16), Number("power", -16, 16)] };
            for (var i = 0; i < EntryIds.Length; i++)
                if ((i < 9) == (group == "structures") && Includes(edition, EntryIds[i]))
                    table.Rows.Add([EntryIds[i], Names[i], .. Stats[i].Select(Invariant)]);
            content.Tables.Add(table);
        }
        content.Tables.Add(new()
        {
            Name = "economy",
            Columns = [Text("objective"), Number("start",0,20000), Number("goal",0,20000), Number("trial",0,20000), Number("load",1,255),
                Number("harvest",1,250), Number("unload",1,250), Number("repair",0,30), Number("upgrade",0,10000)],
            // One row per mission and a last one for the test map. The goal is ferrite or, for "survive", seconds;
            // the trial column is the goal used on the test map.
            Rows = [
                ["outpost","850","3000","100","100","80","140","4","500"],
                ["annihilate","1150","0","0","100","80","140","4","500"],
                ["survive","1400","480",edition.Compact ? "320" : "140","100","80","140","4","500"],
                ["harvest","900","5000","1500","100","70","120","4","500"],
                ["reach","1300","0","0","100","80","140","4","500"],
                ["headquarters","1600","0","0","100","80","140","4","500"],
                ["outpost","800","100","100","100","4","4","4","50"],
            ],
        });
        var full = !edition.Compact;
        content.Tables.Add(new()
        {
            Name = "ai",
            Columns = [Number("first",1,900), Number("interval",1,900), Number("size",1,24),
                Number("growth",0,6), Number("start",0,20000), Number("retreat",0,60), Number("harvesters",0,6), Number("difficulty",50,200),
                Text("order"), Text("composition")],
            Rows =
            [
                ["300","180","3","1","850","20","1","100","solar fornax castra","legionary"],
                ["240","180","5","1","1800","25","2","100",full ? "solar fornax castra fabrica specula" : "solar fornax castra turris",
                    full ? "legionary raider testudo" : "legionary"],
                ["100","80","3","1","2600","0","2","100",full ? "solar fornax castra fabrica" : "solar fornax castra",
                    full ? "legionary raider legionary testudo" : "legionary"],
                ["240","160","3","1","1200","25","3","100","solar fornax castra turris", full ? "legionary legionary sagittarius" : "legionary"],
                ["360","200","3","1","1500","30","2","100",full ? "solar fornax castra turris fabrica" : "solar fornax castra turris",
                    full ? "legionary sagittarius testudo" : "legionary"],
                ["300","150","5","1","2500","30","2","100",full ? "solar fornax castra turris fabrica specula collegium" : "solar fornax castra turris",
                    full ? "legionary testudo sagittarius ballista" : "legionary"],
                ["4","30","3","0",full ? "500" : "60","0",full ? "0" : "1","100","solar fornax castra","legionary"],
            ],
        });
        var story = new DataTable { Name = "story", KeyColumn = "id", Columns = [Text("id"), Text("text")] };
        story.Rows =
        [
            ["intro","Rome did not fall. It moved. Elomus Aurelianus has a fleet of ore haulers and the right to prospect Mars. He does not want ore. He wants a planet. Press 1 to 6 to choose a mission."],
            ["brief1","1 CASTRUM PRIMUM. Mars is empty, and what is empty belongs to whoever builds on it. Collect 3,000 ferrite and destroy the Ceres outpost."],
            ["brief2","2 THE VALLEY OF WINDS. The Syndicate answers from the winding valley. Wipe out every Ceres structure."],
            ["brief3","3 THE LONG NIGHT. A dust storm cuts the fleet off for eight minutes. Keep the Castrum standing until it passes. Three gates lead in."],
            ["brief4","4 IRON GORGE. The fleet leaves soon. Bring home 5,000 ferrite from across the gorge. Two bridges, and Ceres wants them both."],
            ["brief5","5 THE RELAY. Walk any unit to the old relay mast, marked by an eagle, beyond the two ridges."],
            ["brief6","6 OLYMPUS GATE. The Ceres headquarters sits behind its own walls. Break the gate or find the back way, and destroy their Castrum."],
            ["victory","The eagle stands on the Red Plain. Elomus names his province Roma Nova and orders the first road to be paved to the sky."],
            ["defeat","The dust takes the camp. The scroll is found years later, still sealed."],
        ];
        content.Tables.Add(story);
        return content;
    }

    private static DataColumn Text(string id) => new() { Name = id, Type = DataColumnType.String };
    private static DataColumn Number(string id, int min, int max) => new() { Name = id, Type = DataColumnType.Int16, Min = min, Max = max };
    private static string Invariant(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal static LevelDocument Map(MarsEdition edition, int mission)
    {
        var test = mission == Missions;
        var size = test ? 16 : edition.Size;
        var seed = edition.Id switch { "mac" => 5, "amiga" => 13, "vic" => 23, "c128" => 31, "iie" => 41, "ultimate" => 53, _ => 67 };
        var layout = test ? null : MarsLayouts.All[mission];
        var map = new LevelDocument
        {
            Name = MapNames[mission], Order = mission, Width = size, Height = size, ArrayName = "mars_terrain",
            TileSet = "mars.cmsprites", Music = (mission & 1) == 1 ? "Valley of Winds" : "Red Plain", Encoding = LevelEncoding.Bytes,
            Cells = new byte[size * size], Tiles = TileNames.Select((name, i) => new LevelTile(name, (byte)i, i, i is 5 or 6)).ToList(),
        };
        // Layouts are drawn on a 32 by 32 grid and stretched to the edition's map.
        int At(int grid) => grid * size / 32;
        var homeX = test ? 2 : At(layout!.Home.X);
        var homeY = test ? 7 : At(layout!.Home.Y);
        var enemyX = test ? 11 : At(layout!.Enemy.X);
        var enemyY = test ? 7 : At(layout!.Enemy.Y);
        var ground = layout?.Draw();
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            // Dust and dune drifts come in small patches, different on every edition and mission.
            // The maps are stored run length encoded, so the editions short of memory get sparser drifts.
            var noise = (((x + seed) / 3) * 29 ^ ((y + mission) / 2) * 47 ^ (seed * 11 + mission * 53)) %
                (edition.Compact || edition.Id == "ultimate" ? 31 : 13);
            var tile = (byte)(noise is 0 or 7 ? 2 : noise == 4 ? 4 : 1);
            if (!test)
            {
                var feature = x == 0 || y == 0 || x == size - 1 || y == size - 1 ? '#' : ground![y * 32 / size, x * 32 / size];
                if (feature == '#') tile = 6;
                else if (feature == 'o') tile = 5;
                else if (feature == 'r') tile = 3;
            }
            else if (x >= homeX - 1 && x <= homeX + 6 && y >= homeY - 5 && y <= homeY + 4 ||
                     x >= enemyX - 4 && x <= enemyX + 4 && y >= enemyY - 4 && y <= enemyY + 4)
            {
                tile = y == homeY - 5 || y == enemyY - 4 ? (byte)8 : x == homeX - 1 || x == enemyX - 4 ? (byte)14 : (byte)3;
            }
            map.Cells[y * size + x] = tile;
        }

        // The building ground around both camps gets its lighter edges.
        if (!test)
            for (var y = 1; y < size - 1; y++)
            for (var x = 1; x < size - 1; x++)
                if (map.Cells[y * size + x] == 3)
                {
                    if (map.Cells[(y - 1) * size + x] is 1 or 2 or 4) map.Cells[y * size + x] = 8;
                    else if (map.Cells[y * size + x - 1] is 1 or 2 or 4) map.Cells[y * size + x] = 14;
                }

        Actor("castrum", homeX, homeY, 0, start: true);
        Actor("legionary", homeX + 2, homeY, 0);
        Actor("legionary", homeX + 2, homeY + 1, 0);
        Actor("legionary", homeX + 2, homeY + 2, 0);
        Actor("castrum", enemyX, enemyY, 1, start: true);
        // The compact test map has no tank for the player, so it has no standing enemy guard either.
        if (!test || !edition.Compact)
        {
            Actor("legionary", enemyX - 1, enemyY + 1, 1);
            Actor("legionary", enemyX - 1, enemyY + 2, 1);
        }

        if (test)
        {
            Ore(homeX + 3, homeY - 4, 2000);
            Ore(enemyX - 2, enemyY - 2, 1500);
            Actor("solar", homeX, homeY - 2, 0);
            Actor("fornax", homeX + 2, homeY - 2, 0);
            Actor("fossor", homeX + 2, homeY - 3, 0);
            Actor("solar", enemyX, enemyY - 2, 1);
            Actor("castra", enemyX + 2, enemyY, 1);
            Actor(edition.Compact ? "legionary" : "testudo", homeX + 3, homeY + 2, 0);
            if (edition.Compact)
            {
                Actor("legionary", homeX + 4, homeY, 0);
                Actor("legionary", homeX + 4, homeY + 1, 0);
                Actor("legionary", homeX + 5, homeY + 1, 0);
            }
            map.Objects.Add(new("beacon", 12, 14));
            return map;
        }

        foreach (var ore in layout!.Ore)
            if (!edition.Compact || !ore.FullOnly) Ore(At(ore.X), At(ore.Y), ore.Amount);
        foreach (var guard in layout.Guards)
        {
            var id = edition.Compact && !CompactIds.Contains(guard.Id) ? "legionary" : guard.Id;
            Actor(id, At(guard.X), At(guard.Y), guard.Side);
        }

        if (layout.Beacon is { } beacon)
        {
            map.Cells[At(beacon.Y) * size + At(beacon.X)] = 3;
            map.Objects.Add(new("beacon", At(beacon.X), At(beacon.Y)));
        }

        return map;

        void Actor(string id, int x, int y, int side, bool start = false) =>
            map.Objects.Add(new(id, x, y, PlayerStart: start && side == 0, Start: start,
                Properties: new() { ["side"] = Invariant(side) }));
        void Ore(int x, int y, int amount)
        {
            map.Cells[y * size + x] = 7;
            map.Objects.Add(new("ferrite", x, y, Properties: new() { ["amount"] = Invariant(amount) }));
        }
    }

    internal static ConfigDocument Controls(MarsEdition edition)
    {
        var doc = new ConfigDocument { Name = "mars", Players = new() { Min = 1, Max = 1 } };
        foreach (var (id, key) in new (string, string)[]
        {
            ("up","UP"), ("down","DOWN"), ("left","LEFT"), ("right","RIGHT"), ("select","SPACE"),
            ("attack","A"), ("stop","S"), ("build","B"), ("confirm","ENTER"), ("cancel","X"),
            ("next","TAB"), ("forces","F"), ("harvest","H"), ("upgrade","R"), ("overview","V"),
            ("group1","1"), ("group2","2"), ("group3","3"), ("group4","4"), ("store","G"),
        })
        {
            if (id == "next") continue;
            doc.Actions.Add(new() { Id = id });
            doc.Bindings.Add(new() { Action = id, Key = key });
        }
        // Groups and fleet commands occupy a separate logical page in the engine; Config exposes the 16 primary actions.
        foreach (var action in new[] { "group2", "group3", "group4" })
        {
            doc.Actions.RemoveAll(a => a.Id == action);
            doc.Bindings.RemoveAll(b => b.Action == action);
        }

        foreach (var (id, key) in new[] { ("up","W"), ("down","K"), ("left","J"), ("right","L") })
            doc.Bindings.Add(new() { Action = id, Key = key });
        var stick = edition.Id is "vic" or "c128" or "ultimate" ? "joystick2" : edition.Id == "iie" ? "paddle" : null;
        if (stick is not null)
        {
            foreach (var (id, button) in new[] { ("up",5), ("down",6), ("left",7), ("right",8), ("select",1) })
                doc.Bindings.Add(new() { Action = id, Button = button, Device = stick });
        }
        return doc;
    }
}
