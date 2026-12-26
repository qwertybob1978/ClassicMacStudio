/* DOS (Open Watcom, 16-bit, large model) backend of the portable graphics level, see retro_gfx.h.
 *
 * The display mode is chosen when compiling, no FreeRTOS or other runtime is needed:
 *   (default)       -DGFX_VGA   VGA mode 13h 320 x 200 x 256; the frame is centred, logical colours 0..15 are
 *                               loaded into DAC entries 0..15 (C64 palette), scale 1.
 *                   -DGFX_CGA4  CGA 320 x 200, 4 colours (palette 1 high intensity: black, cyan, magenta, white);
 *                               every logical colour is a 4 x 4 ordered dither of two of them, scale 1.
 *                   -DGFX_CGA2  CGA 640 x 200 monochrome; ordered dither, pixels doubled horizontally (512 x 192).
 *                   -DGFX_HERC  Hercules 720 x 348 monochrome; ordered dither, 2 x horizontally and 3:2
 *                               vertically (512 x 288), which gives nearly square pixels on a monochrome monitor.
 * Only changed rows are converted. The keyboard uses INT 16h (cursor keys become w a s d, Esc is RETRO_QUIT).
 * The mouse (INT 33h through dos_mouse.h, when a driver is present) draws a pointer in the frame, gives ' ' (left
 * button) and 'e' (right button), or the key of the click hotspot under the pointer (retro_gfx_mouse_hotspots), and
 * can be read directly with retro_gfx_mouse(). Without a driver everything stays keyboard only.
 * Hercules: the driver takes the mode for text mode, so it reports the 640 x 200 text space; the position is the
 * fixed mapping of that space onto 720 x 348 (dos_mouse.h, "text80x25" -> "herc720x348"), which is what the driver
 * defines on real hardware. Only in an emulator (DOS variable CSEMU=1 or a MOUSE.CAL file; see dosmouse_emulator) the
 * motion counters refine it and F9 starts a corner calibration (retro_gfx_mouse_calibrate, stored in MOUSE.CAL).
 */
#include <bios.h>
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <stdio.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_gfx_fps.h"
#include "dos_mouse.h"

#ifdef RETRO_FPS
static unsigned long fps_ticks(void)
{
    unsigned long ticks;
    _bios_timeofday(_TIME_GETCLOCK, &ticks);
    return ticks;
}
#endif

#if !defined(GFX_VGA) && !defined(GFX_CGA4) && !defined(GFX_CGA2) && !defined(GFX_HERC)
#define GFX_VGA 1
#endif
#ifdef RETRO_HCM
#include "hcm_palette.h"
#if defined(GFX_VGA)
#define GFX_PEN(color) (color)
#else
#define GFX_PEN(color) hcm_legacy_pens[color]
#endif
#else
#define GFX_PEN(color) ((color) & 15)
#endif

/* ---- Shared drawing core (as in retro_gfx_mac.c; this copy also draws the mouse pointer) ---------------------------------
 * A 256 x 192 logical frame buffer of colour indices is drawn into by every call. retro_gfx_present() composes
 * the sprites over it, converts only the rows that changed to the native screen format (gfx_flush_cells, supplied
 * by the platform part below) and then takes the sprites away again, so the buffer never holds sprite pixels.
 */

static unsigned char *gfx_fb;       /* 256 x 192 colour indices */
static unsigned char *gfx_tiles;    /* 256 tiles x 64 */
static unsigned char *gfx_under;    /* save-under for sprites, 32 x 32 per slot */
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

#if defined(RETRO_DOS_PACKED) && !defined(GFX_VGA)
#define GFX_PACKED 1
#define GFX_STRIDE (RETRO_GFX_WIDTH / 4)
static unsigned char gfx_pack_pen(short x, short y, unsigned char color);
#else
#define GFX_STRIDE RETRO_GFX_WIDTH
#endif

/* Packed get/put operate on native pens, so save-under restores the exact dithered bits. */
static unsigned char gfx_read_pixel(short x, short y)
{
#ifdef GFX_PACKED
    return (gfx_fb[(unsigned)y * GFX_STRIDE + (unsigned)(x >> 2)] >> (6 - 2 * (x & 3))) & 3;
#else
    return gfx_fb[(unsigned)y * GFX_STRIDE + (unsigned)x];
#endif
}

static void gfx_write_pixel(short x, short y, unsigned char pen)
{
#ifdef GFX_PACKED
    unsigned char *dst = gfx_fb + (unsigned)y * GFX_STRIDE + (x >> 2);
    unsigned char shift = (unsigned char)(6 - 2 * (x & 3));
    *dst = (unsigned char)((*dst & ~(3u << shift)) | (pen << shift));
#else
    gfx_fb[(unsigned)y * GFX_STRIDE + (unsigned)x] = pen;
#endif
}

