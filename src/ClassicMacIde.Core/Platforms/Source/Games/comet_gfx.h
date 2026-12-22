/* Comet Courier on the graphics layer: the world is a 96 x 24 tile map and the view a 32 x 20 window on it that follows
 * the courier one tile at a time. A shadow of the view means only the cells that changed are drawn. The courier (8 x 16),
 * three blaster shots, up to five enemies and two turret bolts are sprites; the status lines are text. */
#define RETRO_ART_COMET
#define RETRO_GFX_LINE_CACHE
#include "retro_art.h"
#include "retro_gfx_game.h"

#define CMT_SPRITE_SHOTS 1
#define CMT_SPRITE_FOES 4
#define CMT_SPRITE_BOLTS 9
#define CMT_SHOWN_FOES 5

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < CMT_ART_COUNT; ++i) art_define(i, art_comet[i]);
    return 1;
}

static unsigned char cmt_shown[CMT_VIEW_W * CMT_VIEW_H];

static unsigned char cmt_tile(int tx, int ty)
{
    switch (cmt_cell(tx, ty)) {
    case '#': return cmt_cell(tx, ty - 1) == '#' && ty > 0 ? CMT_DIRT : CMT_GRASS;
    case '=': return CMT_PLAT;
    case 'H': return CMT_LADDER;
    case '^': return CMT_SPIKE;
    case '$': return CMT_GEM;
    case 'K': return CMT_CARD;
    case 'A': return CMT_AMMO;
    case '+': return CMT_HEART;
    case 'S': return CMT_SPRING;
    case 'F': return cmt_is_taken(tx, ty) ? CMT_FLAG1 : CMT_FLAG0;
    case 'L': return CMT_LOCK;
    case 'X': return CMT_EXIT;
    default: return (unsigned char)(((tx * 7 + ty * 13) % 29) == 0 ? CMT_STAR : CMT_SKY);
    }
}

static void cmt_draw_map(void)
{
    unsigned char col, row, id;
    unsigned char *shown = cmt_shown;
    for (row = 0; row < CMT_VIEW_H; ++row) {
        for (col = 0; col < CMT_VIEW_W; ++col, ++shown) {
            id = cmt_tile(cm.cam_x + col, cm.cam_y + row);
            if (*shown == id + 1) continue;
            *shown = (unsigned char)(id + 1);
            retro_gfx_tile(col, (unsigned char)(CMT_TOP + row), id);
        }
    }
}

static void draw_all(void)
{
    retro_gfx_clear(RETRO_BLACK);
    memset(cmt_shown, 0, sizeof cmt_shown);
    cm.dirty = 1;
    gfx_line(0, 0, 32, RETRO_YELLOW, "COMET COURIER");
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "AD RUN W JUMP S STOP SPACE FIRE");
}

static unsigned char cmt_hero_tile(void)
{
    unsigned char frame;
    if (cm.climbing) return (unsigned char)(CMT_HERO_C0_T + (((cm.y >> 2) & 1) ? 2 : 0));
    if (!cm.on_ground) frame = 3;
    else frame = (unsigned char)(cm.move ? 1 + ((cm.x >> 3) & 1) : 0);
    return (unsigned char)((cm.face > 0 ? CMT_HERO_R0_T : CMT_HERO_L0_T) + frame * 2);
}

static void draw_frame(int paused)
{
    char text[40];
    unsigned char i, shown;
    short sx, sy;
    if (cm.dirty) { cmt_draw_map(); cm.dirty = 0; }
    sprintf(text, "%06lu H%u L%u A%02u G%02u/%02u%s", cm.score, (unsigned)cm.hp, (unsigned)cm.lives, (unsigned)cm.ammo,
            (unsigned)cm.gems, (unsigned)cm.gems_total, cm.key ? " KEY" : "");
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(14, 0, 18, RETRO_YELLOW, cm.outcome > 0 ? (cm.outcome > 1 ? "PERFECT RUN! R" : "COURIER DONE! R") : cm.outcome < 0 ? "OUT OF LIVES. R" :
             paused ? "PAUSED" : cm.ready ? "GET READY" : "");
    shown = (unsigned char)(cm.outcome >= 0 && (!cm.invuln || (cm.frame & 4)));
    retro_gfx_sprite_ex(0, (short)(cm.x - cm.cam_x * 8), (short)(CMT_TOP * 8 + cm.y - cm.cam_y * 8), shown ? cmt_hero_tile() : 255, 1, 2);
    for (i = 0; i < CMT_SHOTS; ++i) {
        sx = (short)(cm.shot[i].x - cm.cam_x * 8);
        sy = (short)(CMT_TOP * 8 + cm.shot[i].y - cm.cam_y * 8);
        retro_gfx_sprite((unsigned char)(CMT_SPRITE_SHOTS + i), sx, sy, cm.shot[i].on ? CMT_SHOT : 255);
    }
    shown = 0;
    for (i = 0; i < cm.foes && shown < CMT_SHOWN_FOES; ++i) {
        sx = (short)(cm.foe[i].x - cm.cam_x * 8);
        sy = (short)(CMT_TOP * 8 + cm.foe[i].y - cm.cam_y * 8);
        if (!cm.foe[i].alive || sx < -8 || sx > 256 || sy < 8 || sy > 176) continue;
        retro_gfx_sprite((unsigned char)(CMT_SPRITE_FOES + shown), sx, sy,
                         cm.foe[i].kind == CMT_TURRET ? CMT_TURRET_T : (unsigned char)((cm.foe[i].kind == CMT_DRONE ? CMT_DRONE0 : CMT_CRAWL0) + ((cm.frame >> 3) & 1)));
        ++shown;
    }
    while (shown < CMT_SHOWN_FOES) retro_gfx_sprite((unsigned char)(CMT_SPRITE_FOES + shown++), 0, 0, 255);
    for (i = 0; i < CMT_BOLTS; ++i) {
        sx = (short)(cm.bolt[i].x - cm.cam_x * 8);
        sy = (short)(CMT_TOP * 8 + cm.bolt[i].y - cm.cam_y * 8);
        retro_gfx_sprite((unsigned char)(CMT_SPRITE_BOLTS + i), sx, sy, cm.bolt[i].on ? CMT_BOLT : 255);
    }
    retro_gfx_present();
}
