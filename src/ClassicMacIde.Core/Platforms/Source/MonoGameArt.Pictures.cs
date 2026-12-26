using System.Globalization;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>The native pictures of each game, in the order of its tile ids.</summary>
internal static partial class MonoGameArt
{
    private static readonly Dictionary<string, (string Stem, Picture[] Pictures)> Games = new()
    {
        [PortableGameTemplate.DepotId] = ("depot", Depot()),
        ["cellar-chase"] = ("maze", Maze()),
        [PortableGameTemplate.FlipId] = ("flip", Flip()),
        [PortableGameTemplate.TwentyOneId] = ("twentyone", Cards()),
        [PortableGameTemplate.ReelsId] = ("reels", Reels()),
        [PortableGameTemplate.WatershedId] = ("watershed", Watershed()),
        [PortableGameTemplate.HarborId] = ("harbor", Harbor()),
        [PortableGameTemplate.MetroId] = ("metro", Metro()),
        [PortableGameTemplate.BellrootId] = ("bellroot", Bellroot()),
        [PortableGameTemplate.FloodplainId] = ("floodplain", Floodplain()),
        [PortableGameTemplate.GlassId] = ("glass", Glass()),
        [PortableGameTemplate.KilnId] = ("kiln", Kiln()),
        [PortableGameTemplate.LedgeBaseId] = ("ledge", Ledge()),
        [PortableGameTemplate.ArcadeBaseId] = ("arcade", Arcade()),
        [PortableGameTemplate.CanyonBaseId] = ("canyon", Canyon()),
        [PortableGameTemplate.CryptBaseId] = ("crypt", Crypt()),
        [PortableGameTemplate.CometBaseId] = ("comet", Comet()),
        [PortableGameTemplate.PinballBaseId] = ("pinball", Pinball()),
        [PortableGameTemplate.TouchlineId] = ("touchline", Touchline()),
        [PortableGameTemplate.RaceBaseId] = ("race", Race()),
    };

    /// <summary>A map square of the grid games at 8 x 8 logical pixels and doubled (ids 64 and up), from the same shapes.</summary>
    private static Picture[] Squares(int id, string name, string shapes) =>
        [Tile(name, id, shapes), new(name + "_big", 64 + 4 * id, 2, 2, false, shapes, 2)];

    private static Picture Tile(string name, int id, string shapes) => new(name, id, 1, 1, false, shapes);

    private static Picture Big(string name, int id, string shapes) => new(name, id, 2, 2, false, shapes);

    private static Picture BigActor(string name, int id, string shapes) => new(name, id, 2, 2, true, shapes);

    private static Picture Wide(string name, int id, int wide, int high, string shapes) => new(name, id, wide, high, true, shapes);

    private static Picture Actor(string name, int id, string shapes) => new(name, id, 1, 1, true, shapes);

    private static Picture[] Depot()
    {
        const string worker = "b 13 3 6 6; -b 14 5 1 2; -b 17 5 1 2; b 11 10 10 9; b 8 11 3 7; b 21 11 3 7; b 12 19 3 6; " +
                              "b 17 19 3 6; b 11 25 4 2; b 17 25 4 2; -b 11 15 10 1";
        const string braces = "r 4 4 24 20; l 5 5 26 22; l 26 5 5 22";
        return
        [
            Big("floor", 0, "b 7 7 1 1; b 23 21 1 1"),
            Big("wall", 4, "b 0 0 32 6; b 0 7 32 6; b 0 14 32 6; b 0 21 32 6; -b 8 0 1 6; -b 24 0 1 6; -b 0 7 1 6; -b 16 7 1 6; " +
                           "-b 8 14 1 6; -b 24 14 1 6; -b 0 21 1 6; -b 16 21 1 6"),
            Big("goal", 8, "p 16 3 29 14 16 25 3 14; -p 16 7 24 14 16 21 8 14; e 16 14 3 3"),
            Big("crate", 12, "r 1 1 30 26; " + braces),
            Big("crate_done", 16, "b 1 1 30 26; -r 4 4 24 20; -l 5 5 26 22; -l 26 5 5 22"),
            Big("worker", 20, worker),
            Big("worker_goal", 24, worker + "; b 0 0 5 2; b 27 0 5 2; b 0 26 5 2; b 27 26 5 2"),
        ];
    }

    private static Picture[] Maze()
    {
        const string ghost = "e 8 6.5 6 5.5; b 2 6 12 7; -b 5 4 2 3; -b 9 4 2 3";
        const string feet0 = "; -b 5 11 2 2; -b 9 11 2 2", feet1 = "; -b 3 11 2 2; -b 7 11 2 2; -b 11 11 2 2";
        const string striped = "; -b 3 8 10 1; -b 3 10 10 1";
        const string fright = "e 8 6.5 6 5.5; b 2 6 12 7; -e 8 7 4.5 4.5; -b 4 8 8 4; b 5 4 2 2; b 9 4 2 2; l 4 10 6 8; l 6 8 8 10; l 8 10 10 8; l 10 8 12 10";
        return
        [
            Tile("floor", 0, ""),
            Tile("wall", 1, "b 0 0 16 14; -l 0 6 15 6; -l 0 13 15 13; -l 4 0 4 5; -l 11 7 11 12"),
            Tile("dot", 2, "b 7 6 2 2"),
            Tile("pellet", 3, "e 8 7 4.5 4"),
            Actor("player_open", 4, "e 8 7 6.5 6; -p 7 7 16 1 16 13"),
            Actor("player_closed", 5, "e 8 7 6.5 6; -b 8 7 7 1"),
            Actor("ghost_a0", 6, ghost + feet0),
            Actor("ghost_a1", 7, ghost + feet1),
            Actor("ghost_b0", 8, ghost + striped + feet0),
            Actor("ghost_b1", 9, ghost + striped + feet1),
            Actor("fright0", 10, fright + feet0),
            Actor("fright1", 11, fright + feet1),
        ];
    }

