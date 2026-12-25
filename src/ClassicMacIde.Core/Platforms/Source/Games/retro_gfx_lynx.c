/* Graphics backend of the portable game layer for the Atari Lynx (cc65).
 *
 * The games draw on a logical screen of 256 x 192 pixels (32 x 24 tiles). The Lynx shows 160 x 102, so the backend keeps
 * the picture (tile map, text rows, rectangles, sprites) and draws it into the hidden screen on present() with the Suzy
 * sprite engine, which also scales. The Lynx has no tile map hardware and a whole field of tiles takes about ten frames to
 * draw, so each of the two screen buffers remembers what is out of date in it: only changed cells and the places where
 * sprites stood are drawn again. A moved camera, a changed rectangle or a new screen draws everything. How the logical screen maps onto the LCD is the game's view (lynx_view.h):
 *
 *   LYNX_ZOOM       8.8 fixed point scale of tiles, sprites and rectangles (256 = 1:1, 160 = 5 pixels per tile).
 *   LYNX_CAMERA     1 = a window on the field LYNX_X0..LYNX_X1 x LYNX_Y0..LYNX_Y1 (logical pixels) below a one-line HUD;
 *                   it follows sprite slot 0 when LYNX_FOLLOW is 1.
 *                   0 = every logical text row has its own screen line (lynx_row_y, 255 = not shown).
 *   lynx_hud        text rows shown as fixed lines: the row, the first column taken from it and the screen line.
 *
 * Text uses a 3 x 5 font in 4 x 6 cells. A screen that holds only text (menus, pay tables) is laid out as a page: the
 * rows that are not empty, one below the other, up to 17 of them.
 *
 * Colours: the 16 logical colours are 16 of the Lynx' 4096 (lynx_palette.h, made from lynx.cmspal in the Palette editor).
 * Pen 4 is kept black so that black is opaque inside sprites; logical purple therefore shares the pen of pink. */
#include <string.h>
#include <lynx.h>
#include <tgi.h>
#include <6502.h>
#include <time.h>
#include "retro_gfx.h"
#include "lynx_view.h"
#include "lynx_palette.h"

/* The backend does not recurse, so its locals can live at fixed addresses: much faster on the 6502. */
#pragma static-locals (on)

#ifndef RETRO_LYNX_MAX_TILES
#define RETRO_LYNX_MAX_TILES 128
#endif
#ifndef RETRO_LYNX_KEY_LEFT
#define RETRO_LYNX_KEY_LEFT 'a'
#endif
#ifndef RETRO_LYNX_KEY_RIGHT
#define RETRO_LYNX_KEY_RIGHT 'd'
#endif
#ifndef RETRO_LYNX_KEY_UP
#define RETRO_LYNX_KEY_UP 'w'
#endif
#ifndef RETRO_LYNX_KEY_DOWN
#define RETRO_LYNX_KEY_DOWN 's'
#endif
#ifndef RETRO_LYNX_KEY_A
#define RETRO_LYNX_KEY_A ' '
#endif
#ifndef RETRO_LYNX_KEY_B
#define RETRO_LYNX_KEY_B 'e'
#endif
#ifndef RETRO_LYNX_KEY_OPTION1
#define RETRO_LYNX_KEY_OPTION1 'p'
#endif
#ifndef RETRO_LYNX_KEY_OPTION2
#define RETRO_LYNX_KEY_OPTION2 'r'
#endif
#ifndef RETRO_LYNX_KEY_PAUSE
#define RETRO_LYNX_KEY_PAUSE 'p'
#endif
#ifndef RETRO_LYNX_KEY_STOP
#define RETRO_LYNX_KEY_STOP 0 /* sent when the direction pad is released */
#endif

#define TILE_BYTES 49 /* eight rows of offset, four data bytes and a pad byte, then the end mark */
#define CELLS (RETRO_GFX_COLS * RETRO_GFX_ROWS)
#define RECTS 32
#define BLACK_PEN 4

static unsigned char tiles[RETRO_LYNX_MAX_TILES][TILE_BYTES];
static unsigned char blank_tile[RETRO_LYNX_MAX_TILES]; /* 1 = nothing but black and transparent */
static unsigned char solid_tile[RETRO_LYNX_MAX_TILES]; /* 1 = no transparent pixel: hides what is under it */
static unsigned char map[CELLS];                       /* tile id + 1, 0 = empty */
static unsigned char chars[CELLS];                     /* 0 = no character */
static unsigned char inks[CELLS];                      /* logical colour of the character */
static unsigned char used[RETRO_GFX_ROWS];             /* characters in the row */
static unsigned char pictures;                         /* tiles or rectangles since the last clear */
static unsigned char dirty = 1;

typedef struct LynxRect { short x, y, w, h; unsigned char color; } LynxRect;
static LynxRect rects[RECTS];
static unsigned char rect_count;

typedef struct LynxSprite { short x, y; unsigned char id, w, h; } LynxSprite;
static LynxSprite sprites[RETRO_GFX_MAX_SPRITES];

/* What each of the two screen buffers still has to redraw. */
typedef struct LynxBox { short x, y; unsigned char w, h; } LynxBox;
static unsigned char stale[2][CELLS / 8];                  /* one bit per cell */
static unsigned char full[2] = {1, 1};                     /* 1 = draw the whole screen */
static unsigned char back;                                 /* the buffer that is drawn next */
static LynxBox drawn[2][RETRO_GFX_MAX_SPRITES];            /* where the sprites are in each buffer */
static unsigned char hud_drawn[2];                         /* HUD lines with text, one bit each */
static short seen_x[2], seen_y[2];                         /* the camera of each buffer */
static const unsigned char bits[8] = {1, 2, 4, 8, 16, 32, 64, 128};
static short column_x[RETRO_GFX_COLS];
static struct { short x0, y0, x1, y1; } shapes[RECTS];     /* the rectangles on the screen, for this draw */

#define CELL_SIZE ((8 * LYNX_ZOOM) >> 8) /* 4, 5, 6 or 8 pixels */

static SCB_REHV_PAL scb;
static unsigned char dot[4] = {3, 0x80, 0, 0};
static short camera_x = LYNX_X0;
static short camera_y;
static short row_y[RETRO_GFX_ROWS];

/* Logical colour to pen: black is the opaque pen 4, purple shares pink's. */
static const unsigned char pens[16] = {BLACK_PEN, 1, 2, 3, 10, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15};

/* 3 x 5 glyphs for ASCII 32..95, one byte per row, bit 2 = left pixel. */
static const unsigned char glyphs[64][5] = {
    {0,0,0,0,0}, {2,2,2,0,2}, {5,5,0,0,0}, {5,7,5,7,5}, {3,6,2,3,6}, {5,1,2,4,5}, {2,5,2,5,3}, {2,2,0,0,0},
    {1,2,2,2,1}, {4,2,2,2,4}, {5,2,7,2,5}, {0,2,7,2,0}, {0,0,0,2,4}, {0,0,7,0,0}, {0,0,0,0,2}, {1,1,2,4,4},
    {7,5,5,5,7}, {2,6,2,2,7}, {7,1,7,4,7}, {7,1,3,1,7}, {5,5,7,1,1}, {7,4,7,1,7}, {7,4,7,5,7}, {7,1,1,2,2},
    {7,5,7,5,7}, {7,5,7,1,7}, {0,2,0,2,0}, {0,2,0,2,4}, {1,2,4,2,1}, {0,7,0,7,0}, {4,2,1,2,4}, {7,1,3,0,2},
    {7,5,7,4,7}, {2,5,7,5,5}, {6,5,6,5,6}, {3,4,4,4,3}, {6,5,5,5,6}, {7,4,6,4,7}, {7,4,6,4,4}, {3,4,5,5,3},
    {5,5,7,5,5}, {7,2,2,2,7}, {1,1,1,5,2}, {5,5,6,5,5}, {4,4,4,4,7}, {5,7,7,5,5}, {6,5,5,5,5}, {2,5,5,5,2},
    {6,5,6,4,4}, {2,5,5,6,3}, {6,5,6,5,5}, {3,4,2,1,6}, {7,2,2,2,2}, {5,5,5,5,7}, {5,5,5,5,2}, {5,5,7,7,5},
    {5,5,2,5,5}, {5,5,2,2,2}, {7,1,2,4,7}, {3,2,2,2,3}, {4,4,2,1,1}, {6,2,2,2,6}, {2,5,0,0,0}, {0,0,0,0,7}
};
static unsigned char font[64][19]; /* the glyphs as 1-bit sprites */

static void build_font(void)
{
    unsigned char i, row, *out;
    for (i = 0; i < 64; ++i) {
        out = font[i];
        for (row = 0; row < 5; ++row) {
            *out++ = 3;
            *out++ = (unsigned char)(glyphs[i][row] << 5);
            *out++ = 0;
        }
        *out = 0;
    }
}