#if defined(GFX_HERC)
/* The native page for games with 1-bit art: 32 x 24 cells of 22 x 14 pixels, built in far memory and copied by rows. */
#include <malloc.h>
#if defined(RETRO_DWM)
#include "dwm.h"
#define GFX_FAR_ALLOC(n) dwm_alloc(n)
#else
#define GFX_FAR_ALLOC(n) _fmalloc(n)
#endif
#define NAT_W 720
#define NAT_H 348
#define NAT_CW 22
#define NAT_FAR __far
#define NAT_GLYPH(code, row, x) (gfx_font[(code) - 32][row] & (1 << (x)))
#include "retro_mono_canvas.h"

int retro_gfx_mono_active(void)
{
    return nat_screen != 0;
}

void retro_gfx_mono_begin(void)
{
    unsigned char __far *screen, __far *out;
    if (nat_screen) return;
#if defined(RETRO_DWM)
    if (dwm_screen()->width < 32 * NAT_CW || dwm_screen()->height - dwm_screen()->menu_height < 24 * 14) return;
#endif
    screen = (unsigned char __far *)GFX_FAR_ALLOC(NAT_SIZE);
    out = (unsigned char __far *)GFX_FAR_ALLOC(NAT_SIZE);
    if (screen && out) { nat_start(screen, out); return; }
#if !defined(RETRO_DWM)
    if (screen) _ffree(screen);
    if (out) _ffree(out);
#endif
}

void retro_gfx_mono_picture(unsigned char id, const unsigned char *bits, const unsigned char *mask,
                            unsigned char row_bytes, unsigned char cells_wide, unsigned char cells_high)
{
    retro_gfx_mono_begin();
    nat_register(id, bits, mask, row_bytes, cells_wide, cells_high);
}

#if defined(RETRO_DWM)
static void nat_present(void);
#else
static void nat_present(void)
{
    short y;
    nat_compose();
    for (y = nat_show_top; y < nat_show_bottom; ++y)
        _fmemcpy(MK_FP(0xB000, (unsigned)((y & 3) * 0x2000u) + (unsigned)(y >> 2) * 90u),
                 nat_out + (unsigned)y * NAT_STRIDE_BYTES, NAT_STRIDE_BYTES);
}
#endif
#define NAT_DRAW(call) if (nat_screen) { call; return; }
#else
#define NAT_DRAW(call)
#endif

static void gfx_put(short x, short y, unsigned char color)
{
#if defined(GFX_PACKED)
    gfx_write_pixel(x, y, gfx_pack_pen(x, y, color & 15));
#elif defined(RETRO_HCM) && defined(GFX_VGA)
    gfx_write_pixel(x, y, color);
#else
    gfx_write_pixel(x, y, color & 15);
#endif
}

static void gfx_plot(short x, short y, unsigned char color)
{
    if (x < 0 || y < 0 || x >= RETRO_GFX_WIDTH || y >= RETRO_GFX_HEIGHT) return;
    gfx_put(x, y, color);
    dirty_cell((unsigned char)(x >> 3), (unsigned char)(y >> 3));
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char *tile = gfx_tiles + (unsigned)id * 64u;
    unsigned char i;
    for (i = 0; i < 64; ++i) tile[i] = pixels[i] == RETRO_TRANSPARENT ? RETRO_TRANSPARENT : GFX_PEN(pixels[i]);
}

void retro_gfx_clear(unsigned char color)
{
    NAT_DRAW(nat_clear(color))
#ifdef GFX_PACKED
    retro_gfx_fill(0, 0, RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, color);
#else
    memset(gfx_fb, color & 15, (unsigned)RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT);
    memset(gfx_dirty, 255, sizeof gfx_dirty);
#endif
}

/* Draws one 8 x 8 tile (transparent pixels leave the frame untouched) at any pixel position. */
static void gfx_blit_tile(short x, short y, const unsigned char *tile)
{
    short ty, tx;
    if (x >= 0 && x <= RETRO_GFX_WIDTH - 8 && y >= 0 && y <= RETRO_GFX_HEIGHT - 8) {
        for (ty = 0; ty < 8; ++ty)
            for (tx = 0; tx < 8; ++tx)
                if (tile[ty * 8 + tx] != RETRO_TRANSPARENT) gfx_put(x + tx, y + ty, tile[ty * 8 + tx]);
        dirty_rect(x, y, x + 7, y + 7);
    } else {
        for (ty = 0; ty < 8; ++ty)
            for (tx = 0; tx < 8; ++tx)
                if (tile[ty * 8 + tx] != RETRO_TRANSPARENT) gfx_plot(x + tx, y + ty, tile[ty * 8 + tx]);
    }
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    NAT_DRAW(nat_tile(col, row, id))
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS) return;
    gfx_blit_tile((short)col * 8, (short)row * 8, gfx_tiles + (unsigned)id * 64u);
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
#ifdef GFX_PACKED
    for (yy = y; yy < y1; ++yy) {
        short xx = x;
        unsigned char pattern = (unsigned char)((gfx_pack_pen(0, yy, color) << 6) |
            (gfx_pack_pen(1, yy, color) << 4) | (gfx_pack_pen(2, yy, color) << 2) |
            gfx_pack_pen(3, yy, color));
        while (xx < x1 && (xx & 3)) {
            gfx_write_pixel(xx, yy, gfx_pack_pen(xx, yy, color));
            ++xx;
        }
        if (x1 - xx >= 4) {
            memset(gfx_fb + (unsigned)yy * GFX_STRIDE + (xx >> 2), pattern, (x1 - xx) >> 2);
            xx = x1 & ~3;
        }
        for (; xx < x1; ++xx) gfx_write_pixel(xx, yy, gfx_pack_pen(xx, yy, color));
    }
