/* Macintosh (Retro68, QuickDraw) backend of the portable graphics level, see retro_gfx.h.
 *
 * Colour Macs (Color QuickDraw and a colour main screen): the frame is converted into a 4-bit offscreen GWorld
 * that carries the 16 logical colours and is copied into the window. Plus/SE/Classic and other 1-bit screens:
 * the frame is ordered-dithered into a 1-bit offscreen BitMap. In both cases the 256 x 192 frame is scaled by
 * the largest integer factor that fits the screen (1..4). Only the changed rows are converted and copied.
 *
 * With RETRO_HIRES (colour Macs with a 640 x 480 screen or larger) the frame is 512 x 384: 16 x 16 cells with art and
 * a font of their own, shown unscaled. Coordinates of the API stay 256 x 192.
 */
#include <Devices.h>
#include <Dialogs.h>
#include <Events.h>
#include <Fonts.h>
#include <Gestalt.h>
#include <Memory.h>
#include <Menus.h>
#include <OSUtils.h>
#include <Quickdraw.h>
#include <Sound.h>
#include <TextEdit.h>
#include <Windows.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_gfx_fps.h"

/* ---- Shared drawing core (identical in retro_gfx_mac.c and retro_gfx_dos.c) ---------------------------------
 * A 256 x 192 logical frame buffer of colour indices is drawn into by every call. retro_gfx_present() composes
 * the sprites over it, converts only the rows that changed to the native screen format (gfx_flush_cells, supplied
 * by the platform part below) and then takes the sprites away again, so the buffer never holds sprite pixels.
 */

#ifdef RETRO_HIRES
#define HZ 2                        /* frame buffer pixels per logical pixel */
#else
#define HZ 1
#endif
#define FB_WIDTH (RETRO_GFX_WIDTH * HZ)
#define FB_HEIGHT (RETRO_GFX_HEIGHT * HZ)
#define CELL (8 * HZ)               /* frame buffer pixels of a cell */
#define TILE_BYTES (CELL * CELL)
#define UNDER_STRIDE (4 * CELL)     /* the widest sprite, 4 tiles */
#define UNDER_BYTES ((long)UNDER_STRIDE * UNDER_STRIDE)

static unsigned char *gfx_fb;       /* FB_WIDTH x FB_HEIGHT colour indices */
static unsigned char *gfx_tiles;    /* 256 tiles x TILE_BYTES */
static unsigned char *gfx_under;    /* save-under for sprites, UNDER_BYTES per slot */
#include "retro_gfx_dirty.h"

typedef struct GfxSprite
{
    short x, y;
    unsigned char id, w, h;
    short sx, sy, sw, sh;   /* clipped rectangle currently saved under the sprite, sw = 0 when none */
} GfxSprite;

static GfxSprite gfx_sprites[RETRO_GFX_MAX_SPRITES];

/* Ordered-dither threshold matrix and the brightness (0..16) of each logical colour, used on every display that
 * cannot show the colour itself. */
static const unsigned char gfx_bayer[4][4] = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
static const unsigned char gfx_luma[16] = { 0, 16, 5, 10, 6, 8, 4, 12, 6, 4, 8, 5, 8, 12, 8, 10 };

/* Palette (red, green, blue, 0..255) of the 16 logical colours: the C64 palette. */
#ifdef RETRO_MARS_PALETTE
#include "mars_palette.h"
#define gfx_rgb mars_rgb
#else
static const unsigned char gfx_rgb[16][3] = {
    { 0, 0, 0 }, { 255, 255, 255 }, { 136, 57, 50 }, { 103, 182, 189 }, { 139, 63, 150 }, { 85, 160, 73 },
    { 64, 49, 141 }, { 191, 206, 114 }, { 139, 84, 41 }, { 87, 66, 0 }, { 184, 105, 98 }, { 80, 80, 80 },
    { 120, 120, 120 }, { 148, 224, 137 }, { 120, 105, 196 }, { 159, 159, 159 } };
#endif

