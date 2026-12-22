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

#ifdef RETRO_ART_ARCADE
/* Starfall Guard. Invaders, shields and ground are opaque 8 x 8 tiles on the text grid (the formation moves one cell
 * per step, like the arcade originals); the cannon, shot, bombs, saucer (2 tiles wide) and burst are sprites. */
enum { ARC_BLANK, ARC_SHIELD3, ARC_SHIELD2, ARC_SHIELD1, ARC_GROUND, ARC_SQUID0, ARC_SQUID1, ARC_CRAB0, ARC_CRAB1,
       ARC_GRUNT0, ARC_GRUNT1, ARC_CANNON, ARC_SHOT, ARC_BOMB0, ARC_BOMB1, ARC_UFO_L, ARC_UFO_R, ARC_BURST, ARC_ART_COUNT };
static const char *const art_arcade[ARC_ART_COUNT][8] = {
    /* BLANK */ {"00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000"},
    /* SHIELD3 */ {"dddddddd", "55555555", "55555555", "55555555", "55555555", "55555555", "55555555", "55555555"},
    /* SHIELD2 */ {"dd0ddddd", "55555055", "50555555", "55555505", "55055555", "55555550", "05555055", "55550555"},
    /* SHIELD1 */ {"d00d0d0d", "50550505", "05055050", "55050555", "00505050", "05055000", "50500505", "05005050"},
    /* GROUND */ {"00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "dddddddd", "55555555"},
    /* SQUID0 */ {"00a00a00", "000aa000", "00aaaa00", "0aa00aa0", "aaaaaaaa", "0a0aa0a0", "a0a00a0a", "0a0000a0"},
    /* SQUID1 */ {"00a00a00", "000aa000", "00aaaa00", "0aa00aa0", "aaaaaaaa", "a0a00a0a", "0a0000a0", "00a00a00"},
    /* CRAB0 */ {"03000030", "00300300", "03333330", "33033033", "33333333", "30333303", "30300303", "00033000"},
    /* CRAB1 */ {"03000030", "30300303", "33333333", "33033033", "33333333", "03333330", "00300300", "03000030"},
    /* GRUNT0 */ {"00dddd00", "0dddddd0", "dddddddd", "dd0dd0dd", "dddddddd", "00d00d00", "0d0dd0d0", "d0d00d0d"},
    /* GRUNT1 */ {"00dddd00", "0dddddd0", "dddddddd", "dd0dd0dd", "dddddddd", "0d0000d0", "d00dd00d", "0d0000d0"},
    /* CANNON */ {"...11...", "...11...", "..eeee..", "eeeeeeee", "eeeeeeee", "eeeeeeee", "eeeeeeee", "e.eeee.e"},
    /* SHOT */ {"...11...", "...11...", "...11...", "...11...", "........", "........", "........", "........"},
    /* BOMB0 */ {"...8....", "..88....", "...88...", "..88....", "...88...", "..88....", "...8....", "........"},
    /* BOMB1 */ {"....8...", "....88..", "...88...", "....88..", "...88...", "....88..", "....8...", "........"},
    /* UFO_L */ {"....2222", "..222222", ".2222222", "22122122", "22222222", "..22..22", "........", "........"},
    /* UFO_R */ {"2222....", "222222..", "2222222.", "22122122", "22222222", "22..22..", "........", "........"},
    /* BURST */ {"1..22..1", ".1.22.1.", "..2772..", "22777722", "22777722", "..2772..", ".1.22.1.", "1..22..1"}
};
#endif

#ifdef RETRO_ART_LEDGE
/* Ember Ledges. Level tiles are opaque 8 x 8 cells; the hero (facing right or left, two walking frames and a jump
 * frame) and the two frames of the walking cinder are 8 x 8 sprites. */
enum { LEDGE_AIR, LEDGE_BRICK, LEDGE_LEDGE, LEDGE_SPIKE, LEDGE_GEM, LEDGE_DOOR_SHUT, LEDGE_DOOR_OPEN,
       LEDGE_HERO_R0, LEDGE_HERO_R1, LEDGE_HERO_L0, LEDGE_HERO_L1, LEDGE_HERO_JR, LEDGE_HERO_JL, LEDGE_FOE0, LEDGE_FOE1,
       LEDGE_ART_COUNT };
static const char *const art_ledge[LEDGE_ART_COUNT][8] = {
    /* AIR */ {"00000000", "00000000", "0000b000", "00000000", "00000000", "0b000000", "00000000", "00000000"},
    /* BRICK */ {"ffffffff", "fccccccb", "fccccccb", "fccccccb", "fccccccb", "fccccccb", "fccccccb", "bbbbbbbb"},
    /* LEDGE */ {"dddddddd", "55d55d55", "99999999", "99099099", "99999999", "90999909", "99999999", "99999999"},
    /* SPIKE */ {"00000000", "00100100", "00100100", "01110110", "01110110", "11111111", "11111111", "cccccccc"},
    /* GEM */ {"00000000", "00133100", "01333310", "13333331", "01333310", "00133100", "00033000", "00000000"},
    /* DOOR_SHUT */ {"09999990", "99999999", "99999999", "99999999", "99999799", "99999999", "99999999", "99999999"},
    /* DOOR_OPEN */ {"09999990", "90777709", "90777709", "90777709", "90777709", "90777709", "90777709", "90777709"},
    /* HERO_R0 */ {"..0000..", ".0aaaa0.", ".0a1a00.", "..0aa0..", ".066660.", "0a6666a0", ".06..60.", ".00..00."},
    /* HERO_R1 */ {"..0000..", ".0aaaa0.", ".0a1a00.", "..0aa0..", ".066660.", "0a6666a0", "..0660..", "..0000.."},
    /* HERO_L0 */ {"..0000..", ".0aaaa0.", ".00a1a0.", "..0aa0..", ".066660.", "0a6666a0", ".06..60.", ".00..00."},
    /* HERO_L1 */ {"..0000..", ".0aaaa0.", ".00a1a0.", "..0aa0..", ".066660.", "0a6666a0", "..0660..", "..0000.."},
    /* HERO_JR */ {"a.0000..", "a0aaaa0.", ".0a1a00.", "..0aa0..", ".066660.", ".066660.", ".06..60.", "00....00"},
    /* HERO_JL */ {"..0000.a", ".0aaaa0a", ".00a1a0.", "..0aa0..", ".066660.", ".066660.", ".06..60.", "00....00"},
    /* FOE0 */ {"........", "..8888..", ".888888.", "88188188", "88888888", "88888888", ".8.88.8.", "8......8"},
    /* FOE1 */ {"........", "..8888..", ".888888.", "88188188", "88888888", "88888888", "..8888..", ".8....8."}
};
#endif

#ifdef RETRO_ART_PINBALL
/* Orbit Pinball. Table tiles are opaque 8 x 8 cells (the two bumper styles are 16 x 16, four tiles each); the ball and the
 * plunger head are 8 x 8 sprites; each flipper pose is a 32 x 24 sprite of 4 x 3 tiles (rest, middle, up; left and right). */
enum {
    PINA_FELT, PINA_STAR, PINA_SOLID, PINA_WALL, PINA_RAIL, PINA_SLING, PINA_SLING_LIT, PINA_TARGET_UP,
    PINA_TARGET_DOWN, PINA_LANE_OFF, PINA_LANE_ON, PINA_ORBIT_OFF, PINA_ORBIT_ON, PINA_BONUS_OFF, PINA_BONUS_ON,
    PINA_BUMP0, PINA_BUMP1, PINA_BUMP2, PINA_BUMP3, PINA_BUMP_LIT0, PINA_BUMP_LIT1, PINA_BUMP_LIT2, PINA_BUMP_LIT3,
    PINA_BALL, PINA_PLUNGER, PINA_FLL0_0, PINA_FLL0_1, PINA_FLL0_2, PINA_FLL0_3, PINA_FLL0_4, PINA_FLL0_5,
    PINA_FLL0_6, PINA_FLL0_7, PINA_FLL0_8, PINA_FLL0_9, PINA_FLL0_10, PINA_FLL0_11, PINA_FLL1_0, PINA_FLL1_1,
    PINA_FLL1_2, PINA_FLL1_3, PINA_FLL1_4, PINA_FLL1_5, PINA_FLL1_6, PINA_FLL1_7, PINA_FLL1_8, PINA_FLL1_9,
    PINA_FLL1_10, PINA_FLL1_11, PINA_FLL2_0, PINA_FLL2_1, PINA_FLL2_2, PINA_FLL2_3, PINA_FLL2_4, PINA_FLL2_5,
    PINA_FLL2_6, PINA_FLL2_7, PINA_FLL2_8, PINA_FLL2_9, PINA_FLL2_10, PINA_FLL2_11, PINA_FLR0_0, PINA_FLR0_1,
    PINA_FLR0_2, PINA_FLR0_3, PINA_FLR0_4, PINA_FLR0_5, PINA_FLR0_6, PINA_FLR0_7, PINA_FLR0_8, PINA_FLR0_9,
    PINA_FLR0_10, PINA_FLR0_11, PINA_FLR1_0, PINA_FLR1_1, PINA_FLR1_2, PINA_FLR1_3, PINA_FLR1_4, PINA_FLR1_5,
    PINA_FLR1_6, PINA_FLR1_7, PINA_FLR1_8, PINA_FLR1_9, PINA_FLR1_10, PINA_FLR1_11, PINA_FLR2_0, PINA_FLR2_1,
    PINA_FLR2_2, PINA_FLR2_3, PINA_FLR2_4, PINA_FLR2_5, PINA_FLR2_6, PINA_FLR2_7, PINA_FLR2_8, PINA_FLR2_9,
    PINA_FLR2_10, PINA_FLR2_11,
    PINA_ART_COUNT
};
static const char *const art_pinball[PINA_ART_COUNT][8] = {
    /* FELT */ {"66666666", "66666666", "66666666", "66666666", "66666666", "66666666", "66666666", "66666666"},
    /* STAR */ {"66666666", "66666666", "66667666", "66677766", "66667666", "66666666", "66666666", "66666666"},
    /* SOLID */ {"00000000", "0b000000", "00000000", "00000b00", "00000000", "000b0000", "00000000", "0000000b"},
    /* WALL */ {"ffffffff", "fccccccb", "fccccccb", "fccccccb", "bbbbbbbb", "ccccfccc", "ccccfccc", "bbbbbbbb"},
    /* RAIL */ {"66666666", "66ffcc66", "6ff1fcc6", "6ff1fcc6", "6fffccc6", "66fccc66", "66666666", "66666666"},
    /* SLING */ {"66666666", "68888866", "68888886", "68888886", "68888886", "68888886", "68888866", "66666666"},
    /* SLING_LIT */ {"66666666", "67777766", "67777776", "67777776", "67777776", "67777776", "67777766", "66666666"},
    /* TARGET_UP */ {"66666666", "66222266", "62111126", "62111126", "62111126", "62111126", "66222266", "66666666"},
    /* TARGET_DOWN */ {"66666666", "66666666", "66666666", "66666666", "66666666", "66bbbb66", "66bbbb66", "66666666"},
    /* LANE_OFF */ {"66666666", "66666666", "66bbbb66", "6bbbbbb6", "66bbbb66", "66bbbb66", "66666666", "66666666"},
    /* LANE_ON */ {"66666666", "66666666", "66777766", "67777776", "66777766", "66777766", "66666666", "66666666"},
    /* ORBIT_OFF */ {"66666666", "66666666", "66bbbb66", "6bbbbbb6", "6bbbbbb6", "66bbbb66", "66666666", "66666666"},
    /* ORBIT_ON */ {"66666666", "66666666", "66333366", "63333336", "63333336", "66333366", "66666666", "66666666"},
    /* BONUS_OFF */ {"66666666", "66666666", "66bbbb66", "6bbbbbb6", "6bbbbbb6", "66bbbb66", "66666666", "66666666"},
    /* BONUS_ON */ {"66666666", "66666666", "66aaaa66", "6aaaaaa6", "6aaaaaa6", "66aaaa66", "66666666", "66666666"},
    /* BUMP0 */ {"66666660", "66660000", "66600222", "66002211", "60021111", "60221188", "60211888", "00211887"},
    /* BUMP1 */ {"06666666", "00006666", "22200666", "11220066", "11112006", "88112206", "88811206", "78811200"},
    /* BUMP2 */ {"00211887", "60211888", "60221188", "60021111", "66002211", "66600222", "66660000", "66666660"},
    /* BUMP3 */ {"78811200", "88811206", "88112206", "11112006", "11220066", "22200666", "00006666", "06666666"},
    /* BUMP_LIT0 */ {"66666660", "66660000", "66600777", "66007711", "60071111", "607711ff", "60711fff", "00711ff1"},
    /* BUMP_LIT1 */ {"06666666", "00006666", "77700666", "11770066", "11117006", "ff117706", "fff11706", "1ff11700"},
    /* BUMP_LIT2 */ {"00711ff1", "60711fff", "607711ff", "60071111", "66007711", "66600777", "66660000", "66666660"},
    /* BUMP_LIT3 */ {"1ff11700", "fff11706", "ff117706", "11117006", "11770066", "77700666", "00006666", "06666666"},
    /* BALL */ {"........", "..bbbb..", ".b11ffb.", ".b1fffb.", ".bffffb.", ".bffffb.", "..bbbb..", "........"},
    /* PLUNGER */ {"..cccc..", ".cffffc.", ".cfccfc.", "..cffc..", "..cffc..", "..cffc..", "..cffc..", "..cccc.."},
    /* FLL0_0 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL0_1 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL0_2 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL0_3 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL0_4 */ {"........", "...0000.", "..077770", ".0777777", ".0777777", ".0777777", "..077777", "...00777"},
    /* FLL0_5 */ {"........", "........", "........", "00......", "7700....", "777700..", "77777700", "77777777"},
    /* FLL0_6 */ {"........", "........", "........", "........", "........", "........", "........", "00......"},
    /* FLL0_7 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL0_8 */ {".....000", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL0_9 */ {"77777777", "00777777", "..000777", ".....000", "........", "........", "........", "........"},
    /* FLL0_10 */ {"770.....", "77700...", "7777700.", "77777770", "00777777", "..000777", ".....000", "........"},
    /* FLL0_11 */ {"........", "........", "........", "0.......", "700.....", "7770....", "7770....", "0000...."},
    /* FLL1_0 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL1_1 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL1_2 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL1_3 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL1_4 */ {"........", "...00000", "..077777", ".0777777", ".0777777", ".0777777", "..077777", "...00000"},
    /* FLL1_5 */ {"........", "00000...", "77777000", "77777777", "77777777", "77777777", "77777000", "00000..."},
    /* FLL1_6 */ {"........", "........", "00000000", "77777777", "77777777", "77777777", "00000000", "........"},
    /* FLL1_7 */ {"........", "........", "000.....", "777000..", "777770..", "777000..", "000.....", "........"},
    /* FLL1_8 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL1_9 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL1_10 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL1_11 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL2_0 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL2_1 */ {"........", "........", "........", "........", "........", ".....000", "..000777", "00777777"},
    /* FLL2_2 */ {"........", "........", ".....000", "..000777", "00777777", "77777770", "7777700.", "77700..."},
    /* FLL2_3 */ {"........", "0000....", "7770....", "7770....", "700.....", "0.......", "........", "........"},
    /* FLL2_4 */ {".....000", "...00777", "..077777", ".0777777", ".0777777", ".0777777", "..077770", "...0000."},
    /* FLL2_5 */ {"77777777", "77777777", "77777700", "777700..", "7700....", "00......", "........", "........"},
    /* FLL2_6 */ {"770.....", "00......", "........", "........", "........", "........", "........", "........"},
    /* FLL2_7 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL2_8 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL2_9 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL2_10 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLL2_11 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR0_0 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR0_1 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR0_2 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR0_3 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR0_4 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR0_5 */ {"........", "........", "........", "........", "........", "........", "........", "......00"},
    /* FLR0_6 */ {"........", "........", "........", "......00", "....0077", "..007777", "00777777", "77777777"},
    /* FLR0_7 */ {"........", ".0000...", "077770..", "7777770.", "7777770.", "7777770.", "777770..", "77700..."},
    /* FLR0_8 */ {"........", "........", "........", ".......0", ".....007", "....0777", "....0777", "....0000"},
    /* FLR0_9 */ {".....077", "...00777", ".0077777", "07777777", "77777700", "777000..", "000.....", "........"},
    /* FLR0_10 */ {"77777777", "77777700", "777000..", "000.....", "........", "........", "........", "........"},
    /* FLR0_11 */ {"000.....", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_0 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_1 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_2 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_3 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_4 */ {"........", "........", ".....000", "..000777", "..077777", "..000777", ".....000", "........"},
    /* FLR1_5 */ {"........", "........", "00000000", "77777777", "77777777", "77777777", "00000000", "........"},
    /* FLR1_6 */ {"........", "...00000", "00077777", "77777777", "77777777", "77777777", "00077777", "...00000"},
    /* FLR1_7 */ {"........", "00000...", "777770..", "7777770.", "7777770.", "7777770.", "777770..", "00000..."},
    /* FLR1_8 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_9 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_10 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR1_11 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR2_0 */ {"........", "....0000", "....0777", "....0777", ".....007", ".......0", "........", "........"},
    /* FLR2_1 */ {"........", "........", "000.....", "777000..", "77777700", "07777777", ".0077777", "...00777"},
    /* FLR2_2 */ {"........", "........", "........", "........", "........", "000.....", "777000..", "77777700"},
    /* FLR2_3 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR2_4 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR2_5 */ {".....077", "......00", "........", "........", "........", "........", "........", "........"},
    /* FLR2_6 */ {"77777777", "77777777", "00777777", "..007777", "....0077", "......00", "........", "........"},
    /* FLR2_7 */ {"000.....", "77700...", "777770..", "7777770.", "7777770.", "7777770.", "077770..", ".0000..."},
    /* FLR2_8 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR2_9 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR2_10 */ {"........", "........", "........", "........", "........", "........", "........", "........"},
    /* FLR2_11 */ {"........", "........", "........", "........", "........", "........", "........", "........"}
};
#endif

#ifdef RETRO_ART_CANYON
/* Canyon Strike. Terrain and sky are opaque tiles that scroll one cell at a time; the ship (16 x 8, two tiles), shots
 * and drones are sprites, the boss is 16 x 16 (four tiles in row-major order). */
enum { CAN_SKY, CAN_STAR, CAN_ROCK, CAN_CEIL_EDGE, CAN_FLOOR_EDGE, CAN_SHIP_L, CAN_SHIP_R, CAN_SHOT, CAN_DRONE0, CAN_DRONE1,
       CAN_GUNNER, CAN_ESHOT, CAN_BOSS_TL, CAN_BOSS_TR, CAN_BOSS_BL, CAN_BOSS_BR, CAN_ART_COUNT };
static const char *const art_canyon[CAN_ART_COUNT][8] = {
    /* SKY */ {"00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000"},
    /* STAR */ {"00000000", "00000000", "00001000", "00000000", "00000000", "00000000", "00000000", "00000000"},
    /* ROCK */ {"99999990", "99b99999", "99999999", "9999b999", "99999999", "0999999b", "99999999", "99b99999"},
    /* CEIL_EDGE */ {"99999999", "99b99999", "99999999", "99999b99", "99999999", "88888888", "c8c8c8c8", "00000000"},
    /* FLOOR_EDGE */ {"00000000", "c8c8c8c8", "88888888", "99999999", "99b99999", "99999999", "99999b99", "99999999"},
    /* SHIP_L */ {"........", "....11..", "..cccc1.", "e1cccccc", "eecccccc", "..8cc...", "........", "........"},
    /* SHIP_R */ {"........", "........", "11111...", "cccccc1.", "cccccc11", "...88...", "........", "........"},
    /* SHOT */ {"........", "........", "........", "..7777..", "..7777..", "........", "........", "........"},
    /* DRONE0 */ {"........", ".2.22.2.", "..2222..", "22122122", "22222222", "..2222..", ".2.22.2.", "........"},
    /* DRONE1 */ {"........", "..2222..", ".222222.", "22122122", "22222222", ".2.22.2.", "..2222..", "........"},
    /* GUNNER */ {"..0000..", ".077770.", "07711770", "77777777", "88888888", ".0.88.0.", "...88...", "..8..8.."},
    /* ESHOT */ {"........", "........", "........", ".aaaa...", ".aaaa...", "........", "........", "........"},
    /* BOSS_TL */ {".......0", "....0099", "..009999", ".0999999", ".0922299", "09221c99", "09221c99", "09999999"},
    /* BOSS_TR */ {"0.......", "9900....", "99990...", "999999c0", "99999990", "99999990", "99999990", "99999999"},
    /* BOSS_BL */ {"09999999", "09aa9999", ".09aa999", ".0999999", "..009999", "....0099", ".......0", "........"},
    /* BOSS_BR */ {"99999999", "99999990", "9999990.", "99999c0.", "999990..", "9900....", "0.......", "........"}
};
#endif

#ifdef RETRO_ART_CRYPT
/* Torchlight Crypt. Room tiles are opaque 8 x 8 cells; the adventurer (four directions, two frames each), the sword
 * (four directions), slimes and bats (two frames each) are sprites. */
enum { CRYPT_FLOOR, CRYPT_WALL, CRYPT_TORCH, CRYPT_GATE, CRYPT_KEY, CRYPT_HEART, CRYPT_TREASURE,
       CRYPT_DOWN0, CRYPT_DOWN1, CRYPT_UP0, CRYPT_UP1, CRYPT_LEFT0, CRYPT_LEFT1, CRYPT_RIGHT0, CRYPT_RIGHT1,
       CRYPT_SWORD_U, CRYPT_SWORD_D, CRYPT_SWORD_L, CRYPT_SWORD_R, CRYPT_SLIME0, CRYPT_SLIME1, CRYPT_BAT0, CRYPT_BAT1,
       CRYPT_ART_COUNT };
static const char *const art_crypt[CRYPT_ART_COUNT][8] = {
    /* FLOOR */ {"bbbbbbbb", "b0000000", "b0000000", "b0000000", "b0000000", "b0000000", "b0000000", "b0000000"},
    /* WALL */ {"cccccccc", "c9999990", "c9999990", "c9999990", "cccccccc", "99990999", "99990999", "99990999"},
    /* TORCH */ {"cccccccc", "c99779c0", "c97887c0", "c99779c0", "cccc9ccc", "99990999", "99990999", "99990999"},
    /* GATE */ {"11111111", "1cc11cc1", "1cc11cc1", "1cc11cc1", "1cc7ccc1", "1cc11cc1", "1cc11cc1", "11111111"},
    /* KEY */ {"00000000", "00777000", "07707700", "00777000", "00070000", "00077000", "00070000", "00077000"},
    /* HEART */ {"00000000", "02200220", "22222222", "22122222", "22222222", "02222220", "00222200", "00022000"},
    /* TREASURE */ {"00000000", "00777700", "07777770", "07787770", "07777770", "99999999", "98899889", "99999999"},
    /* DOWN0 */ {"..0000..", ".0aaaa0.", ".0a1a10.", "..0aa0..", ".055550.", "0a5555a0", ".05..50.", ".00..00."},
    /* DOWN1 */ {"..0000..", ".0aaaa0.", ".0a1a10.", "..0aa0..", ".055550.", "0a5555a0", "..0550..", "..0000.."},
    /* UP0 */ {"..0000..", ".077770.", ".077770.", "..0770..", ".055550.", "0a5555a0", ".05..50.", ".00..00."},
    /* UP1 */ {"..0000..", ".077770.", ".077770.", "..0770..", ".055550.", "0a5555a0", "..0550..", "..0000.."},
    /* LEFT0 */ {"..0000..", ".0aaaa0.", ".01a0a0.", "..0aa0..", ".055550.", "..5555a0", ".05..50.", ".00..00."},
    /* LEFT1 */ {"..0000..", ".0aaaa0.", ".01a0a0.", "..0aa0..", ".055550.", "..5555a0", "..0550..", "..0000.."},
    /* RIGHT0 */ {"..0000..", ".0aaaa0.", ".0a0a10.", "..0aa0..", ".055550.", "0a5555..", ".05..50.", ".00..00."},
    /* RIGHT1 */ {"..0000..", ".0aaaa0.", ".0a0a10.", "..0aa0..", ".055550.", "0a5555..", "..0550..", "..0000.."},
    /* SWORD_U */ {"...11...", "...11...", "...cc...", "...cc...", "...cc...", "..7777..", "...99...", "........"},
    /* SWORD_D */ {"........", "...99...", "..7777..", "...cc...", "...cc...", "...cc...", "...11...", "...11..."},
    /* SWORD_L */ {"........", "........", "...c....", "11cc7799", "11cc7799", "...c....", "........", "........"},
    /* SWORD_R */ {"........", "........", "....c...", "9977cc11", "9977cc11", "....c...", "........", "........"},
    /* SLIME0 */ {"........", "........", "..dddd..", ".dddddd.", "d1dddd1d", "dddddddd", "dddddddd", ".d.dd.d."},
    /* SLIME1 */ {"........", "..dddd..", ".dddddd.", "d1dddd1d", "dddddddd", "dddddddd", "ddddddd.", "........"},
    /* BAT0 */ {"........", "9......9", "99.99.99", "99999999", "9929929.", ".999999.", "..9999..", "...99..."},
    /* BAT1 */ {"........", "........", "........", "9.9999.9", "99999999", "9929929.", ".999999.", "..9..9.."}
};
#endif

#ifdef RETRO_ART_COMET
/* Comet Courier. Level tiles are opaque 8 x 8 cells that scroll with the camera; the courier is a 8 x 16 sprite (two tiles,
 * top then bottom) in four frames facing right (stand, two walk, jump); the game mirrors them for facing left,
 * and mirrors the crawler and the drone for their second animation frame. The turret and the two kinds of bolt are
 * 8 x 8 sprites. */
enum {
       CMT_SKY, CMT_GRASS, CMT_DIRT, CMT_PLAT, CMT_SPIKE, CMT_GEM,
       CMT_CARD, CMT_AMMO, CMT_HEART, CMT_SPRING, CMT_FLAG0, CMT_FLAG1,
       CMT_LOCK, CMT_EXIT, CMT_HERO_R0_T, CMT_HERO_R0_B, CMT_HERO_R1_T, CMT_HERO_R1_B,
       CMT_HERO_R2_T, CMT_HERO_R2_B, CMT_HERO_RJ_T, CMT_HERO_RJ_B, CMT_CRAWL0, CMT_DRONE0,
       CMT_TURRET_T, CMT_SHOT, CMT_BOLT,
       CMT_ART_COUNT };
static const char *const art_comet[CMT_ART_COUNT][8] = {
    /* SKY */ {"00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000", "00000000"},
    /* GRASS */ {"d5d5d5d5", "55555555", "99999999", "99b99999", "99999999", "999999b9", "99999999", "9b999999"},
    /* DIRT */ {"99999999", "99b99999", "99999999", "999999b9", "99999999", "9b999999", "99999999", "999b9999"},
    /* PLAT */ {"cccccccc", "c111111b", "cccccccc", "bbbbbbbb", "b0bb0bb0", "bbbbbbbb", "bbbbbbbb", "00000000"},
    /* SPIKE */ {"00000000", "00000000", "00c000c0", "0cfc0cfc", "0cfc0cfc", "cffccfff", "cffccfff", "bbbbbbbb"},
    /* GEM */ {"00000000", "00033000", "00311300", "03311330", "03333330", "00333300", "00033000", "00000000"},
    /* CARD */ {"00000000", "07777770", "07722770", "07777770", "07000770", "07777770", "07777770", "00000000"},
    /* AMMO */ {"00000000", "0cccccc0", "0c7777c0", "0c7bb7c0", "0c7777c0", "0c7bb7c0", "0cccccc0", "00000000"},
    /* HEART */ {"00000000", "02200220", "22222222", "22122222", "22222222", "02222220", "00222200", "00022000"},
    /* SPRING */ {"00000000", "00000000", "0cccccc0", "00c00c00", "0cccccc0", "00c00c00", "0cccccc0", "bbbbbbbb"},
    /* FLAG0 */ {"01cccc00", "01cccc00", "01cccc00", "01000000", "01000000", "01000000", "01000000", "bbbbbbbb"},
    /* FLAG1 */ {"01dddd00", "01dddd00", "01dddd00", "01000000", "01000000", "01000000", "01000000", "bbbbbbbb"},
    /* LOCK */ {"bbbbbbbb", "b222222b", "b222222b", "b222722b", "b222222b", "b222222b", "b222222b", "bbbbbbbb"},
    /* EXIT */ {"33333333", "31111113", "31333313", "31311313", "31333313", "31311313", "31111113", "33333333"},
    /* HERO_R0_T */ {"..0000..", ".088880.", "088eee80", "08e11e80", "08eeee80", ".088880.", "08888cc.", "08888880"},
    /* HERO_R0_B */ {"08888880", ".088880.", ".08..80.", ".08..80.", ".09..90.", ".09..90.", ".00..00.", "........"},
    /* HERO_R1_T */ {"..0000..", ".088880.", "088eee80", "08e11e80", "08eeee80", ".088880.", "08888cc.", "08888880"},
    /* HERO_R1_B */ {"08888880", ".088880.", "..0880..", ".08..80.", ".09..090", "09....90", "00....00", "........"},
    /* HERO_R2_T */ {"..0000..", ".088880.", "088eee80", "08e11e80", "08eeee80", ".088880.", "08888cc.", "08888880"},
    /* HERO_R2_B */ {"08888880", ".088880.", "..0880..", "..0880..", "..0990..", "..0990..", "..0000..", "........"},
    /* HERO_RJ_T */ {"..0000..", ".088880.", "088eee80", "08e11e80", "08eeee80", ".088880.", "08888cc.", "08888880"},
    /* HERO_RJ_B */ {"08888880", ".088880.", ".08..80.", "09....90", "00....00", "........", "........", "........"},
    /* CRAWL0 */ {"........", "........", "..4444..", ".444444.", "44444144", "44444444", ".4.44.4.", "4......4"},
    /* DRONE0 */ {"........", "c......c", "cc.22.cc", ".cc22cc.", "..cccc..", "...cc...", "........", "........"},
    /* TURRET_T */ {"...cc...", "..cccc..", ".cc22cc.", "cccccccc", "bbbbbbbb", "b.bbbb.b", "bbbbbbbb", "bbbbbbbb"},
    /* SHOT */ {"........", "........", "........", "..3333..", "..1111..", "........", "........", "........"},
    /* BOLT */ {"........", "........", "........", ".aaaa...", ".aaaa...", "........", "........", "........"}
};
#endif

#ifdef RETRO_ART_RACE
/* Sunset Circuit. The road is drawn from the four opaque 8 x 8 stripe pairs (grass, rumble strip, tarmac, tarmac with the
 * centre line) on the reduced editions; the player's car (24 x 16, six tiles), the rival cars in two liveries and three
 * sizes (24 x 16, 16 x 8, 8 x 8), the palms, signs and billboards in three sizes each and the crash spark are sprites
 * whose tiles follow each other in row-major order. */
enum {
    RACE_GRASS_A, RACE_GRASS_B, RACE_RUMBLE_A, RACE_RUMBLE_B, RACE_ROAD_A, RACE_ROAD_B, RACE_LANE_A, RACE_LANE_B,
    RACE_PLAYER_0, RACE_PLAYER_1, RACE_PLAYER_2, RACE_PLAYER_3, RACE_PLAYER_4, RACE_PLAYER_5, RACE_RIVAL_A_L_0,
    RACE_RIVAL_A_L_1, RACE_RIVAL_A_L_2, RACE_RIVAL_A_L_3, RACE_RIVAL_A_L_4, RACE_RIVAL_A_L_5, RACE_RIVAL_A_M_0,
    RACE_RIVAL_A_M_1, RACE_RIVAL_A_S, RACE_RIVAL_B_L_0, RACE_RIVAL_B_L_1, RACE_RIVAL_B_L_2, RACE_RIVAL_B_L_3,
    RACE_RIVAL_B_L_4, RACE_RIVAL_B_L_5, RACE_RIVAL_B_M_0, RACE_RIVAL_B_M_1, RACE_RIVAL_B_S, RACE_PALM_S,
    RACE_PALM_M_0, RACE_PALM_M_1, RACE_PALM_M_2, RACE_PALM_M_3, RACE_PALM_L_0, RACE_PALM_L_1, RACE_PALM_L_2,
    RACE_PALM_L_3, RACE_PALM_L_4, RACE_PALM_L_5, RACE_SIGN_S, RACE_SIGN_M_0, RACE_SIGN_M_1, RACE_SIGN_L_0,
    RACE_SIGN_L_1, RACE_SIGN_L_2, RACE_SIGN_L_3, RACE_BOARD_S, RACE_BOARD_M_0, RACE_BOARD_M_1, RACE_BOARD_L_0,
    RACE_BOARD_L_1, RACE_BOARD_L_2, RACE_BOARD_L_3, RACE_BOARD_L_4, RACE_BOARD_L_5, RACE_SPARK_0, RACE_SPARK_1,
    RACE_SPARK_2, RACE_SPARK_3, RACE_ART_COUNT
};
static const char *const art_race[RACE_ART_COUNT][8] = {
    /* GRASS_A */ {"55555555", "55555555", "55555555", "55555555", "55555555", "55555555", "55555555", "55555555"},
    /* GRASS_B */ {"dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd", "dddddddd"},
    /* RUMBLE_A */ {"22222222", "22222222", "22222222", "22222222", "22222222", "22222222", "22222222", "22222222"},
    /* RUMBLE_B */ {"11111111", "11111111", "11111111", "11111111", "11111111", "11111111", "11111111", "11111111"},
    /* ROAD_A */ {"bbbbbbbb", "bbbbbbbb", "bbbbbbbb", "bbbbbbbb", "bbbbbbbb", "bbbbbbbb", "bbbbbbbb", "bbbbbbbb"},
    /* ROAD_B */ {"cccccccc", "cccccccc", "cccccccc", "cccccccc", "cccccccc", "cccccccc", "cccccccc", "cccccccc"},
    /* LANE_A */ {"bbb11bbb", "bbb11bbb", "bbb11bbb", "bbb11bbb", "bbb11bbb", "bbb11bbb", "bbb11bbb", "bbb11bbb"},
    /* LANE_B */ {"ccc11ccc", "ccc11ccc", "ccc11ccc", "ccc11ccc", "ccc11ccc", "ccc11ccc", "ccc11ccc", "ccc11ccc"},
    /* PLAYER_0 */ {"......00", ".....0ee", "....0eee", "...02222", "..022222", ".0222222", "02222222", "02777222"},
    /* PLAYER_1 */ {"00000000", "eeeeeeee", "eeeeeeee", "22222222", "22222222", "22222222", "22222222", "21111112"},
    /* PLAYER_2 */ {"00......", "ee0.....", "eee0....", "22220...", "222220..", "2222220.", "22222220", "22277720"},
    /* PLAYER_3 */ {"02777222", "02222222", "0bbbbbbb", ".0000000", ".0cc0000", ".0cc0000", ".0cc0000", ".00000.."},
    /* PLAYER_4 */ {"21111112", "22222222", "bbbbbbbb", "00000000", "00000000", "00000000", "00000000", "........"},
    /* PLAYER_5 */ {"22277720", "22222220", "bbbbbbb0", "0000000.", "0000cc0.", "0000cc0.", "0000cc0.", "..00000."},
    /* RIVAL_A_L_0 */ {"......00", ".....0ee", "....0eee", "...07777", "..077777", ".0777777", "07777777", "07222777"},
    /* RIVAL_A_L_1 */ {"00000000", "eeeeeeee", "eeeeeeee", "77777777", "77777777", "77777777", "77777777", "71111117"},
    /* RIVAL_A_L_2 */ {"00......", "ee0.....", "eee0....", "77770...", "777770..", "7777770.", "77777770", "77722270"},
    /* RIVAL_A_L_3 */ {"07222777", "07777777", "0bbbbbbb", ".0000000", ".0cc0000", ".0cc0000", ".0cc0000", ".00000.."},
    /* RIVAL_A_L_4 */ {"71111117", "77777777", "bbbbbbbb", "00000000", "00000000", "00000000", "00000000", "........"},
    /* RIVAL_A_L_5 */ {"77722270", "77777770", "bbbbbbb0", "0000000.", "0000cc0.", "0000cc0.", "0000cc0.", "..00000."},
    /* RIVAL_A_M_0 */ {"....0000", "...0eeee", "..077777", "..072277", "..077777", "..0bbbbb", "..0c0000", "...00000"},
    /* RIVAL_A_M_1 */ {"0000....", "eeee0...", "777770..", "772270..", "777770..", "bbbbb0..", "0000c0..", "00000..."},
    /* RIVAL_A_S */ {"..0000..", ".0eeee0.", "07777770", "07277270", "07777770", "0bbbbbb0", "0c0000c0", ".00..00."},
    /* RIVAL_B_L_0 */ {"......00", ".....0ee", "....0eee", "...03333", "..033333", ".0333333", "03333333", "03222333"},
    /* RIVAL_B_L_1 */ {"00000000", "eeeeeeee", "eeeeeeee", "33333333", "33333333", "33333333", "33333333", "31111113"},
    /* RIVAL_B_L_2 */ {"00......", "ee0.....", "eee0....", "33330...", "333330..", "3333330.", "33333330", "33322230"},
    /* RIVAL_B_L_3 */ {"03222333", "03333333", "0bbbbbbb", ".0000000", ".0cc0000", ".0cc0000", ".0cc0000", ".00000.."},
    /* RIVAL_B_L_4 */ {"31111113", "33333333", "bbbbbbbb", "00000000", "00000000", "00000000", "00000000", "........"},
    /* RIVAL_B_L_5 */ {"33322230", "33333330", "bbbbbbb0", "0000000.", "0000cc0.", "0000cc0.", "0000cc0.", "..00000."},
    /* RIVAL_B_M_0 */ {"....0000", "...0eeee", "..033333", "..032233", "..033333", "..0bbbbb", "..0c0000", "...00000"},
    /* RIVAL_B_M_1 */ {"0000....", "eeee0...", "333330..", "332230..", "333330..", "bbbbb0..", "0000c0..", "00000..."},
    /* RIVAL_B_S */ {"..0000..", ".0eeee0.", "03333330", "03233230", "03333330", "0bbbbbb0", "0c0000c0", ".00..00."},
    /* PALM_S */ {"dd5555dd", "55....55", "...99...", "...98...", "...99...", "...98...", "...99...", "...98..."},
    /* PALM_M_0 */ {"........", "......dd", "....dddd", "..dd.d55", ".d..d5..", "..dd5..9", ".d55...9", "d5.....9"},
    /* PALM_M_1 */ {"........", "dd......", "dddd....", "55d.dd..", "..5d..d.", "8..5dd..", "9...55d.", "8.....5d"},
    /* PALM_M_2 */ {"5......9", ".......9", ".......9", ".......9", ".......9", ".......9", ".......9", ".......9"},
    /* PALM_M_3 */ {"9......5", "8.......", "9.......", "8.......", "9.......", "8.......", "9.......", "8......."},
    /* PALM_L_0 */ {"........", "........", "........", "........", "......dd", "....dddd", "..dd.d55", ".d..d5.."},
    /* PALM_L_1 */ {"........", "........", "........", "........", "dd......", "dddd....", "55d.dd..", "..5d..d."},
    /* PALM_L_2 */ {"..dd5..9", ".d55...9", "d5.....9", "5......9", ".......9", ".......9", ".......9", ".......9"},
    /* PALM_L_3 */ {"9..5dd..", "8...55d.", "9.....5d", "8......5", "9.......", "8.......", "9.......", "8......."},
    /* PALM_L_4 */ {".......9", ".......9", ".......9", ".......9", ".......9", ".......9", ".......9", ".......9"},
    /* PALM_L_5 */ {"9.......", "8.......", "9.......", "8.......", "9.......", "8.......", "9.......", "8......."},
    /* SIGN_S */ {"22222222", "21111112", "20001112", "21111112", "22222222", "...cc...", "...cc...", "...cc..."},
    /* SIGN_M_0 */ {"22222222", "21111111", "20000000", "21111111", "22222222", ".......c", ".......c", ".......c"},
    /* SIGN_M_1 */ {"22222222", "11111112", "11111112", "11111112", "22222222", "c.......", "c.......", "c......."},
    /* SIGN_L_0 */ {"22222222", "21111111", "21111111", "21111111", "21111111", "20000000", "21111111", "21111111"},
    /* SIGN_L_1 */ {"22222222", "11111112", "11111112", "11111112", "11111112", "11111112", "11111112", "11111112"},
    /* SIGN_L_2 */ {"21111111", "22222222", ".......c", ".......c", ".......c", ".......c", ".......c", ".......c"},
    /* SIGN_L_3 */ {"11111112", "22222222", "c.......", "c.......", "c.......", "c.......", "c.......", "c......."},
    /* BOARD_S */ {"00000000", "07277270", "07277270", "07277270", "00000000", "..c..c..", "..c..c..", "..c..c.."},
    /* BOARD_M_0 */ {"00000000", "07277277", "07277277", "07277277", "00000000", "....c...", "....c...", "....c..."},
    /* BOARD_M_1 */ {"00000000", "27727770", "27727770", "27727770", "00000000", "...c....", "...c....", "...c...."},
    /* BOARD_L_0 */ {"00000000", "07277277", "07277277", "07277277", "07277277", "07277277", "07277277", "07277277"},
    /* BOARD_L_1 */ {"00000000", "27727727", "27727727", "27727727", "27727727", "27727727", "27727727", "27727727"},
    /* BOARD_L_2 */ {"00000000", "72772770", "72772770", "72772770", "72772770", "72772770", "72772770", "72772770"},
    /* BOARD_L_3 */ {"07277277", "00000000", "......c.", "......c.", "......c.", "......c.", "......c.", "......c."},
    /* BOARD_L_4 */ {"27727727", "00000000", "........", "........", "........", "........", "........", "........"},
    /* BOARD_L_5 */ {"72772770", "00000000", ".c......", ".c......", ".c......", ".c......", ".c......", ".c......"},
    /* SPARK_0 */ {".8......", "..8.....", "...8....", "....8...", "....8...", ".....8..", "......11", "......17"},
    /* SPARK_1 */ {"..8..7..", "..8.7...", "..8.7...", ".8.7....", ".8.7....", ".877.88.", "11788...", "718....."},
    /* SPARK_2 */ {"......17", "......11", "........", "........", "........", "........", "........", "........"},
    /* SPARK_3 */ {"71......", "118777..", ".7.88.77", "........", "........", "........", "........", "........"}
};
#endif

#endif