static void set_palette(void)
{
    unsigned char i;
    for (i = 0; i < 16; ++i) {
        MIKEY.palette[pens[i]] = lynx_game_green[i];
        MIKEY.palette[16 + pens[i]] = lynx_game_bluered[i];
    }
    MIKEY.palette[0] = lynx_game_green[0];
    MIKEY.palette[16] = lynx_game_bluered[0];
}

/* ---- drawing primitives --------------------------------------------------------------------------------------------- */

static void identity_pens(void)
{
    scb.penpal[0] = 0x01; scb.penpal[1] = 0x23; scb.penpal[2] = 0x45; scb.penpal[3] = 0x67;
    scb.penpal[4] = 0x89; scb.penpal[5] = 0xAB; scb.penpal[6] = 0xCD; scb.penpal[7] = 0xEF;
}

static void box(short x, short y, unsigned short w, unsigned short h, unsigned char pen)
{
    scb.sprctl0 = BPP_1 | TYPE_NORMAL;
    scb.penpal[0] = pen;
    scb.data = dot;
    scb.hpos = x;
    scb.vpos = y;
    scb.hsize = w << 8;
    scb.vsize = h << 8;
    tgi_sprite(&scb);
}

static void glyph(short x, short y, unsigned char code, unsigned char pen)
{
    if (code >= 'a' && code <= 'z') code -= 32;
    if (code <= 32 || code > 95) return;
    scb.sprctl0 = BPP_1 | TYPE_NORMAL;
    scb.penpal[0] = pen;
    scb.data = font[code - 32];
    scb.hpos = x;
    scb.vpos = y;
    scb.hsize = 0x100;
    scb.vsize = 0x100;
    tgi_sprite(&scb);
}

static void redraw_all(void) { full[0] = full[1] = 1; dirty = 1; }

static void mark(unsigned short at)
{
    unsigned char bit = bits[at & 7];
    stale[0][at >> 3] |= bit;
    stale[1][at >> 3] |= bit;
    dirty = 1;
}

/* The scaled, four-colour-bit mode the tiles are drawn in (box() and glyph() change it). */
static void tile_mode(void)
{
    scb.sprctl0 = BPP_4 | TYPE_NORMAL;
    scb.penpal[0] = 0x01;
    scb.hsize = LYNX_ZOOM;
    scb.vsize = LYNX_ZOOM;
}

static void picture(short x, short y, unsigned char id)
{
    scb.data = tiles[id];
    scb.hpos = x;
    scb.vpos = y;
    tgi_sprite(&scb);
}

/* ---- the view ------------------------------------------------------------------------------------------------------- */

static short scaled(short value)
{
#if LYNX_ZOOM == 256
    return value;
#elif LYNX_ZOOM == 192
    return (short)((value * 3) >> 2);
#elif LYNX_ZOOM == 160
    return (short)((value * 5) >> 3);
#else
    return (short)(value >> 1);
#endif
}

static short screen_x(short x) { return (short)(scaled((short)(x - camera_x)) + LYNX_OFFX); }

static short screen_y(short y)
{
    unsigned char row;
    if (y < 0) return (short)(row_y[0] + scaled(y));
    row = (unsigned char)(y >> 3);
    if (row >= RETRO_GFX_ROWS) return (short)(row_y[RETRO_GFX_ROWS - 1] + scaled((short)(y - (RETRO_GFX_ROWS - 1) * 8)));
    return (short)(row_y[row] + scaled((short)(y & 7)));
}

static void place_camera(void)
{
    unsigned char row;
#if LYNX_CAMERA
    short want_x = LYNX_X0, want_y = LYNX_Y0;
    short view_w = (short)LYNX_VIEW_W, view_h = (short)LYNX_VIEW_H; /* logical pixels that fit on the LCD */
#if LYNX_FOLLOW
    if (sprites[0].id != 255) {
        want_x = (short)(sprites[0].x + 4 - view_w / 2);
        want_y = (short)(sprites[0].y + 4 - view_h / 2);
    } else {
        want_x = camera_x;
        want_y = camera_y;
    }
#endif
    if (want_x > LYNX_X1 - view_w) want_x = (short)(LYNX_X1 - view_w);
    if (want_x < LYNX_X0) want_x = LYNX_X0;
    if (want_y > LYNX_Y1 - view_h) want_y = (short)(LYNX_Y1 - view_h);
    if (want_y < LYNX_Y0) want_y = LYNX_Y0;
    camera_x = want_x;
    camera_y = want_y;
    for (row = 0; row < RETRO_GFX_ROWS; ++row) row_y[row] = (short)(scaled((short)(row * 8 - camera_y)) + LYNX_AREA_TOP);
#else
    for (row = 0; row < RETRO_GFX_ROWS; ++row) row_y[row] = lynx_row_y[row];
#endif
}

