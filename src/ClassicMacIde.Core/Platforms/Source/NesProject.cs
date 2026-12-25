using ClassicMacIde.Core.Data;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// What a NES project holds besides the shared game sources: the hardware header, the colour data set and the header
/// made from it, the controller mapping of the game and on-screen texts that name the controller instead of a keyboard.
/// </summary>
internal static class NesProject
{
    /// <summary>The files of a program that is not one of the games: the backend and its headers.</summary>
    public static void AddRuntime(Dictionary<string, string> files)
    {
        foreach (var (name, text) in PortableGameTemplate.Resources("retro_gfx.h", "retro_gfx_nes.c", "retro_nes.h", "retro_hgr_font.h"))
        {
            files[name] = text;
        }

        AddPalette(files, "");
    }

    public static void Add(Dictionary<string, string> files, string game)
    {
        foreach (var (name, text) in PortableGameTemplate.Resources("retro_nes.h", "retro_hgr_font.h"))
        {
            files[name] = text;
        }

        AddPalette(files, game);
        // Static locals make cc65 code far faster on the 1.8 MHz CPU. Flip Fields searches moves recursively, so it keeps
        // its locals on the stack; a program of your own is left alone.
        if (game != PortableGameTemplate.FlipId)
        {
            files["main.c"] = "#pragma static-locals (on)\n" + files["main.c"];
        }

        var defines = string.Concat(Keys(game).Select(key => $"#define RETRO_NES_KEY_{key.Button} {key.Value}\n"));
        if (game == PortableGameTemplate.BellrootId)
        {
            defines += "#define RETRO_NES_SHIFT_A 'f'\n#define RETRO_NES_SHIFT_B 'n'\n";
        }

        files["retro_gfx_nes.c"] = defines + files["retro_gfx_nes.c"];
        foreach (var (file, text, to) in Texts(game).Concat(Drawing(game)))
        {
            var from = text.ReplaceLineEndings("\n");
            var source = files.GetValueOrDefault(file)?.ReplaceLineEndings("\n");
            if (source is null || !source.Contains(from, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"NES edition of {game}: '{from}' is not in {file}.");
            }

            files[file] = source.Replace(from, to.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        }
    }

    private static void AddPalette(Dictionary<string, string> files, string game)
    {
        var data = NesArt.DefaultData(game);
        files[NesArt.PaletteFile] = data.ToJson();
        files[NesArt.HeaderFile] = NesArt.Header(data);
    }

    /// <summary>The characters the controller sends where they differ from A = space, B = e, Start = p, Select = r.</summary>
    private static (string Button, string Value)[] Keys(string game) => game switch
    {
        PortableGameTemplate.ArcadeBaseId => [("STOP", "'s'")],
        PortableGameTemplate.LedgeBaseId => [("STOP", "'s'"), ("A", "'w'")],
        PortableGameTemplate.CanyonBaseId or PortableGameTemplate.CryptBaseId => [("STOP", "'x'")],
        PortableGameTemplate.CometBaseId => [("STOP", "'s'"), ("A", "'w'"), ("B", "' '")],
        PortableGameTemplate.DepotId => [("B", "'u'"), ("START", "'n'")],
        PortableGameTemplate.FlipId => [("B", "'h'"), ("START", "'2'"), ("SELECT", "'m'")],
        PortableGameTemplate.TwentyOneId => [("B", "'h'")],
        PortableGameTemplate.ReelsId => [("B", "'s'"), ("LEFT", "'1'"), ("DOWN", "'2'"), ("RIGHT", "'3'"), ("START", "'p'")],
        PortableGameTemplate.BellrootId => [("B", "'k'"), ("START", "'i'")],
        PortableGameTemplate.FloodplainId => [("B", "'n'")],
        PortableGameTemplate.KilnId => [("B", "'f'"), ("START", "'h'"), ("SELECT", "'m'")],
        _ => [],
    };

    /// <summary>
    /// Replacements in the drawing code for the 1.8 MHz CPU. Cellar Chase and Ember Ledges compare one row of the map per
    /// frame (a dot or gem that was taken is under a sprite until then); Canyon Strike steps its star pattern instead of
    /// dividing for every cell.
    /// </summary>
    internal static (string File, string From, string To)[] Drawing(string game) => game switch
    {
        "cellar-chase" =>
        [
            ("maze_gfx.h", "static void draw_maze(void)\n{", """
                static unsigned char nes_row, nes_full = 1;

                static void draw_maze(void)
                {
                    static unsigned char x, y, rows;
                    static unsigned char *cell, *shown;
                    rows = nes_full ? MAZE_H : 1;
                    nes_full = 0;
                    while (rows--) {
                        y = nes_row;
                        if (++nes_row == MAZE_H) nes_row = 0;
                        cell = maze_cells + y * MAZE_W;
                        shown = drawn_cells + y * MAZE_W;
                        for (x = 0; x < MAZE_W; ++x, ++cell, ++shown) {
                            if (*shown == (unsigned char)(*cell + 1)) continue;
                            *shown = (unsigned char)(*cell + 1);
                            draw_cell(x, y);
                        }
                    }
                }

                static void nes_unused_draw_maze(void)
                {
                """),
            ("maze_gfx.h", "memset(drawn_cells, 0, sizeof drawn_cells);", "memset(drawn_cells, 0, sizeof drawn_cells);\n    nes_full = 1;"),
        ],
        PortableGameTemplate.LedgeBaseId =>
        [
            ("ledge_gfx.h", "static void draw_level(void)\n{", """
                static unsigned char nes_row, nes_full = 1;

                static void draw_level(void)
                {
                    static unsigned char x, y, rows, id;
                    static unsigned char *cell, *shown;
                    rows = nes_full ? LEDGE_H : 1;
                    nes_full = 0;
                    while (rows--) {
                        y = nes_row;
                        if (++nes_row == LEDGE_H) nes_row = 0;
                        cell = ledge_cells + y * LEDGE_W;
                        shown = ledge_shown + y * LEDGE_W;
                        for (x = 0; x < LEDGE_W; ++x, ++cell, ++shown) {
                            id = ledge_tile(*cell);
                            if (*shown == (unsigned char)(id + 1)) continue;
                            *shown = (unsigned char)(id + 1);
                            retro_gfx_tile(x, (unsigned char)(LEDGE_ROW + y), id);
                        }
                    }
                }

                static void nes_unused_draw_level(void)
                {
                """),
            ("ledge_gfx.h", "memset(ledge_shown, 0, sizeof ledge_shown);", "memset(ledge_shown, 0, sizeof ledge_shown);\n    nes_full = 1;"),
        ],
        PortableGameTemplate.CanyonBaseId =>
        [
            ("canyon_gfx.h", "static void can_draw_map(void)\n{", """
                static void can_draw_map(void)
                {
                    static unsigned char col, row, id, star, ceil, ground;
                    static unsigned world;
                    static unsigned char *shown;
                    for (col = 0; col < 32; ++col) {
                        world = can_scroll + col;
                        ceil = (unsigned char)can_ceiling((int)world);
                        ground = (unsigned char)can_ground((int)world);
                        star = (unsigned char)((world * 5u) % 23u);
                        shown = can_shown + col;
                        for (row = 0; row < CAN_ROWS; ++row, shown += 32) {
                            /* row + 1 against ceil: a column without a ceiling has ceil 0 */
                            if ((unsigned char)(row + 1) < ceil || row > ground) id = CAN_ROCK;
                            else if ((unsigned char)(row + 1) == ceil) id = CAN_CEIL_EDGE;
                            else if (row == ground) id = CAN_FLOOR_EDGE;
                            else id = star ? CAN_SKY : CAN_STAR;
                            star = (unsigned char)(star < 12 ? star + 11 : star - 12);
                            if (*shown == (unsigned char)(id + 1)) continue;
                            *shown = (unsigned char)(id + 1);
                            retro_gfx_tile(col, (unsigned char)(CAN_TOP + row), id);
                        }
                    }
                }

                static void nes_unused_draw_map(void)
                {
                """),
        ],
        _ => [],
    };

    /// <summary>Lines of the shared sources that name keys, with what the NES edition shows instead.</summary>
    internal static (string File, string From, string To)[] Texts(string game) => game switch
    {
        "cellar-chase" =>
        [
            ("maze_gfx.h", "WASD STEER P PAUSE R NEW Q QUIT", "PAD STEER  START PAUSE  SEL NEW"),
            ("maze_gfx.h", "R FOR ANOTHER", "PRESS SELECT"),
            ("maze_gfx.h", "R TO RETRY", "PRESS SELECT"),
        ],
        PortableGameTemplate.ArcadeBaseId =>
        [
            ("arcade_gfx.h", "A D MOVE S STOP SPACE FIRE P R Q", "PAD MOVE  A FIRE  START  SELECT"),
            ("arcade_gfx.h", "R FOR ANOTHER", "SELECT: AGAIN"),
            ("arcade_gfx.h", "R TO RETRY", "PRESS SELECT"),
        ],
        PortableGameTemplate.LedgeBaseId =>
        [
            ("ledge_gfx.h", "A D WALK S STOP W JUMP P R Q", "PAD WALK  A JUMP  START  SELECT"),
            ("ledge_gfx.h", "ALL LEVELS DONE! R", "ALL LEVELS DONE!"),
            ("ledge_gfx.h", "OUT OF LIVES. R", "OUT OF LIVES"),
        ],
        PortableGameTemplate.CanyonBaseId =>
        [
            ("canyon_gfx.h", "WASD FLY X STOP SPACE FIRE P R Q", "PAD FLY  A FIRE  START  SELECT"),
            ("canyon_gfx.h", "CANYON CLEARED! R", "CANYON CLEARED!"),
            ("canyon_gfx.h", "SHOT DOWN. R", "SHOT DOWN"),
        ],
        PortableGameTemplate.CryptBaseId =>
        [
            ("crypt_gfx.h", "WASD WALK X STOP SPACE SWORD P R Q", "PAD WALK  A SWORD  START SELECT"),
            ("crypt_gfx.h", "TREASURE FOUND! R", "TREASURE FOUND!"),
            ("crypt_gfx.h", "YOU FELL. R TO RETRY", "YOU FELL: SELECT"),
        ],
        PortableGameTemplate.CometBaseId =>
        [
            ("comet_gfx.h", "AD RUN W JUMP S STOP SPACE FIRE", "PAD RUN  A JUMP  B FIRE"),
            ("comet_gfx.h", "PERFECT RUN! R", "PERFECT RUN!"),
            ("comet_gfx.h", "COURIER DONE! R", "COURIER DONE!"),
            ("comet_gfx.h", "OUT OF LIVES. R", "OUT OF LIVES"),
        ],
        PortableGameTemplate.DepotId =>
        [
            ("depot_gfx.h", "#define DEPOT_BOARD_COL 7", "#define DEPOT_BOARD_COL 8"),
            ("depot_gfx.h", "WASD MOVE  U UNDO  R RESET", "PAD MOVE  B UNDO  SELECT RESET"),
            ("depot_gfx.h", "\"Q QUIT\"", "\"\""),
            ("depot_gfx.h", "LEVEL CLEAR! N FOR NEXT LEVEL", "LEVEL CLEAR! PRESS START"),
        ],
        PortableGameTemplate.FlipId =>
        [
            ("main.c", "1 PLAY EASY COMPUTER", "PRESS START TO PLAY THE"),
            ("main.c", "2 PLAY MEDIUM COMPUTER", "COMPUTER."),
            ("main.c", "3 PLAY HARD COMPUTER", ""),
            ("main.c", "P TWO PLAYERS", ""),
            ("main.c", "H HINTS ON/OFF   Q QUIT", "B HINTS ON/OFF   SELECT MENU"),
            ("main.c", "WASD MOVE  SPACE PLAY  H HINTS", "PAD MOVE  A PLAY  B HINTS"),
            ("main.c", "M MENU  Q QUIT", "SELECT MENU"),
            ("main.c", "N START: %s", "OPENING: %s"),
        ],
        PortableGameTemplate.TwentyOneId =>
        [
            ("main.c", "SPACE SIT DOWN AND DEAL", "A SIT DOWN AND DEAL"),
            ("main.c", "\"Q QUIT\"", "\"\""),
            ("main.c", "A/D LOWER/RAISE BET  SPACE DEAL", "LEFT/RIGHT BET   A DEAL"),
            ("main.c", "H HIT  S STAND  D DOUBLE DOWN", "B HIT  DOWN STAND  RIGHT DOUBLE"),
            ("main.c", "H HIT  S STAND", "B HIT  DOWN STAND"),
        ],
        PortableGameTemplate.ReelsId =>
        [
            ("main.c", "SPACE START PLAYING", "A START PLAYING"),
            ("main.c", "P PAY TABLE", "START PAY TABLE"),
            ("main.c", "\"Q QUIT\"", "\"\""),
            ("main.c", "W/S BET  SPACE SPIN", "UP/B BET  A SPIN"),
            ("main.c", "1 2 3 HOLD  P PAYS  Q QUIT", "LEFT DOWN RIGHT HOLD  START PAYS"),
        ],
        PortableGameTemplate.BellrootId =>
        [
            ("bellroot_engine.h", "Find the bell keeper (E).", "Find the bell keeper (A)."),
            ("bellroot_engine.h", "Tonic packed. I uses one.", "Tonic packed: START uses."),
            ("bellroot_engine.h", "WASD move  E use  F back", "PAD move  A use  SEL+A back"),
            ("bellroot_engine.h", "E hit K skill I tonic F flee", "A hit  B skill  START tonic"),
            ("bellroot_engine.h", "N next hero    Charges", "SEL+A flee SEL+B next  Chg"),
        ],
        PortableGameTemplate.FloodplainId => [("floodplain_engine.h", "E select/move/attack  N end", "A select/move/attack  B end")],
        PortableGameTemplate.KilnId =>
        [
            ("kiln_circuit_engine.h", "M mode   H difficulty", "SELECT mode  START difficulty"),
            ("kiln_circuit_engine.h", "E start  Q quit", "A start"),
            ("kiln_circuit_engine.h", "P1 AD E/F/G/R   P2 JL U/I/O/P", "A hit B kick DN block UP spark"),
        ],
        PortableGameTemplate.GlassId => [("glass_archive_engine.h", "WASD move  E wait  Q quit", "PAD move  A wait")],
        _ => [],
    };
}
