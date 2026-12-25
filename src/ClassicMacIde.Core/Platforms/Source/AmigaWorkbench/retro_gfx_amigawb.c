/* Workbench backend of retro_gfx.h: the game runs in a window on the Workbench screen (retro_wb.h).
 *
 * - The logical 256 x 192 screen is drawn into an off-screen bitmap already scaled for the Workbench mode: twice as
 *   wide on a high-resolution screen, twice as high on an interlaced one. present() blits only the changed cells into
 *   the window (BltBitMapRastPort, so other windows may overlap). On a screen with less than 192 free lines (NTSC
 *   without interlace) a few lines are left out.
 * - The 16 (HCM: 32) logical colours use the pens of the Workbench without changing its palette. On 2.0+ screens with
 *   16 or more colours, shared pens are obtained (V39); otherwise each colour is the best solid pen or two-pen dither
 *   of the pens the screen has, so 4-colour Workbenches work.
 * - Keys come from the keymap, the left mouse button in the window acts as 'e', a joystick in port 2 works while the
 *   window is active. The close gadget and Project > Quit report RETRO_QUIT. The game pauses (and is silent) while its
 *   window is inactive and sleeps meanwhile; it never takes over the system.
 */
#include <devices/audio.h>
#include <exec/memory.h>
#include <graphics/gfx.h>
#include <graphics/gfxbase.h>
#include <graphics/rastport.h>
#include <graphics/text.h>
#include <graphics/view.h>
#include <intuition/intuition.h>
#include <intuition/screens.h>
#include <proto/exec.h>
#include <proto/graphics.h>
#include <proto/intuition.h>
#include <string.h>
#include "retro_gfx.h"
#include "retro_wb.h"
#include "retro_gfx_fps.h"
#ifdef RETRO_FPS
#include <dos/dos.h>
#include <proto/dos.h>
static unsigned long fps_ticks(void)
{
    struct DateStamp stamp;
    DateStamp(&stamp);
    return (unsigned long)stamp.ds_Minute * 3000UL + stamp.ds_Tick;
}
#endif
#include "retro_gfx_dirty.h"

#ifndef RETRO_REDRAW
#define RETRO_REDRAW 256
#endif
#ifndef RETRO_QUIT
#define RETRO_QUIT 257
#endif

#ifdef RETRO_HCM
#include "hcm_palette.h"
#define COLOURS 32
#else
#define COLOURS 16
#endif
#ifdef RETRO_MARS_PALETTE
#include "mars_palette.h"
#endif

enum { MENU_ABOUT = 1, MENU_PAUSE, MENU_SOUND, MENU_QUIT };

static const RwbMenuItem menu[] = {
    RWB_MENU("Project"),
    RWB_ITEM("About...", 'H', MENU_ABOUT),
    RWB_ITEM("Pause", 'P', MENU_PAUSE),
    RWB_ITEM("Sound on/off", 'M', MENU_SOUND),
    RWB_SEPARATOR,
    RWB_ITEM("Quit", 'Q', MENU_QUIT),
    RWB_END
};

static RwbWindow *wb;
static struct BitMap scene_map;
static unsigned char *planes[8];
static int depth, sx, sy, row_bytes, scene_h, view_h;
static unsigned char pen_a[COLOURS], pen_b[COLOURS], pen_text[COLOURS];
static long owned_pen[COLOURS];
static unsigned char tile_pix[RETRO_GFX_MAX_TILES][64];
#ifdef RETRO_HIRES
static const unsigned char *native_pix[RETRO_GFX_MAX_TILES];  /* 16 x 16 art of a cell, `native_stride` bytes a row */
static unsigned char native_stride[RETRO_GFX_MAX_TILES];
static unsigned short font16[96][16];
#endif
static unsigned char *tile_data;                 /* [tile][plane][8*sy rows][sx bytes] */
static unsigned char tile_mask[RETRO_GFX_MAX_TILES][16][2];   /* per screen line of the cell */
static unsigned long tile_data_size;
static unsigned char font8[96][8];
static char window_title[64];
static unsigned char paused, user_paused, quit_pending, mouse_buttons, joy_state;

typedef struct { short x, y; unsigned char id, w, h; } SpriteSlot;
static SpriteSlot sprites[RETRO_GFX_MAX_SPRITES];
static unsigned char *save_data;
static unsigned long save_slot_size;
static short save_x0[RETRO_GFX_MAX_SPRITES], save_y0[RETRO_GFX_MAX_SPRITES];
static short save_bw[RETRO_GFX_MAX_SPRITES], save_rows[RETRO_GFX_MAX_SPRITES];

#define KEY_QUEUE 16
static struct { unsigned char raw, ascii; } key_queue[KEY_QUEUE];
static unsigned char key_head, key_count;

static void amiga_sound_close(void);
#include "retro_amiga_audio.h"

#define TILE_BYTES (depth * 8 * sy * sx)