#else
    for (yy = y; yy < y1; ++yy)
        memset(gfx_fb + (unsigned)yy * RETRO_GFX_WIDTH + (unsigned)x, color, x1 - x);
#endif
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
#if !defined(RETRO_HCM) || !defined(GFX_VGA)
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
#endif
    for (;;)
    {
        gfx_plot(x1, y1, color);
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
        for (y = 0; y < 8; ++y)
        {
            bits = gfx_font[code - 32][y];
            for (bit = 0; bit < 8; ++bit)
                gfx_put((short)col * 8 + bit, (short)row * 8 + y, (bits & (1 << bit)) ? color : 0);
        }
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
        under = gfx_under + (unsigned)slot * 1024u;
        for (y = 0; y < s->sh; ++y)
#ifdef GFX_PACKED
        {
            short col;
            for (col = 0; col < s->sw; ++col)
                under[(unsigned)y * 32u + col] = gfx_read_pixel(s->sx + col, s->sy + y);
        }
#else
            memcpy(under + (unsigned)y * 32u, gfx_fb + (unsigned)(s->sy + y) * RETRO_GFX_WIDTH + (unsigned)s->sx,
                   (unsigned)s->sw);
#endif
        for (ty = 0; ty < s->h; ++ty)
            for (tx = 0; tx < s->w; ++tx)
            {
                unsigned tile = (unsigned)s->id + (unsigned)ty * s->w + tx;
                if (tile > 255u) continue;
                px = s->x + tx * 8;
                py = s->y + ty * 8;
                gfx_blit_tile(px, py, gfx_tiles + tile * 64u);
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
        for (y = 0; y < s->sh; ++y)
#ifdef GFX_PACKED
        {
            short col;
            const unsigned char *under = gfx_under + (unsigned)slot * 1024u + (unsigned)y * 32u;
            for (col = 0; col < s->sw; ++col)
                gfx_write_pixel(s->sx + col, s->sy + y, under[col]);
        }
#else
            memcpy(gfx_fb + (unsigned)(s->sy + y) * RETRO_GFX_WIDTH + (unsigned)s->sx,
                   gfx_under + (unsigned)slot * 1024u + (unsigned)y * 32u, (unsigned)s->sw);
#endif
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
    memset(gfx_tiles, RETRO_TRANSPARENT, 256u * 64u);
}

/* Converts a dirty rectangle of cells to the screen. */
static void gfx_flush_cells(short left, short top, short right, short bottom);
static void gfx_wait_tick(void);
static void gfx_cursor_draw(void);
static void gfx_cursor_remove(void);
#if defined(GFX_HERC)
static void gfx_native_pointer(void);
#endif

void retro_gfx_present(void)
{
    unsigned char slot;
    GfxSprite *s;
#ifdef RETRO_FPS
    fps_draw(fps_ticks(), 18);
#endif
#if defined(GFX_HERC)
    if (nat_screen) {
        gfx_native_pointer();
        gfx_wait_tick();
        nat_present();
        return;
    }
#endif
    gfx_sprites_draw();
    gfx_cursor_draw();
    gfx_wait_tick();
    dirty_flush(gfx_flush_cells);
    gfx_cursor_remove();
    gfx_sprites_remove();
    /* The screen still shows the sprites where the frame no longer has them: refresh those cells next time. */
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot)
    {
        s = &gfx_sprites[slot];
        if (s->sw > 0) dirty_rect(s->sx, s->sy, s->sx + s->sw - 1, s->sy + s->sh - 1);
    }
}

#if defined(RETRO_DWM)
/* A window of the DOS desktop (platforms/dos/desktop): screen, keys and sound go through its window manager. */
#include "dwm_gfx_part.h"
#else

/* ---- DOS part ------------------------------------------------------------------------------------------- */

/* The logical frame in native pixels, per display mode: where it starts and how many native pixels one logical
 * pixel takes (num/den). These match gfx_flush_cells() below. */
