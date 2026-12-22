/* Macintosh (Retro68, QuickDraw) backend of the portable graphics level, see retro_gfx.h.
 *
 * Colour Macs (Color QuickDraw and a colour main screen): the frame is converted into a 4-bit offscreen GWorld
 * that carries the 16 logical colours and is copied into the window. Plus/SE/Classic and other 1-bit screens:
 * the frame is ordered-dithered into a 1-bit offscreen BitMap. In both cases the 256 x 192 frame is scaled by
 * the largest integer factor that fits the screen (1..4). Only the changed rows are converted and copied.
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

/* ---- Shared drawing core (identical in retro_gfx_mac.c and retro_gfx_dos.c) ---------------------------------
 * A 256 x 192 logical frame buffer of colour indices is drawn into by every call. retro_gfx_present() composes
 * the sprites over it, converts only the rows that changed to the native screen format (gfx_flush_rows, supplied
 * by the platform part below) and then takes the sprites away again, so the buffer never holds sprite pixels.
 */

static unsigned char *gfx_fb;       /* 256 x 192 colour indices */
static unsigned char *gfx_tiles;    /* 256 tiles x 64 */
static unsigned char *gfx_under;    /* save-under for sprites, 32 x 32 per slot */
static unsigned char gfx_dirty[RETRO_GFX_HEIGHT];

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
static const unsigned char gfx_rgb[16][3] = {
    { 0, 0, 0 }, { 255, 255, 255 }, { 136, 57, 50 }, { 103, 182, 189 }, { 139, 63, 150 }, { 85, 160, 73 },
    { 64, 49, 141 }, { 191, 206, 114 }, { 139, 84, 41 }, { 87, 66, 0 }, { 184, 105, 98 }, { 80, 80, 80 },
    { 120, 120, 120 }, { 148, 224, 137 }, { 120, 105, 196 }, { 159, 159, 159 } };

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

static void gfx_mark(short y0, short y1)
{
    short y;
    if (y0 < 0) y0 = 0;
    if (y1 >= RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT - 1;
    for (y = y0; y <= y1; ++y) gfx_dirty[y] = 1;
}

static void gfx_plot(short x, short y, unsigned char color)
{
    if (x < 0 || y < 0 || x >= RETRO_GFX_WIDTH || y >= RETRO_GFX_HEIGHT) return;
    gfx_fb[(unsigned)y * RETRO_GFX_WIDTH + (unsigned)x] = color & 15;
    gfx_dirty[y] = 1;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char *tile = gfx_tiles + (unsigned)id * 64u;
    unsigned char i;
    for (i = 0; i < 64; ++i) tile[i] = pixels[i] == RETRO_TRANSPARENT ? RETRO_TRANSPARENT : (pixels[i] & 15);
}

void retro_gfx_clear(unsigned char color)
{
    unsigned i;
    color &= 15;
    for (i = 0; i < (unsigned)RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT - 1u; ++i) gfx_fb[i] = color;
    gfx_fb[(unsigned)RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT - 1u] = color;
    gfx_mark(0, RETRO_GFX_HEIGHT - 1);
}

/* Draws one 8 x 8 tile (transparent pixels leave the frame untouched) at any pixel position. */
static void gfx_blit_tile(short x, short y, const unsigned char *tile)
{
    short ty, tx;
    for (ty = 0; ty < 8; ++ty)
        for (tx = 0; tx < 8; ++tx)
            if (tile[ty * 8 + tx] != RETRO_TRANSPARENT) gfx_plot(x + tx, y + ty, tile[ty * 8 + tx]);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS) return;
    gfx_blit_tile((short)col * 8, (short)row * 8, gfx_tiles + (unsigned)id * 64u);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short xx, yy, x1 = x + w, y1 = y + h;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
    if (x >= x1 || y >= y1) return;
    color &= 15;
    for (yy = y; yy < y1; ++yy)
        for (xx = x; xx < x1; ++xx) gfx_fb[(unsigned)yy * RETRO_GFX_WIDTH + (unsigned)xx] = color;
    gfx_mark(y, y1 - 1);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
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
    unsigned char code, bits;
    if (row >= RETRO_GFX_ROWS) return;
    while (*text && col < RETRO_GFX_COLS)
    {
        code = (unsigned char)*text++;
        if (code < 32 || code > 126) code = '?';
        for (y = 0; y < 8; ++y)
        {
            bits = gfx_font[code - 32][y];
            for (bit = 0; bit < 8; ++bit)
                gfx_plot((short)col * 8 + bit, (short)row * 8 + y, (bits & (1 << bit)) ? color : 0);
        }
        ++col;
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id,
                         unsigned char w_tiles, unsigned char h_tiles)
{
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
            memcpy(under + (unsigned)y * 32u, gfx_fb + (unsigned)(s->sy + y) * RETRO_GFX_WIDTH + (unsigned)s->sx,
                   (unsigned)s->sw);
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
            memcpy(gfx_fb + (unsigned)(s->sy + y) * RETRO_GFX_WIDTH + (unsigned)s->sx,
                   gfx_under + (unsigned)slot * 1024u + (unsigned)y * 32u, (unsigned)s->sw);
    }
}

