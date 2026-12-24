
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// One Mars Conquest edition. <c>Mono</c> marks every 1-bit screen; <c>Native</c> marks the ones that get dedicated 1-bit art and
/// a full-screen native renderer (repository rule 6): the Hercules card (720 x 348) and the compact Macintosh (512 x 342).
/// </summary>
internal sealed record MarsEdition(string Id, int Size, int Cap, int Slice, bool Compact, bool Mono, bool Native = false)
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
            "retro_gfx_c64.c" when hardware is PlatformFamily.UltimateU64 or PlatformFamily.UltimateElite2 => new("ultimate", 64, 48, 12, false, false),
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
    internal static readonly string[] MapNames = ["red_plain", "valley_of_winds", "test_map"];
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
                Requires = new() { All = [.. Prerequisites[i]] }, AvailableIn = i is 6 or 14 or 15 ? [2] : [1, 2],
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
            Columns = [Number("start",0,20000), Number("goal",0,20000), Number("load",1,255), Number("harvest",1,250),
                Number("unload",1,250), Number("repair",0,30), Number("upgrade",0,10000)],
            Rows = [["850","3000","100","80","140","4","500"],["1150","0","100","80","140","4","500"],
                ["800","100","100","4","4","4","50"]],
        });
        content.Tables.Add(new()
        {
            Name = "ai",
            Columns = [Number("first",1,900), Number("interval",1,900), Number("size",1,24),
                Number("growth",0,6), Number("start",0,20000), Number("retreat",0,60), Number("difficulty",50,200),
                Text("order"), Text("composition")],
            Rows =
            [
                ["300","180","3","1","850","20","100","solar fornax castra","legionary"],
                ["240","180","6","2","1800","25","100",edition.Compact ? "solar fornax castra turris" : "solar fornax castra fabrica specula",
                    edition.Compact ? "legionary" : "legionary raider testudo"],
                ["4","3","4","1","1100","0","100","solar fornax castra","legionary"],
            ],
        });
        var story = new DataTable { Name = "story", KeyColumn = "id", Columns = [Text("id"), Text("text")] };
        story.Rows =
        [
            ["intro","Rome did not fall. It moved. Eleven centuries after the last legion left the old Empire, the Aurelian family still keeps its records, its eagles and its ambition. Elomus Aurelianus has a fleet of ore haulers and the right to prospect the Red Plain. He does not want ore. He wants a planet."],
            ["brief1","CASTRUM PRIMUM. A command pod, three legionaries, a scroll. Mars is empty, and what is empty belongs to whoever builds on it. Claim the Red Plain. Collect 3,000 ferrite and destroy the Ceres outpost."],
            ["brief2","THE VALLEY OF WINDS. The Syndicate answers from the valley. Fortify the ore routes and wipe out every Ceres structure."],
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
        var test = mission == 2;
        var size = test ? 16 : edition.Size;
        var seed = edition.Id switch { "mac" => 5, "amiga" => 13, "vic" => 23, "c128" => 31, "iie" => 41, "ultimate" => 53, _ => 67 };
        var map = new LevelDocument
        {
            Name = MapNames[mission], Order = mission, Width = size, Height = size, ArrayName = "mars_terrain",
            TileSet = "mars.cmsprites", Music = mission == 1 ? "Valley of Winds" : "Red Plain", Encoding = LevelEncoding.Bytes,
            Cells = new byte[size * size], Tiles = TileNames.Select((name, i) => new LevelTile(name, (byte)i, i, i is 5 or 6)).ToList(),
        };
        var homeX = test ? 2 : 5;
        var homeY = test ? 7 : size - 12;
        var enemyX = test ? 11 : size - 10;
        var enemyY = test ? 7 : 7 + seed % 4;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var noise = (x * 19 ^ y * 31 ^ (x * y * 3 + seed)) & 31;
            var tile = (byte)(noise < 6 ? 2 : noise < 9 ? 4 : 1);
            if (!test && (x == 0 || y == 0 || x == size - 1 || y == size - 1)) tile = 6;
            else if (!test && Escarpment(edition, mission, x, y))
                tile = (byte)(noise < 15 ? 5 : 6);
            if ((x >= homeX - 1 && x <= homeX + 6 && y >= homeY - 5 && y <= homeY + 4) ||
                (x >= enemyX - 4 && x <= enemyX + 4 && y >= enemyY - 4 && y <= enemyY + 4))
            {
                if (y == homeY - 5 || y == enemyY - 4) tile = 8;
                else if (x == homeX - 1 || x == enemyX - 4) tile = 14;
                else tile = 3;
            }
            map.Cells[y * size + x] = tile;
        }

        Actor("castrum", homeX, homeY, 0, start: true);
        Actor("legionary", homeX + 2, homeY, 0);
        Actor("legionary", homeX + 2, homeY + 1, 0);
        Actor("legionary", homeX + 2, homeY + 2, 0);
        Actor("castrum", enemyX, enemyY, 1, start: true);
        Actor("legionary", enemyX - 1, enemyY + 1, 1);
        Actor("legionary", enemyX - 2, enemyY + 2, 1);
        Ore(homeX + (test ? 3 : 6), homeY - 4, test ? 600 : 6200);
        Ore(enemyX - 2, enemyY - 2, test ? 650 : 2600);
        if (!test && mission == 1 && !edition.Compact)
        {
            Ore(size / 2 + 5, size / 2 + 3, 5400);
            Actor("fabrica", enemyX - 4, enemyY + 2, 1);
        }
        if (test)
        {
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

    private static bool Escarpment(MarsEdition edition, int mission, int x, int y)
    {
        var mid = edition.Size / 2;
        var dx = x - mid;
        var dy = y - mid;
        var width = mission == 0 ? 1 : 2;
        return edition.Id switch
        {
            // QuickDraw's high-resolution display gives the ring and its narrow gates a clear outline.
            "mac" => Math.Abs(Math.Abs(dx) + Math.Abs(dy) - (mid - 7)) <= width &&
                Math.Abs(dx) > 2 && Math.Abs(dy) > 2,
            // Amiga valleys run diagonally. A tall spur separates each approach to the refinery.
            "amiga" => Math.Abs(dx + dy / 2) <= width && Math.Abs(dy) is > 4 and < 23 ||
                Math.Abs(dx - 12) <= 1 && dy is > 1 and < 24,
            // Short islands of basalt make several routes visible on the narrow VIC-II frontier.
            "vic" => (Math.Abs(dx - 3) <= width && dy is > 3 and < 12) ||
                (Math.Abs(dx + 3) <= width && dy is > -12 and < -3),
            "c128" => Math.Abs(dx - dy) <= width && Math.Abs(dx) is > 3 and < 11 ||
                Math.Abs(dx + dy) <= 1 && dx is > 3 and < 8,
            // Hi-Res art uses two horizontal strata with gaps at opposite ends.
            "iie" => (Math.Abs(dy - 4) <= width && dx is > -3 and < 9) ||
                (Math.Abs(dy + 4) <= width && dx is > -9 and < 3),
            // Recon has to choose between three routes through the Ultimate edition's nested ridges.
            "ultimate" => (Math.Abs(dx - 9) <= width || Math.Abs(dx + 9) <= width) &&
                Math.Abs(dy) is > 4 and < 25 && (dy + dx + 64) % 13 > 3,
            _ => Math.Abs(dx - dy / 5) <= width && Math.Abs(dy) is > 3 and < 22 && (y % 14 < 10),
        };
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