#if defined(GFX_VGA)
#define GFX_MOUSE_MAP { 32, GFX_VERTICAL_OFFSET, 1, 1, 1, 1 }
#define GFX_NATIVE_WIDTH 320
#elif defined(GFX_CGA4)
#define GFX_MOUSE_MAP { 32, GFX_VERTICAL_OFFSET, 1, 1, 1, 1 }
#define GFX_NATIVE_WIDTH 320
#elif defined(GFX_CGA2)
#define GFX_MOUSE_MAP { 64, GFX_VERTICAL_OFFSET, 2, 1, 1, 1 }
#define GFX_NATIVE_WIDTH 640
#else
#define GFX_MOUSE_MAP { 104, 30, 2, 1, 3, 2 }
#define GFX_NATIVE_WIDTH 720
#endif

static unsigned char gfx_store_fb[(unsigned)GFX_STRIDE * RETRO_GFX_HEIGHT];
static unsigned char gfx_store_tiles[256u * 64u];
static unsigned char gfx_store_under[(unsigned)RETRO_GFX_MAX_SPRITES * 1024u];
static DosMouse gfx_mouse;
static unsigned char gfx_mouse_pending;   /* button edges not yet handed out by retro_gfx_poll_key()/retro_gfx_mouse() */
static short gfx_mouse_px, gfx_mouse_py;  /* pointer in native pixels (tracked from motion counters on Hercules) */
static short gfx_mouse_lx, gfx_mouse_ly;  /* pointer in logical 256 x 192 pixels, clamped into the frame */
static unsigned short gfx_mouse_raw_x = 639, gfx_mouse_raw_y = 199;  /* what the driver reports in the far corner */
static unsigned short gfx_mouse_last_x, gfx_mouse_last_y;  /* previous driver position, see dosmouse_follow() */
static unsigned char gfx_mouse_inside;    /* 1 when the pointer is over the frame, 0 over the border */
static unsigned char gfx_mouse_visible = 1;
static const RetroGfxHotspot *gfx_hotspots;
static unsigned char gfx_hotspot_count;
static unsigned char gfx_cursor_saved;
static short gfx_cursor_x, gfx_cursor_y;
static unsigned char gfx_cursor_under[64];

#define GFX_VERTICAL_OFFSET 4

#if defined(GFX_HERC)
/* Corner calibration of drivers that do not report real Hercules pixels: raw readings at two marks. */
static unsigned char gfx_cal_valid;
static unsigned char gfx_emulator;   /* emulator workarounds on (see dosmouse_emulator) */
static unsigned short gfx_cal_raw[4];   /* x0, y0, x1, y1 */
#define GFX_CAL_X0 116   /* native position of the marks: logical (6, 6) and (249, 185) */
#define GFX_CAL_Y0 39
#define GFX_CAL_X1 602
#define GFX_CAL_Y1 307

static unsigned short gfx_herc_x(unsigned short raw)
{
    return gfx_cal_valid ? (unsigned short)dosmouse_cal_map(raw, gfx_cal_raw[0], gfx_cal_raw[2], GFX_CAL_X0, GFX_CAL_X1, 719)
                         : dosmouse_scale(raw, gfx_mouse_raw_x, 719);
}

static unsigned short gfx_herc_y(unsigned short raw)
{
    return gfx_cal_valid ? (unsigned short)dosmouse_cal_map(raw, gfx_cal_raw[1], gfx_cal_raw[3], GFX_CAL_Y0, GFX_CAL_Y1, 347)
                         : dosmouse_scale(raw, gfx_mouse_raw_y, 347);
}

static void gfx_cal_load(void)
{
    FILE *file = fopen("MOUSE.CAL", "r");
    unsigned a, b, c, d;
    gfx_cal_valid = 0;
    if (!file) return;
    if (fscanf(file, "%u %u %u %u", &a, &b, &c, &d) == 4 && a != c && b != d)
    {
        gfx_cal_raw[0] = a; gfx_cal_raw[1] = b; gfx_cal_raw[2] = c; gfx_cal_raw[3] = d;
        gfx_cal_valid = 1;
    }
    fclose(file);
}
#endif

static void gfx_mouse_update(void)
{
#if defined(GFX_HERC)
    static const DosMouseMap portable = GFX_MOUSE_MAP;
    static const DosMouseMap native = { NAT_OX, NAT_OY, 11, 4, 7, 4 }; /* the 22 x 14 cells of the native screen */
    DosMouseMap map = nat_screen ? native : portable;
#else
    static const DosMouseMap map = GFX_MOUSE_MAP;
#endif
    if (!gfx_mouse.present) return;
    dosmouse_poll(&gfx_mouse);
    gfx_mouse_pending |= gfx_mouse.pressed;
#if defined(GFX_HERC)
    if (gfx_emulator)
    {
        /* Emulator only: follow the motion counters (host mouse integration reports none, then the scaled position). */
        short dx, dy;
        dosmouse_motion(&gfx_mouse, &dx, &dy);
        dosmouse_follow(&gfx_mouse_px, &gfx_mouse_py, dx, dy,
                        gfx_herc_x(gfx_mouse.x), gfx_herc_y(gfx_mouse.y),
                        &gfx_mouse_last_x, &gfx_mouse_last_y, 719, 347);
    }
    else
    {
        /* Real hardware: the driver's own 640 x 200 space, mapped by the fixed table. */
        gfx_mouse_px = (short)gfx_herc_x(gfx_mouse.x);
        gfx_mouse_py = (short)gfx_herc_y(gfx_mouse.y);
    }
#else
    gfx_mouse_px = (short)dosmouse_native_x(gfx_mouse.x, GFX_NATIVE_WIDTH);
    gfx_mouse_py = (short)gfx_mouse.y;
#endif
    gfx_mouse_inside = (unsigned char)dosmouse_logical(&map, (unsigned short)gfx_mouse_px, (unsigned short)gfx_mouse_py,
                                                       RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, &gfx_mouse_lx, &gfx_mouse_ly);
}