    private static Picture[] Flip()
    {
        // Twelve squares: plain, shaded and under the cursor, each empty, dark (X), light (solid) or a hint.
        string[] ground = ["r 0 0 32 28", "r 0 0 32 28; b 3 3 2 2; b 27 3 2 2; b 3 23 2 2; b 27 23 2 2", "r 0 0 32 28; r 1 1 30 26; r 3 3 26 22"];
        string[] piece = ["", "o 16 14 10 9; l 12 10 19 17; l 19 10 12 17", "e 16 14 10 9", "b 14 12 4 4"];
        string[] grounds = ["plain", "shaded", "cursor"], pieces = ["empty", "dark", "light", "hint"];
        return Enumerable.Range(0, 12).Select(i => Big(pieces[i % 4] + "_" + grounds[i / 4], 4 * i, ground[i / 4] + "; " + piece[i % 4])).ToArray();
    }

    private static Picture[] Cards() =>
    [
        Tile("heart", 0, "e 5 4.5 3.5 3.5; e 11 4.5 3.5 3.5; p 1.7 5.5 14.3 5.5 8 13"),
        Tile("diamond", 1, "p 8 1 14 7 8 13 2 7"),
        Tile("club", 2, "e 8 3.5 3 3; e 4.5 8 3 3; e 11.5 8 3 3; b 7 5 2 5; p 8 8 11 13 5 13"),
        Tile("spade", 3, "p 8 0.5 15 8.5 1 8.5; e 4.5 8 3.5 3; e 11.5 8 3.5 3; p 8 8 11 13 5 13"),
        Tile("card_back", 4, "h 1 1 14 12"),
    ];

    private static Picture[] Reels() =>
    [
        Big("cherry", 0, "e 9 20 6 5.5; e 23 20 6 5.5; l 9 15 19 3; l 23 15 19 3; p 19 3 29 3 23 9; -e 7 18 1.5 1.5; -e 21 18 1.5 1.5"),
        Big("lemon", 4, "e 16 14 12 9; b 2 13 4 2; b 26 13 4 2; -e 11 11 2.5 2"),
        Big("grape", 8, "e 8 9 4 3.5; e 16 9 4 3.5; e 24 9 4 3.5; e 12 15 4 3.5; e 20 15 4 3.5; e 16 21 4 3.5; l 16 5 21 1"),
        Big("bell", 12, "e 16 10 7 7; p 9 10 23 10 27 21 5 21; b 3 20 26 3; e 16 25 3 2.5"),
        Big("bar", 16, "r 2 6 28 16; b 5 9 22 10; -b 8 11 3 6; -b 14 11 4 6; -b 21 11 3 6"),
        Big("seven", 20, "b 6 3 20 5; p 26 3 26 8 18 26 11 26 20 8"),
        Big("star", 24, "p 16 1 19.5 10 30 10 21.5 16 25 26 16 20 7 26 10.5 16 2 10 12.5 10"),
    ];

    private static Picture[] Watershed() =>
    [
        Tile("land", 0, "b 3 4 1 1; b 11 10 1 1"),
        Tile("wood", 1, "p 8 1 13 10 3 10; b 7 10 2 3"),
        Tile("ridge", 2, "l 1 12 6 3; l 6 3 9 8; l 9 8 11 5; l 11 5 14 12"),
        Tile("water", 3, "l 1 4 4 2; l 4 2 7 4; l 8 10 11 8; l 11 8 14 10"),
        Tile("meadow", 4, "l 4 10 4 6; l 4 10 2 8; l 4 10 6 8; l 12 6 12 2; l 12 6 10 4; l 12 6 14 4"),
        Tile("fog", 5, "h 0 0 16 14"),
        Big("town", 16, "r 0 0 32 28; p 4 12 10 5 16 12; b 6 12 8 12; -b 9 17 2 7; p 16 14 23 7 30 14; b 18 14 10 10; -b 22 18 2 6"),
        Big("rival_town", 20, "b 0 0 32 28; -p 4 12 10 5 16 12; -b 6 12 8 12; b 9 17 2 7; -p 16 14 23 7 30 14; -b 18 14 10 10; b 22 18 2 6"),
        BigActor("scout", 24, "e 14 7 4 4; p 10 11 18 11 20 20 8 20; l 10 20 7 26; l 18 20 21 26; l 25 3 25 25; p 25 3 30 6 25 9"),
        BigActor("guard", 28, "e 18 6 5 4; b 13 11 10 10; b 14 21 3 6; b 19 21 3 6; p 4 9 12 9 12 17 8 23 4 17; -b 7 12 2 6"),
        BigActor("rival", 32, "e 16 8 6 5; -b 13 7 2 2; -b 17 7 2 2; p 8 26 16 13 24 26; l 6 3 11 6; l 26 3 21 6"),
    ];

