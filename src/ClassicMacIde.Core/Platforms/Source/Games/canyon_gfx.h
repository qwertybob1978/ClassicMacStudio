/* Canyon Strike on the graphics layer: the canyon is a 32 x 20 tile map that scrolls one cell at a time (a shadow of
 * the screen means only the cells that changed are drawn); the ship (16 x 8), two shots, three enemies, two enemy shots
 * and the boss (16 x 16) are sprites. */
#define RETRO_ART_CANYON
#define RETRO_GFX_LINE_CACHE
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < CAN_ART_COUNT; ++i) art_define(i, art_canyon[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static unsigned char can_shown[CAN_ROWS * 32];

static void can_draw_map(void)
{
    unsigned char col, row, id;
    int ceil_rows, ground_rows, world;
    unsigned char *shown = can_shown;
    for (col = 0; col < 32; ++col) {
        world = (int)can_scroll + col;
        ceil_rows = can_ceiling(world);
        ground_rows = can_ground(world);
        for (row = 0; row < CAN_ROWS; ++row) {
            shown = &can_shown[row * 32 + col];
            if (row < ceil_rows - 1) id = CAN_ROCK;
            else if (row == ceil_rows - 1) id = CAN_CEIL_EDGE;
            else if (row > ground_rows) id = CAN_ROCK;
            else if (row == ground_rows) id = CAN_FLOOR_EDGE;
            else id = (unsigned char)(((world * 5 + row * 11) % 23) == 0 ? CAN_STAR : CAN_SKY);
            if (*shown == id + 1) continue;
            *shown = (unsigned char)(id + 1);
            retro_gfx_tile(col, (unsigned char)(CAN_TOP + row), id);
        }
    }
}

static void draw_all(void)
{
    retro_gfx_clear(RETRO_BLACK);
    memset(can_shown, 0, sizeof can_shown);
    can_dirty = 1;
    gfx_line(0, 0, 32, RETRO_YELLOW, "CANYON STRIKE");
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "WASD FLY X STOP SPACE FIRE P R Q");
}

static void draw_frame(int paused)
{
    char text[40];
    unsigned char i, shown_ship;
    if (can_dirty) { can_draw_map(); can_dirty = 0; }
    sprintf(text, "SCORE %06lu LIVES %u", can_score, (unsigned)can_lives);
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(16, 0, 16, RETRO_YELLOW, can_outcome > 0 ? "CANYON CLEARED! R" : can_outcome < 0 ? "SHOT DOWN. R" :
             paused ? "PAUSED" : can_ready ? "GET READY" : can_boss_on ? "BOSS!" : "");
    shown_ship = (unsigned char)(can_outcome >= 0 && (!can_invuln || (can_frame & 4)));
    retro_gfx_sprite_ex(0, can_ship_x, (short)(CAN_TOP * 8 + can_ship_y), shown_ship ? CAN_SHIP_L : 255, 2, 1);
    for (i = 0; i < CAN_SHOTS; ++i)
        retro_gfx_sprite((unsigned char)(1 + i), can_shot_x[i], (short)(CAN_TOP * 8 + can_shot_y[i]), can_shot_on[i] ? CAN_SHOT : 255);
    for (i = 0; i < CAN_ENEMIES; ++i)
        retro_gfx_sprite((unsigned char)(3 + i), can_enemy[i].x, (short)(CAN_TOP * 8 + can_enemy[i].y),
                         can_enemy[i].on ? (can_enemy[i].kind == CAN_KIND_GUNNER ? CAN_GUNNER : (unsigned char)(CAN_DRONE0 + ((can_frame >> 3) & 1))) : 255);
    retro_gfx_sprite_ex(6, can_boss_x, (short)(CAN_TOP * 8 + can_boss_y), can_boss_on ? CAN_BOSS_TL : 255, 2, 2);
    for (i = 0; i < CAN_ESHOTS; ++i)
        retro_gfx_sprite((unsigned char)(7 + i), can_eshot_x[i], (short)(CAN_TOP * 8 + can_eshot_y[i]), can_eshot_on[i] ? CAN_ESHOT : 255);
    retro_gfx_present();
}