/* Public domain 8 x 8 font, ASCII 32..126; bit 0 of each byte is the leftmost pixel. */
static const unsigned char gfx_font[95][8] = {
    { 0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00 }, { 0x18,0x3C,0x3C,0x18,0x18,0x00,0x18,0x00 },
    { 0x36,0x36,0x00,0x00,0x00,0x00,0x00,0x00 }, { 0x36,0x36,0x7F,0x36,0x7F,0x36,0x36,0x00 },
    { 0x0C,0x3E,0x03,0x1E,0x30,0x1F,0x0C,0x00 }, { 0x00,0x63,0x33,0x18,0x0C,0x66,0x63,0x00 },
    { 0x1C,0x36,0x1C,0x6E,0x3B,0x33,0x6E,0x00 }, { 0x06,0x06,0x03,0x00,0x00,0x00,0x00,0x00 },
    { 0x18,0x0C,0x06,0x06,0x06,0x0C,0x18,0x00 }, { 0x06,0x0C,0x18,0x18,0x18,0x0C,0x06,0x00 },
    { 0x00,0x66,0x3C,0xFF,0x3C,0x66,0x00,0x00 }, { 0x00,0x0C,0x0C,0x3F,0x0C,0x0C,0x00,0x00 },
    { 0x00,0x00,0x00,0x00,0x00,0x0C,0x0C,0x06 }, { 0x00,0x00,0x00,0x3F,0x00,0x00,0x00,0x00 },
    { 0x00,0x00,0x00,0x00,0x00,0x0C,0x0C,0x00 }, { 0x60,0x30,0x18,0x0C,0x06,0x03,0x01,0x00 },
    { 0x3E,0x63,0x73,0x7B,0x6F,0x67,0x3E,0x00 }, { 0x0C,0x0E,0x0C,0x0C,0x0C,0x0C,0x3F,0x00 },
    { 0x1E,0x33,0x30,0x1C,0x06,0x33,0x3F,0x00 }, { 0x1E,0x33,0x30,0x1C,0x30,0x33,0x1E,0x00 },
    { 0x38,0x3C,0x36,0x33,0x7F,0x30,0x78,0x00 }, { 0x3F,0x03,0x1F,0x30,0x30,0x33,0x1E,0x00 },
    { 0x1C,0x06,0x03,0x1F,0x33,0x33,0x1E,0x00 }, { 0x3F,0x33,0x30,0x18,0x0C,0x0C,0x0C,0x00 },
    { 0x1E,0x33,0x33,0x1E,0x33,0x33,0x1E,0x00 }, { 0x1E,0x33,0x33,0x3E,0x30,0x18,0x0E,0x00 },
    { 0x00,0x0C,0x0C,0x00,0x00,0x0C,0x0C,0x00 }, { 0x00,0x0C,0x0C,0x00,0x00,0x0C,0x0C,0x06 },
    { 0x18,0x0C,0x06,0x03,0x06,0x0C,0x18,0x00 }, { 0x00,0x00,0x3F,0x00,0x00,0x3F,0x00,0x00 },
    { 0x06,0x0C,0x18,0x30,0x18,0x0C,0x06,0x00 }, { 0x1E,0x33,0x30,0x18,0x0C,0x00,0x0C,0x00 },
    { 0x3E,0x63,0x7B,0x7B,0x7B,0x03,0x1E,0x00 }, { 0x0C,0x1E,0x33,0x33,0x3F,0x33,0x33,0x00 },
    { 0x3F,0x66,0x66,0x3E,0x66,0x66,0x3F,0x00 }, { 0x3C,0x66,0x03,0x03,0x03,0x66,0x3C,0x00 },
    { 0x1F,0x36,0x66,0x66,0x66,0x36,0x1F,0x00 }, { 0x7F,0x46,0x16,0x1E,0x16,0x46,0x7F,0x00 },
    { 0x7F,0x46,0x16,0x1E,0x16,0x06,0x0F,0x00 }, { 0x3C,0x66,0x03,0x03,0x73,0x66,0x7C,0x00 },
    { 0x33,0x33,0x33,0x3F,0x33,0x33,0x33,0x00 }, { 0x1E,0x0C,0x0C,0x0C,0x0C,0x0C,0x1E,0x00 },
    { 0x78,0x30,0x30,0x30,0x33,0x33,0x1E,0x00 }, { 0x67,0x66,0x36,0x1E,0x36,0x66,0x67,0x00 },
    { 0x0F,0x06,0x06,0x06,0x46,0x66,0x7F,0x00 }, { 0x63,0x77,0x7F,0x7F,0x6B,0x63,0x63,0x00 },
    { 0x63,0x67,0x6F,0x7B,0x73,0x63,0x63,0x00 }, { 0x1C,0x36,0x63,0x63,0x63,0x36,0x1C,0x00 },
    { 0x3F,0x66,0x66,0x3E,0x06,0x06,0x0F,0x00 }, { 0x1E,0x33,0x33,0x33,0x3B,0x1E,0x38,0x00 },
    { 0x3F,0x66,0x66,0x3E,0x36,0x66,0x67,0x00 }, { 0x1E,0x33,0x07,0x0E,0x38,0x33,0x1E,0x00 },
    { 0x3F,0x2D,0x0C,0x0C,0x0C,0x0C,0x1E,0x00 }, { 0x33,0x33,0x33,0x33,0x33,0x33,0x3F,0x00 },
    { 0x33,0x33,0x33,0x33,0x33,0x1E,0x0C,0x00 }, { 0x63,0x63,0x63,0x6B,0x7F,0x77,0x63,0x00 },
    { 0x63,0x63,0x36,0x1C,0x1C,0x36,0x63,0x00 }, { 0x33,0x33,0x33,0x1E,0x0C,0x0C,0x1E,0x00 },
    { 0x7F,0x63,0x31,0x18,0x4C,0x66,0x7F,0x00 }, { 0x1E,0x06,0x06,0x06,0x06,0x06,0x1E,0x00 },
    { 0x03,0x06,0x0C,0x18,0x30,0x60,0x40,0x00 }, { 0x1E,0x18,0x18,0x18,0x18,0x18,0x1E,0x00 },
    { 0x08,0x1C,0x36,0x63,0x00,0x00,0x00,0x00 }, { 0x00,0x00,0x00,0x00,0x00,0x00,0x00,0xFF },
    { 0x0C,0x0C,0x18,0x00,0x00,0x00,0x00,0x00 }, { 0x00,0x00,0x1E,0x30,0x3E,0x33,0x6E,0x00 },
    { 0x07,0x06,0x06,0x3E,0x66,0x66,0x3B,0x00 }, { 0x00,0x00,0x1E,0x33,0x03,0x33,0x1E,0x00 },
    { 0x38,0x30,0x30,0x3E,0x33,0x33,0x6E,0x00 }, { 0x00,0x00,0x1E,0x33,0x3F,0x03,0x1E,0x00 },
    { 0x1C,0x36,0x06,0x0F,0x06,0x06,0x0F,0x00 }, { 0x00,0x00,0x6E,0x33,0x33,0x3E,0x30,0x1F },
    { 0x07,0x06,0x36,0x6E,0x66,0x66,0x67,0x00 }, { 0x0C,0x00,0x0E,0x0C,0x0C,0x0C,0x1E,0x00 },
    { 0x30,0x00,0x30,0x30,0x30,0x33,0x33,0x1E }, { 0x07,0x06,0x66,0x36,0x1E,0x36,0x67,0x00 },
    { 0x0E,0x0C,0x0C,0x0C,0x0C,0x0C,0x1E,0x00 }, { 0x00,0x00,0x33,0x7F,0x7F,0x6B,0x63,0x00 },
    { 0x00,0x00,0x1F,0x33,0x33,0x33,0x33,0x00 }, { 0x00,0x00,0x1E,0x33,0x33,0x33,0x1E,0x00 },
    { 0x00,0x00,0x3B,0x66,0x66,0x3E,0x06,0x0F }, { 0x00,0x00,0x6E,0x33,0x33,0x3E,0x30,0x78 },
    { 0x00,0x00,0x3B,0x6E,0x66,0x06,0x0F,0x00 }, { 0x00,0x00,0x3E,0x03,0x1E,0x30,0x1F,0x00 },
    { 0x08,0x0C,0x3E,0x0C,0x0C,0x2C,0x18,0x00 }, { 0x00,0x00,0x33,0x33,0x33,0x33,0x6E,0x00 },
    { 0x00,0x00,0x33,0x33,0x33,0x1E,0x0C,0x00 }, { 0x00,0x00,0x63,0x6B,0x7F,0x7F,0x36,0x00 },
    { 0x00,0x00,0x63,0x36,0x1C,0x36,0x63,0x00 }, { 0x00,0x00,0x33,0x33,0x33,0x3E,0x30,0x1F },
    { 0x00,0x00,0x3F,0x19,0x0C,0x26,0x3F,0x00 }, { 0x38,0x0C,0x0C,0x07,0x0C,0x0C,0x38,0x00 },
    { 0x18,0x18,0x18,0x00,0x18,0x18,0x18,0x00 }, { 0x07,0x0C,0x0C,0x38,0x0C,0x0C,0x07,0x00 },
    { 0x6E,0x3B,0x00,0x00,0x00,0x00,0x00,0x00 } };

