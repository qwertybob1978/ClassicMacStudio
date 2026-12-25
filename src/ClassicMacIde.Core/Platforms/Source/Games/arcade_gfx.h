/* Starfall Guard on the graphics layer: invaders, shields and ground are opaque 8 x 8 tiles patched when the formation
 * steps or a cell is hit (a shadow of the screen avoids redrawing unchanged cells); the cannon, shot, three bombs, the
 * saucer and a burst are sprites. */
#define RETRO_ART_ARCADE
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define ARC_FIELD_TOP 3
#define ARC_FIELD_ROWS 19

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < ARC_ART_COUNT; ++i) art_define(i, art_arcade[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static unsigned char arc_shown[ARC_FIELD_ROWS * 32];

static unsigned char arc_cell_tile(unsigned char col, unsigned char row)
{
    int idx;
    if (row == ARC_GROUND_ROW) return ARC_GROUND;
    idx = arc_invader_at(col, row);
    if (idx >= 0) {
        unsigned char kind = (unsigned char)(idx / ARC_COLS);
        return (unsigned char)((kind == 0 ? ARC_SQUID0 : kind < 3 ? ARC_CRAB0 : ARC_GRUNT0) + arc_anim);
    }
    idx = arc_shield_at(col, row);
    if (idx >= 0 && arc_shield[idx]) return (unsigned char)(ARC_SHIELD1 - arc_shield[idx] + 1);
    return ARC_BLANK;
}

static void arc_draw_field(void)
{
    unsigned char col, row, id;
    unsigned char *shown = arc_shown;
    for (row = ARC_FIELD_TOP; row < ARC_FIELD_TOP + ARC_FIELD_ROWS; ++row) {
        for (col = 0; col < 32; ++col, ++shown) {
            id = arc_cell_tile(col, row);
            if (*shown == id + 1) continue;
            *shown = (unsigned char)(id + 1);
            retro_gfx_tile(col, row, id);
        }
    }
}

static void draw_all(void)
{
    retro_gfx_clear(RETRO_BLACK);
    memset(arc_shown, 0, sizeof arc_shown);
    arc_dirty = 1;
    gfx_line(0, 0, 32, RETRO_YELLOW, "STARFALL GUARD");
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "A D MOVE S STOP SPACE FIRE P R Q");
}

static void draw_frame(int paused)
{
    char text[40];
    unsigned char i;
    if (arc_dirty) { arc_draw_field(); arc_dirty = 0; }
    sprintf(text, "SCORE %06lu LIVES %u WAVE %u", arc_score, (unsigned)arc_lives, (unsigned)arc_wave);
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(0, 22, 32, RETRO_YELLOW, arc_outcome > 0 ? "EARTH IS SAFE! R FOR ANOTHER" :
             arc_outcome < 0 ? "OVERRUN. R TO RETRY" : paused ? "PAUSED" : arc_ready ? "GET READY" : "");
    retro_gfx_sprite(0, arc_cannon_x, ARC_CANNON_Y, arc_outcome < 0 ? 255 : ARC_CANNON);
    retro_gfx_sprite(1, arc_shot_x, arc_shot_y, arc_shot_on ? ARC_SHOT : 255);
    for (i = 0; i < ARC_BOMBS; ++i)
        retro_gfx_sprite((unsigned char)(2 + i), arc_bomb_x[i], arc_bomb_y[i], arc_bomb_on[i] ? (unsigned char)(ARC_BOMB0 + ((arc_frame >> 2) & 1)) : 255);
    retro_gfx_sprite_ex(5, arc_ufo_x, ARC_SAUCER_ROW * 8, arc_ufo_on ? ARC_UFO_L : 255, 2, 1);
    retro_gfx_sprite(6, arc_boom_x, arc_boom_y, arc_boom_time ? ARC_BURST : 255);
    retro_gfx_present();
}