#if defined(GFX_HERC)
static void gfx_native_pointer(void)
{
    nat_pointer_x = -1;
    if (!gfx_mouse.present || !gfx_mouse_visible) return;
    gfx_mouse_update();
    nat_pointer_x = gfx_mouse_px;
    nat_pointer_y = gfx_mouse_py;
}
#endif

/* The pointer: an 8 x 8 arrow ('X' black, '#' white) drawn into the frame over the sprites, with its own save-under. */
static const char gfx_cursor_shape[8][9] = {
    "X       ", "XX      ", "X#X     ", "X##X    ", "X###X   ", "X##XXX  ", "XX#X    ", "  XX    " };

static void gfx_cursor_draw(void)
{
    short x, y, px, py;
    gfx_cursor_saved = 0;
    if (!gfx_mouse.present || !gfx_mouse_visible) return;
    gfx_mouse_update();
    gfx_cursor_x = gfx_mouse_lx;
    gfx_cursor_y = gfx_mouse_ly;
    for (y = 0; y < 8; ++y)
        for (x = 0; x < 8; ++x)
        {
            px = gfx_cursor_x + x;
            py = gfx_cursor_y + y;
            if (px >= RETRO_GFX_WIDTH || py >= RETRO_GFX_HEIGHT) continue;
            gfx_cursor_under[y * 8 + x] = gfx_read_pixel(px, py);
            if (gfx_cursor_shape[y][x] == ' ') continue;
            gfx_plot(px, py, gfx_cursor_shape[y][x] == '#' ? RETRO_WHITE : RETRO_BLACK);
        }
    gfx_cursor_saved = 1;
}

static void gfx_cursor_remove(void)
{
    short x, y, px, py;
    if (!gfx_cursor_saved) return;
    for (y = 0; y < 8; ++y)
        for (x = 0; x < 8; ++x)
        {
            px = gfx_cursor_x + x;
            py = gfx_cursor_y + y;
            if (px >= RETRO_GFX_WIDTH || py >= RETRO_GFX_HEIGHT) continue;
            gfx_write_pixel(px, py, gfx_cursor_under[y * 8 + x]);
        }
    /* The screen still shows the arrow where the frame no longer has it: refresh those cells next time. */
    dirty_rect(gfx_cursor_x, gfx_cursor_y, gfx_cursor_x + 7, gfx_cursor_y + 7);
    gfx_cursor_saved = 0;
}

#if defined(GFX_HERC)
/* Asks the user to click two marks, learns what the driver reports there and stores it in MOUSE.CAL. Returns 1 when
 * done, 0 when cancelled (Esc) or when there is no mouse. */
int retro_gfx_mouse_calibrate(void)
{
    static const short mark[2][2] = { { 6, 6 }, { 249, 185 } };
    static const short native[2][2] = { { GFX_CAL_X0, GFX_CAL_Y0 }, { GFX_CAL_X1, GFX_CAL_Y1 } };
    unsigned short raw[4];
    unsigned char step;
    FILE *file;
    if (!gfx_mouse.present || !gfx_emulator) return 0;   /* calibration exists for emulators only */
    gfx_cal_valid = 0;
    for (step = 0; step < 2; ++step)
    {
        retro_gfx_clear(RETRO_BLACK);
        retro_gfx_text(7, 9, RETRO_WHITE, "CALIBRATE THE MOUSE");
        retro_gfx_text(4, 11, RETRO_LIGHT_GREY, step ? "CLICK THE + MARK (2 OF 2)" : "CLICK THE + MARK (1 OF 2)");
        retro_gfx_text(6, 13, RETRO_LIGHT_GREY, "ESC CANCELS");
        retro_gfx_line(mark[step][0] - 4, mark[step][1], mark[step][0] + 4, mark[step][1], RETRO_WHITE);
        retro_gfx_line(mark[step][0], mark[step][1] - 4, mark[step][0], mark[step][1] + 4, RETRO_WHITE);
        gfx_mouse_pending = 0;
        for (;;)
        {
            retro_gfx_present();
            gfx_mouse_update();
            if (_bios_keybrd(_KEYBRD_READY) && (_bios_keybrd(_KEYBRD_READ) & 0xFF) == 27) return 0;
            if (gfx_mouse_pending & DOSMOUSE_LEFT) break;
            gfx_mouse_pending = 0;
        }
        gfx_mouse_pending = 0;
        raw[step * 2] = gfx_mouse.x;
        raw[step * 2 + 1] = gfx_mouse.y;
        /* The pointer is on the mark: resync the tracked position (relative drivers). */
        gfx_mouse_px = native[step][0];
        gfx_mouse_py = native[step][1];
    }
    if (raw[0] == raw[2] || raw[1] == raw[3]) return 0;
    memcpy(gfx_cal_raw, raw, sizeof raw);
    gfx_cal_valid = 1;
    file = fopen("MOUSE.CAL", "w");
    if (file)
    {
        fprintf(file, "%u %u %u %u\n", raw[0], raw[1], raw[2], raw[3]);
        fclose(file);
    }
    return 1;
}
#endif