#ifdef RETRO_MAC_MONO_BUFFER
#define MONO_STRIDE (RETRO_GFX_WIDTH / 8)
#define MONO_SAVE_STRIDE 5
#define MONO_PHASES 16
static int gfx_mono;
static unsigned char *mono_data, *mono_mask;

static unsigned char mono_black(short x, short y, unsigned char color)
{
    return gfx_luma[color & 15] <= gfx_bayer[y & 3][x & 3];
}

/* Both edge bytes keep pixels outside the fill. The 4-wide dither repeats twice per byte. */
static void mono_fill(short x, short y, short right, short bottom, unsigned char color)
{
    unsigned char pattern[4], mask, bits, *dst;
    short i, p, a = x >> 3, b = (right - 1) >> 3;
    unsigned char start = (unsigned char)(255u >> (x & 7));
    unsigned char end = (unsigned char)(255u << (7 - ((right - 1) & 7)));
    for (p = 0; p < 4; ++p) {
        pattern[p] = 0;
        for (i = 0; i < 8; ++i)
            if (mono_black(i, p, color)) pattern[p] |= (unsigned char)(0x80u >> i);
    }
    for (; y < bottom; ++y) {
        dst = gfx_fb + (unsigned)y * MONO_STRIDE;
        bits = pattern[y & 3];
        mask = a == b ? start & end : start;
        dst[a] = (unsigned char)((dst[a] & ~mask) | (bits & mask));
        if (b == a) continue;
        dst[b] = (unsigned char)((dst[b] & ~end) | (bits & end));
#ifdef RETRO_ASM_MAC_SPAN
        {
            short count = b - a - 1;
            unsigned long word = (unsigned long)bits * 0x01010101UL;
            dst += a + 1;
            /* The 68000 requires even addresses for longword stores. */
            if (count && ((unsigned long)dst & 1)) { *dst++ = bits; --count; }
            while (count >= 4) {
                __asm__ volatile ("move.l %1,(%0)" : : "a"(dst), "d"(word) : "memory", "cc");
                dst += 4;
                count -= 4;
            }
            if (count) memset(dst, bits, count);
        }
#else
        if (b > a + 1) memset(dst + a + 1, bits, b - a - 1);
#endif
    }
}
#endif

/* The native full screen for games with 1-bit art (compact Macintoshes; a colour Mac never enters it). */
#define NAT_W 512
#define NAT_H 342
#define NAT_CW 16
#define NAT_FAR
#define NAT_GLYPH(code, row, x) (gfx_font[(code) - 32][row] & (1 << (x)))
#include "retro_mono_canvas.h"
#define NAT_DRAW(call) if (nat_screen) { call; return; }

static void gfx_put(short x, short y, unsigned char color)
{
#ifdef RETRO_MAC_MONO_BUFFER
    if (gfx_mono) {
        unsigned char *out = gfx_fb + (unsigned)y * MONO_STRIDE + (x >> 3);
        unsigned char mask = (unsigned char)(0x80u >> (x & 7));
        if (mono_black(x, y, color)) *out |= mask;
        else *out &= (unsigned char)~mask;
    } else
#endif
    gfx_fb[(long)y * FB_WIDTH + x] = color & 15;
}

/* Puts a frame buffer pixel (not a logical one), clipped. */
static void gfx_pixel(short x, short y, unsigned char color)
{
    if (x < 0 || y < 0 || x >= FB_WIDTH || y >= FB_HEIGHT) return;
    gfx_put(x, y, color);
    dirty_cell((unsigned char)(x / CELL), (unsigned char)(y / CELL));
}

static void gfx_plot(short x, short y, unsigned char color)
{
    short i, k;
    if (x < 0 || y < 0 || x >= RETRO_GFX_WIDTH || y >= RETRO_GFX_HEIGHT) return;
    for (i = 0; i < HZ; ++i)
        for (k = 0; k < HZ; ++k) gfx_put(x * HZ + k, y * HZ + i, color);
    dirty_cell((unsigned char)(x >> 3), (unsigned char)(y >> 3));
}

#ifdef RETRO_HIRES
static unsigned char native_tile[256];    /* 1: the id has art of its own, define_tile leaves it */
static unsigned char font16[95][16][2];   /* a 16 x 16 font made from the 8 x 8 one (bit 7 leftmost) */

static int font_bit(int c, int x, int y)
{
    return x < 0 || x > 7 || y < 0 || y > 7 ? 0 : (gfx_font[c][y] >> x) & 1;
}

/* The Scale2x rule keeps diagonals smooth. */
static void smooth_font(void)
{
    int c, x, y;
    for (c = 0; c < 95; ++c)
        for (y = 0; y < 8; ++y) {
            unsigned top = 0, bottom = 0;
            for (x = 0; x < 8; ++x) {
                int e = font_bit(c, x, y), b = font_bit(c, x, y - 1), d = font_bit(c, x - 1, y);
                int f = font_bit(c, x + 1, y), h = font_bit(c, x, y + 1);
                int e0 = e, e1 = e, e2 = e, e3 = e;
                if (b != h && d != f) {
                    e0 = d == b ? d : e;
                    e1 = b == f ? f : e;
                    e2 = d == h ? d : e;
                    e3 = h == f ? f : e;
                }
                top = top << 2 | (unsigned)(e0 << 1 | e1);
                bottom = bottom << 2 | (unsigned)(e2 << 1 | e3);
            }
            font16[c][2 * y][0] = (unsigned char)(top >> 8);
            font16[c][2 * y][1] = (unsigned char)top;
            font16[c][2 * y + 1][0] = (unsigned char)(bottom >> 8);
            font16[c][2 * y + 1][1] = (unsigned char)bottom;
        }
}

void retro_gfx_native_picture(unsigned char id, const unsigned char *pixels, unsigned char cells_wide, unsigned char cells_high)
{
    int x, y, row, i;
    if (!gfx_tiles) return;
    for (y = 0; y < cells_high; ++y)
        for (x = 0; x < cells_wide; ++x) {
            unsigned char cell = (unsigned char)(id + y * cells_wide + x);
            unsigned char *tile = gfx_tiles + (long)cell * TILE_BYTES;
            for (row = 0; row < 16; ++row)
                for (i = 0; i < 16; ++i) {
                    unsigned char c = pixels[(long)(y * 16 + row) * 16 * cells_wide + x * 16 + i];
                    tile[row * 16 + i] = c == RETRO_TRANSPARENT ? RETRO_TRANSPARENT : (c & 15);
                }
            native_tile[cell] = 1;
        }
}
#endif

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char *tile = gfx_tiles + (long)id * TILE_BYTES;
    short i;