    private static Picture[] Harbor() =>
    [
        Tile("grain", 1, "e 8 3 2 2.5; e 5 7 2 2.5; e 11 7 2 2.5; l 8 5 8 13"),
        Tile("tools", 2, "b 2 2 7 4; l 7 6 12 13; l 8 6 13 13"),
        Tile("timber", 3, "r 1 2 14 5; r 1 7 14 5; b 3 4 1 1; b 3 9 1 1"),
        Tile("coin", 4, "o 8 7 6 6; b 7 4 2 6"),
        Tile("fuel", 5, "r 3 2 8 12; b 5 4 4 3; l 11 4 13 6; l 13 6 13 12"),
        Tile("hull", 6, "p 1 7 15 7 12 13 4 13; l 8 1 8 7; p 8 1 13 5 8 5"),
        Tile("anchor", 7, "o 8 2.5 2 2; l 8 4 8 12; l 5 6 11 6; l 2 8 4 11; l 4 11 8 13; l 8 13 12 11; l 12 11 14 8"),
        Tile("day", 8, "r 2 2 12 11; b 2 2 12 3; b 5 8 2 2; b 9 8 2 2"),
        Tile("scroll", 9, "r 3 1 10 13; l 5 4 10 4; l 5 7 10 7; l 5 10 9 10"),
        Tile("wave", 10, "l 0 8 4 5; l 4 5 8 8; l 8 8 12 5; l 12 5 15 8"),
        Tile("cursor", 11, "p 3 2 13 7 3 12"),
        BigActor("ship", 16, "p 2 18 30 18 25 26 7 26; b 14 3 2 15; p 16 3 27 10 16 14; b 6 12 6 6; -b 8 21 2 2; -b 14 21 2 2; -b 20 21 2 2"),
    ];

    private static Picture[] Metro()
    {
        const string lot = "b 1 1 3 1; b 1 1 1 3; b 12 1 3 1; b 14 1 1 3; b 1 12 3 1; b 1 10 1 3; b 12 12 3 1; b 14 10 1 3; ";
        (string Name, string Shapes)[] tiles =
        [
            ("grass", "b 4 4 1 1; b 12 10 1 1"),
            ("water", "l 1 4 4 3; l 4 3 7 4; l 8 10 11 9; l 11 9 14 10"),
            ("forest", "e 4 5 3.5 4; e 12 6 3.5 4; e 8 9 3.5 4"),
            ("road", "b 0 2 3 1; b 13 2 3 1; b 0 11 3 1; b 13 11 3 1; b 2 0 1 2; b 13 0 1 2; b 2 12 1 2; b 13 12 1 2; b 7 6 2 2"),
            ("road_h", "b 0 2 16 1; b 0 11 16 1; b 2 6 4 2; b 10 6 4 2"),
            ("road_v", "b 2 0 1 14; b 13 0 1 14; b 7 2 2 4; b 7 9 2 4"),
            ("res0", lot + "l 4 7 8 3; l 8 3 12 7; r 5 7 6 4"),
            ("res1", "p 3 7 8 2 13 7; b 4 7 8 6; -b 7 9 2 4"),
            ("res2", "p 0 7 4 3 8 7; b 1 7 6 6; p 8 6 12 2 16 6; b 9 6 6 7; -b 3 9 2 4; -b 11 9 2 4"),
            ("res3", "b 3 1 10 13; -b 5 3 2 2; -b 9 3 2 2; -b 5 7 2 2; -b 9 7 2 2; -b 7 11 2 3"),
            ("com0", lot + "r 4 4 8 6"),
            ("com1", "b 2 6 12 8; r 1 2 14 3; -b 4 8 3 3; -b 9 8 3 6"),
            ("com2", "b 1 2 14 12; -b 3 4 10 2; -b 3 8 3 3; -b 10 8 3 3; -b 7 9 2 5"),
            ("com3", "b 2 0 12 14; -b 5 1 1 12; -b 10 1 1 12; -b 2 4 12 1; -b 2 8 12 1"),
            ("ind0", lot + "l 4 10 4 4; l 4 4 8 7; l 8 7 8 4; l 8 4 12 7; l 12 7 12 10; l 4 10 12 10"),
            ("ind1", "b 2 7 12 7; b 10 1 3 6; -b 4 9 2 2; -b 8 9 2 2"),
            ("ind2", "b 1 8 14 6; b 3 1 2 7; b 8 3 2 5; -b 3 10 2 2; -b 7 10 2 2; -b 11 10 2 2"),
            ("ind3", "b 0 6 16 8; b 2 0 2 6; b 7 0 2 6; b 12 1 2 5; -b 2 9 2 2; -b 7 9 2 2; -b 12 9 2 2"),
            ("wire", "l 0 5 15 5; l 8 2 8 13; l 6 2 10 2"),
            ("plant", "b 1 6 14 8; b 2 1 3 5; b 8 1 3 5; -p 10 7 5 11 8 11 6 14 12 9 9 9"),
            ("park", "e 5 5 3 3; l 5 8 5 12; e 11 6 3 3; l 11 9 11 12; l 1 12 14 12"),
            ("police", "p 8 0 14 3 13 10 8 14 3 10 2 3; -e 8 6 2.5 2.5"),
            ("fire", "p 8 1 12 6 13 10 10 14 6 14 3 10 4 4 6 8; -p 8 7 10 11 8 13 6 11"),
            ("rubble", "l 2 11 5 8; l 5 8 7 12; b 9 10 3 2; l 10 4 13 7; b 3 3 2 2; l 1 13 14 13"),
            ("burn0", "p 8 1 14 14 2 14; -p 8 7 11 13 5 13"),
            ("burn1", "p 5 2 9 14 1 14; p 11 4 15 14 8 14"),
            ("heat0", "b 7 6 2 2"),
            ("heat1", "r 1 1 14 12; b 6 5 4 4"),
            ("heat2", "h 1 1 14 12"),
            ("heat3", "b 1 1 14 12"),
        ];
        return
        [
            .. tiles.Select((tile, id) => Tile(tile.Name, id, tile.Shapes)),
            Actor("cursor", 30, "r 0 0 16 14"),
            Tile("icon_bull", 31, "b 4 3 7 6; b 11 6 4 2; b 2 10 11 4; -b 4 11 2 2; -b 9 11 2 2"),
        ];
    }