static void gfx_core_init(void)
{
    memset(gfx_dirty, 1, sizeof gfx_dirty);
    memset(gfx_sprites, 0, sizeof gfx_sprites);
    {
        unsigned char slot;
        for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot) gfx_sprites[slot].id = RETRO_TRANSPARENT;
    }
    memset(gfx_tiles, RETRO_TRANSPARENT, 256u * 64u);
}

/* Converts rows first..last of gfx_fb to the screen; supplied by the platform part. */
static void gfx_flush_rows(short first, short last);
static void gfx_wait_tick(void);

void retro_gfx_present(void)
{
    short y, first;
    unsigned char slot;
    GfxSprite *s;
    gfx_sprites_draw();
    gfx_wait_tick();
    y = 0;
    while (y < RETRO_GFX_HEIGHT)
    {
        if (!gfx_dirty[y]) { ++y; continue; }
        first = y;
        while (y < RETRO_GFX_HEIGHT && gfx_dirty[y]) { gfx_dirty[y] = 0; ++y; }
        gfx_flush_rows(first, y - 1);
    }
    gfx_sprites_remove();
    /* The screen still shows the sprites where the frame no longer has them: refresh those rows next time. */
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot)
    {
        s = &gfx_sprites[slot];
        if (s->sw > 0) gfx_mark(s->sy, s->sy + s->sh - 1);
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
static void gfx_convert_row(short ly)
{
    unsigned char *row = gfx_base + (unsigned long)ly * gfx_scale * gfx_row_bytes;
    const unsigned char *src = gfx_fb + (unsigned)ly * RETRO_GFX_WIDTH;
    short lx, k;
    unsigned long nx;
    unsigned char c;
    memset(row, 0, gfx_row_bytes);
    if (gfx_color)
    {
        for (lx = 0; lx < RETRO_GFX_WIDTH; ++lx)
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
        for (lx = 0; lx < RETRO_GFX_WIDTH; ++lx)
        {
            if (gfx_luma[src[lx]] > gfx_bayer[ly & 3][lx & 3]) continue;   /* lit pixels stay white (bit 0) */
            for (k = 0; k < gfx_scale; ++k)
            {
                nx = (unsigned long)lx * gfx_scale + k;
                row[nx >> 3] |= (unsigned char)(0x80 >> (nx & 7));
            }
        }
    }
    for (k = 1; k < gfx_scale; ++k) memcpy(row + (unsigned long)k * gfx_row_bytes, row, gfx_row_bytes);
}

static void gfx_copy_rows(short first, short last)
{
    Rect area;
    BitMap *source = gfx_color ? (BitMap *)*gfx_pixmap : &gfx_bitmap;
    BitMap *target;
    SetRect(&area, 0, first * gfx_scale, RETRO_GFX_WIDTH * gfx_scale, (last + 1) * gfx_scale);
    SetPort(gfx_window);
    target = gfx_color ? (BitMap *)*((CGrafPtr)gfx_window)->portPixMap : &((GrafPtr)gfx_window)->portBits;
    CopyBits(source, target, &area, &area, srcCopy, 0);
}

static void gfx_flush_rows(short first, short last)
{
    short y;
    for (y = first; y <= last; ++y) gfx_convert_row(y);
    gfx_copy_rows(first, last);
}

static void gfx_wait_tick(void)
{
    unsigned long now;
    do { now = TickCount(); } while (now == gfx_last_tick);
    gfx_last_tick = now;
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
    gfx_scale = scale < 1 ? 1 : (scale > 4 ? 4 : scale);

    gfx_fb = (unsigned char *)NewPtr((long)RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT);
    gfx_tiles = (unsigned char *)NewPtr(256L * 64L);
    gfx_under = (unsigned char *)NewPtr((long)RETRO_GFX_MAX_SPRITES * 1024L);
    if (!gfx_fb || !gfx_tiles || !gfx_under) return -1;
    memset(gfx_fb, 0, (unsigned)RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT);
    gfx_core_init();

    SetRect(&bounds, 0, 0, RETRO_GFX_WIDTH * gfx_scale, RETRO_GFX_HEIGHT * gfx_scale);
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
        gfx_row_bytes = (unsigned long)(((RETRO_GFX_WIDTH * gfx_scale + 15) / 16) * 2);
        bytes = gfx_row_bytes * RETRO_GFX_HEIGHT * gfx_scale;
        gfx_base = (unsigned char *)NewPtrClear((long)bytes);
        if (!gfx_base) return -1;
        gfx_bitmap.baseAddr = (Ptr)gfx_base;
        gfx_bitmap.rowBytes = (short)gfx_row_bytes;
        gfx_bitmap.bounds = bounds;
    }

    gfx_set_pascal(window_title, title ? title : "Game");
    SetRect(&bounds, (width - RETRO_GFX_WIDTH * gfx_scale) / 2, 42,
            (width - RETRO_GFX_WIDTH * gfx_scale) / 2 + RETRO_GFX_WIDTH * gfx_scale,
            42 + RETRO_GFX_HEIGHT * gfx_scale);
    gfx_window = gfx_color
        ? NewCWindow(0, &bounds, window_title, true, noGrowDocProc, (WindowPtr)-1, true, 0)
        : NewWindow(0, &bounds, window_title, true, noGrowDocProc, (WindowPtr)-1, true, 0);
    if (!gfx_window) return -1;
    SetPort(gfx_window);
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
    if (gfx_world) DisposeGWorld(gfx_world);
    else if (gfx_base) DisposePtr((Ptr)gfx_base);
    gfx_world = 0;
    gfx_base = 0;
    if (gfx_fb) DisposePtr((Ptr)gfx_fb);
    if (gfx_tiles) DisposePtr((Ptr)gfx_tiles);
    if (gfx_under) DisposePtr((Ptr)gfx_under);
    gfx_fb = gfx_tiles = gfx_under = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = (unsigned short)(RETRO_GFX_WIDTH * gfx_scale);
    info->native_height = (unsigned short)(RETRO_GFX_HEIGHT * gfx_scale);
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
        if (event.modifiers & cmdKey) return (key == 'q' || key == 'Q' || key == 'w' || key == 'W') ? RETRO_QUIT : 0;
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
        gfx_copy_rows(0, RETRO_GFX_HEIGHT - 1);
        EndUpdate(gfx_window);
        return RETRO_REDRAW;
    case mouseDown:
        part = FindWindow(event.where, &clicked);
        if (part == inGoAway && clicked == gfx_window && TrackGoAway(gfx_window, event.where)) return RETRO_QUIT;
        if (part == inDrag && clicked == gfx_window) DragWindow(gfx_window, event.where, &qd.screenBits.bounds);
        else if (part == inContent && clicked == gfx_window)
        {
            if (gfx_window != FrontWindow()) SelectWindow(gfx_window);
            else if (!physical) return (event.modifiers & (shiftKey | optionKey)) ? 'e' : ' ';
        }
        break;
    }
    return 0;
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }
