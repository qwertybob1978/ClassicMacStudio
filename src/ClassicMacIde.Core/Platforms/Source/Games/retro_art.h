#ifndef CMS_RETRO_ART_H
#define CMS_RETRO_ART_H

/* Original 8 x 8 art of the portable games, for the graphics layer (retro_gfx.h).
 *
 * Each game defines RETRO_ART_<GAME> before including this header and gets its own set. A tile is eight strings
 * of eight characters: '0'..'9','a'..'f' are the 16 logical colours of retro_gfx.h (0 black, 1 white, 2 red,
 * 3 cyan, 4 purple, 5 green, 6 blue, 7 yellow, 8 orange, 9 brown, a pink, b dark grey, c grey, d light green,
 * e light blue, f light grey) and '.' is transparent (sprites only; tiles drawn with retro_gfx_tile are opaque).
 *
 * Colours were chosen so that every shape also reads in black and white: dark outlines, light and dark fills side
 * by side, never two mid tones that dither to the same grey next to each other.
 *
 * The same art is stored as <game>.cmsprites, so the Sprites editor opens it (a test keeps both in step; the
 * dataset has 17 colours, the last one is the transparent key). Edit the tiles here, then regenerate the dataset.
 */

#include "retro_gfx.h"

static void art_define(unsigned char id, const char *const rows[8])
{
    unsigned char pixels[64], row, column;
    char c;
    for (row = 0; row < 8; ++row) {
        for (column = 0; column < 8; ++column) {
            c = rows[row][column];
            pixels[row * 8 + column] = c == '.' ? RETRO_TRANSPARENT : (unsigned char)(c <= '9' ? c - '0' : c - 'a' + 10);
        }
    }
    retro_gfx_define_tile(id, pixels);
}

/* Defines the four tiles id..id+3 (top-left, top-right, bottom-left, bottom-right) of the 16 x 16 enlargement
 * of an 8 x 8 tile: every pixel becomes 2 x 2. Draw them with art_cell2x() or retro_gfx_sprite_ex(.., 2, 2). */
static void art_define2x(unsigned char id, const char *const rows[8])
{
    unsigned char pixels[64], quarter, row, column;
    char c;
    for (quarter = 0; quarter < 4; ++quarter) {
        for (row = 0; row < 8; ++row) {
            for (column = 0; column < 8; ++column) {
                c = rows[((quarter >> 1) * 8 + row) / 2][((quarter & 1) * 8 + column) / 2];
                pixels[row * 8 + column] = c == '.' ? RETRO_TRANSPARENT : (unsigned char)(c <= '9' ? c - '0' : c - 'a' + 10);
            }
        }
        retro_gfx_define_tile((unsigned char)(id + quarter), pixels);
    }
}

static void art_cell2x(unsigned char col, unsigned char row, unsigned char id)
{
    retro_gfx_tile(col, row, id);
    retro_gfx_tile((unsigned char)(col + 1), row, (unsigned char)(id + 1));
    retro_gfx_tile(col, (unsigned char)(row + 1), (unsigned char)(id + 2));
    retro_gfx_tile((unsigned char)(col + 1), (unsigned char)(row + 1), (unsigned char)(id + 3));
}

#ifdef RETRO_ART_DEPOT
/* Depot Shift. Every tile is opaque and is shown enlarged to 16 x 16: a 9 x 7 board fills 144 x 112 pixels. */
enum { ART_DEPOT_FLOOR, ART_DEPOT_WALL, ART_DEPOT_GOAL, ART_DEPOT_CRATE, ART_DEPOT_CRATE_DONE, ART_DEPOT_WORKER, ART_DEPOT_WORKER_GOAL, ART_DEPOT_COUNT };
static const char *const art_depot[ART_DEPOT_COUNT][8] = {
    /* FLOOR */ {"ffffffff", "fffcffff", "ffffffff", "ffffffcf", "ffffffff", "fcffffff", "ffffffff", "ffffcfff"},
    /* WALL */ {"00000000", "99909999", "99909999", "99909999", "00000000", "99999990", "99999990", "99999990"},
    /* GOAL */ {"ffffffff", "ff2222ff", "f2ffff2f", "f2f22f2f", "f2f22f2f", "f2ffff2f", "ff2222ff", "ffffffff"},
    /* CRATE */ {"00000000", "09888890", "08988980", "08899880", "08899880", "08988980", "09888890", "00000000"},
    /* CRATE_DONE */ {"00000000", "01555510", "05155150", "05511550", "05511550", "05155150", "01555510", "00000000"},
    /* WORKER */ {"ff0000ff", "ff0aa0ff", "ff0aa0ff", "f066660f", "0a6666a0", "f066660f", "f06ff60f", "f00ff00f"},
    /* WORKER_GOAL */ {"ff0000ff", "ff0aa0ff", "ff0aa0ff", "f066660f", "0a6666a0", "f066660f", "206ff602", "22022022"}
};
#endif

#ifdef RETRO_ART_TOUCHLINE
/* Touchline Cup. Pitch cells are 16 x 16 (four grass tiles); players, keepers and the ring are 16 x 16 sprites
 * made with art_define2x(); the ball is an 8 x 8 sprite. */
enum { TOUCH_GRASS_A, TOUCH_GRASS_B, TOUCH_NET, TOUCH_BALL, TOUCH_PLAYER, TOUCH_RIVAL, TOUCH_KEEPER, TOUCH_RIVAL_KEEPER, TOUCH_RING, TOUCH_ART_COUNT };
static const char *const art_touchline[TOUCH_ART_COUNT][8] = {
    /* GRASS_A */ {"55555555", "55d55555", "55555555", "55555d55", "55555555", "d5555555", "55555555", "5555d555"},
    /* GRASS_B */ {"dddddddd", "dd5ddddd", "dddddddd", "ddddd5dd", "dddddddd", "5ddddddd", "dddddddd", "dddd5ddd"},
    /* NET */ {"1c1c1c1c", "c1c1c1c1", "1c1c1c1c", "c1c1c1c1", "1c1c1c1c", "c1c1c1c1", "1c1c1c1c", "c1c1c1c1"},
    /* BALL */ {"..0000..", ".011110.", "01101110", "01011010", "01011010", "01101110", ".011110.", "..0000.."},
    /* PLAYER */ {"..0000..", ".0aaaa0.", "..0aa0..", ".066660.", "0a6116a0", ".066660.", ".011110.", ".00..00."},
    /* RIVAL */ {"..0000..", ".0aaaa0.", "..0aa0..", ".011110.", "0a1221a0", ".012210.", ".022220.", ".00..00."},
    /* KEEPER */ {"..0000..", ".0aaaa0.", "..0aa0..", "0077770.", "0a7777a0", ".077770.", ".066660.", ".00..00."},
    /* RIVAL_KEEPER */ {"..0000..", ".0aaaa0.", "..0aa0..", "0033330.", "0a3333a0", ".033330.", ".022220.", ".00..00."},
    /* RING */ {"..7777..", ".7....7.", "7......7", "7......7", "7......7", "7......7", ".7....7.", "..7777.."}
};
#endif

#ifdef RETRO_ART_WATERSHED
/* Watershed Councils. Terrain tiles repeat in 2 x 2 per map cell; towns are opaque 16 x 16 cells and units are
 * 16 x 16 sprites (art_define2x). */
enum { WATER_LAND, WATER_WOOD, WATER_RIDGE, WATER_WATER, WATER_MEADOW, WATER_FOG, WATER_TOWN, WATER_RIVAL_TOWN, WATER_SCOUT, WATER_GUARD, WATER_RIVAL, WATER_ART_COUNT };
static const char *const art_watershed[WATER_ART_COUNT][8] = {
    /* LAND */ {"dddddddd", "dd5ddddd", "dddddddd", "ddddd5dd", "dddddddd", "5ddddddd", "dddddd5d", "dddddddd"},
    /* WOOD */ {"dd5ddd5d", "d555d555", "55555555", "dd9ddd9d", "dd5ddd5d", "d555d555", "55555555", "dd9ddd9d"},
    /* RIDGE */ {"ddd1dddd", "dd1c1d1d", "d1ccc1c1", "1cbbbcbc", "cbbbbbbb", "bbbbbbbb", "9bbbb9bb", "99b99999"},
    /* WATER */ {"66666666", "6ee66666", "66666ee6", "66666666", "e6666666", "66ee6666", "66666666", "66666ee6"},
    /* MEADOW */ {"dddddddd", "d7ddd1dd", "dddddddd", "ddd7dddd", "dddddd7d", "d1dddddd", "dddd7ddd", "dddddddd"},
    /* FOG */ {"0b0b0b0b", "b0b0b0b0", "0b0b0b0b", "b0b0b0b0", "0b0b0b0b", "b0b0b0b0", "0b0b0b0b", "b0b0b0b0"},
    /* TOWN */ {"ddd66ddd", "dd6666dd", "d666666d", "66666666", "d111111d", "d161161d", "d111001d", "d111001d"},
    /* RIVAL_TOWN */ {"d2dddddd", "d222dddd", "d2dd22dd", "dd222222", "dffffffd", "df0ff0fd", "dfffff0d", "dfffff0d"},
    /* SCOUT */ {"..7777..", "..0aa0..", "..0aa0..", ".066660.", "0a6666a0", ".066660.", ".06..60.", ".00..00."},
    /* GUARD */ {"..0cc0..", "..0aa0..", ".0cccc0.", "0c1661c0", "0c1661c0", ".066660.", ".06..60.", ".00..00."},
    /* RIVAL */ {"..0220..", "..0aa0..", ".0222210", "02222210", "0a2222a0", ".022220.", ".02..20.", ".00..00."}
};
#endif

