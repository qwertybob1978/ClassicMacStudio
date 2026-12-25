/* Ember Ledges on the graphics layer: opaque 8 x 8 level tiles drawn once and patched when a gem is taken or the
 * door opens, and four 8 x 8 sprites (the hero and up to three cinders) moved every frame. */
#define RETRO_ART_LEDGE
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define LEDGE_ROW 2
#define LEDGE_Y (LEDGE_ROW * 8)

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < LEDGE_ART_COUNT; ++i) art_define(i, art_ledge[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static unsigned char ledge_shown[LEDGE_W * LEDGE_H];

static unsigned char ledge_tile(unsigned char kind)
{
    switch (kind) {
    case LEDGE_WALL_CELL: return LEDGE_BRICK;
    case LEDGE_LEDGE_CELL: return LEDGE_LEDGE;
    case LEDGE_SPIKE_CELL: return LEDGE_SPIKE;
    case LEDGE_GEM_CELL: return LEDGE_GEM;
    case LEDGE_DOOR_CELL: return ledge_gems ? LEDGE_DOOR_SHUT : LEDGE_DOOR_OPEN;
    default: return LEDGE_AIR;
    }
}

static void draw_level(void)
{
    unsigned char x, y, id;
    for (y = 0; y < LEDGE_H; ++y) {
        for (x = 0; x < LEDGE_W; ++x) {
            id = ledge_tile(ledge_cells[y * LEDGE_W + x]);
            if (ledge_shown[y * LEDGE_W + x] == id + 1) continue;
            ledge_shown[y * LEDGE_W + x] = (unsigned char)(id + 1);
            retro_gfx_tile(x, (unsigned char)(LEDGE_ROW + y), id);
        }
    }
}

static void draw_all(void)
{
    retro_gfx_clear(RETRO_BLACK);
    memset(ledge_shown, 0, sizeof ledge_shown);
    gfx_line(0, 0, 32, RETRO_YELLOW, "EMBER LEDGES");
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "A D WALK S STOP W JUMP P R Q");
}

static void draw_frame(int paused)
{
    char text[40];
    unsigned char i, hero;
    draw_level();
    sprintf(text, "SCORE %06lu LIVES %u GEMS %u L%u", ledge_score, (unsigned)ledge_lives, (unsigned)ledge_gems, (unsigned)(ledge_level + 1));
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(14, 0, 18, RETRO_YELLOW, ledge_outcome > 0 ? "ALL LEVELS DONE! R" : ledge_outcome < 0 ? "OUT OF LIVES. R" :
             paused ? "PAUSED" : ledge_pause ? "GET READY" : ledge_gems ? "" : "THE DOOR IS OPEN");
    if (!ledge_ground) hero = ledge_face > 0 ? LEDGE_HERO_JR : LEDGE_HERO_JL;
    else if (ledge_face > 0) hero = (unsigned char)(LEDGE_HERO_R0 + (ledge_move ? ledge_walk : 0));
    else hero = (unsigned char)(LEDGE_HERO_L0 + (ledge_move ? ledge_walk : 0));
    retro_gfx_sprite(0, ledge_x, (short)(LEDGE_Y + ledge_y), ledge_outcome < 0 ? 255 : hero);
    for (i = 0; i < LEDGE_FOES; ++i)
        retro_gfx_sprite((unsigned char)(1 + i), ledge_foe[i].x, (short)(LEDGE_Y + ledge_foe[i].y),
                         ledge_foe[i].alive ? (unsigned char)(LEDGE_FOE0 + ((ledge_frame >> 3) & 1)) : 255);
    retro_gfx_present();
}