#ifdef RETRO_HIRES
    if (native_tile[id]) return;
#endif
    for (i = 0; i < TILE_BYTES; ++i) {
        unsigned char c = pixels[(i / CELL / HZ) * 8 + (i % CELL) / HZ];
        tile[i] = c == RETRO_TRANSPARENT ? RETRO_TRANSPARENT : (c & 15);
    }
#ifdef RETRO_MAC_MONO_BUFFER
    if (gfx_mono) {
        unsigned char x, y, phase, colored;
        unsigned char *mask = mono_mask + (unsigned)id * 8u;
        unsigned char *data = mono_data + (unsigned)id * (MONO_PHASES * 8u);
        for (y = 0; y < 8; ++y) {
            mask[y] = 0;
            for (x = 0; x < 8; ++x)
                if (tile[y * 8 + x] != RETRO_TRANSPARENT) mask[y] |= (unsigned char)(0x80u >> x);
            for (phase = 0; phase < MONO_PHASES; ++phase) {
                colored = 0;
                for (x = 0; x < 8; ++x)
                    if ((mask[y] & (0x80u >> x)) && mono_black(x + (phase & 3), y + (phase >> 2), tile[y * 8 + x]))
                        colored |= (unsigned char)(0x80u >> x);
                data[phase * 8 + y] = colored;
            }
        }
    }
#endif
}

void retro_gfx_clear(unsigned char color)
{
    NAT_DRAW(nat_clear(color))
#ifdef RETRO_MAC_MONO_BUFFER
    if (gfx_mono) mono_fill(0, 0, RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, color);
    else
#endif
    memset(gfx_fb, color & 15, (long)FB_WIDTH * FB_HEIGHT);
    memset(gfx_dirty, 255, sizeof gfx_dirty);
}

/* Draws one 8 x 8 tile (transparent pixels leave the frame untouched) at any pixel position. */
static void gfx_blit_tile(short x, short y, const unsigned char *tile)
{
    short ty, tx;
#ifdef RETRO_MAC_MONO_BUFFER
    if (gfx_mono && x >= 0 && x <= RETRO_GFX_WIDTH - 8 && y >= 0 && y <= RETRO_GFX_HEIGHT - 8) {
        unsigned id = (unsigned)((tile - gfx_tiles) >> 6);
        unsigned char *dst = gfx_fb + (unsigned)y * MONO_STRIDE + (x >> 3);
        const unsigned char *mask = mono_mask + id * 8u;
        const unsigned char *data = mono_data + id * (MONO_PHASES * 8u) + ((y & 3) * 4 + (x & 3)) * 8u;
        unsigned char shift = (unsigned char)(x & 7);
        /* Split the tile and opacity mask at the byte boundary. A clipped tile uses the pixel loop. */
        for (ty = 0; ty < 8; ++ty, dst += MONO_STRIDE) {
            *dst = (unsigned char)((*dst & ~(mask[ty] >> shift)) | (data[ty] >> shift));
            if (shift) {
                unsigned char spill = (unsigned char)(mask[ty] << (8 - shift));
                dst[1] = (unsigned char)((dst[1] & ~spill) | (unsigned char)(data[ty] << (8 - shift)));
            }
        }
        dirty_rect(x, y, x + 7, y + 7);
        return;
    }
#endif
    if (x >= 0 && x <= RETRO_GFX_WIDTH - 8 && y >= 0 && y <= RETRO_GFX_HEIGHT - 8) {
        for (ty = 0; ty < CELL; ++ty)
            for (tx = 0; tx < CELL; ++tx)
                if (tile[ty * CELL + tx] != RETRO_TRANSPARENT) gfx_put(x * HZ + tx, y * HZ + ty, tile[ty * CELL + tx]);
        dirty_rect(x, y, x + 7, y + 7);
    } else {
        for (ty = 0; ty < CELL; ++ty)
            for (tx = 0; tx < CELL; ++tx)
                if (tile[ty * CELL + tx] != RETRO_TRANSPARENT) gfx_pixel(x * HZ + tx, y * HZ + ty, tile[ty * CELL + tx]);
    }
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    NAT_DRAW(nat_tile(col, row, id))
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS) return;
    gfx_blit_tile((short)col * 8, (short)row * 8, gfx_tiles + (long)id * TILE_BYTES);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short yy, x1 = x + w, y1 = y + h;
    NAT_DRAW(nat_fill(x, y, w, h, color))
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
    if (x >= x1 || y >= y1) return;
    color &= 15;
#ifdef RETRO_MAC_MONO_BUFFER
    if (gfx_mono) mono_fill(x, y, x1, y1, color);
    else