/* ---- colours ------------------------------------------------------------ */

static void logical_rgb(int i, int *r, int *g, int *b)
{
#ifdef RETRO_HCM
    *r = (hcm_rgb4[i * 2] & 15) * 17;
    *g = (hcm_rgb4[i * 2 + 1] >> 4) * 17;
    *b = (hcm_rgb4[i * 2 + 1] & 15) * 17;
#elif defined(RETRO_MARS_PALETTE)
    *r = mars_rgb[i & 15][0]; *g = mars_rgb[i & 15][1]; *b = mars_rgb[i & 15][2];
#else
    static const UWORD c64[16] = {
        0x000, 0xFFF, 0x633, 0x7AB, 0x738, 0x584, 0x328, 0xBC7,
        0x752, 0x430, 0x966, 0x444, 0x666, 0x9D8, 0x66B, 0x999
    };
    *r = (c64[i & 15] >> 8 & 15) * 17; *g = (c64[i & 15] >> 4 & 15) * 17; *b = (c64[i & 15] & 15) * 17;
#endif
}

static long colour_distance(int r1, int g1, int b1, int r2, int g2, int b2)
{
    long r = r1 - r2, g = g1 - g2, b = b1 - b2;
    return 3 * r * r + 6 * g * g + b * b;
}

static int luminance(int r, int g, int b) { return (3 * r + 6 * g + b) / 10; }

/* One logical colour as a solid pen or a checkerboard of two, from the pens of the screen. */
static void dither_colour(int i, int r, int g, int b)
{
    int count = wb->colors > 32 ? 32 : wb->colors, a, c, black = wb->pens.ink;
    long best = 0x7FFFFFFF, best_text = 0x7FFFFFFF;
    unsigned char rgb[32][3];
    for (a = 0; a < count; ++a) rwb_pen_rgb(wb, a, &rgb[a][0], &rgb[a][1], &rgb[a][2]);
    pen_a[i] = pen_b[i] = pen_text[i] = (unsigned char)black;
    for (a = 0; a < count; ++a) {
        long d = colour_distance(r, g, b, rgb[a][0], rgb[a][1], rgb[a][2]);
        /* text must stay readable on black */
        if (luminance(rgb[a][0], rgb[a][1], rgb[a][2]) > 80 && d < best_text) { best_text = d; pen_text[i] = (unsigned char)a; }
        for (c = a; c < count; ++c) {
            long e;
            /* only black itself may vanish into the background */
            if (a == black && c == black && luminance(r, g, b) > 30) continue;
            e = colour_distance(r, g, b, (rgb[a][0] + rgb[c][0]) / 2, (rgb[a][1] + rgb[c][1]) / 2, (rgb[a][2] + rgb[c][2]) / 2);
            /* a penalty for the visible grain of very different pens */
            e += colour_distance(rgb[a][0], rgb[a][1], rgb[a][2], rgb[c][0], rgb[c][1], rgb[c][2]) / 32;
            if (e < best) { best = e; pen_a[i] = (unsigned char)a; pen_b[i] = (unsigned char)c; }
        }
    }
    if (luminance(r, g, b) < 24) pen_a[i] = pen_b[i] = pen_text[i] = (unsigned char)black;
}

static void release_colours(void)
{
    int i;
#ifndef __KICK13__
    for (i = 0; i < COLOURS; ++i) {
        if (owned_pen[i] >= 0) ReleasePen(wb->screen->ViewPort.ColorMap, owned_pen[i]);
        owned_pen[i] = -1;
    }
#else
    (void)i;
#endif
}

#ifdef RETRO_HIRES
#define MATCH_PRECISION PRECISION_EXACT   /* its own screen has pens to spare */
#else
#define MATCH_PRECISION PRECISION_IMAGE
#endif

static void map_colour(int i, int r, int g, int b)
{
#ifndef __KICK13__             /* shared pens need graphics.library V39; the 1.3 build only dithers */
    if (GfxBase->LibNode.lib_Version >= 39 && depth >= 4 && i) {
        long pen = ObtainBestPen(wb->screen->ViewPort.ColorMap, (ULONG)r * 0x01010101UL, (ULONG)g * 0x01010101UL,
                                 (ULONG)b * 0x01010101UL, OBP_Precision, MATCH_PRECISION, TAG_DONE);
        if (pen >= 0) {
            owned_pen[i] = pen;
            pen_a[i] = pen_b[i] = pen_text[i] = (unsigned char)pen;
            return;
        }
    }
#endif
    dither_colour(i, r, g, b);
}

/* ---- tiles -------------------------------------------------------------- */

