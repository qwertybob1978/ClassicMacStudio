using System.Globalization;

namespace ClassicMacIde.Core.Platforms.Source;

/// <summary>
/// What a Lynx project holds besides the shared game sources: the palette and its header, the game's view of the
/// 256 x 192 playfield on the 160 x 102 LCD (<c>lynx_view.h</c>), the button mapping and on-screen texts that name the
/// buttons instead of a keyboard.
/// </summary>
internal static class LynxProject
{
    public const string ViewFile = "lynx_view.h";

    /// <summary>The files of a program that is not one of the games: the backend and its headers.</summary>
    public static void AddRuntime(Dictionary<string, string> files)
    {
        foreach (var (name, text) in PortableGameTemplate.Resources("retro_gfx.h", "retro_gfx_lynx.c"))
        {
            files[name] = text;
        }

        AddPalette(files);
        files[ViewFile] = View(string.Empty);
    }

    public static void Add(Dictionary<string, string> files, string game)
    {
        AddPalette(files);
        files[ViewFile] = View(game);
        // Static locals make cc65 code far faster. Flip Fields searches moves recursively, so it keeps its locals on the
        // stack; a program of your own is left alone.
        if (game != PortableGameTemplate.FlipId)
        {
            files["main.c"] = "#pragma static-locals (on)\n" + files["main.c"];
        }

        var defines = string.Concat(Keys(game).Select(key => $"#define RETRO_LYNX_KEY_{key.Button} {key.Value}\n"));
        files["retro_gfx_lynx.c"] = defines + files["retro_gfx_lynx.c"];
        foreach (var (file, text, to) in Texts(game))
        {
            // Both sides need the same line endings: a CRLF checkout gives the multi-line literals CRLF.
            var from = text.ReplaceLineEndings("\n");
            var source = files.GetValueOrDefault(file)?.ReplaceLineEndings("\n");
            if (source is null || !source.Contains(from, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Lynx edition of {game}: '{from}' is not in {file}.");
            }

            files[file] = source.Replace(from, to.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        }
    }

    private static void AddPalette(Dictionary<string, string> files)
    {
        var palette = LynxArt.DefaultPalette();
        files[LynxArt.PaletteFile] = palette.ToJson();
        files[LynxArt.HeaderFile] = LynxArt.Header(palette);
    }

    /// <summary>The characters the buttons send where they differ from A = space, B = e, Option 1 and Pause = p, Option 2 = r.</summary>
    private static (string Button, string Value)[] Keys(string game) => game switch
    {
        PortableGameTemplate.ArcadeBaseId => [("STOP", "'s'")],
        PortableGameTemplate.LedgeBaseId => [("STOP", "'s'"), ("A", "'w'")],
        PortableGameTemplate.CanyonBaseId or PortableGameTemplate.CryptBaseId => [("STOP", "'x'")],
        PortableGameTemplate.CometBaseId => [("STOP", "'s'"), ("A", "'w'"), ("B", "' '")],
        PortableGameTemplate.DepotId => [("B", "'u'"), ("OPTION1", "'n'")],
        PortableGameTemplate.FlipId => [("B", "'h'"), ("OPTION1", "'2'"), ("OPTION2", "'m'")],
        PortableGameTemplate.TwentyOneId => [("B", "'h'")],
        PortableGameTemplate.ReelsId => [("B", "'s'"), ("LEFT", "'1'"), ("DOWN", "'2'"), ("RIGHT", "'3'")],
        _ => [],
    };

    // ---- views -------------------------------------------------------------------------------------------------------

    /// <summary>A text row shown as a fixed line: the logical row, the first column taken from it, the screen line.</summary>
    private sealed record Hud(int Row, int Column, int Y);

    /// <summary>A window on the field, in logical pixels, below a one-line HUD.</summary>
    private static string Camera(int zoom, int x0, int x1, int y0, int y1, bool follow, int areaTop, params Hud[] hud)
    {
        var viewWidth = 160 * 256 / zoom;
        var viewHeight = (102 - areaTop) * 256 / zoom;
        var width = (x1 - x0) * zoom / 256;
        var offset = width < 160 ? (160 - width) / 2 : 0;
        return Define(zoom, camera: true) + $"""
            #define LYNX_X0 {x0}
            #define LYNX_X1 {x1}
            #define LYNX_Y0 {y0}
            #define LYNX_Y1 {y1}
            #define LYNX_VIEW_W {viewWidth}
            #define LYNX_VIEW_H {viewHeight}
            #define LYNX_FOLLOW {(follow ? 1 : 0)}
            #define LYNX_AREA_TOP {areaTop}
            #define LYNX_OFFX {offset}

            """.ReplaceLineEndings("\n") + Lines(hud);
    }

    /// <summary>Every logical row has its own screen line (rows not listed are not shown).</summary>
    private static string Table(int zoom, int offsetX, IEnumerable<(int Row, int Y)> rows, int labelRows, params Hud[] hud)
    {
        var table = Enumerable.Repeat(255, 24).ToArray();
        foreach (var (row, y) in rows)
        {
            table[row] = y;
        }

        return Define(zoom, camera: false) + $"""
            #define LYNX_X0 0
            #define LYNX_Y0 0
            #define LYNX_OFFX ({offsetX})
            #define LYNX_LABEL_ROWS 0x{labelRows:X}UL
            static const unsigned char lynx_row_y[24] = @TABLE@;

            """.ReplaceLineEndings("\n").Replace("@TABLE@", "{" + string.Join(", ", table) + "}") + Lines(hud);
    }

    private static string Define(int zoom, bool camera) =>
        $"/* How this program's 256 x 192 playfield maps onto the 160 x 102 LCD (see retro_gfx_lynx.c). */\n" +
        $"#define LYNX_ZOOM {zoom.ToString(CultureInfo.InvariantCulture)}\n#define LYNX_CAMERA {(camera ? 1 : 0)}\n";

    private static string Lines(Hud[] hud) =>
        "static const struct { unsigned char row, column, y; } lynx_hud[] = {" +
        string.Join(", ", hud.Select(h => $"{{{h.Row}, {h.Column}, {h.Y}}}")) + "};\n";

    private static IEnumerable<(int, int)> Rows(int first, int last, int top, int step) =>
        Enumerable.Range(first, last - first + 1).Select(row => (row, top + (row - first) * step));

    internal static string View(string game) => game switch
    {
        // The single-screen games show their whole field at 5 pixels per tile. The maze (27 x 17 tiles from column 2,
        // row 3) fits below the score line; the others are 20 rows high and the score line covers part of the top row.
        "cellar-chase" => Camera(160, 16, 232, 24, 160, false, 9, new(1, 0, 0), new(21, 0, 96)),
        PortableGameTemplate.ArcadeBaseId => Camera(160, 0, 256, 24, 176, false, 7, new(1, 0, 0), new(22, 0, 52)),
        PortableGameTemplate.LedgeBaseId => Camera(160, 0, 256, 24, 184, false, 2, new(1, 0, 0), new(0, 14, 96)),
        PortableGameTemplate.CanyonBaseId => Camera(160, 0, 256, 16, 176, false, 2, new(1, 0, 0), new(0, 16, 96)),
        PortableGameTemplate.CryptBaseId => Camera(160, 0, 256, 16, 176, false, 2, new(1, 0, 0), new(0, 16, 96)),
        // The courier's world scrolls: full size tiles in a window that follows him.
        PortableGameTemplate.CometBaseId => Camera(256, 0, 256, 16, 176, true, 6, new(1, 0, 0), new(0, 14, 96)),
        // Half size: the 16 x 16 squares of the board are the 8 x 8 art again.
        PortableGameTemplate.DepotId => Table(128, 16, Rows(3, 18, 16, 4), 0,
            new(0, 0, 0), new(1, 0, 6), new(2, 0, 12), new(22, 0, 80), new(19, 0, 88), new(20, 0, 94)),
        // The 8 x 8 board in 10-pixel squares.
        PortableGameTemplate.FlipId => Table(160, 0, Rows(4, 19, 12, 5), 0,
            new(1, 0, 0), new(2, 0, 6), new(20, 0, 93), new(23, 0, 93)),
        // Cards five pixels per tile: the rank on the upper line of a card, the suit below it.
        PortableGameTemplate.TwentyOneId => Table(160, 5, [.. Rows(4, 7, 14, 5), .. Rows(10, 13, 41, 5)], (1 << 5) | (1 << 11),
            new(1, 0, 0), new(3, 0, 7), new(9, 0, 34), new(15, 0, 64), new(20, 0, 80), new(21, 0, 88)),
        PortableGameTemplate.ReelsId => Table(192, -13, Rows(3, 10, 8, 6), 1 << 6,
            new(1, 0, 0), new(12, 0, 62), new(13, 0, 68), new(19, 0, 76), new(20, 0, 83), new(21, 0, 90), new(22, 0, 96)),
        // A program of your own starts with the upper left corner of the screen at full size.
        _ => Camera(256, 0, 256, 0, 192, false, 0, new Hud(0, 0, 0)),
    };

    /// <summary>Lines of the shared sources that name keys, with what the Lynx edition shows instead.</summary>
    internal static (string File, string From, string To)[] Texts(string game) => game switch
    {
        "cellar-chase" =>
        [
            ("maze_gfx.h", "R FOR ANOTHER", "PRESS OPT 2"),
            ("maze_gfx.h", "R TO RETRY", "OPT 2: AGAIN"),
            // Both multiplications in this loop cost cc65 a third of a second per tick, so walk the two arrays.
            ("maze_gfx.h", """
                    for (y = 0; y < MAZE_H; ++y) {
                        for (x = 0; x < MAZE_W; ++x) {
                            if (drawn_cells[y * MAZE_W + x] == maze_cells[y * MAZE_W + x] + 1) continue;
                            drawn_cells[y * MAZE_W + x] = (unsigned char)(maze_cells[y * MAZE_W + x] + 1);
                            draw_cell(x, y);
                        }
                    }
                """, """
                    unsigned char *cell = maze_cells, *shown = drawn_cells;
                    for (y = 0; y < MAZE_H; ++y) {
                        for (x = 0; x < MAZE_W; ++x, ++cell, ++shown) {
                            if (*shown == (unsigned char)(*cell + 1)) continue;
                            *shown = (unsigned char)(*cell + 1);
                            draw_cell(x, y);
                        }
                    }
                """),
        ],
        PortableGameTemplate.ArcadeBaseId =>
        [
            ("arcade_gfx.h", "R FOR ANOTHER", "OPT 2: AGAIN"),
            ("arcade_gfx.h", "R TO RETRY", "OPT 2: AGAIN"),
        ],
        PortableGameTemplate.LedgeBaseId =>
        [
            ("ledge_gfx.h", "ALL LEVELS DONE! R", "ALL LEVELS DONE!"),
            ("ledge_gfx.h", "OUT OF LIVES. R", "OUT OF LIVES"),
            ("ledge_gfx.h", """
                    for (y = 0; y < LEDGE_H; ++y) {
                        for (x = 0; x < LEDGE_W; ++x) {
                            id = ledge_tile(ledge_cells[y * LEDGE_W + x]);
                            if (ledge_shown[y * LEDGE_W + x] == id + 1) continue;
                            ledge_shown[y * LEDGE_W + x] = (unsigned char)(id + 1);
                            retro_gfx_tile(x, (unsigned char)(LEDGE_ROW + y), id);
                        }
                    }
                """, """
                    unsigned char *cell = ledge_cells, *shown = ledge_shown;
                    for (y = 0; y < LEDGE_H; ++y) {
                        for (x = 0; x < LEDGE_W; ++x, ++cell, ++shown) {
                            id = ledge_tile(*cell);
                            if (*shown == (unsigned char)(id + 1)) continue;
                            *shown = (unsigned char)(id + 1);
                            retro_gfx_tile(x, (unsigned char)(LEDGE_ROW + y), id);
                        }
                    }
                """),
        ],
        PortableGameTemplate.CanyonBaseId =>
        [
            ("canyon_gfx.h", "CANYON CLEARED! R", "CANYON CLEARED!"),
            ("canyon_gfx.h", "SHOT DOWN. R", "SHOT DOWN"),
        ],
        PortableGameTemplate.CryptBaseId =>
        [
            ("crypt_gfx.h", "TREASURE FOUND! R", "TREASURE FOUND!"),
            ("crypt_gfx.h", "YOU FELL. R TO RETRY", "YOU FELL: OPT 2"),
        ],
        PortableGameTemplate.CometBaseId =>
        [
            ("comet_gfx.h", "PERFECT RUN! R", "PERFECT RUN!"),
            ("comet_gfx.h", "COURIER DONE! R", "COURIER DONE!"),
            ("comet_gfx.h", "OUT OF LIVES. R", "OUT OF LIVES"),
        ],
        PortableGameTemplate.DepotId =>
        [
            ("depot_gfx.h", "WASD MOVE  U UNDO  R RESET", "PAD MOVE  B UNDO  OPT2 RESET"),
            ("depot_gfx.h", "\"Q QUIT\"", "\"\""),
            ("depot_gfx.h", "LEVEL CLEAR! N FOR NEXT LEVEL", "LEVEL CLEAR! OPT1: NEXT"),
        ],
        PortableGameTemplate.FlipId =>
        [
            ("main.c", "1 PLAY EASY COMPUTER", "OPT 1 PLAYS THE COMPUTER"),
            ("main.c", "2 PLAY MEDIUM COMPUTER", "PAUSE FOR TWO PLAYERS"),
            ("main.c", "3 PLAY HARD COMPUTER", ""),
            ("main.c", "P TWO PLAYERS", ""),
            ("main.c", "H HINTS ON/OFF   Q QUIT", "B HINTS ON/OFF  OPT 2 MENU"),
            ("main.c", "N START: %s", "OPENING: %s"),
        ],
        PortableGameTemplate.TwentyOneId =>
        [
            ("main.c", "SPACE SIT DOWN AND DEAL", "A SIT DOWN AND DEAL"),
            ("main.c", "\"Q QUIT\"", "\"\""),
            ("main.c", "A/D LOWER/RAISE BET  SPACE DEAL", "LEFT/RIGHT BET   A DEAL"),
            ("main.c", "H HIT  S STAND  D DOUBLE DOWN", "B HIT  DOWN STAND  RIGHT DOUBLE"),
            ("main.c", "H HIT  S STAND", "B HIT  DOWN STAND"),
            ("main.c", "\"R NEW GAME  Q QUIT\" : \"SPACE NEXT HAND  Q QUIT\"", "\"OPT 2 NEW GAME\" : \"A NEXT HAND\""),
        ],
        PortableGameTemplate.ReelsId =>
        [
            ("main.c", "SPACE START PLAYING", "A START PLAYING"),
            ("main.c", "P PAY TABLE", "PAUSE PAY TABLE"),
            ("main.c", "\"Q QUIT\"", "\"\""),
            ("main.c", "W/S BET  SPACE SPIN", "UP/B BET  A SPIN"),
            ("main.c", "1 2 3 HOLD  P PAYS  Q QUIT", "LEFT DOWN RIGHT HOLD  PAUSE PAY"),
            ("main.c", "JACKPOT TARGET! R NEW GAME", "JACKPOT TARGET! OPT 2"),
            ("main.c", "OUT OF CREDITS. R NEW GAME", "OUT OF CREDITS. OPT 2"),
        ],
        _ => [],
    };
}