void retro_gfx_mouse_show(int visible)
{
    gfx_mouse_visible = (unsigned char)(visible != 0);
}

void retro_gfx_mouse_hotspots(const RetroGfxHotspot *list, unsigned char count)
{
    gfx_hotspots = list;
    gfx_hotspot_count = list ? count : 0;
}

int retro_gfx_mouse(RetroGfxMouse *mouse)
{
    gfx_mouse_update();
    mouse->present = gfx_mouse.present;
    mouse->inside = gfx_mouse_inside;
    mouse->x = gfx_mouse_lx;
    mouse->y = gfx_mouse_ly;
    mouse->buttons = gfx_mouse.state;
    mouse->pressed = gfx_mouse_pending;
    gfx_mouse_pending = 0;
    return gfx_mouse.present;
}

static void gfx_bios_mode(unsigned char mode)
{
    union REGS regs;
    regs.x.ax = mode;
    int86(0x10, &regs, &regs);
}

#if defined(GFX_CGA4) || defined(GFX_CGA2) || defined(GFX_HERC)
#define GFX_ROW_BYTES 64

#if defined(GFX_CGA4)
/* Each logical colour is pixel_a on bayer < ratio (of 16), else pixel_b. CGA colours: 0 black, 1 cyan, 2 magenta,
 * 3 white. */
static const unsigned char gfx_cga_mix[16][3] = {
    { 0, 0, 16 }, { 3, 3, 16 }, { 2, 0, 9 },  { 1, 1, 16 }, { 2, 2, 16 }, { 1, 0, 9 },
    { 1, 2, 5 },  { 3, 2, 11 }, { 2, 0, 14 }, { 2, 0, 5 },  { 2, 3, 8 },  { 3, 0, 5 },
    { 3, 0, 8 },  { 1, 3, 9 },  { 3, 1, 8 },  { 3, 0, 11 } };
#endif

/* CGA 2-colour and Hercules double each logical pixel. */
static unsigned char gfx_pack_pen(short x, short y, unsigned char color)
{
#if defined(GFX_CGA4)
    return gfx_bayer[y & 3][x & 3] < gfx_cga_mix[color][2] ? gfx_cga_mix[color][0] : gfx_cga_mix[color][1];
#else
    return gfx_luma[color] > gfx_bayer[y & 3][x & 3] ? 3 : 0;
#endif
}

static const unsigned char *gfx_native_row(short y, short left, short right, unsigned char *scratch)
{
    const unsigned char *src = gfx_fb + (unsigned)y * GFX_STRIDE;
#ifdef GFX_PACKED
    (void)right;
    (void)scratch;
    return src + (left >> 2);
#else
    short x, k;
    unsigned char b;
    for (x = left; x < right; x += 4) {
        b = 0;
        for (k = 0; k < 4; ++k)
            b |= (unsigned char)(gfx_pack_pen(x + k, y, src[x + k]) << (6 - 2 * k));
        scratch[(x - left) >> 2] = b;
    }
    return scratch;
#endif
}
#endif

#if defined(GFX_VGA) && defined(RETRO_ASM_DOS_VGA386)
/* In 16-bit real mode MOVSD uses SI and DI, and copies four bytes per iteration. */
static void gfx_copy_vga386(unsigned offset, const unsigned char __far *source, unsigned dwords);
#pragma aux gfx_copy_vga386 = \
    "push ds" "push es" "mov si,bx" "mov ds,dx" "mov di,ax" \
    "mov ax,0A000h" "mov es,ax" "cld" "rep movsd" "pop es" "pop ds" \
    parm [ax] [dx bx] [cx] modify exact [ax cx si di]
#endif