static void convert_tile(int id)
{
    int p, row, col, k, rep;
    unsigned char *data = tile_data + (unsigned long)id * TILE_BYTES;
    /* a tile drawn without its mask shows black where the art is transparent */
    for (p = 0; p < depth; ++p) memset(data + p * 8 * sy * sx, (pen_a[0] >> p & 1) ? 0xFF : 0, 8 * sy * sx);
#ifdef RETRO_HIRES
    if (native_pix[id]) {
        for (row = 0; row < 16; ++row) {
            tile_mask[id][row][0] = tile_mask[id][row][1] = 0;
            for (col = 0; col < 16; ++col) {
                unsigned char c = native_pix[id][row * native_stride[id] + col], pen;
                unsigned char bit = (unsigned char)(0x80 >> (col & 7));
                if (c == RETRO_TRANSPARENT) continue;
                c &= COLOURS - 1;
                tile_mask[id][row][col >> 3] |= bit;
                pen = ((col ^ row) & 1) ? pen_b[c] : pen_a[c];
                for (p = 0; p < depth; ++p) {
                    if (pen & (1 << p)) data[(p * 16 + row) * 2 + (col >> 3)] |= bit;
                    else data[(p * 16 + row) * 2 + (col >> 3)] &= (unsigned char)~bit;
                }
            }
        }
        return;
    }
#endif
    for (row = 0; row < 8; ++row) {
        for (rep = 0; rep < sy; ++rep) tile_mask[id][row * sy + rep][0] = tile_mask[id][row * sy + rep][1] = 0;
        for (col = 0; col < 8; ++col) {
            unsigned char c = tile_pix[id][row * 8 + col];
            if (c == RETRO_TRANSPARENT) continue;
            c &= COLOURS - 1;
            for (k = 0; k < sx; ++k) {
                int x = col * sx + k;
                unsigned char bit = (unsigned char)(0x80 >> (x & 7));
                for (rep = 0; rep < sy; ++rep) {
                    int y = row * sy + rep;
                    tile_mask[id][y][x >> 3] |= bit;
                    unsigned char pen = ((x ^ y) & 1) ? pen_b[c] : pen_a[c];
                    for (p = 0; p < depth; ++p) {
                        if (pen & (1 << p)) data[(p * 8 * sy + y) * sx + (x >> 3)] |= bit;
                        else data[(p * 8 * sy + y) * sx + (x >> 3)] &= (unsigned char)~bit;
                    }
                }
            }
        }
    }
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
#ifdef RETRO_HIRES
    if (native_pix[id]) return;
#endif
    memcpy(tile_pix[id], pixels, 64);
    if (tile_data) convert_tile(id);
}

#ifdef RETRO_HIRES
void retro_gfx_native_picture(unsigned char id, const unsigned char *pixels, unsigned char cells_wide, unsigned char cells_high)
{
    int x, y;
    for (y = 0; y < cells_high; ++y)
        for (x = 0; x < cells_wide; ++x) {
            unsigned char cell = (unsigned char)(id + y * cells_wide + x);
            native_pix[cell] = pixels + (long)y * 16 * 16 * cells_wide + x * 16;
            native_stride[cell] = (unsigned char)(16 * cells_wide);
            if (tile_data) convert_tile(cell);
        }
}
#endif

#ifdef RETRO_HCM
/* HCM pictures bring their own 32 colours: map them to the pens again and redraw the tiles with them. */
void retro_gfx_amiga_palette(const unsigned char *rgb4)
{
    int i;
    if (!wb) return;
    release_colours();
    for (i = 0; i < 32; ++i)
        map_colour(i, (rgb4[i * 2] & 15) * 17, (rgb4[i * 2 + 1] >> 4) * 17, (rgb4[i * 2 + 1] & 15) * 17);
    for (i = 0; i < RETRO_GFX_MAX_TILES; ++i) convert_tile(i);
}
#endif

/* ---- drawing into the scene --------------------------------------------- */

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    int p, y, rows = 8 * sy;
    const unsigned char *src;
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS || !tile_data) return;
    dirty_cell(col, row);
    src = tile_data + (unsigned long)id * TILE_BYTES;
    WaitBlit();
    for (p = 0; p < depth; ++p) {
        unsigned char *dst = planes[p] + (unsigned long)row * rows * row_bytes + col * sx;
        for (y = 0; y < rows; ++y, dst += row_bytes) {
            dst[0] = *src++;
            if (sx == 2) dst[1] = *src++;
        }
    }
}

/* Fills destination pixels x0..x1-1, y0..y1-1 with the pens a and b as a checkerboard. */
static void scene_fill(int x0, int y0, int x1, int y1, unsigned char a, unsigned char b)
{
    int p, y, first = x0 >> 3, last = (x1 - 1) >> 3;
    unsigned char left = (unsigned char)(0xFF >> (x0 & 7)), right = (unsigned char)(0xFF << (7 - ((x1 - 1) & 7)));
    WaitBlit();
    for (p = 0; p < depth; ++p) {
        unsigned char even = (unsigned char)(((a >> p & 1) ? 0xAA : 0) | ((b >> p & 1) ? 0x55 : 0));
        unsigned char odd = (unsigned char)(((b >> p & 1) ? 0xAA : 0) | ((a >> p & 1) ? 0x55 : 0));
        for (y = y0; y < y1; ++y) {
            unsigned char *row = planes[p] + (unsigned long)y * row_bytes;
            unsigned char value = (y & 1) ? odd : even;
            if (first == last) {
                unsigned char m = left & right;
                row[first] = (unsigned char)((row[first] & ~m) | (value & m));
            } else {
                row[first] = (unsigned char)((row[first] & ~left) | (value & left));
                if (last > first + 1) memset(row + first + 1, value, last - first - 1);
                row[last] = (unsigned char)((row[last] & ~right) | (value & right));
            }
        }
    }
}