#endif
    for (yy = y * HZ; yy < y1 * HZ; ++yy)
        memset(gfx_fb + (long)yy * FB_WIDTH + x * HZ, color, (x1 - x) * HZ);
    dirty_rect(x, y, x1 - 1, y1 - 1);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    NAT_DRAW(nat_frame(x, y, w, h, color))
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill(x + w - 1, y, 1, h, color);
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short dx = x2 > x1 ? x2 - x1 : x1 - x2;
    short dy = y2 > y1 ? y2 - y1 : y1 - y2;
    short sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
    long err = (long)dx - dy, e2;
    NAT_DRAW(nat_line(x1, y1, x2, y2, color))
    /* Axis-aligned Bresenham visits a contiguous, inclusive span. Clip before sizing it. */
    if (dy == 0) {
        short left = x1 < x2 ? x1 : x2, right = x1 > x2 ? x1 : x2;
        if (left < 0) left = 0;
        if (right >= RETRO_GFX_WIDTH) right = RETRO_GFX_WIDTH - 1;
        if (left <= right && y1 >= 0 && y1 < RETRO_GFX_HEIGHT)
            retro_gfx_fill(left, y1, right - left + 1, 1, color);
        return;
    }
    if (dx == 0) {
        short top = y1 < y2 ? y1 : y2, bottom = y1 > y2 ? y1 : y2;
        if (top < 0) top = 0;
        if (bottom >= RETRO_GFX_HEIGHT) bottom = RETRO_GFX_HEIGHT - 1;
        if (top <= bottom && x1 >= 0 && x1 < RETRO_GFX_WIDTH)
            retro_gfx_fill(x1, top, 1, bottom - top + 1, color);
        return;
    }
    x1 *= HZ; y1 *= HZ; x2 *= HZ; y2 *= HZ;
    dx *= HZ; dy *= HZ;
    err = (long)dx - dy;
    for (;;)
    {
        gfx_pixel(x1, y1, color);
        if (x1 == x2 && y1 == y2) break;
        e2 = 2 * err;
        if (e2 > -(long)dy) { err -= dy; x1 += sx; }
        if (e2 < (long)dx) { err += dx; y1 += sy; }
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    short x, y, bit;
    unsigned char code, bits, first = col;
    NAT_DRAW(nat_text(col, row, color, text))
    if (row >= RETRO_GFX_ROWS) return;
    while (*text && col < RETRO_GFX_COLS)
    {
        code = (unsigned char)*text++;
        if (code < 32 || code > 126) code = '?';
#ifdef RETRO_HIRES
        (void)bits;
        for (y = 0; y < 16; ++y)
            for (bit = 0; bit < 16; ++bit)
                gfx_put((short)col * 16 + bit, (short)row * 16 + y,
                        (font16[code - 32][y][bit >> 3] & (0x80 >> (bit & 7))) ? color : 0);
#else
        for (y = 0; y < 8; ++y)
        {
            bits = gfx_font[code - 32][y];
            for (bit = 0; bit < 8; ++bit)
                gfx_put((short)col * 8 + bit, (short)row * 8 + y, (bits & (1 << bit)) ? color : 0);
        }
#endif
        ++col;
    }
    if (col > first) dirty_rect(first * 8, row * 8, col * 8 - 1, row * 8 + 7);
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id,
                         unsigned char w_tiles, unsigned char h_tiles)
{
    NAT_DRAW(nat_sprite(slot, x, y, id, w_tiles, h_tiles))
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    if (w_tiles < 1) w_tiles = 1;
    if (h_tiles < 1) h_tiles = 1;
    if (w_tiles > 4) w_tiles = 4;
    if (h_tiles > 4) h_tiles = 4;
    gfx_sprites[slot].x = x;
    gfx_sprites[slot].y = y;
    gfx_sprites[slot].id = id;
    gfx_sprites[slot].w = w_tiles;
    gfx_sprites[slot].h = h_tiles;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

#ifdef RETRO_MAC_MONO_BUFFER
static void mono_sprite_under(unsigned char slot, const GfxSprite *s, int save)
{
    short y, left = s->sx >> 3, bytes = ((s->sx + s->sw - 1) >> 3) - left + 1;
    unsigned char *fb = gfx_fb + (unsigned)s->sy * MONO_STRIDE + left;
    unsigned char *under = gfx_under + (unsigned)slot * (32u * MONO_SAVE_STRIDE);
    for (y = 0; y < s->sh; ++y) {
        if (save) memcpy(under, fb, bytes);
        else memcpy(fb, under, bytes);
        fb += MONO_STRIDE;
        under += MONO_SAVE_STRIDE;
    }
}
#endif

static void gfx_sprites_draw(void)
{
    unsigned char slot, tx, ty;
    short px, py, y;
    GfxSprite *s;
    unsigned char *under;
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot)
    {
        s = &gfx_sprites[slot];
        s->sw = 0;
        if (s->id == RETRO_TRANSPARENT || s->w == 0) continue;
        s->sx = s->x < 0 ? 0 : s->x;
        s->sy = s->y < 0 ? 0 : s->y;
        s->sw = (s->x + s->w * 8 > RETRO_GFX_WIDTH ? RETRO_GFX_WIDTH : s->x + s->w * 8) - s->sx;
        s->sh = (s->y + s->h * 8 > RETRO_GFX_HEIGHT ? RETRO_GFX_HEIGHT : s->y + s->h * 8) - s->sy;
        if (s->sw <= 0 || s->sh <= 0) { s->sw = 0; continue; }
#ifdef RETRO_MAC_MONO_BUFFER
        if (gfx_mono) mono_sprite_under(slot, s, 1);
        else
#endif
        {
            under = gfx_under + slot * UNDER_BYTES;
            for (y = 0; y < s->sh * HZ; ++y)
                memcpy(under + (long)y * UNDER_STRIDE, gfx_fb + (long)(s->sy * HZ + y) * FB_WIDTH + s->sx * HZ,
                       (size_t)(s->sw * HZ));
        }
        for (ty = 0; ty < s->h; ++ty)
            for (tx = 0; tx < s->w; ++tx)
            {
                unsigned tile = (unsigned)s->id + (unsigned)ty * s->w + tx;
                if (tile > 255u) continue;
                px = s->x + tx * 8;
                py = s->y + ty * 8;
                gfx_blit_tile(px, py, gfx_tiles + (long)tile * TILE_BYTES);
            }
    }
}

static void gfx_sprites_remove(void)
{
    unsigned char slot;
    short y;
    GfxSprite *s;
    for (slot = RETRO_GFX_MAX_SPRITES; slot-- > 0;)
    {
        s = &gfx_sprites[slot];
        if (s->sw <= 0) continue;
#ifdef RETRO_MAC_MONO_BUFFER
        if (gfx_mono) { mono_sprite_under(slot, s, 0); continue; }
#endif
        for (y = 0; y < s->sh * HZ; ++y)
            memcpy(gfx_fb + (long)(s->sy * HZ + y) * FB_WIDTH + s->sx * HZ,
                   gfx_under + slot * UNDER_BYTES + (long)y * UNDER_STRIDE, (size_t)(s->sw * HZ));
    }
}

static void gfx_core_init(void)
{
    memset(gfx_dirty, 255, sizeof gfx_dirty);
    memset(gfx_sprites, 0, sizeof gfx_sprites);
    {
        unsigned char slot;
        for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot) gfx_sprites[slot].id = RETRO_TRANSPARENT;
    }
    memset(gfx_tiles, RETRO_TRANSPARENT, 256L * TILE_BYTES);
#ifdef RETRO_HIRES
    memset(native_tile, 0, sizeof native_tile);
    smooth_font();
#endif
}

/* Converts a dirty rectangle of cells to the screen. */
static void gfx_flush_cells(short left, short top, short right, short bottom);
static void gfx_wait_tick(void);
static void nat_present(void);

void retro_gfx_present(void)
{
    unsigned char slot;
    GfxSprite *s;
#ifdef RETRO_FPS
    fps_draw(TickCount(), 60);
#endif
    if (nat_screen) {
        gfx_wait_tick();
        nat_present();
        return;
    }
    gfx_sprites_draw();
    gfx_wait_tick();
    dirty_flush(gfx_flush_cells);
    gfx_sprites_remove();
    /* The screen still shows the sprites where the frame no longer has them: refresh those cells next time. */
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot)
    {
        s = &gfx_sprites[slot];
        if (s->sw > 0) dirty_rect(s->sx, s->sy, s->sx + s->sw - 1, s->sy + s->sh - 1);
    }
}

/* ---- Macintosh part ------------------------------------------------------------------------------------- */

