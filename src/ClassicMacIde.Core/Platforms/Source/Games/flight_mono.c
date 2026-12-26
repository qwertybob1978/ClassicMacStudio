/* The drawing calls of retro_gfx.h on a native 1-bit screen, for the Hercules (720 x 348) and compact Macintosh
 * (512 x 342) editions of the flight games, and the Atari ST monochrome ones (640 x 400). They draw straight into the screen sized bitmap of the platform file
 * (mars_herc.c / mars_mac1.c: open, present, keys and sound). Nothing is scaled and no colour mode is used.
 * Colour 0 is dark and every other colour is light; on the Macintosh a set bit is black, so the bits are inverted. */
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "flight_mono.h"
#include "mars_mono_font.h"

#define STRIDE ((FLIGHT_W + 7) / 8)

/* 1: set the bit, 0: clear it. */
static unsigned char ink(unsigned char color) { return (unsigned char)((color != 0) != (FLIGHT_INVERT != 0)); }

static void apply(unsigned char *at, unsigned char mask, unsigned char set)
{
    if (set) *at |= mask; else *at &= (unsigned char)~mask;
}

static void span(short x, short y, short w, unsigned char set)
{
    unsigned char *row = mars_mono_screen() + (unsigned)y * STRIDE;
    short last = (short)(x + w - 1), first = (short)(x >> 3), end = (short)(last >> 3), b;
    unsigned char head = (unsigned char)(0xFF >> (x & 7)), tail = (unsigned char)(0xFF << (7 - (last & 7)));
    if (first == end) { apply(row + first, (unsigned char)(head & tail), set); return; }
    apply(row + first, head, set);
    if (end - first > 1) memset(row + first + 1, set ? 0xFF : 0, (unsigned)(end - first - 1));
    apply(row + end, tail, set);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x1 = (short)(x + w), y1 = (short)(y + h), r;
    unsigned char set = ink(color);
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > FLIGHT_W) x1 = FLIGHT_W;
    if (y1 > FLIGHT_H) y1 = FLIGHT_H;
    if (x >= x1 || y >= y1) return;
    for (r = y; r < y1; ++r) span(x, r, (short)(x1 - x), set);
    mars_mono_dirty(y, (short)(y1 - 1));
}

void retro_gfx_clear(unsigned char color)
{
    memset(mars_mono_screen(), ink(color) ? 0xFF : 0, (unsigned)STRIDE * FLIGHT_H);
    mars_mono_dirty(0, FLIGHT_H - 1);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, (short)(y + h - 1), w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill((short)(x + w - 1), y, 1, h, color);
}

void flight_mono_touch(short top, short bottom);

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short dx = x2 > x1 ? x2 - x1 : x1 - x2;
    short dy = y2 > y1 ? y2 - y1 : y1 - y2;
    short sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
    long err = (long)dx - dy, e2;
    unsigned char set = ink(color);
    short top = y1 < y2 ? y1 : y2, bottom = y1 < y2 ? y2 : y1;
    for (;;) {
        if (x1 >= 0 && y1 >= 0 && x1 < FLIGHT_W && y1 < FLIGHT_H)
            apply(mars_mono_screen() + (unsigned)y1 * STRIDE + (x1 >> 3), (unsigned char)(0x80 >> (x1 & 7)), set);
        if (x1 == x2 && y1 == y2) break;
        e2 = 2 * err;
        if (e2 > -(long)dy) { err -= dy; x1 += sx; }
        if (e2 < (long)dx) { err += dx; y1 += sy; }
    }
    flight_mono_touch(top, bottom);
}

/* Marks rows for the next present. */
void flight_mono_touch(short top, short bottom)
{
    if (top < 0) top = 0;
    if (bottom >= FLIGHT_H) bottom = FLIGHT_H - 1;
    if (top <= bottom) mars_mono_dirty(top, bottom);
}

/* One glyph per 8 x 8 cell, light on dark, the cell replaced. */
void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned char *at;
    unsigned char code, bits, out, y, i, lit = (unsigned char)(color != 0);
    short x = (short)col * 8, top = (short)row * 8;
    if (top + 8 > FLIGHT_H) return;
    while (*text && x + 8 <= FLIGHT_W) {
        code = (unsigned char)*text++;
        if (code < 32 || code > 126) code = '?';
        at = mars_mono_screen() + (unsigned)top * STRIDE + (x >> 3);
        for (y = 0; y < 8; ++y, at += STRIDE) {
            bits = mono_font[code - 32][y];
            out = 0;
            for (i = 0; i < 8; ++i) if (bits & (1 << i)) out |= (unsigned char)(0x80 >> i);
            if (!lit) out = 0;
            *at = FLIGHT_INVERT ? (unsigned char)~out : out;
        }
        x += 8;
    }
    mars_mono_dirty(top, (short)(top + 7));
}

/* A masked sprite of any width that is a multiple of 8, at any pixel position. In the data a set image bit is light
 * and a set mask bit means the pixel is drawn. */
void flight_mono_blit(short x, short y, unsigned char wbytes, unsigned char h, const unsigned char *image,
                      const unsigned char *mask)
{
    unsigned char shift = (unsigned char)(x & 7), up = (unsigned char)(8 - shift), m, v, mm, vv, last_m, last_v, b;
    short column = (short)(x >> 3), bottom = (short)(y + h - 1), py, from, to;
    unsigned char *at, *row;
    if (x <= -(short)wbytes * 8 || x >= FLIGHT_W || bottom < FLIGHT_CLIP_TOP || y >= FLIGHT_CLIP_BOTTOM) return;
    from = y < FLIGHT_CLIP_TOP ? FLIGHT_CLIP_TOP : y;
    to = bottom >= FLIGHT_CLIP_BOTTOM ? FLIGHT_CLIP_BOTTOM - 1 : bottom;
    image += (unsigned)(from - y) * wbytes;
    mask += (unsigned)(from - y) * wbytes;
    row = mars_mono_screen() + (unsigned)from * STRIDE;
    for (py = from; py <= to; ++py, row += STRIDE, image += wbytes, mask += wbytes) {
        last_m = last_v = 0;
        for (b = 0; b <= wbytes; ++b) {
            short at_x = (short)(column + b);
            mm = b < wbytes ? mask[b] : 0;
            vv = b < wbytes ? image[b] : 0;
            if (!(mm | last_m)) { last_v = vv; continue; }     /* nothing of this byte is drawn */
            m = (unsigned char)((((unsigned)last_m << up) & 0xFF) | (mm >> shift));
            v = (unsigned char)((((unsigned)last_v << up) & 0xFF) | (vv >> shift));
            last_m = mm;
            last_v = vv;
            if (!m || at_x < 0 || at_x >= (short)STRIDE) continue;
            if (FLIGHT_INVERT) v = (unsigned char)~v;
            at = row + at_x;
            *at = (unsigned char)((*at & ~m) | (v & m));
        }
    }
    flight_mono_touch(from, to);
}

#ifdef RETRO_TEST_HOOKS
static unsigned char host_screen[(unsigned)STRIDE * FLIGHT_H];
unsigned char *mars_mono_screen(void) { return host_screen; }
void mars_mono_dirty(short top, short bottom) { (void)top; (void)bottom; }
#endif