    private static Picture[] Bellroot() =>
    [
        .. Squares(0, "path", "b 4 4 1 1; b 12 10 1 1"),
        .. Squares(1, "rock", "p 1 13 4 4 7 2 10 6 13 4 15 13; -l 7 3 6 8; -l 10 7 11 12"),
        .. Squares(2, "thicket", "l 4 13 4 6; l 4 9 2 6; l 4 9 6 6; l 11 11 11 2; l 11 6 8 3; l 11 6 14 3; l 1 13 14 13"),
        .. Squares(3, "rumour", "l 5 3 8 1; l 8 1 11 3; l 11 3 11 5; l 11 5 8 7; l 8 7 8 9; b 7 11 2 2"),
        .. Squares(4, "healer", "b 6 2 4 10; b 2 5 12 4"),
        .. Squares(5, "market", "r 3 6 10 8; p 1 6 8 1 15 6; b 7 8 2 4"),
        .. Squares(6, "danger", "p 8 1 15 13 1 13; -b 7 5 2 4; -b 7 10 2 2"),
        .. Squares(7, "bell", "p 6 3 10 3 12 11 4 11; b 2 11 12 1; b 7 1 2 2; b 7 13 2 1"),
        .. Squares(8, "caravan", "e 8 5 6 4; b 2 5 12 5; -b 7 6 2 4; e 4 12 2 1.8; e 12 12 2 1.8"),
    ];

    private static Picture[] Floodplain()
    {
        // Allies are solid figures; the rival squad is the same figures hollowed, so sides read without colour.
        string[] figures =
        [
            "e 8 3 2.5 2; p 5 5 11 5 12 9 4 9; l 6 9 3 13; l 10 9 13 13; l 2 7 5 5",
            "e 8 3 2.5 2; p 3 5 13 5 12 11 8 14 4 11",
            "e 8 3 2.5 2; b 6 5 4 6; l 6 11 5 13; l 10 11 11 13; l 13 1 13 12; l 11 3 13 1; l 15 3 13 1",
            "e 8 3 2.5 2; p 4 5 12 5 13 10 3 10; l 1 13 15 13; l 5 10 5 12; l 11 10 11 12",
        ];
        string[] names = ["courier", "warden", "slinger", "ferrier"];
        return
        [
            .. Squares(0, "ground", "b 4 4 1 1; b 12 10 1 1"),
            .. Squares(1, "rock", "p 1 13 4 4 7 2 10 6 13 4 15 13; -l 7 3 6 8; -l 10 7 11 12"),
            .. Squares(2, "rise", "l 1 11 8 3; l 8 3 15 11; l 4 13 8 9; l 8 9 12 13"),
            .. Squares(3, "water", "l 1 4 4 2; l 4 2 7 4; l 7 4 10 2; l 10 2 14 4; l 1 11 4 9; l 4 9 7 11; l 7 11 10 9; l 10 9 14 11"),
            .. Squares(4, "flag", "l 4 1 4 13; p 5 1 14 4 5 8; b 2 13 6 1"),
            .. Enumerable.Range(0, 4).SelectMany(i => Squares(8 + i, "ally_" + names[i], figures[i])),
            .. Enumerable.Range(0, 4).SelectMany(i => Squares(12 + i, "rival_" + names[i], "b 0 0 16 14; " + Invert(figures[i]))),
        ];
    }

    /// <summary>The same shapes drawn in black, for a figure on a lit square.</summary>
    private static string Invert(string shapes) => string.Join("; ", shapes.Split(';', StringSplitOptions.TrimEntries).Select(s => "-" + s));

    private static Picture[] Glass()
    {
        const string body = "e 8 3 2.5 2; b 5 5 6 5; l 5 10 4 13; l 10 10 11 13";
        const string guard = "b 4 1 8 3; b 5 4 6 7; b 3 5 2 5; b 11 5 2 5; b 5 11 2 3; b 9 11 2 3; ";
        return
        [
            .. Squares(0, "floor", "b 7 6 1 1"),
            .. Squares(1, "wall", "b 0 0 16 14; -l 0 6 15 6; -l 0 13 15 13; -l 4 0 4 5; -l 11 7 11 12"),
            .. Squares(2, "key_card", "r 2 3 12 8; b 4 5 3 3; l 8 6 12 6; l 8 8 11 8"),
            .. Squares(3, "exit", "r 2 0 12 14; b 9 6 2 2; l 4 2 11 2"),
            .. Squares(4, "shelf", "r 1 1 14 12; b 1 6 14 1; b 3 2 2 4; b 6 3 2 3; b 10 2 3 4; b 3 8 3 4; b 8 9 2 3; b 11 8 2 4"),
            .. Squares(5, "hatch", "r 2 2 12 10; l 3 3 12 10; l 12 3 3 10"),
            .. Squares(6, "sight", "h 1 1 14 12"),
            .. Squares(8, "runner", body + "; -b 6 2 1 1; -b 9 2 1 1; l 5 6 2 9; l 10 6 13 9"),
            .. Squares(9, "guard_up", guard + "p 6 0 8 -2 10 0; l 8 0 8 1; -b 6 6 4 2"),
            .. Squares(10, "guard_down", guard + "-b 6 2 1 1; -b 9 2 1 1; p 5 12 11 12 8 14"),
            .. Squares(11, "guard_left", guard + "-b 5 2 2 1; l 0 7 4 7; l 0 7 2 5; l 0 7 2 9"),
            .. Squares(12, "guard_right", guard + "-b 9 2 2 1; l 11 7 15 7; l 15 7 13 5; l 15 7 13 9"),
        ];
    }

    private static Picture[] Kiln() =>
    [
        Tile("brick_top", 0, "b 0 1 16 13; -l 0 7 15 7; -l 8 1 8 7; -l 0 7 0 13; -l 3 7 3 13; -l 12 7 12 13"),
        Tile("brick_low", 1, "b 0 0 16 13; -l 0 6 15 6; -l 3 0 3 5; -l 12 0 12 5; -l 8 6 8 12"),
    ];

    private static Picture[] Ledge()
    {
        const string hero = "e 8 3 3 3; -b 9 2 1 2; b 6 6 4 4; l 6 7 3 9; l 9 7 12 9; ";
        const string stride = hero + "l 6 10 4 13; l 9 10 12 13", stand = hero + "l 7 10 7 13; l 9 10 9 13";
        const string jump = "e 8 3 3 3; -b 9 2 1 2; b 6 6 4 3; l 6 7 3 4; l 9 7 12 4; l 6 9 3 11; l 9 9 12 10";
        const string foe = "e 8 8 6 5; -b 5 6 2 2; -b 9 6 2 2; -l 5 10 10 10; l 4 3 6 4; l 12 3 10 4; ";
        return
        [
            Tile("air", 0, ""),
            Tile("brick", 1, "b 0 0 16 13; -l 0 6 15 6; -l 8 0 8 5; -l 4 7 4 12; -l 12 7 12 12"),
            Tile("ledge", 2, "b 0 0 16 4; h 0 4 16 3"),
            Tile("spike", 3, "p 0 14 4 3 8 14; p 8 14 12 3 16 14"),
            Tile("gem", 4, "p 8 2 13 7 8 13 3 7; -l 5 7 8 4"),
            Tile("door_shut", 5, "r 2 0 12 14; b 5 2 7 12; -b 10 7 1 2"),
            Tile("door_open", 6, "r 2 0 12 14; p 4 1 9 3 9 14 4 14"),
            Actor("hero_right0", 7, stride),
            Actor("hero_right1", 8, stand),
            Actor("hero_left0", 9, "~" + stride),
            Actor("hero_left1", 10, "~" + stand),
            Actor("hero_jump_right", 11, jump),
            Actor("hero_jump_left", 12, "~" + jump),
            Actor("foe0", 13, foe + "l 4 12 2 13; l 12 12 14 13"),
            Actor("foe1", 14, foe + "l 6 12 6 13; l 10 12 10 13"),
        ];
    }

    private static Picture[] Arcade()
    {
        const string squid = "e 8 5 4 4; -b 5 4 2 2; -b 9 4 2 2; ";
        const string crab = "b 4 4 8 6; b 2 6 12 3; -b 5 6 2 2; -b 9 6 2 2; l 5 4 3 1; l 11 4 13 1; ";
        const string grunt = "e 8 6 6 4; b 2 6 12 4; -b 4 5 3 2; -b 9 5 3 2; ";
        return
        [
            Tile("blank", 0, ""),
            Tile("shield3", 1, "b 0 0 16 14"),
            Tile("shield2", 2, "b 0 0 16 14; -b 2 2 3 3; -b 10 7 4 3; -b 7 4 2 3; -b 2 11 4 3"),
            Tile("shield1", 3, "h 0 0 16 14"),
            Tile("ground", 4, "b 0 0 16 2; h 0 4 16 3"),
            Actor("squid0", 5, squid + "l 5 8 3 12; l 8 9 8 11; l 11 8 13 12"),
            Actor("squid1", 6, squid + "l 5 8 6 12; l 8 9 8 12; l 11 8 10 12"),
            Actor("crab0", 7, crab + "l 4 9 2 12; l 12 9 14 12"),
            Actor("crab1", 8, crab + "l 5 9 7 12; l 11 9 9 12"),
            Actor("grunt0", 9, grunt + "l 5 10 3 12; l 11 10 13 12"),
            Actor("grunt1", 10, grunt + "l 5 10 7 12; l 11 10 9 12"),
            Actor("cannon", 11, "b 1 9 14 5; b 6 5 4 4; b 7 2 2 3"),
            Actor("shot", 12, "b 7 1 2 11"),
            Actor("bomb0", 13, "l 8 1 6 4; l 6 4 10 7; l 10 7 6 10; l 6 10 8 13"),
            Actor("bomb1", 14, "~l 8 1 6 4; l 6 4 10 7; l 10 7 6 10; l 6 10 8 13"),
            Wide("ufo", 15, 2, 1, "e 16 8 14 4; e 16 5 6 4; -b 6 7 3 2; -b 14 7 3 2; -b 23 7 3 2"),
            Actor("burst", 17, "l 2 2 6 5; l 13 2 9 5; l 2 12 6 9; l 13 12 9 9; l 8 1 8 4; l 8 10 8 13; l 1 7 4 7; l 11 7 14 7; b 7 6 2 2"),
        ];
    }