static WindowPtr gfx_window;
static short gfx_scale = 1;
static int gfx_color;
static GWorldPtr gfx_world;
static PixMapHandle gfx_pixmap;
static BitMap gfx_bitmap;
static unsigned char *gfx_base;
static unsigned long gfx_row_bytes;
static unsigned long gfx_last_tick;
static int gfx_toolbox_ready;

static void gfx_set_pascal(unsigned char *out, const char *text)
{
    unsigned short length = 0;
    while (length < 255 && text[length]) { out[length + 1] = (unsigned char)text[length]; ++length; }
    out[0] = (unsigned char)length;
}

/* Builds one native row (1-bit dithered, or 4-bit indexed) for logical row ly into gfx_base at native row ly*scale
 * and repeats it for the other scale-1 rows. */
static void gfx_convert_row(short ly, short left, short right)
{
    unsigned char *row = gfx_base + (unsigned long)ly * gfx_scale * gfx_row_bytes;
    const unsigned char *src = gfx_fb + (long)ly * FB_WIDTH;
    short lx, k, shift = gfx_color ? 1 : 3;
    unsigned offset = (left * gfx_scale) >> shift;
    unsigned bytes = ((right - left) * gfx_scale) >> shift;
    unsigned long nx;
    unsigned char c;
    memset(row + offset, 0, bytes);
    if (gfx_color)
    {
        for (lx = left; lx < right; ++lx)
        {
            c = src[lx];
            for (k = 0; k < gfx_scale; ++k)
            {
                nx = (unsigned long)lx * gfx_scale + k;
                if (nx & 1) row[nx >> 1] |= c; else row[nx >> 1] |= (unsigned char)(c << 4);
            }
        }
    }
    else
    {
        for (lx = left; lx < right; ++lx)
        {
            if (gfx_luma[src[lx]] > gfx_bayer[ly & 3][lx & 3]) continue;   /* lit pixels stay white (bit 0) */
            for (k = 0; k < gfx_scale; ++k)
            {
                nx = (unsigned long)lx * gfx_scale + k;
                row[nx >> 3] |= (unsigned char)(0x80 >> (nx & 7));
            }
        }
    }
    for (k = 1; k < gfx_scale; ++k) memcpy(row + (unsigned long)k * gfx_row_bytes + offset, row + offset, bytes);
}

static void gfx_copy_cells(short left, short top, short right, short bottom)
{
    Rect area;
    BitMap *source = gfx_color ? (BitMap *)*gfx_pixmap : &gfx_bitmap;
    BitMap *target;
    SetRect(&area, left * CELL * gfx_scale, top * CELL * gfx_scale, right * CELL * gfx_scale, bottom * CELL * gfx_scale);
    SetPort(gfx_window);
    target = gfx_color ? (BitMap *)*((CGrafPtr)gfx_window)->portPixMap : &((GrafPtr)gfx_window)->portBits;
    CopyBits(source, target, &area, &area, srcCopy, 0);
}

static void gfx_flush_cells(short left, short top, short right, short bottom)
{
    short y;
#ifdef RETRO_MAC_MONO_BUFFER
    if (gfx_mono) {
        for (y = top * 8; y < bottom * 8; ++y)
            memcpy(gfx_base + (unsigned)y * MONO_STRIDE + left,
                   gfx_fb + (unsigned)y * MONO_STRIDE + left, right - left);
    } else
#endif
    for (y = top * CELL; y < bottom * CELL; ++y) gfx_convert_row(y, left * CELL, right * CELL);
    gfx_copy_cells(left, top, right, bottom);
}

/* The native screen: a full-screen window over the menu bar; changed rows are copied with ink as black pixels
 * turned round, so that lit pixels are white as on the other 1-bit screens. */
static unsigned char *nat_shown;
static BitMap nat_bitmap;
static short nat_saved_menu_height;
static RgnHandle nat_saved_gray;

static void nat_present(void)
{
    Rect area;
    unsigned long i, end;
    nat_compose();
    if (nat_show_bottom <= nat_show_top) return;
    end = (unsigned long)nat_show_bottom * NAT_STRIDE_BYTES;
    for (i = (unsigned long)nat_show_top * NAT_STRIDE_BYTES; i < end; ++i) nat_shown[i] = (unsigned char)~nat_out[i];
    SetRect(&area, 0, nat_show_top, NAT_W, nat_show_bottom);
    SetPort(gfx_window);
    CopyBits(&nat_bitmap, &((GrafPtr)gfx_window)->portBits, &area, &area, srcCopy, 0);
}

#ifndef RETRO_HIRES   /* the high-resolution editions have colour art, not the 1-bit native screen */
int retro_gfx_mono_active(void)
{
    return nat_screen != 0;
}

void retro_gfx_mono_begin(void)
{
    unsigned char *screen, *out;
    Rect bounds;
    if (nat_screen || gfx_color) return;
    screen = (unsigned char *)NewPtr((long)NAT_SIZE);
    out = (unsigned char *)NewPtr((long)NAT_SIZE);
    nat_shown = (unsigned char *)NewPtrClear((long)NAT_SIZE);
    if (!screen || !out || !nat_shown) {
        if (screen) DisposePtr((Ptr)screen);
        if (out) DisposePtr((Ptr)out);
        if (nat_shown) DisposePtr((Ptr)nat_shown);
        nat_shown = 0;
        return;
    }
    SetRect(&bounds, 0, 0, NAT_W, NAT_H);
    /* Cover the menu bar: no menu bar height, and the desktop region is the whole screen. */
    nat_saved_menu_height = *(short *)0x0BAA;
    *(short *)0x0BAA = 0;
    nat_saved_gray = NewRgn();
    CopyRgn(GetGrayRgn(), nat_saved_gray);
    RectRgn(GetGrayRgn(), &qd.screenBits.bounds);
    nat_bitmap.baseAddr = (Ptr)nat_shown;
    nat_bitmap.rowBytes = NAT_STRIDE_BYTES;
    nat_bitmap.bounds = bounds;
    DisposeWindow(gfx_window);
    gfx_window = NewWindow(0, &bounds, "\\p", true, plainDBox, (WindowPtr)-1, false, 0);
    SetPort(gfx_window);
    PaintRect(&bounds);
    nat_start(screen, out);
}

void retro_gfx_mono_picture(unsigned char id, const unsigned char *bits, const unsigned char *mask,
                            unsigned char row_bytes, unsigned char cells_wide, unsigned char cells_high)
{
    retro_gfx_mono_begin();
    nat_register(id, bits, mask, row_bytes, cells_wide, cells_high);
}
#endif