static unsigned char row_shown(unsigned char row)
{
#if LYNX_CAMERA
#if LYNX_Y0
    if (row < (LYNX_Y0 >> 3)) return 0;
#endif
    return (unsigned char)(row < (LYNX_Y1 >> 3));
#else
    return (unsigned char)(lynx_row_y[row] != 255);
#endif
}

/* Where the rectangles are on the screen. Scaling is slow on the 6502, so it is done once per draw, not per cell. */
static void place_rects(void)
{
    unsigned char i;
    LynxRect *rect = rects;
    for (i = 0; i < rect_count; ++i, ++rect) {
        shapes[i].x0 = screen_x(rect->x);
        shapes[i].x1 = screen_x((short)(rect->x + rect->w));
        shapes[i].y0 = screen_y(rect->y);
        shapes[i].y1 = (short)(screen_y((short)(rect->y + rect->h - 1)) + 1);
    }
}

/* The parts of the rectangles that lie inside an area of the screen. */
static void draw_rects(short x0, short y0, short x1, short y1)
{
    unsigned char i;
    short x, y, right, bottom;
    for (i = 0; i < rect_count; ++i) {
        if (shapes[i].y0 >= y1 || shapes[i].y1 <= y0 || shapes[i].x0 >= x1 || shapes[i].x1 <= x0) continue;
        x = shapes[i].x0 < x0 ? x0 : shapes[i].x0;
        y = shapes[i].y0 < y0 ? y0 : shapes[i].y0;
        right = shapes[i].x1 > x1 ? x1 : shapes[i].x1;
        bottom = shapes[i].y1 > y1 ? y1 : shapes[i].y1;
        if (right > x && bottom > y) box(x, y, (unsigned short)(right - x), (unsigned short)(bottom - y), pens[rects[i].color]);
    }
}

static void draw_cells(void)
{
    unsigned char row, col, id;
    unsigned char *cell;
    short x, y;

    tile_mode();
    identity_pens();
    for (row = 0; row < RETRO_GFX_ROWS; ++row) {
        if (!row_shown(row)) continue;
        y = row_y[row];
        if (y <= -8 || y >= 102) continue;
        cell = map + (unsigned short)row * RETRO_GFX_COLS;
        for (col = 0; col < RETRO_GFX_COLS; ++col, ++cell) {
            if (!*cell) continue;
            id = (unsigned char)(*cell - 1);
            x = column_x[col];
            if (blank_tile[id] || x <= -8 || x >= 160) continue;
            picture(x, y, id);
        }
    }
}

/* Takes a sprite out of the hidden buffer: black, the rectangles under it, and its cells marked for drawing. */
static void repair(const LynxBox *area)
{
    unsigned char row, col;
    unsigned short at;
    short x1 = (short)(area->x + area->w), y1 = (short)(area->y + area->h), y;
    box(area->x, area->y, area->w, area->h, BLACK_PEN);
    draw_rects(area->x, area->y, x1, y1);
    for (row = 0; row < RETRO_GFX_ROWS; ++row) {
        if (!row_shown(row)) continue;
        y = row_y[row];
        if (y >= y1 || y + CELL_SIZE <= area->y) continue;
        at = (unsigned short)row * RETRO_GFX_COLS;
        for (col = 0; col < RETRO_GFX_COLS; ++col, ++at)
            if (column_x[col] < x1 && column_x[col] + CELL_SIZE > area->x) stale[back][at >> 3] |= bits[at & 7];
    }
}

static void draw_stale_cells(void)
{
    unsigned char group, bit, changed, row, col, id;
    unsigned short at;
    short x, y;
    for (group = 0; group < CELLS / 8; ++group) {
        changed = stale[back][group];
        if (!changed) continue;
        stale[back][group] = 0;
        for (bit = 0; bit < 8; ++bit) {
            if (!(changed & bits[bit])) continue;
            at = (unsigned short)group * 8 + bit;
            row = (unsigned char)(at / RETRO_GFX_COLS);
            col = (unsigned char)(at & (RETRO_GFX_COLS - 1));
            if (!row_shown(row)) continue;
            x = column_x[col];
            y = row_y[row];
            if (x <= -8 || x >= 160 || y <= -8 || y >= 102) continue;
            id = map[at];
            if (!id || !solid_tile[(unsigned char)(id - 1)]) {
                box(x, y, CELL_SIZE, CELL_SIZE, BLACK_PEN);
                if (rect_count) draw_rects(x, y, (short)(x + CELL_SIZE), (short)(y + CELL_SIZE));
                if (id && blank_tile[(unsigned char)(id - 1)]) id = 0;
            }
            if (id) {
                tile_mode();
                identity_pens();
                picture(x, y, (unsigned char)(id - 1));
            }
        }
    }
}