static void gfx_flush_cells(short left, short top, short right, short bottom)
{
    short y;
#if defined(GFX_VGA)
    for (y = top * 8; y < bottom * 8; ++y)
#ifdef RETRO_ASM_DOS_VGA386
        gfx_copy_vga386((unsigned)(y + GFX_VERTICAL_OFFSET) * 320u + 32u + left * 8u,
                        gfx_fb + (unsigned)y * GFX_STRIDE + left * 8u, (right - left) * 2u);
#else
        _fmemcpy(MK_FP(0xA000, (unsigned)(y + GFX_VERTICAL_OFFSET) * 320u + 32u + left * 8u),
                 gfx_fb + (unsigned)y * RETRO_GFX_WIDTH + left * 8u, (right - left) * 8u);
#endif
#elif defined(GFX_CGA4) || defined(GFX_CGA2)
    unsigned char row[GFX_ROW_BYTES];
    unsigned offset;
    for (y = top * 8; y < bottom * 8; ++y)
    {
        const unsigned char *packed = gfx_native_row(y, left * 8, right * 8, row);
        offset = (unsigned)(((y + GFX_VERTICAL_OFFSET) & 1) ? 0x2000u : 0u) +
                 (unsigned)((y + GFX_VERTICAL_OFFSET) >> 1) * 80u + 8u;
        _fmemcpy(MK_FP(0xB800, offset + left * 2u), packed, (right - left) * 2u);
    }
#else
    unsigned char row[GFX_ROW_BYTES];
    short r, from, to;
    unsigned offset;
    for (y = top * 8; y < bottom * 8; ++y)
    {
        const unsigned char *packed = gfx_native_row(y, left * 8, right * 8, row);
        from = (short)(((long)y * 3) / 2);
        to = (short)(((long)(y + 1) * 3) / 2);
        for (r = from; r < to; ++r)
        {
            offset = (unsigned)(((r + 30) & 3) * 0x2000u) + (unsigned)((r + 30) >> 2) * 90u + 13u;
            _fmemcpy(MK_FP(0xB000, offset + left * 2u), packed, (right - left) * 2u);
        }
    }
#endif
}

static void gfx_wait_tick(void)
{
#if defined(GFX_HERC)
    unsigned port = 0x3BA;
#else
    unsigned port = 0x3DA;
#endif
    unsigned long guard = 0;
    while ((inp(port) & 8) && ++guard < 200000UL) { }
    guard = 0;
    while (!(inp(port) & 8) && ++guard < 200000UL) { }
}

int retro_gfx_open(const char *title)
{
    union REGS regs;
    unsigned i;
    (void)title;
    gfx_fb = gfx_store_fb;
    gfx_tiles = gfx_store_tiles;
    gfx_under = gfx_store_under;
    memset(gfx_fb, 0, sizeof gfx_store_fb);
#ifdef RETRO_FPS
    fps_reset(fps_ticks());
#endif
    gfx_core_init();
#if defined(GFX_VGA)
    gfx_bios_mode(0x13);
#ifdef RETRO_HCM
    outp(0x3C8, 0);
    for (i = 0; i < sizeof hcm_dac; ++i) outp(0x3C9, hcm_dac[i]);
#else
    for (i = 0; i < 16; ++i)
    {
        outp(0x3C8, (int)i);
        outp(0x3C9, gfx_rgb[i][0] >> 2);
        outp(0x3C9, gfx_rgb[i][1] >> 2);
        outp(0x3C9, gfx_rgb[i][2] >> 2);
    }
#endif
#elif defined(GFX_CGA4)
    gfx_bios_mode(0x04);
    outp(0x3D9, 0x30);   /* palette 1, high intensity, black background */
    _fmemset(MK_FP(0xB800, 0), 0, 16384u);
#elif defined(GFX_CGA2)
    gfx_bios_mode(0x06);
    _fmemset(MK_FP(0xB800, 0), 0, 16384u);
#else
    {
        static const unsigned char crtc[12] = { 0x35, 0x2D, 0x2E, 0x07, 0x5B, 0x02, 0x57, 0x57, 0x02, 0x03, 0x00, 0x00 };
        outp(0x3BF, 0x03);
        outp(0x3B8, 0x00);
        for (i = 0; i < 12; ++i)
        {
            outp(0x3B4, (int)i);
            outp(0x3B5, crtc[i]);
        }
        _fmemset(MK_FP(0xB000, 0), 0, 32768u);
        outp(0x3B8, 0x0A);
    }
#endif
    (void)regs;
    gfx_mouse_pending = 0;
    gfx_cursor_saved = 0;
    if (dosmouse_reset(&gfx_mouse))
    {
#if defined(GFX_HERC)
        /* The BIOS still says text mode: the driver reports its 640 x 200 text space (dos_mouse.h, "text80x25"). The
         * range is left alone; the fixed mapping onto the screen is all real hardware needs. */
        gfx_mouse_raw_x = dosmouse_find_mode("text80x25")->virtual_w - 1;
        gfx_mouse_raw_y = dosmouse_find_mode("text80x25")->virtual_h - 1;
        gfx_mouse_px = 360;
        gfx_mouse_py = 174;
        gfx_emulator = (unsigned char)dosmouse_emulator();
        if (gfx_emulator)
        {
            dosmouse_set_ratio(&gfx_mouse, 8, 8);
            dosmouse_poll(&gfx_mouse);
            gfx_mouse_last_x = gfx_mouse.x;
            gfx_mouse_last_y = gfx_mouse.y;
            gfx_cal_load();
        }
#endif
        gfx_mouse_update();
    }
    retro_gfx_clear(RETRO_BLACK);
    retro_gfx_present();
    return 0;
}