    private static Picture[] Canyon()
    {
        const string drone = "e 8 8 6 4; -b 4 7 2 2; -b 10 7 2 2; l 8 3 8 4; ";
        return
        [
            Tile("sky", 0, ""),
            Tile("star", 1, "b 7 6 1 1"),
            Tile("rock", 2, "h 0 0 16 14; b 2 2 5 4; b 9 7 5 4"),
            Tile("ceiling_edge", 3, "p 0 0 16 0 16 5 12 11 9 5 5 13 2 6 0 8"),
            Tile("floor_edge", 4, "p 0 14 0 8 3 2 7 9 10 1 13 7 16 4 16 14"),
            Wide("ship", 5, 2, 1, "p 1 2 9 5 30 8 9 11 1 12 5 7; -b 16 7 5 2"),
            Actor("shot", 7, "b 2 6 12 2"),
            Actor("drone0", 8, drone + "l 2 2 13 2"),
            Actor("drone1", 9, drone + "l 5 2 10 2"),
            Actor("gunner", 10, "b 2 9 12 5; e 8 9 4 4; l 7 6 2 1"),
            Actor("enemy_shot", 11, "e 8 7 3.5 3.5; -b 7 6 2 2"),
            Wide("boss", 12, 2, 2, "e 18 14 12 12; -e 13 10 3.5 3.5; e 13 10 1.5 1.5; -b 8 17 14 3; l 22 3 30 1; l 22 25 30 27; b 1 12 8 4"),
        ];
    }

    private static Picture[] Crypt()
    {
        const string front = "e 8 3 3 3; -b 6 3 1 1; -b 9 3 1 1; b 5 6 6 5; l 3 7 4 9; l 11 7 12 9; l 5 11 4 13; l 9 11 9 12";
        const string back = "e 8 3 3 3; b 5 6 6 5; -b 7 7 2 3; l 3 7 4 9; l 11 7 12 9; l 5 11 4 13; l 9 11 9 12";
        const string side = "e 8 3 3 3; -b 5 2 2 2; b 6 6 4 5; l 6 7 3 9; ";
        const string walk = side + "l 6 11 4 13; l 9 11 11 13", stand = side + "l 7 11 7 13; l 9 11 9 13";
        const string slash = "b 3 6 11 2; b 11 4 2 6; p 3 6 0 7 3 8";
        return
        [
            Tile("floor", 0, "b 7 7 1 1"),
            Tile("wall", 1, "b 0 0 16 13; -l 0 6 15 6; -l 8 0 8 5; -l 4 7 4 12; -l 12 7 12 12"),
            Tile("torch", 2, "b 7 7 2 7; p 8 0 11 4 8 7 5 4"),
            Tile("gate", 3, "r 1 0 14 14; l 4 1 4 13; l 8 1 8 13; l 11 1 11 13; l 1 6 14 6"),
            Tile("key", 4, "o 4 7 3.5 3.5; l 7 7 14 7; l 11 7 11 10; l 14 7 14 11"),
            Tile("heart", 5, "e 5 5 3.5 3.5; e 11 5 3.5 3.5; p 1.7 6 14.3 6 8 13"),
            Tile("treasure", 6, "r 2 6 12 8; b 2 6 12 3; b 7 9 2 3; p 3 6 5 3 11 3 13 6"),
            Actor("down0", 7, front),
            Actor("down1", 8, "~" + front),
            Actor("up0", 9, back),
            Actor("up1", 10, "~" + back),
            Actor("left0", 11, walk),
            Actor("left1", 12, stand),
            Actor("right0", 13, "~" + walk),
            Actor("right1", 14, "~" + stand),
            Actor("sword_up", 15, "b 7 2 2 9; b 5 10 6 2; p 7 2 8 0 9 2"),
            Actor("sword_down", 16, "b 7 3 2 9; b 5 2 6 2; p 7 12 8 14 9 12"),
            Actor("sword_left", 17, slash),
            Actor("sword_right", 18, "~" + slash),
            Actor("slime0", 19, "e 8 10 6 4; b 2 10 12 3; -b 5 9 2 2; -b 9 9 2 2"),
            Actor("slime1", 20, "e 8 9 5 5; b 3 10 10 3; -b 5 8 2 2; -b 9 8 2 2"),
            Actor("bat0", 21, "e 8 7 3 3.5; p 5 6 0 2 1 10 5 8; p 11 6 16 2 15 10 11 8; -b 7 6 1 1; -b 9 6 1 1"),
            Actor("bat1", 22, "e 8 7 3 3.5; p 5 7 0 12 2 5; p 11 7 16 12 14 5; -b 7 6 1 1; -b 9 6 1 1"),
        ];
    }