static void draw_sprites(void)
{
    unsigned char i, id, part, col, w, h;
    short x, y, left, top;
    LynxSprite *sprite = sprites;
    LynxBox *area = drawn[back];

    tile_mode();
    identity_pens();
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i, ++sprite, ++area) {
        area->w = 0;
        id = sprite->id;
        if (id == 255) continue;
        x = screen_x(sprite->x);
        y = screen_y(sprite->y);
        w = sprite->w;
        h = sprite->h;
        if (x >= 160 || y >= 102 || x + w * CELL_SIZE <= 0 || y + h * CELL_SIZE <= 0) continue;
        area->x = x;
        area->y = y;
        area->w = (unsigned char)(w * CELL_SIZE);
        area->h = (unsigned char)(h * CELL_SIZE);
        for (part = 0; part < h; ++part) {
            top = (short)(y + scaled((short)(part * 8)));
            for (col = 0; col < w; ++col, ++id) {
                left = (short)(x + scaled((short)(col * 8)));
                if (id < RETRO_LYNX_MAX_TILES && left > -8 && left < 160 && top > -8 && top < 102) picture(left, top, id);
            }
        }
    }
}

/* Brings the hidden buffer up to date: everything, or only what changed since it was last drawn. */
static void draw_field(void)
{
    unsigned char col, i;

    for (col = 0; col < RETRO_GFX_COLS; ++col) column_x[col] = screen_x((short)(col * 8));
    place_rects();
    if (full[back]) {
        box(0, 0, 160, 102, BLACK_PEN);
        draw_rects(0, 0, 160, 102);
        draw_cells();
        memset(stale[back], 0, sizeof stale[back]);
        full[back] = 0;
    } else {
        for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i)
            if (drawn[back][i].w) repair(&drawn[back][i]);
        draw_stale_cells();
    }
    draw_sprites();
}

/* ---- text ----------------------------------------------------------------------------------------------------------- */

/* The row's characters from column first, on the 4 pixel grid that centres the 32 columns. */
static void text_line(unsigned char row, unsigned char first, short y)
{
    unsigned char col;
    unsigned short at = (unsigned short)row * RETRO_GFX_COLS + first;
    short x = (short)(16 + first * 4);
#if LYNX_CAMERA
    if (first) x = (short)(16); /* a message that shares its row with the title is shown from the left */
#endif
    for (col = first; col < RETRO_GFX_COLS; ++col, ++at, x += 4) {
        if (chars[at]) glyph(x, y, chars[at], pens[inks[at] & 15]);
    }
}

static unsigned char has_text(unsigned char row, unsigned char first)
{
    unsigned char col;
    unsigned char *c = chars + (unsigned short)row * RETRO_GFX_COLS + first;
    if (!used[row]) return 0;
    for (col = first; col < RETRO_GFX_COLS; ++col, ++c) if (*c && *c != ' ') return 1;
    return 0;
}

static void draw_text(void)
{
    unsigned char i, row, count = 0, gaps = 0, last = 255;
#if !LYNX_CAMERA
    unsigned char col;
    unsigned short at;
    short x;
#endif
    short y;

    if (!pictures) {
        /* A page of text: the rows that say something, one below the other. */
        for (row = 0; row < RETRO_GFX_ROWS; ++row) {
            if (!has_text(row, 0)) continue;
            if (last != 255 && row > last + 1) ++gaps;
            last = row;
            ++count;
        }
        if ((short)(count * 6 + gaps * 3) > 102) gaps = 0;
        y = 0;
        last = 255;
        for (row = 0; row < RETRO_GFX_ROWS && y <= 96; ++row) {
            if (!has_text(row, 0)) continue;
            if (gaps && last != 255 && row > last + 1) y += 3;
            last = row;
            text_line(row, 0, y);
            y += 6;
        }
        return;
    }

#if !LYNX_CAMERA
    /* Labels inside the picture (card ranks, arrows) start at their scaled position. */
    for (row = 0; row < RETRO_GFX_ROWS; ++row) {
        if (!used[row] || lynx_row_y[row] == 255 || !(LYNX_LABEL_ROWS & (1UL << row))) continue;
        at = (unsigned short)row * RETRO_GFX_COLS;
        x = 0;
        for (col = 0; col < RETRO_GFX_COLS; ++col, ++at) {
            if (!chars[at] || chars[at] == ' ') { x = 0; continue; }
            if (!x) x = screen_x((short)(col * 8));
            glyph(x, lynx_row_y[row], chars[at], pens[inks[at] & 15]);
            x += 4;
        }
    }
#endif
    for (i = 0; i < sizeof lynx_hud / sizeof lynx_hud[0]; ++i) {
        row = lynx_hud[i].row;
        if (!has_text(row, lynx_hud[i].column)) continue;
        box(0, lynx_hud[i].y, 160, 6, BLACK_PEN);
        text_line(row, lynx_hud[i].column, lynx_hud[i].y);
    }
}