void retro_gfx_close(void)
{
#if defined(GFX_HERC)
    if (nat_screen) {
        _ffree(nat_screen);
        _ffree(nat_out);
        nat_screen = 0;
    }
#endif
    nosound();
#if defined(GFX_HERC)
    outp(0x3B8, 0x00);
    outp(0x3BF, 0x00);
    gfx_bios_mode(0x07);
#else
    gfx_bios_mode(0x03);
#endif
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
#if defined(GFX_VGA)
    info->native_width = 320; info->native_height = 200; info->colors = 255; info->scale = 1;
    info->dithered = 0; info->pixel_aspect_x100 = 83;
#elif defined(GFX_CGA4)
    info->native_width = 320; info->native_height = 200; info->colors = 4; info->scale = 1;
    info->dithered = 1; info->pixel_aspect_x100 = 83;
#elif defined(GFX_CGA2)
    info->native_width = 640; info->native_height = 200; info->colors = 2; info->scale = 2;
    info->dithered = 1; info->pixel_aspect_x100 = 83;
#else
    info->native_width = 720; info->native_height = 348; info->colors = 2; info->scale = 2;
    info->dithered = 1; info->pixel_aspect_x100 = 86;
#endif
    info->hardware_sprites = 0;
}

void retro_gfx_beep(void)
{
    sound(880);
    delay(80);
    nosound();
}

#ifndef RETRO_NO_SOUND
/* Background tones (retro_sound.h) on the PC speaker, one voice for tune and effects. dos_hz holds the frequency of the
 * notes C..B of octave 8 in MIDI numbering (MIDI 96..107); other octaves shift it. Noise is a rattle: the pitch
 * jumps about by a pseudo-random amount on every call. */
static const unsigned short dos_hz[12] = { 2093, 2217, 2349, 2489, 2637, 2794, 2960, 3136, 3322, 3520, 3729, 3951 };

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    static unsigned short seed = 12345;
    unsigned long hz;
    unsigned char octave;
    (void)voice;
    if (!note) { nosound(); return; }
    octave = (unsigned char)(note / 12);
    hz = dos_hz[note % 12];
    hz = octave >= 8 ? hz << (octave - 8) : hz >> (8 - octave);
    if (noise) {
        seed = (unsigned short)(seed * 25173u + 13849u);
        hz = hz / 2 + (seed >> 7);
    }
    if (hz < 40) hz = 40;
    if (hz > 12000) hz = 12000;
    sound((unsigned)hz);
}
#endif

static int poll_key(int physical)
{
    unsigned key, ascii, scan;
    if (_bios_keybrd(_KEYBRD_READY))
    {
        key = _bios_keybrd(_KEYBRD_READ);
        ascii = key & 0xFF;
        scan = key >> 8;
        if (physical) {
            if (ascii != 0 && ascii != 0xE0) return (int)ascii;
            if (scan >= 0x3B && scan <= 0x44) return 276 + scan - 0x3B;
            switch (scan) {
            case 0x48: return 272;
            case 0x50: return 273;
            case 0x4B: return 274;
            case 0x4D: return 275;
            }
            return 0;
        }
        if (ascii == 27) return RETRO_QUIT;
        if (ascii == 0 || ascii == 0xE0)
        {
            switch (scan)
            {
#if defined(GFX_HERC)
            case 0x43:   /* F9: calibration, emulators only (not offered on real hardware) */
                if (gfx_emulator && gfx_mouse.present) { (void)retro_gfx_mouse_calibrate(); return RETRO_REDRAW; }
                return 0;
#endif
            case 0x48: return 'w';
            case 0x4B: return 'a';
            case 0x50: return 's';
            case 0x4D: return 'd';
            }
            return 0;
        }
        return (int)ascii;
    }
    if (!physical && gfx_mouse.present)
    {
        gfx_mouse_update();
        if (gfx_mouse_pending & DOSMOUSE_LEFT)
        {
            gfx_mouse_pending &= (unsigned char)~DOSMOUSE_LEFT;
            if (!gfx_mouse_inside) return 0;
            key = (unsigned)dosmouse_find_hotspot((const DosMouseHotspot *)gfx_hotspots, gfx_hotspot_count,
                                                  gfx_mouse_lx / 8, gfx_mouse_ly / 8);
            return key ? (int)key : ' ';
        }
        if (gfx_mouse_pending & DOSMOUSE_RIGHT)
        {
            gfx_mouse_pending &= (unsigned char)~DOSMOUSE_RIGHT;
            return 'e';
        }
        gfx_mouse_pending = 0;
    }
    return 0;
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }
#endif /* RETRO_DWM */