    private static Picture[] Comet()
    {
        const string body = "e 8 5 4 4; -b 9 4 2 2; b 5 10 6 9; l 10 12 14 15; ";
        string[] poses =
        [
            body + "l 6 19 3 26; l 9 19 13 26", body + "l 7 19 7 26; l 9 19 9 26",
            body + "l 6 19 6 23; l 6 23 3 25; l 9 19 11 26", body + "l 6 19 3 23; l 9 19 13 21; l 5 12 2 7",
        ];
        const string crawl = "e 8 9 7 4; -b 10 7 2 2; l 3 12 2 13; l 7 12 7 13; l 12 12 13 13";
        return
        [
            Tile("sky", 0, ""),
            Tile("grass", 1, "b 0 0 16 3; h 0 3 16 4; b 3 9 2 2; b 11 11 2 2"),
            Tile("dirt", 2, "b 3 3 2 2; b 11 6 2 2; b 6 10 2 2"),
            Tile("platform", 3, "b 0 0 16 5; -b 3 2 2 1; -b 11 2 2 1"),
            Tile("spike", 4, "p 0 14 4 3 8 14; p 8 14 12 3 16 14"),
            Tile("gem", 5, "p 8 2 13 7 8 13 3 7; -l 5 7 8 4"),
            Tile("key_card", 6, "r 2 3 12 8; b 4 5 3 3; l 8 6 12 6; l 8 8 11 8"),
            Tile("ammo", 7, "b 4 7 3 6; b 9 7 3 6; p 4 7 5.5 2 7 7; p 9 7 10.5 2 12 7"),
            Tile("heart", 8, "e 5 5 3.5 3.5; e 11 5 3.5 3.5; p 1.7 6 14.3 6 8 13"),
            Tile("spring", 9, "b 2 12 12 2; l 4 11 12 9; l 12 9 4 7; l 4 7 12 6; b 2 3 12 2"),
            Tile("flag0", 10, "l 4 1 4 13; r 5 2 8 5"),
            Tile("flag1", 11, "l 4 1 4 13; p 5 1 14 4 5 8"),
            Tile("lock", 12, "r 1 0 14 14; o 8 5 3 3; b 4 6 8 6; -b 7 8 2 3"),
            Tile("exit", 13, "r 2 0 12 14; l 5 7 11 7; l 11 7 8 4; l 11 7 8 10"),
            .. poses.Select((pose, i) => Wide("hero_right" + i, 14 + 2 * i, 1, 2, pose)),
            Actor("crawler", 22, crawl),
            Actor("drone", 23, "e 8 8 5 4; -b 6 7 4 2; l 1 3 14 3; l 8 3 8 4"),
            Actor("turret", 24, "b 4 9 8 5; e 8 9 4 3; b 0 6 6 2; l 5 7 7 8"),
            Actor("shot", 25, "b 3 6 10 2"),
            Actor("bolt", 26, "e 8 7 3 3"),
            .. poses.Select((pose, i) => Wide("hero_left" + i, 27 + 2 * i, 1, 2, "~" + pose)),
            Actor("crawler_left", 35, "~" + crawl),
        ];
    }

    private static Picture[] Pinball()
    {
        // The three positions of a flipper in its block of 4 x 3 cells: down, level and up; the right one is mirrored.
        string[] flipper = ["p 6 16 13 17 53 37 50 40 5 23", "p 6 18 56 20 56 23 6 25", "p 5 19 50 3 54 6 13 26"];
        return
        [
            Tile("felt", 0, ""),
            Tile("star", 1, "b 7 6 1 1"),
            Tile("solid", 2, "h 0 0 16 14"),
            Tile("wall", 3, "b 0 0 16 14; -h 4 3 8 8"),
            Tile("rail", 4, "b 6 0 4 14"),
            Tile("sling", 5, "p 1 13 15 13 15 1; -p 7 11 13 11 13 5"),
            Tile("sling_lit", 6, "p 1 13 15 13 15 1"),
            Tile("target_up", 7, "r 3 2 10 10; b 6 4 4 6"),
            Tile("target_down", 8, "b 3 10 10 2"),
            Tile("lane_off", 9, "o 8 7 4 4"),
            Tile("lane_on", 10, "e 8 7 5 5"),
            Tile("orbit_off", 11, "l 4 10 8 4; l 8 4 12 10"),
            Tile("orbit_on", 12, "p 2 11 8 1 14 11; -p 6 10 8 6 10 10"),
            Tile("bonus_off", 13, "r 4 4 8 6"),
            Tile("bonus_on", 14, "b 3 3 10 8"),
            Big("bumper", 15, "o 16 14 14 13; o 16 14 9 8; b 14 12 4 4"),
            Big("bumper_lit", 19, "e 16 14 15 13; -o 16 14 10 9; -b 14 12 4 4"),
            Actor("ball", 23, "e 8 7 5.5 5.5; -b 5 4 2 2"),
            Actor("plunger", 24, "b 5 0 6 4; b 7 4 2 10"),
            .. Enumerable.Range(0, 6).Select(i => Wide((i < 3 ? "flipper_left" : "flipper_right") + i % 3, 25 + 12 * i, 4, 3,
                (i < 3 ? "" : "~") + flipper[i % 3])),
        ];
    }