/* A HUD line that lost its text leaves the field to be drawn where it was. */
static unsigned char hud_lines(void)
{
    unsigned char i, lines = 0;
    for (i = 0; i < sizeof lynx_hud / sizeof lynx_hud[0]; ++i)
        if (has_text(lynx_hud[i].row, lynx_hud[i].column)) lines |= bits[i & 7];
    return lines;
}

static void render(void)
{
    while (tgi_busy()) {}
    scb.sprctl1 = LITERAL | REHV;
    scb.sprcoll = 0x20; /* no collision */
    scb.next = 0;
    if (pictures) {
        unsigned char lines = hud_lines();
        place_camera();
        if (camera_x != seen_x[back] || camera_y != seen_y[back] || (hud_drawn[back] & ~lines)) full[back] = 1;
        seen_x[back] = camera_x;
        seen_y[back] = camera_y;
        hud_drawn[back] = lines;
        draw_field();
    } else {
        box(0, 0, 160, 102, BLACK_PEN); /* tgi_clear() would use TGI's own background colour */
        full[back] = 1;
    }
    draw_text();
    tgi_updatedisplay();
    back ^= 1;
    dirty = 0;
}

/* ---- the API of retro_gfx.h ----------------------------------------------------------------------------------------- */

int retro_gfx_open(const char *title)
{
    unsigned char i;
    (void)title;
    tgi_install(tgi_static_stddrv);
    tgi_init();
    CLI();
    tgi_setcollisiondetection(0);
    tgi_setframerate(60);
    set_palette();
    build_font();
    MIKEY.mstereo = 0;
    for (i = 0; i < 4; ++i) rects[i].w = 0;
    retro_gfx_clear(RETRO_BLACK);
    return 0;
}

void retro_gfx_close(void)
{
    render();
    MIKEY.channel_a.volume = 0;
    MIKEY.channel_b.volume = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    memset(info, 0, sizeof *info);
    info->native_width = 160;
    info->native_height = 102;
    info->colors = 16;
    info->scale = 1;
    info->hardware_sprites = 1;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char row, x, colour, high, blank = 1, solid = 1;
    unsigned char *out;
    const unsigned char *in = pixels;
    if (id >= RETRO_LYNX_MAX_TILES) return;
    out = tiles[id];
    for (row = 0; row < 8; ++row) {
        *out++ = 6;
        for (x = 0; x < 4; ++x) {
            colour = *in++;
            if (colour == RETRO_TRANSPARENT) solid = 0;
            else if (colour & 15) blank = 0;
            high = colour == RETRO_TRANSPARENT ? 0 : pens[colour & 15];
            colour = *in++;
            if (colour == RETRO_TRANSPARENT) solid = 0;
            else if (colour & 15) blank = 0;
            *out++ = (unsigned char)((high << 4) | (colour == RETRO_TRANSPARENT ? 0 : pens[colour & 15]));
        }
        *out++ = 0;
    }
    *out = 0;
    blank_tile[id] = blank;
    solid_tile[id] = solid;
    redraw_all();
}

static void clear_cells(void)
{
    memset(map, 0, sizeof map);
    memset(chars, 0, sizeof chars);
    memset(used, 0, sizeof used);
}

void retro_gfx_clear(unsigned char color)
{
    unsigned char i;
    clear_cells();
    rect_count = 0;
    pictures = 0;
    redraw_all();
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
    if (color) retro_gfx_fill(0, 0, RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, color);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    unsigned short at;
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS || id >= RETRO_LYNX_MAX_TILES) return;
    at = (unsigned short)row * RETRO_GFX_COLS + col;
    pictures = 1;
    if (map[at] == (unsigned char)(id + 1) && !chars[at]) return; /* the games send their whole field every tick */
    map[at] = (unsigned char)(id + 1);
    chars[at] = 0;
    mark(at);
}