static void gfx_wait_tick(void)
{
    unsigned long now;
    do { now = TickCount(); } while (now == gfx_last_tick);
    gfx_last_tick = now;
}

/* A normal Macintosh application has a menu bar: the Apple menu (About and the desk accessories) and File > Quit. */
static MenuHandle gfx_apple_menu;

static void gfx_menus(const unsigned char *title)
{
    MenuHandle file;
    unsigned char about[280];
    unsigned short n, i;
    static const char prefix[] = "About ";
    for (i = 0; i < 6; ++i) about[i + 1] = (unsigned char)prefix[i];
    for (n = 0; n < title[0] && n < 60; ++n) about[7 + n] = title[n + 1];
    about[0] = (unsigned char)(6 + n);
    gfx_apple_menu = NewMenu(128, "\p\024");
    AppendMenu(gfx_apple_menu, about);
    AppendMenu(gfx_apple_menu, "\p(-");
    AppendResMenu(gfx_apple_menu, 'DRVR');
    InsertMenu(gfx_apple_menu, 0);
    file = NewMenu(129, "\pFile");
    AppendMenu(file, "\pQuit/Q");
    InsertMenu(file, 0);
    DrawMenuBar();
}

/* A chosen menu item; 1 for Quit. */
static int gfx_menu_choice(long choice)
{
    short menu = (short)(choice >> 16), item = (short)(choice & 0xFFFF);
    unsigned char name[256];
    if (menu == 128 && item > 2) {
        GetMenuItemText(gfx_apple_menu, item, name);
        OpenDeskAcc(name);
    }
    HiliteMenu(0);
    return menu == 129 && item == 1;
}

int retro_gfx_open(const char *title)
{
    Rect bounds;
    unsigned char window_title[256];
    long answer;
    short width, height, scale;
    unsigned long bytes;

    if (!gfx_toolbox_ready)
    {
        InitGraf(&qd.thePort);
        InitFonts();
        InitWindows();
        InitMenus();
        TEInit();
        InitDialogs(0);
        InitCursor();
        gfx_toolbox_ready = 1;
    }
    gfx_color = Gestalt(gestaltQuickdrawVersion, &answer) == noErr && answer >= gestalt8BitQD &&
                TestDeviceAttribute(GetMainDevice(), 0);
    width = qd.screenBits.bounds.right - qd.screenBits.bounds.left;
    height = qd.screenBits.bounds.bottom - qd.screenBits.bounds.top;
    scale = (width - 8) / RETRO_GFX_WIDTH;
    if ((height - 60) / RETRO_GFX_HEIGHT < scale) scale = (height - 60) / RETRO_GFX_HEIGHT;
    gfx_scale = scale < 1 || HZ > 1 ? 1 : (scale > 4 ? 4 : scale);

#ifdef RETRO_MAC_MONO_BUFFER
    gfx_mono = !gfx_color && gfx_scale == 1 && HZ == 1;
    if (gfx_mono) {
        mono_data = (unsigned char *)NewPtr(256L * MONO_PHASES * 8L);
        mono_mask = (unsigned char *)NewPtrClear(256L * 8L);
        if (!mono_data || !mono_mask) {
            if (mono_data) DisposePtr((Ptr)mono_data);
            if (mono_mask) DisposePtr((Ptr)mono_mask);
            mono_data = mono_mask = 0;
            gfx_mono = 0;
        } else memset(mono_data, 0, 256u * MONO_PHASES * 8u);
    }
    gfx_fb = (unsigned char *)NewPtrClear(gfx_mono ? (long)MONO_STRIDE * RETRO_GFX_HEIGHT : (long)FB_WIDTH * FB_HEIGHT);
    gfx_under = (unsigned char *)NewPtr((long)RETRO_GFX_MAX_SPRITES * (gfx_mono ? 32 * MONO_SAVE_STRIDE : UNDER_BYTES));
#else
    gfx_fb = (unsigned char *)NewPtrClear((long)FB_WIDTH * FB_HEIGHT);
    gfx_under = (unsigned char *)NewPtr(RETRO_GFX_MAX_SPRITES * UNDER_BYTES);
#endif
    gfx_tiles = (unsigned char *)NewPtr(256L * TILE_BYTES);
    if (!gfx_fb || !gfx_tiles || !gfx_under) { retro_gfx_close(); return -1; }
    gfx_core_init();

    SetRect(&bounds, 0, 0, FB_WIDTH * gfx_scale, FB_HEIGHT * gfx_scale);
    gfx_world = 0;
    if (gfx_color)
    {
        long entries = 16, i;
        CTabHandle table = (CTabHandle)NewHandleClear(8L + entries * 8L);
        if (table)
        {
            (*table)->ctSeed = GetCTSeed();
            (*table)->ctFlags = 0;
            (*table)->ctSize = (short)(entries - 1);
            for (i = 0; i < entries; ++i)
            {
                (*table)->ctTable[i].value = (short)i;
                (*table)->ctTable[i].rgb.red = (unsigned short)(gfx_rgb[i][0] * 257);
                (*table)->ctTable[i].rgb.green = (unsigned short)(gfx_rgb[i][1] * 257);
                (*table)->ctTable[i].rgb.blue = (unsigned short)(gfx_rgb[i][2] * 257);
            }
            if (NewGWorld(&gfx_world, 4, &bounds, table, 0, 0) != noErr) gfx_world = 0;
            DisposeHandle((Handle)table);
        }
        if (gfx_world)
        {
            gfx_pixmap = GetGWorldPixMap(gfx_world);
            LockPixels(gfx_pixmap);
            gfx_base = (unsigned char *)GetPixBaseAddr(gfx_pixmap);
            gfx_row_bytes = (unsigned long)((*gfx_pixmap)->rowBytes & 0x3FFF);
        }
        else gfx_color = 0;
    }
    if (!gfx_color)
    {
        gfx_row_bytes = (unsigned long)(((FB_WIDTH * gfx_scale + 15) / 16) * 2);
        bytes = gfx_row_bytes * FB_HEIGHT * gfx_scale;
        gfx_base = (unsigned char *)NewPtrClear((long)bytes);
        if (!gfx_base) return -1;
        gfx_bitmap.baseAddr = (Ptr)gfx_base;
        gfx_bitmap.rowBytes = (short)gfx_row_bytes;
        gfx_bitmap.bounds = bounds;
    }

    gfx_set_pascal(window_title, title ? title : "Game");
    SetRect(&bounds, (width - FB_WIDTH * gfx_scale) / 2, 42,
            (width - FB_WIDTH * gfx_scale) / 2 + FB_WIDTH * gfx_scale,
            42 + FB_HEIGHT * gfx_scale);
    gfx_window = gfx_color
        ? NewCWindow(0, &bounds, window_title, true, noGrowDocProc, (WindowPtr)-1, true, 0)
        : NewWindow(0, &bounds, window_title, true, noGrowDocProc, (WindowPtr)-1, true, 0);
    if (!gfx_window) return -1;
    gfx_menus(window_title);
    SetPort(gfx_window);
#ifdef RETRO_FPS
    fps_reset(TickCount());
#endif
    gfx_last_tick = TickCount();
    retro_gfx_clear(RETRO_BLACK);
    retro_gfx_present();
    return 0;
}