#ifdef RETRO_ART_HARBOR
/* Breakwater Ledger. Icons are opaque on black and sit on the text grid; the ship is shown 16 x 16. */
enum { HARBOR_SHIP, HARBOR_GRAIN, HARBOR_TOOLS, HARBOR_TIMBER, HARBOR_COIN, HARBOR_FUEL, HARBOR_HULL, HARBOR_ANCHOR, HARBOR_DAY, HARBOR_SCROLL, HARBOR_WAVE, HARBOR_CURSOR, HARBOR_ART_COUNT };
static const char *const art_harbor[HARBOR_ART_COUNT][8] = {
    /* SHIP */ {"...1....", "..11....", "..111...", "..1111..", "...0....", "cccccccc", ".cc88cc.", "..cccc.."},
    /* GRAIN */ {"..7.7...", ".77.77..", "..7.7...", ".77.77..", "..777...", ".77777..", ".77877..", "..777..."},
    /* TOOLS */ {".ccccc..", "c1ccccc.", ".ccccc..", "...77...", "...77...", "...77...", "...77...", "...77..."},
    /* TIMBER */ {"........", ".888888.", "81111118", "88888888", ".888888.", "81111118", "88888888", ".888888."},
    /* COIN */ {"..7777..", ".777777.", "77788777", "77878777", "77878777", "77788777", ".777777.", "..7777.."},
    /* FUEL */ {".111....", ".1001...", ".1221111", ".1221001", ".1111001", ".1111001", ".1111111", "11111111"},
    /* HULL */ {"cccccccc", "c111111c", "c1c11c1c", "c111111c", ".c1111c.", "..c11c..", "...cc...", "........"},
    /* ANCHOR */ {"...11...", "..1111..", "...11...", "1.1111.1", "1..11..1", "1..11..1", ".111111.", "..1111.."},
    /* DAY */ {"22222222", "21111112", "11111111", "10101011", "11111111", "10101011", "11111111", "11111111"},
    /* SCROLL */ {".ffffff.", "f0f00fff", "ffffffff", "f0000fff", "ffffffff", "f00f00ff", "ffffffff", ".ffffff."},
    /* WAVE */ {"00000000", "00000000", "0e000e00", "e0e0e0e0", "00e000e0", "66666666", "00000000", "00000000"},
    /* CURSOR */ {"00700000", "00770000", "00777000", "00777700", "00777000", "00770000", "00700000", "00000000"}
};
#endif

#ifdef RETRO_ART_MAZE
/* Cellar Chase. Map tiles are opaque 8 x 8 cells; the lantern keeper and the ghosts are 8 x 8 sprites with two
 * animation frames each (ghosts also have a frightened colour set). */
enum { MAZE_FLOOR, MAZE_WALL, MAZE_DOT, MAZE_PELLET, MAZE_PLAYER_OPEN, MAZE_PLAYER_CLOSED, MAZE_GHOST_A0, MAZE_GHOST_A1,
       MAZE_GHOST_B0, MAZE_GHOST_B1, MAZE_FRIGHT0, MAZE_FRIGHT1, MAZE_ART_COUNT };
static const char *const art_maze[MAZE_ART_COUNT][8] = {
    /* FLOOR */ {"00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000"},
    /* WALL */ {"eeeeeeee", "e666666e", "e666666e", "e666666e", "e666666e", "e666666e", "e666666e", "eeeeeeee"},
    /* DOT */ {"00000000", "00000000", "00000000", "00077000", "00077000", "00000000", "00000000", "00000000"},
    /* PELLET */ {"00000000", "00777700", "07777770", "07777770", "07777770", "07777770", "00777700", "00000000"},
    /* PLAYER_OPEN */ {"..7777..", ".770777.", "77777777", "7777777.", "77777...", "7777777.", ".777777.", "..7777.."},
    /* PLAYER_CLOSED */ {"..7777..", ".770777.", "77777777", "77777777", "77777777", "77777777", ".777777.", "..7777.."},
    /* GHOST_A0 */ {"..aaaa..", ".aaaaaa.", "a10aa10a", "aaaaaaaa", "aaaaaaaa", "aaaaaaaa", "aa.aa.aa", "a..aa..a"},
    /* GHOST_A1 */ {"..aaaa..", ".aaaaaa.", "a10aa10a", "aaaaaaaa", "aaaaaaaa", "aaaaaaaa", "a.aaaa.a", ".aa..aa."},
    /* GHOST_B0 */ {"..3333..", ".333333.", "31033103", "33333333", "33333333", "33333333", "33.33.33", "3..33..3"},
    /* GHOST_B1 */ {"..3333..", ".333333.", "31033103", "33333333", "33333333", "33333333", "3.3333.3", ".33..33."},
    /* FRIGHT0 */ {"..6666..", ".666666.", "66166166", "66666666", "61616161", "16161616", "66.66.66", "6..66..6"},
    /* FRIGHT1 */ {"..6666..", ".666666.", "66166166", "66666666", "16161616", "61616161", "6.6666.6", ".66..66."}
};
#endif

#endif