void retro_gfx_clear(unsigned char color)
{
    if (!tile_data) return;
    color &= COLOURS - 1;
    scene_fill(0, 0, RETRO_GFX_WIDTH * sx, scene_h, pen_a[color], pen_b[color]);
    memset(gfx_dirty, 255, sizeof gfx_dirty);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x2 = x + w - 1, y2 = y + h - 1;
    if (w <= 0 || h <= 0 || !tile_data) return;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x2 >= RETRO_GFX_WIDTH) x2 = RETRO_GFX_WIDTH - 1;
    if (y2 >= RETRO_GFX_HEIGHT) y2 = RETRO_GFX_HEIGHT - 1;
    if (x > x2 || y > y2) return;
    color &= COLOURS - 1;
    scene_fill(x * sx, y * sy, (x2 + 1) * sx, (y2 + 1) * sy, pen_a[color], pen_b[color]);
    dirty_rect(x, y, x2, y2);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill(x + w - 1, y, 1, h, color);
}

#ifdef RETRO_HIRES
/* Lines at the screen's own pixels: the logical end points are cell centres of 2 x 2, the line is two pixels thick
 * vertically so that a horizontal line does not flicker on the interlaced screen. */
static void plot(int x, int y, unsigned char pen)
{
    int p;
    unsigned char bit = (unsigned char)(0x80 >> (x & 7));
    if (x < 0 || y < 0 || x >= RETRO_GFX_WIDTH * 2 || y >= scene_h) return;
    for (p = 0; p < depth; ++p) {
        unsigned char *at = planes[p] + (unsigned long)y * row_bytes + (x >> 3);
        if (pen & (1 << p)) *at |= bit;
        else *at &= (unsigned char)~bit;
    }
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    int ax = x1 * 2, ay = y1 * 2, bx = x2 * 2, by = y2 * 2;
    int dx = bx > ax ? bx - ax : ax - bx, dy = by > ay ? by - ay : ay - by;
    int stepx = ax < bx ? 1 : -1, stepy = ay < by ? 1 : -1, err = dx - dy;
    unsigned char pen;
    if (!tile_data) return;
    pen = pen_a[color & (COLOURS - 1)];
    dirty_rect(x1 < x2 ? x1 : x2, y1 < y2 ? y1 : y2, x1 < x2 ? x2 : x1, y1 < y2 ? y2 : y1);
    WaitBlit();
    for (;;) {
        int e2;
        plot(ax, ay, pen);
        plot(ax, ay + 1, pen);
        if (ax == bx && ay == by) break;
        e2 = 2 * err;
        if (e2 > -dy) { err -= dy; ax += stepx; }
        if (e2 < dx) { err += dx; ay += stepy; }
    }
}
#else
void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    int dx = x2 > x1 ? x2 - x1 : x1 - x2;
    int dy = y2 > y1 ? y2 - y1 : y1 - y2;
    int stepx = x1 < x2 ? 1 : -1, stepy = y1 < y2 ? 1 : -1;
    int err = dx - dy;
    for (;;) {
        int e2;
        retro_gfx_fill(x1, y1, 1, 1, color);
        if (x1 == x2 && y1 == y2) break;
        e2 = 2 * err;
        if (e2 > -dy) { err -= dy; x1 += stepx; }
        if (e2 < dx) { err += dx; y1 += stepy; }
    }
}
#endif

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    static const unsigned char doubled[16] = { 0x00, 0x03, 0x0C, 0x0F, 0x30, 0x33, 0x3C, 0x3F,
                                               0xC0, 0xC3, 0xCC, 0xCF, 0xF0, 0xF3, 0xFC, 0xFF };
    int n, p, y, rows = 8 * sy;
    unsigned char fg, bg;
    if (row >= RETRO_GFX_ROWS || col >= RETRO_GFX_COLS || !tile_data) return;
    fg = pen_text[color & (COLOURS - 1)];
    bg = pen_a[0];
    WaitBlit();
    for (n = 0; col + n < RETRO_GFX_COLS && text[n]; ++n) {
        unsigned char ch = (unsigned char)text[n];
        const unsigned char *glyph = font8[ch >= 32 && ch < 128 ? ch - 32 : 0];
        for (p = 0; p < depth; ++p) {
            unsigned char on = (fg >> p & 1) ? 0xFF : 0, off = (bg >> p & 1) ? 0xFF : 0;
            unsigned char *dst = planes[p] + (unsigned long)row * rows * row_bytes + (col + n) * sx;
            for (y = 0; y < rows; ++y, dst += row_bytes) {
                unsigned char bits = glyph[y / sy];
#ifdef RETRO_HIRES
                unsigned short wide = font16[ch >= 32 && ch < 128 ? ch - 32 : 0][y];
                (void)bits;
                dst[0] = (unsigned char)(((wide >> 8) & on) | (~(wide >> 8) & off));
                dst[1] = (unsigned char)((wide & on) | (~wide & off));
                continue;
#endif
                if (sx == 2) {
                    unsigned char hi = doubled[bits >> 4], lo = doubled[bits & 15];
                    dst[0] = (unsigned char)((hi & on) | (~hi & off));
                    dst[1] = (unsigned char)((lo & on) | (~lo & off));
                } else dst[0] = (unsigned char)((bits & on) | (~bits & off));
            }
        }
    }
    if (n) dirty_rect(col * 8, row * 8, (col + n) * 8 - 1, row * 8 + 7);
}