    private static Picture[] Touchline()
    {
        const string player = "e 16 6 5 4; b 11 11 10 9; b 7 11 4 3; b 21 11 4 3; b 11 20 4 7; b 17 20 4 7";
        const string rival = "o 16 6 5 4; r 10 11 12 10; l 10 12 6 17; l 22 12 26 17; l 13 21 11 27; l 19 21 21 27";
        const string gloves = "; b 1 3 4 4; b 27 3 4 4";
        return
        [
            Tile("grass_a", 0, "b 3 3 1 1; b 11 10 1 1"),
            Tile("grass_b", 1, "b 7 6 1 1"),
            Tile("net", 2, "l 0 0 15 13; l 15 0 0 13"),
            Actor("ball", 3, "e 8 7 4 4; -b 7 6 2 2"),
            BigActor("player", 16, player),
            BigActor("rival", 20, rival),
            BigActor("keeper", 24, "e 16 6 5 4; b 11 11 10 9; l 11 12 4 6; l 20 12 27 6; b 11 20 4 7; b 17 20 4 7" + gloves),
            BigActor("rival_keeper", 28, "o 16 6 5 4; r 10 11 12 10; l 10 12 4 6; l 22 12 27 6; l 13 21 11 27; l 19 21 21 27" + gloves),
            BigActor("ring", 32, "o 16 23 15 4"),
        ];
    }

    private static Picture[] Race()
    {
        // The road is drawn with fills; the tiles 0..7 are only used by the 8-bit editions.
        const string car = "p 9 9 14 1 34 1 39 9; -p 13 8 16 3 32 3 35 8; b 4 9 40 11; b 2 15 7 12; b 39 15 7 12; b 9 20 30 4; -b 7 12 8 3; -b 33 12 8 3";
        const string driver = car + "; e 24 6 3 2.5";
        const string rival = car + "; -b 17 14 14 3";
        const string striped = car + "; -b 11 11 3 12; -b 34 11 3 12; -h 17 12 14 6";
        const string palm = "p 15 12 18 12 17 41 13 41; e 16 8 5 4; p 14 8 2 6 0 16 6 11; p 18 8 30 6 32 16 26 11; p 14 7 5 0 1 2 9 4; p 18 7 27 0 31 2 23 4";
        const string sign = "b 1 2 30 16; -r 3 4 26 12; -l 8 10 21 10; -l 21 10 16 6; -l 21 10 16 14; b 14 18 4 10";
        const string board = "b 0 0 48 18; -r 3 2 42 14; -b 8 6 8 6; -b 20 6 8 6; -b 32 6 8 6; b 7 18 3 10; b 38 18 3 10";
        return
        [
            Wide("player", 8, 3, 2, driver),
            Wide("rival_a_large", 14, 3, 2, rival),
            new("rival_a_middle", 20, 2, 1, true, Fit(car, 32.0 / 48, 14.0 / 28)),
            Actor("rival_a_small", 22, Fit(car, 16.0 / 48, 14.0 / 28)),
            Wide("rival_b_large", 23, 3, 2, striped),
            new("rival_b_middle", 29, 2, 1, true, Fit(striped, 32.0 / 48, 14.0 / 28)),
            Actor("rival_b_small", 31, Fit(striped, 16.0 / 48, 14.0 / 28)),
            Actor("palm_small", 32, Fit(palm, 0.5, 14.0 / 42)),
            Wide("palm_middle", 33, 2, 2, Fit(palm, 1, 28.0 / 42)),
            Wide("palm_large", 37, 2, 3, palm),
            Actor("sign_small", 43, Fit(sign, 0.5, 0.5)),
            new("sign_middle", 44, 2, 1, true, Fit(sign, 1, 0.5)),
            Wide("sign_large", 46, 2, 2, sign),
            Actor("board_small", 50, Fit(board, 16.0 / 48, 0.5)),
            new("board_middle", 51, 2, 1, true, Fit(board, 32.0 / 48, 0.5)),
            Wide("board_large", 53, 3, 2, board),
            Wide("spark", 59, 2, 2, "l 2 2 12 10; l 30 2 20 10; l 2 26 12 18; l 30 26 20 18; l 16 0 16 9; l 16 19 16 27; l 0 14 10 14; l 22 14 31 14"),
        ];
    }

    /// <summary>The shapes squeezed to a smaller size of the same thing: x and widths by one factor, y and heights by another.</summary>
    private static string Fit(string shapes, double across, double down) => string.Join("; ",
        shapes.Split(';', StringSplitOptions.TrimEntries).Select(shape =>
        {
            var at = shape.IndexOf(' ');
            return shape[..at] + " " + string.Join(' ', shape[(at + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select((v, i) => (double.Parse(v, CultureInfo.InvariantCulture) * (i % 2 == 0 ? across : down))
                    .ToString("0.##", CultureInfo.InvariantCulture)));
        }));
}