/* Adds or replaces a rectangle; the list holds what stays visible until the next clear. */
static void remember(short x, short y, short w, short h, unsigned char color)
{
    unsigned char i;
    LynxRect *rect = rects;
    for (i = 0; i < rect_count; ++i, ++rect)
        if (rect->x == x && rect->y == y && rect->w == w && rect->h == h) break;
    if (i == RECTS) return;
    pictures = 1;
    if (i == rect_count) ++rect_count;
    else if (rect->color == color) return;
    rect->x = x;
    rect->y = y;
    rect->w = w;
    rect->h = h;
    rect->color = color;
    redraw_all();
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    unsigned char i, kept = 0;
    short row, col, col0, col1, row0, row1;
    unsigned short at;
    LynxRect *rect;
    /* What the rectangle covers is gone: whole cells inside it and older rectangles inside it. */
    col0 = (short)((x + 3) >> 3);
    col1 = (short)((x + w + 3) >> 3);
    row0 = (short)((y + 3) >> 3);
    row1 = (short)((y + h + 3) >> 3);
    if (col0 < 0) col0 = 0;
    if (row0 < 0) row0 = 0;
    if (col1 > RETRO_GFX_COLS) col1 = RETRO_GFX_COLS;
    if (row1 > RETRO_GFX_ROWS) row1 = RETRO_GFX_ROWS;
    for (row = row0; row < row1; ++row) {
        at = (unsigned short)row * RETRO_GFX_COLS + col0;
        for (col = col0; col < col1; ++col, ++at) {
            if (!map[at] && !chars[at]) continue;
            map[at] = 0;
            chars[at] = 0;
            mark(at);
        }
    }
    for (i = 0; i < rect_count; ++i) {
        rect = &rects[i];
        if (rect->x >= x && rect->y >= y && rect->x + rect->w <= x + w && rect->y + rect->h <= y + h
            && !(color && rect->x == x && rect->y == y && rect->w == w && rect->h == h)) {
            redraw_all();
            continue;
        }
        if (kept != i) rects[kept] = *rect;
        ++kept;
    }
    rect_count = kept;
    if (color) remember(x, y, w, h, color & 15);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    /* Two logical pixels thick, so that no side disappears when the view is scaled down. */
    remember(x, y, w, 2, color & 15);
    remember(x, (short)(y + h - 2), w, 2, color & 15);
    remember(x, y, 2, h, color & 15);
    remember((short)(x + w - 2), y, 2, h, color & 15);
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    /* Level and upright lines only; the games draw no others on this backend. */
    if (y1 == y2) remember(x1, y1, (short)(x2 - x1 + 1), 2, color & 15);
    else if (x1 == x2) remember(x1, y1, 2, (short)(y2 - y1 + 1), color & 15);
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned short at;
    unsigned char c;
    if (row >= RETRO_GFX_ROWS) return;
    at = (unsigned short)row * RETRO_GFX_COLS + col;
    for (; col < RETRO_GFX_COLS && *text; ++col, ++at, ++text) {
        c = (unsigned char)*text;
        if (map[at]) {
            map[at] = 0;
            mark(at);
        }
        if (chars[at] == c && inks[at] == color) continue;
        chars[at] = c;
        inks[at] = color;
        used[row] = 1;
        dirty = 1;
#if !LYNX_CAMERA
        if (LYNX_LABEL_ROWS & (1UL << row)) redraw_all(); /* labels have no background of their own */
#endif
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w_tiles, unsigned char h_tiles)
{
    LynxSprite *sprite;
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    sprite = &sprites[slot];
    if (sprite->id == id && (id == 255 || (sprite->x == x && sprite->y == y && sprite->w == w_tiles && sprite->h == h_tiles))) return;
    sprite->x = x;
    sprite->y = y;
    sprite->id = id;
    sprite->w = w_tiles;
    sprite->h = h_tiles;
    dirty = 1;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

/* ---- the controls ---------------------------------------------------------------------------------------------------- */

static unsigned char pad_before;
static unsigned char pause_before;
static unsigned char held_frames;
static unsigned char events[8], event_count;
static clock_t pad_clock;

static void push_key(unsigned char key)
{
    if (key && event_count < sizeof events) events[event_count++] = key;
}

/* The pad as key events: the game reads the same characters as on a keyboard. */
static void read_pad(void)
{
    unsigned char pad = SUZY.joystick, pause = (unsigned char)(SUZY.switches & BUTTON_PAUSE);
    unsigned char pressed = (unsigned char)(pad & ~pad_before), released = (unsigned char)(pad_before & ~pad);
    unsigned char directions = JOYPAD_UP | JOYPAD_DOWN | JOYPAD_LEFT | JOYPAD_RIGHT;
    clock_t now = clock();
    pad_before = pad;
    /* A direction that stays down repeats, as a held key does on a keyboard: after a third of a second, then every tenth. */
    if (!(pad & directions) || (pressed & directions)) { held_frames = 0; pad_clock = now; }
    else {
        if ((unsigned char)(now - pad_clock) >= (held_frames ? 6 : 20)) {
            held_frames = 1;
            pad_clock = now;
            pressed |= (unsigned char)(pad & directions);
        }
    }
    if (released & directions) {
        /* A direction that is still held takes over; with none left the game is told to stop. */
        if (pad & JOYPAD_LEFT) push_key(RETRO_LYNX_KEY_LEFT);
        else if (pad & JOYPAD_RIGHT) push_key(RETRO_LYNX_KEY_RIGHT);
        else if (pad & JOYPAD_UP) push_key(RETRO_LYNX_KEY_UP);
        else if (pad & JOYPAD_DOWN) push_key(RETRO_LYNX_KEY_DOWN);
        else push_key(RETRO_LYNX_KEY_STOP);
    }
    if (pressed & JOYPAD_LEFT) push_key(RETRO_LYNX_KEY_LEFT);
    if (pressed & JOYPAD_RIGHT) push_key(RETRO_LYNX_KEY_RIGHT);
    if (pressed & JOYPAD_UP) push_key(RETRO_LYNX_KEY_UP);
    if (pressed & JOYPAD_DOWN) push_key(RETRO_LYNX_KEY_DOWN);
    if (pressed & BUTTON_OUTER) push_key(RETRO_LYNX_KEY_A);
    if (pressed & BUTTON_INNER) push_key(RETRO_LYNX_KEY_B);
    if (pressed & BUTTON_OPTION1) push_key(RETRO_LYNX_KEY_OPTION1);
    if (pressed & BUTTON_OPTION2) push_key(RETRO_LYNX_KEY_OPTION2);
    if (pause && !pause_before) push_key(RETRO_LYNX_KEY_PAUSE);
    pause_before = pause;
}

void retro_gfx_present(void)
{
    static clock_t shown;
    if (dirty) render();
    else while (clock() == shown) {} /* nothing moved: keep the pace of one frame */
    shown = clock();
    read_pad();
}

int retro_gfx_poll_key(void)
{
    unsigned char key, i;
    if (!event_count) {
        if (dirty) render(); /* a loop that only polls still has to show what it drew */
        read_pad();
    }
    if (!event_count) return 0;
    key = events[0];
    --event_count;
    for (i = 0; i < event_count; ++i) events[i] = events[i + 1];
    return key;
}

int retro_gfx_input_key(void)
{
    return retro_gfx_poll_key();
}

/* ---- sound: two of Mikey's four channels. Voice 0 (channel A) is the tune, voice 1 (channel B) the effects. -------- */

#ifndef RETRO_NO_SOUND
/* Half periods in microseconds of MIDI notes 36..47 (C2..B2); each octave up halves them. */
static const unsigned int periods[12] = {7645, 7215, 6810, 6428, 6067, 5727, 5405, 5102, 4816, 4545, 4290, 4050};
#endif

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
#ifdef RETRO_NO_SOUND
    (void)voice; (void)note; (void)noise;
#else
    _mikey_audio *channel = (voice & 1) ? &MIKEY.channel_b : &MIKEY.channel_a;
    unsigned char octave = 0, clock_select = 0;
    unsigned int half;
    channel->control = 0;
    if (!note) { channel->volume = 0; return; }
    while (note < 36) note += 12;
    note -= 36;
    while (note >= 12) { note -= 12; ++octave; }
    half = periods[note] >> octave;
    while (half > 256) { half >>= 1; ++clock_select; } /* timer clock 1 us << clock_select */
    channel->volume = (voice & 1) ? 0x50 : 0x40;
    /* One tap on bit 0 gives a square wave; several taps a noise. */
    channel->feedback = noise ? 0x3F : 0x01;
    channel->shiftlo = 0;
    channel->other = 0;
    channel->reload = (unsigned char)(half - 1);
    channel->control = (unsigned char)(0x18 | clock_select); /* count and reload */
#endif
}

void retro_gfx_beep(void)
{
    clock_t end;
    retro_gfx_tone(1, 72, 0);
    end = clock() + 6;
    while (clock() < end) {}
    retro_gfx_tone(1, 0, 0);
}