#ifdef RETRO_HIRES
/* A 16 x 16 font for the high-resolution screen: the ROM glyphs enlarged with the Scale2x rule, which keeps diagonals
 * and corners smooth instead of doubling every pixel. */
static void smooth_font(void)
{
    int c, x, y;
    for (c = 0; c < 96; ++c)
        for (y = 0; y < 8; ++y) {
            unsigned short top = 0, bottom = 0;
            for (x = 0; x < 8; ++x) {
#define PIXEL(px, py) ((px) < 0 || (px) > 7 || (py) < 0 || (py) > 7 ? 0 : (font8[c][py] >> (7 - (px))) & 1)
                int e = PIXEL(x, y), b = PIXEL(x, y - 1), d = PIXEL(x - 1, y), f = PIXEL(x + 1, y), h = PIXEL(x, y + 1);
                int e0 = e, e1 = e, e2 = e, e3 = e;
#undef PIXEL
                if (b != h && d != f) {
                    e0 = d == b ? d : e;
                    e1 = b == f ? f : e;
                    e2 = d == h ? d : e;
                    e3 = h == f ? f : e;
                }
                top = (unsigned short)(top << 2 | e0 << 1 | e1);
                bottom = (unsigned short)(bottom << 2 | e2 << 1 | e3);
            }
            font16[c][2 * y] = top;
            font16[c][2 * y + 1] = bottom;
        }
}
#endif

/* The glyphs of Topaz 8, read once from the ROM font so text can be scaled like the tiles. */
static int read_font(void)
{
    struct RastPort rp;
    struct BitMap map;
    PLANEPTR plane = AllocRaster(8, 8);
    int c, y;
    if (!plane) return 0;
    InitBitMap(&map, 1, 8, 8);
    map.Planes[0] = plane;
    InitRastPort(&rp);
    rp.BitMap = &map;
    if (wb->font) SetFont(&rp, wb->font);
    SetAPen(&rp, 1);
    SetBPen(&rp, 0);
    SetDrMd(&rp, JAM2);
    for (c = 0; c < 96; ++c) {
        char ch = (char)(32 + c);
        Move(&rp, 0, 6);
        Text(&rp, (STRPTR)&ch, 1);
        WaitBlit();
        for (y = 0; y < 8; ++y) font8[c][y] = ((unsigned char *)plane)[y * map.BytesPerRow];
    }
    FreeRaster(plane, 8, 8);
#ifdef RETRO_HIRES
    smooth_font();
#endif
    return 1;
}