static SndChannelPtr gfx_snd_channel;
static unsigned char gfx_snd_state;   /* 0 = not tried, 1 = open, 2 = unavailable */

void retro_gfx_close(void)
{
    if (gfx_snd_state == 1) SndDisposeChannel(gfx_snd_channel, true);
    gfx_snd_state = 0;
    if (gfx_window) DisposeWindow(gfx_window);
    gfx_window = 0;
    if (nat_screen) {
        CopyRgn(nat_saved_gray, GetGrayRgn());
        DisposeRgn(nat_saved_gray);
        *(short *)0x0BAA = nat_saved_menu_height;
        DisposePtr((Ptr)nat_screen);
        DisposePtr((Ptr)nat_out);
        DisposePtr((Ptr)nat_shown);
        nat_screen = nat_out = nat_shown = 0;
    }
    if (gfx_world) DisposeGWorld(gfx_world);
    else if (gfx_base) DisposePtr((Ptr)gfx_base);
    gfx_world = 0;
    gfx_base = 0;
    if (gfx_fb) DisposePtr((Ptr)gfx_fb);
    if (gfx_tiles) DisposePtr((Ptr)gfx_tiles);
    if (gfx_under) DisposePtr((Ptr)gfx_under);
    gfx_fb = gfx_tiles = gfx_under = 0;
#ifdef RETRO_MAC_MONO_BUFFER
    if (mono_data) DisposePtr((Ptr)mono_data);
    if (mono_mask) DisposePtr((Ptr)mono_mask);
    mono_data = mono_mask = 0;
#endif
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = (unsigned short)(FB_WIDTH * gfx_scale);
    info->native_height = (unsigned short)(FB_HEIGHT * gfx_scale);
    info->colors = gfx_color ? 16 : 2;
    info->scale = (unsigned char)gfx_scale;
    info->hardware_sprites = 0;
    info->dithered = gfx_color ? 0 : 1;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_beep(void)
{
    SysBeep(5);
}

/* Background tones (retro_sound.h): one Sound Manager channel with the note synthesiser (the square wave one), played by freqCmd (MIDI
 * note numbers) until the next quietCmd. Needs the Sound Manager (System 6.0.8 or later; Gestalt reports it); without it
 * the tones stay silent. Noise has no counterpart on this synthesiser and sounds as a tone. */
static void gfx_snd_open(void)
{
    long attributes;
    gfx_snd_state = 2;
    if (Gestalt(gestaltSoundAttr, &attributes) != noErr) return;
    if (SndNewChannel(&gfx_snd_channel, noteSynth, 0x0080L, 0) == noErr) gfx_snd_state = 1;
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    SndCommand command;
    (void)voice;
    (void)noise;
    if (!gfx_snd_state) gfx_snd_open();
    if (gfx_snd_state != 1) return;
    command.cmd = quietCmd;
    command.param1 = 0;
    command.param2 = 0;
    SndDoImmediate(gfx_snd_channel, &command);
    if (!note) return;
    command.cmd = freqCmd;
    command.param1 = 0;
    command.param2 = note;
    SndDoImmediate(gfx_snd_channel, &command);
}

#ifdef RETRO_MARS_POINTER
static unsigned char mars_option_click;
unsigned char retro_mars_pointer(short *x, short *y)
{
    Point mouse;
    if (!gfx_window || gfx_window != FrontWindow()) return 0;
    SetPort(gfx_window);
    GetMouse(&mouse);
    *x = mouse.h / (gfx_scale * HZ); *y = mouse.v / (gfx_scale * HZ);
    return Button() ? (mars_option_click ? 2 : 1) : 0;
}
#endif

static int poll_key(int physical)
{
    EventRecord event;
    WindowPtr clicked;
    short part;
    int key, raw;
    if (!WaitNextEvent(everyEvent, &event, 0, 0)) return 0;
    switch (event.what)
    {
    case keyDown:
    case autoKey:
        key = (int)(event.message & charCodeMask);
        if (event.modifiers & cmdKey) {
            if (gfx_menu_choice(MenuKey((short)key))) return RETRO_QUIT;
            return (key == 'w' || key == 'W') ? RETRO_QUIT : 0;
        }
        if (physical) {
            static const unsigned char function_keys[] = {122, 120, 99, 118, 96, 97, 98, 100, 101, 109};
            raw = (int)((event.message >> 8) & 255);
            for (part = 0; part < 10; ++part) if (raw == function_keys[part]) return 276 + part;
            if (key == 0x1E) return 272;
            if (key == 0x1F) return 273;
            if (key == 0x1C) return 274;
            if (key == 0x1D) return 275;
            return key;
        }
        switch (key)
        {
        case 0x1C: return 'a';
        case 0x1D: return 'd';
        case 0x1E: return 'w';
        case 0x1F: return 's';

        }
        return key;
    case updateEvt:
        if ((WindowPtr)event.message != gfx_window) return 0;
        SetPort(gfx_window);
        BeginUpdate(gfx_window);
        gfx_copy_cells(0, 0, RETRO_GFX_COLS, RETRO_GFX_ROWS);
        EndUpdate(gfx_window);
        return RETRO_REDRAW;
    case mouseDown:
        part = FindWindow(event.where, &clicked);
        if (part == inMenuBar) return gfx_menu_choice(MenuSelect(event.where)) ? RETRO_QUIT : 0;
        if (part == inSysWindow) SystemClick(&event, clicked);
        if (part == inGoAway && clicked == gfx_window && TrackGoAway(gfx_window, event.where)) return RETRO_QUIT;
        if (part == inDrag && clicked == gfx_window) DragWindow(gfx_window, event.where, &qd.screenBits.bounds);
        else if (part == inContent && clicked == gfx_window)
        {
#ifdef RETRO_MARS_POINTER
            mars_option_click = (event.modifiers & optionKey) != 0;
#endif
            if (gfx_window != FrontWindow()) SelectWindow(gfx_window);
            else if (!physical) return (event.modifiers & (shiftKey | optionKey)) ? 'e' : ' ';
        }
        break;
    }
    return 0;
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }
