/* Comet Courier on the graphics layer: the world is a 96 x 24 tile map and the view a 32 x 20 window on it that follows
 * the courier one tile at a time. A shadow of the view means only the cells that changed are drawn. The courier (8 x 16),
 * five shots (three blaster shots, two turret bolts) and up to five enemies are sprites; the status lines are text. */
#define RETRO_ART_COMET
#define RETRO_GFX_LINE_CACHE
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define CMT_SPRITE_SHOTS 1
#define CMT_SPRITE_FOES 6
#define CMT_SHOWN_FOES 5

/* The courier facing left and a crawler facing left are the right-facing tiles mirrored, made at start-up. */
#define CMT_HERO_L0_T CMT_ART_COUNT
#define CMT_CRAWL_L (CMT_ART_COUNT + 8)


static void cmt_define(unsigned char id, const char *const *rows, unsigned char flip)
{
    unsigned char pixels[64], row, column;
    char c;
    for (row = 0; row < 8; ++row) {
        for (column = 0; column < 8; ++column) {
            c = rows[row][flip ? 7 - column : column];
            pixels[row * 8 + column] = c == '.' ? RETRO_TRANSPARENT : (unsigned char)(c <= '9' ? c - '0' : c - 'a' + 10);
        }
    }
    retro_gfx_define_tile(id, pixels);
}

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < CMT_ART_COUNT; ++i) cmt_define(i, art_comet[i], 0);
    for (i = 0; i < 8; ++i) cmt_define((unsigned char)(CMT_HERO_L0_T + i), art_comet[CMT_HERO_R0_T + i], 1);
    cmt_define(CMT_CRAWL_L, art_comet[CMT_CRAWL0], 1);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static unsigned char cmt_shown[CMT_VIEW_W * CMT_VIEW_H];

static unsigned char cmt_tile(unsigned char tx, unsigned char ty)
{
    switch (cmt_cell(tx, ty)) {
    case '#': return cmt_cell(tx, ty - 1) == '#' ? CMT_DIRT : CMT_GRASS;
    case '=': return CMT_PLAT;
    case '^': return CMT_SPIKE;
    case '$': return CMT_GEM;
    case 'K': return CMT_CARD;
    case 'A': return CMT_AMMO;
    case '+': return CMT_HEART;
    case 'S': return CMT_SPRING;
    case 'F': return cmt_is_taken(tx, ty) ? CMT_FLAG1 : CMT_FLAG0;
    case 'L': return CMT_LOCK;
    case 'X': return CMT_EXIT;
    default: return CMT_SKY;
    }
}

static void cmt_draw_map(void)
{
    register unsigned char col, row;
    unsigned char id;
    register unsigned char *shown = cmt_shown;
    for (row = 0; row < CMT_VIEW_H; ++row) {
        for (col = 0; col < CMT_VIEW_W; ++col, ++shown) {
            id = cmt_tile((unsigned char)(cm.cam_x + col), (unsigned char)(cm.cam_y + row));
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

/* Writes v as n decimal digits at p. */
static void cmt_digits(char *p, unsigned v, unsigned char n)
{
    while (n--) {
        p[n] = (char)('0' + v % 10);
        v /= 10;
    }
}

/* One sprite slot from a world position (sx, sy are the pixel position of the view's top-left corner); id 255 hides it. */
static void cmt_sprite(unsigned char slot, short x, short y, unsigned char id, unsigned char h)
{
    retro_gfx_sprite_ex(slot, x, (short)(CMT_TOP * 8 + y), id, 1, h);
}

static void draw_frame(int paused)
{
    char text[33];
    register unsigned char i;
    unsigned char shown, id;
    short cx = (short)(cm.cam_x * 8), cy = (short)(cm.cam_y * 8), x, y;
    register CmtFoe *f;
    if (cm.dirty) { cmt_draw_map(); cm.dirty = 0; }
    memset(text, ' ', 32);
    text[32] = 0;
    cmt_digits(text, cm.score, 5);
    text[6] = 'H';
    text[7] = (char)('0' + cm.hp);
    text[9] = 'L';
    text[10] = (char)('0' + cm.lives);
    text[12] = 'A';
    cmt_digits(text + 13, cm.ammo, 2);
    text[16] = 'G';
    cmt_digits(text + 17, cm.gems, 2);
    text[19] = '/';
    cmt_digits(text + 20, cm.gems_total, 2);
    if (cm.key) memcpy(text + 23, "KEY", 3);
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(14, 0, 18, RETRO_YELLOW, cm.outcome > 0 ? (cm.outcome > 1 ? "PERFECT RUN! R" : "COURIER DONE! R") : cm.outcome < 0 ? "OUT OF LIVES. R" :
             paused ? "PAUSED" : cm.ready ? "GET READY" : "");
    id = (unsigned char)((cm.face > 0 ? CMT_HERO_R0_T : CMT_HERO_L0_T) + (cm.on_ground ? (cm.move ? 2 + ((cm.x >> 3) & 1) * 2 : 0) : 6));
    cmt_sprite(0, (short)(cm.x - cx), (short)(cm.y - cy), cm.outcome >= 0 && (!cm.invuln || (cm.frame & 4)) ? id : 255, 2);
    for (i = 0; i < CMT_SHOTS; ++i)
        cmt_sprite((unsigned char)(CMT_SPRITE_SHOTS + i), (short)(cm.shot[i].x - cx), (short)(cm.shot[i].y - cy),
                   cm.shot[i].life ? (i < CMT_PLAYER_SHOTS ? CMT_SHOT : CMT_BOLT) : 255, 1);
    shown = 0;
    for (i = 0; i < cm.foes && shown < CMT_SHOWN_FOES; ++i) {
        f = &cm.foe[i];
        x = (short)(f->x - cx);
        y = (short)(f->y - cy);
        if (!f->hp || (unsigned short)(x + 8) > 264 || (unsigned short)y > 160) continue;
        id = f->kind == CMT_TURRET ? CMT_TURRET_T : f->kind == CMT_DRONE ? CMT_DRONE0 : f->dir > 0 ? CMT_CRAWL0 : CMT_CRAWL_L;
        cmt_sprite((unsigned char)(CMT_SPRITE_FOES + shown++), x, (short)(y + (f->kind == CMT_DRONE ? (cm.frame >> 3) & 1 : 0)), id, 1);
    }
    while (shown < CMT_SHOWN_FOES) cmt_sprite((unsigned char)(CMT_SPRITE_FOES + shown++), 0, 0, 255, 1);
    retro_gfx_present();
}