/* ---- sprites and present ------------------------------------------------ */

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w_tiles, unsigned char h_tiles)
{
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    sprites[slot].x = x;
    sprites[slot].y = y;
    sprites[slot].id = id;
    sprites[slot].w = w_tiles ? w_tiles : 1;
    sprites[slot].h = h_tiles ? h_tiles : 1;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

static void draw_tile_masked(short x, short y, unsigned char id)
{
    int row, rep, p, shift, byte, k, rows = 8 * sy;
    int dx = x * sx;
    const unsigned char *data = tile_data + (unsigned long)id * TILE_BYTES;
    if (x <= -8 || x >= RETRO_GFX_WIDTH || y <= -8 || y >= RETRO_GFX_HEIGHT) return;
    shift = dx & 7;
    byte = dx >> 3;
    for (row = 0; row < 8; ++row) {
        ULONG m;
        if (y + row < 0 || y + row >= RETRO_GFX_HEIGHT) continue;
        for (rep = 0; rep < sy; ++rep) {
            m = ((ULONG)tile_mask[id][row * sy + rep][0] << 24 |
                 (sx == 2 ? (ULONG)tile_mask[id][row * sy + rep][1] << 16 : 0)) >> shift;
            if (!m) continue;
            for (p = 0; p < depth; ++p) {
                const unsigned char *src = data + (p * rows + row * sy + rep) * sx;
                ULONG d = ((ULONG)src[0] << 24 | (sx == 2 ? (ULONG)src[1] << 16 : 0)) >> shift;
                unsigned char *dst = planes[p] + (unsigned long)((y + row) * sy + rep) * row_bytes;
                for (k = 0; k <= sx; ++k) {
                    unsigned char mm = (unsigned char)(m >> (24 - 8 * k));
                    if (mm && byte + k >= 0 && byte + k < row_bytes)
                        dst[byte + k] = (unsigned char)((dst[byte + k] & ~mm) | ((d >> (24 - 8 * k)) & mm));
                }
            }
        }
    }
}

/* Saves (restore = 0) or puts back the bytes of the scene under a sprite slot. */
static void copy_under(int s, int restore)
{
    unsigned char *buffer = save_data + s * save_slot_size;
    int p, r;
    for (p = 0; p < depth; ++p)
        for (r = 0; r < save_rows[s]; ++r) {
            unsigned char *at = planes[p] + (unsigned long)(save_y0[s] + r) * row_bytes + save_x0[s];
            memcpy(restore ? at : buffer, restore ? buffer : at, save_bw[s]);
            buffer += save_bw[s];
        }
}

static void save_under(int s)
{
    int x0 = (sprites[s].x * sx) >> 3, x1 = ((sprites[s].x + sprites[s].w * 8) * sx - 1) >> 3;
    int y0 = sprites[s].y, y1 = sprites[s].y + sprites[s].h * 8 - 1;
    save_bw[s] = save_rows[s] = 0;
    if (x0 < 0) x0 = 0;
    if (x1 >= row_bytes) x1 = row_bytes - 1;
    if (y0 < 0) y0 = 0;
    if (y1 >= RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT - 1;
    if (x1 < x0 || y1 < y0) return;
    save_x0[s] = (short)x0;
    save_y0[s] = (short)(y0 * sy);
    save_bw[s] = (short)(x1 - x0 + 1);
    save_rows[s] = (short)((y1 - y0 + 1) * sy);
    dirty_rect(x0 * 8 / sx, y0, (x1 * 8 + 7) / sx, y1);
    copy_under(s, 0);
}

/* Screen line of a scene line when the window has fewer lines than the scene. */
static int view_line(int y) { return view_h == scene_h ? y : (int)((long)y * view_h / scene_h); }

static void flush_cells(short left, short top, short right, short bottom)
{
    int x = left * 8 * sx, width = (right - left) * 8 * sx;
    int y = top * 8 * sy, end = bottom * 8 * sy;
    while (y < end) {
        /* one blit per run of lines that stay next to each other on the screen */
        int stop = y + 1, line = view_line(y);
        if (view_h == scene_h) stop = end;
        else {
            while (stop < end && view_line(stop) == line + (stop - y)) ++stop;
        }
        BltBitMapRastPort(&scene_map, x, y, wb->rp, wb->left + x, wb->top + line, width, stop - y, 0xC0);
        y = stop;
    }
}

/* Draws the sprites into the scene, blits the changed cells and takes the sprites out again. */
static void show_frame(void)
{
    int s, tx, ty;
    WaitBlit();
    for (s = 0; s < RETRO_GFX_MAX_SPRITES; ++s) {
        save_bw[s] = save_rows[s] = 0;
        if (sprites[s].id == 255 || sprites[s].w > 4 || sprites[s].h > 4) continue;
        save_under(s);
        for (ty = 0; ty < sprites[s].h; ++ty)
            for (tx = 0; tx < sprites[s].w; ++tx)
                draw_tile_masked(sprites[s].x + tx * 8, sprites[s].y + ty * 8, (unsigned char)(sprites[s].id + ty * sprites[s].w + tx));
    }
    WaitTOF();
    dirty_flush(flush_cells);
    WaitBlit();
    for (s = RETRO_GFX_MAX_SPRITES - 1; s >= 0; --s)
        if (save_rows[s]) {
            copy_under(s, 1);
            dirty_rect(save_x0[s] * 8 / sx, save_y0[s] / sy, ((save_x0[s] + save_bw[s]) * 8 - 1) / sx,
                       (save_y0[s] + save_rows[s] - 1) / sy);
        }
}

/* ---- events ------------------------------------------------------------- */

static void push_key(unsigned char raw, unsigned char ascii)
{
    int at;
    if (key_count == KEY_QUEUE) return;
    at = (key_head + key_count++) % KEY_QUEUE;
    key_queue[at].raw = raw;
    key_queue[at].ascii = ascii;
}

static void silence(void)
{
    int i;
    for (i = 0; i < AMIGA_VOICES; ++i) amiga_voice_stop(&amiga_voice[i]);
}

static void set_paused(int now)
{
    static char title[80];
    if (now == paused) return;
    paused = (unsigned char)now;
    if (now) {
        silence();
        strcpy(title, window_title);
        strcat(title, " (paused)");
        rwb_set_title(wb, title);
    } else rwb_set_title(wb, window_title);
}

#ifdef RETRO_MARS_POINTER
/* The right button gives orders in the play area and opens the menus everywhere else. */
static void trap_right_button(int x, int y)
{
    Forbid();
    if (x >= 0 && y >= 0 && x < wb->width && y < view_h) wb->window->Flags |= WFLG_RMBTRAP;
    else wb->window->Flags &= ~WFLG_RMBTRAP;
    Permit();
}
#endif

static void pump(void)
{
    RwbEvent ev;
    while (wb && rwb_next_event(wb, &ev)) {
        switch (ev.type) {
        case RWB_EV_CLOSE: quit_pending = 1; break;
        case RWB_EV_KEY: push_key(ev.raw, ev.ascii); break;
        case RWB_EV_MOUSEDOWN:
            mouse_buttons |= ev.button;
            if (ev.button == 1 && ev.x >= 0 && ev.y >= 0 && ev.x < wb->width && ev.y < view_h && !paused) push_key(0, 'e');
            break;
        case RWB_EV_MOUSEUP: mouse_buttons &= ~ev.button; break;
#ifdef RETRO_MARS_POINTER
        case RWB_EV_MOVE: trap_right_button(ev.x, ev.y); break;
#endif
        case RWB_EV_REFRESH: memset(gfx_dirty, 255, sizeof gfx_dirty); dirty_flush(flush_cells); break;
        case RWB_EV_ACTIVE: set_paused(user_paused); break;
        case RWB_EV_INACTIVE: mouse_buttons = 0; set_paused(1); break;
        case RWB_EV_MENU:
            if (ev.id == MENU_QUIT) quit_pending = 1;
            else if (ev.id == MENU_SOUND) push_key(0, 'm');
            else if (ev.id == MENU_PAUSE) { user_paused = !user_paused; set_paused(user_paused); }
            else if (ev.id == MENU_ABOUT) {
                silence();
                rwb_message(wb, "About", window_title[0] ? window_title : "ClassicStudio game", "OK");
                memset(gfx_dirty, 255, sizeof gfx_dirty);
            }
            break;
        default: break;
        }
    }
}

/* While paused the task sleeps until Intuition sends something. */
static void wait_while_paused(void)
{
    while (wb && paused && !quit_pending) {
        rwb_wait(wb);
        pump();
    }
}

void retro_gfx_present(void)
{
    if (!wb || !tile_data) return;
#ifdef RETRO_FPS
    fps_draw(fps_ticks(), 50);
#endif
    pump();
    show_frame();
    wait_while_paused();
}

static int poll_joystick(void)
{
    volatile unsigned short *joy1dat = (volatile unsigned short *)0xDFF00C;
    volatile unsigned char *ciaa_pra = (volatile unsigned char *)0xBFE001;
    unsigned short j = *joy1dat;
    unsigned char now = 0, newly;
    if (j & 0x0002) now |= 1;
    if (j & 0x0200) now |= 2;
    if (((j >> 1) ^ j) & 0x0001) now |= 4;
    if (((j >> 1) ^ j) & 0x0100) now |= 8;
    if (!(*ciaa_pra & 0x80)) now |= 16;
    newly = now & ~joy_state;
    joy_state = now;
    if (newly & 1) return 'd';
    if (newly & 2) return 'a';
    if (newly & 4) return 's';
    if (newly & 8) return 'w';
    if (newly & 16) return ' ';
    return 0;
}

static int poll_key(int physical)
{
    if (!wb) return 0;
    pump();
    wait_while_paused();
    if (quit_pending) { quit_pending = 0; return RETRO_QUIT; }
    while (key_count) {
        unsigned char raw = key_queue[key_head].raw, c = key_queue[key_head].ascii;
        key_head = (unsigned char)((key_head + 1) % KEY_QUEUE);
        --key_count;
        if (physical) {
            if (raw == RWB_KEY_ESC) return 27;
            if (raw >= RWB_KEY_F1 && raw <= 0x59) return 276 + raw - RWB_KEY_F1;
            if (raw == RWB_KEY_UP) return 272;
            if (raw == RWB_KEY_DOWN) return 273;
            if (raw == RWB_KEY_LEFT) return 274;
            if (raw == RWB_KEY_RIGHT) return 275;
        }
        if (raw == RWB_KEY_ESC) return RETRO_QUIT;
        if (raw == RWB_KEY_UP) return 'w';
        if (raw == RWB_KEY_DOWN) return 's';
        if (raw == RWB_KEY_RIGHT) return 'd';
        if (raw == RWB_KEY_LEFT) return 'a';
        if (c == '\r' || c == '\n') return '\r';
        if (c >= 'A' && c <= 'Z') return c - 'A' + 'a';
        if (c >= ' ' && c < 127) return c;
    }
    return physical || !wb->active ? 0 : poll_joystick();
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }

#ifdef RETRO_MARS_POINTER
unsigned char retro_mars_pointer(short *x, short *y)
{
    if (!wb) return 0;
    pump();
    *x = (short)((wb->window->MouseX - wb->left) / sx);
    *y = (short)((long)(wb->window->MouseY - wb->top) * scene_h / view_h / sy);
    return wb->active ? mouse_buttons : 0;
}
#endif

/* ---- open and close ----------------------------------------------------- */

int retro_gfx_open(const char *title)
{
    RwbSpec spec;
    short width, height, screen_depth, title_height, border, bottom;
    int i, p;

    if (wb) return 0;
#ifdef RETRO_HIRES
    memset(native_pix, 0, sizeof native_pix);
#endif
    if (!rwb_screen_info(&width, &height, &screen_depth, &title_height, &border, &bottom)) return 1;
    sx = width >= RETRO_GFX_WIDTH * 2 + 2 * border ? 2 : 1;
    sy = height >= RETRO_GFX_HEIGHT * 2 + title_height + bottom ? 2 : 1;
    depth = screen_depth > 8 ? 8 : screen_depth;
    row_bytes = RETRO_GFX_COLS * sx;
    scene_h = RETRO_GFX_HEIGHT * sy;
    view_h = height - title_height - bottom;
    if (view_h > scene_h) view_h = scene_h;

    strncpy(window_title, title ? title : "Game", sizeof window_title - 1);
    memset(&spec, 0, sizeof spec);
    spec.title = window_title;
    spec.width = (short)(RETRO_GFX_WIDTH * sx);
    spec.height = (short)view_h;
    spec.menu = menu;
#ifdef RETRO_MARS_POINTER
    spec.flags = RWB_MOUSEMOVE;
#endif
    wb = rwb_open(&spec);
    if (!wb) return 1;
    view_h = wb->height < view_h ? wb->height : view_h;

    InitBitMap(&scene_map, depth, RETRO_GFX_WIDTH * sx, scene_h);
    for (p = 0; p < depth; ++p) {
        planes[p] = (unsigned char *)AllocRaster(RETRO_GFX_WIDTH * sx, scene_h);
        if (!planes[p]) goto fail;
        scene_map.Planes[p] = (PLANEPTR)planes[p];
    }
    tile_data_size = (unsigned long)RETRO_GFX_MAX_TILES * TILE_BYTES;
    tile_data = (unsigned char *)AllocMem(tile_data_size, MEMF_ANY | MEMF_CLEAR);
    /* a sprite of up to 4 x 4 tiles covers at most 4 * sx + 1 bytes per row */
    save_slot_size = (unsigned long)(4 * sx + 1) * 32 * sy * depth;
    save_data = (unsigned char *)AllocMem(save_slot_size * RETRO_GFX_MAX_SPRITES, MEMF_ANY);
    if (!tile_data || !save_data || !read_font()) goto fail;

    for (i = 0; i < COLOURS; ++i) owned_pen[i] = -1;
    for (i = 0; i < COLOURS; ++i) {
        int r, g, b;
        logical_rgb(i, &r, &g, &b);
        map_colour(i, r, g, b);
    }
    for (i = 0; i < RETRO_GFX_MAX_TILES; ++i) convert_tile(i);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
    paused = user_paused = quit_pending = mouse_buttons = key_count = 0;
    rwb_fill(wb, 0, 0, wb->width, wb->height, wb->pens.ink);
    retro_gfx_clear(RETRO_BLACK);
#ifdef RETRO_FPS
    fps_reset(fps_ticks());
#endif
    retro_gfx_present();
    return 0;
fail:
    retro_gfx_close();
    return 1;
}

void retro_gfx_close(void)
{
    int p;
    amiga_sound_close();
    if (!wb) return;
    WaitBlit();
    release_colours();
    for (p = 0; p < 8; ++p) {
        if (planes[p]) FreeRaster((PLANEPTR)planes[p], RETRO_GFX_WIDTH * sx, scene_h);
        planes[p] = 0;
    }
    if (tile_data) { FreeMem(tile_data, tile_data_size); tile_data = 0; }
    if (save_data) { FreeMem(save_data, save_slot_size * RETRO_GFX_MAX_SPRITES); save_data = 0; }
    rwb_close(wb);
    wb = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = (unsigned short)(RETRO_GFX_WIDTH * sx);
    info->native_height = (unsigned short)view_h;
    info->colors = wb ? (wb->colors > 16 ? 16 : wb->colors) : 4;
    info->scale = 1;
    info->hardware_sprites = 0;
    info->dithered = depth < 4;
    info->pixel_aspect_x100 = sx == sy ? 100 : 50;
}
