/* Graphics backend of the portable game layer for the Apple II (cc65, Hi-Res 280 x 192, apple2 and apple2enh).
 *
 * Memory. Hi-Res page 1 ($2000-$3FFF) is the display, so the program has to be linked above it:
 *   cl65 -t apple2 -O --start-addr 0x4000 ...   (about 21 KB remain up to $9600, less the 2 KB C stack)
 * retro_gfx_open() returns -1 when the program starts too low. By default drawing is done on the visible page
 * (single buffered; software sprites never leave trails because they save and restore their background).
 *
 * Page flipping (define RETRO_A2_PAGEFLIP). Page 2 ($4000-$5FFF) becomes the second buffer, so the program must
 * start at 0x6000 and only about 11 KB are left for code, data and stack, which is tight for C; it is therefore off
 * by default. Drawing then goes to the hidden page; retro_gfx_present() waits for the vertical blank ($C019 on the
 * Apple IIe/IIc/IIgs), flips the page and copies changed byte runs in 8-line bands to the hidden
 * one, so both pages always agree and engines may redraw only what changes. Lower RETRO_A2_MAX_TILES (default 128,
 * 19 bytes per tile) and SAVE_POOL to gain memory.
 *
 * Colours. The logical 256 x 192 screen sits at x = 12..267 (y = 0..191). Hi-Res has black, white and, by the
 * parity of the pixel column and the palette bit of each byte, violet/green or blue/orange. Each of the 16 logical
 * colours is a recipe of two of these colours mixed with an ordered 2 x 2 pattern of pixel pairs (see recipe[]); for
 * example brown is orange/black at 50 percent and grey is white/black at 50 percent. A byte has one palette bit, so
 * a tile picks the palette that most of its coloured pixels need and the others are moved to the same-parity colour
 * of that palette (violet to blue, green to orange and back); bytes shared with a neighbouring tile follow the tile
 * drawn last (the usual Apple II colour fringe).
 *
 * Tiles are converted at define time to bit patterns for both column parities (a sprite at an odd x lands on odd
 * columns) plus a mask. Shifting to the 7 pixel phases of a byte is done per row when blitting rather than storing
 * seven copies of every tile (RAM). Sprites are masked software blits with saved backgrounds, drawn at present().
 * Text is opaque: the glyph in the colour on black (UNSCII 8, public domain). Software sprites are clipped to the
 * 280 x 192 hardware screen, not to the logical screen.
 *
 * Input. Keyboard $C000/$C010 (cursor keys = w a s d, Return = space, ESC = RETRO_QUIT); button 0 (open apple) is
 * ' ' and button 1 (solid apple) is 'e'. Define RETRO_A2_PADDLES to also read paddles 0 and 1 as w/a/s/d.
 */
#include <conio.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_gfx_fps.h"

#ifndef RETRO_A2_MAX_TILES
#define RETRO_A2_MAX_TILES 128
#endif
#ifdef RETRO_A2_PAGEFLIP
#define PAGEFLIP 1
#define MIN_START 0x6000u
#else
#define PAGEFLIP 0
#define MIN_START 0x4000u
#endif
#define X0 12
#if PAGEFLIP
#define SAVE_POOL 1100 /* the dirty-column table needs room in the low tables */
#else
#define SAVE_POOL 1400
#endif

#define SW(addr) (*(volatile unsigned char *)(addr))

enum { HK, HW, HV, HG, HB, HO }; /* black white violet green blue orange */

typedef struct Recipe
{
    unsigned char a, b, level, pal; /* level = how many of the 4 dither cells use colour a; pal 0, 1 or 2 (neutral) */
} Recipe;

#ifdef RETRO_A2_LCX
extern unsigned char _LCX_LOAD__[], _LCX_SIZE__[];
#pragma rodata-name (push, "LCX")
#endif
static const Recipe recipe[16] = {
    {HK, HK, 4, 2}, {HW, HW, 4, 2}, {HO, HK, 3, 1}, {HB, HW, 2, 1}, {HV, HV, 4, 0}, {HG, HG, 4, 0},
    {HB, HB, 4, 1}, {HW, HO, 2, 1}, {HO, HO, 4, 1}, {HO, HK, 2, 1}, {HV, HW, 2, 0}, {HW, HK, 1, 2},
    {HW, HK, 2, 2}, {HG, HW, 2, 0}, {HB, HW, 3, 1}, {HW, HK, 3, 2}};
static const unsigned char rank[4] = {0, 2, 3, 1};
static const unsigned char c0tab[4] = {0x33, 0x19, 0x4c, 0x66}; /* pixels of cell column 0 for (7 * byte) mod 4 */

static const unsigned char font[95 * 8] = {
    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x18, 0x18, 0x18, 0x18, 0x18, 0x00, 0x18, 0x00,
    0x66, 0x66, 0x66, 0x00, 0x00, 0x00, 0x00, 0x00, 0x36, 0x36, 0x7f, 0x36, 0x7f, 0x36, 0x36, 0x00,
    0x18, 0x7c, 0x06, 0x3c, 0x60, 0x3e, 0x18, 0x00, 0x00, 0x63, 0x33, 0x18, 0x0c, 0x66, 0x63, 0x00,
    0x1c, 0x36, 0x1c, 0x6e, 0x3b, 0x33, 0x6e, 0x00, 0x18, 0x18, 0x0c, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x30, 0x18, 0x0c, 0x0c, 0x0c, 0x18, 0x30, 0x00, 0x0c, 0x18, 0x30, 0x30, 0x30, 0x18, 0x0c, 0x00,
    0x00, 0x66, 0x3c, 0xff, 0x3c, 0x66, 0x00, 0x00, 0x00, 0x18, 0x18, 0x7e, 0x18, 0x18, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x18, 0x18, 0x0c, 0x00, 0x00, 0x00, 0x7e, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x18, 0x18, 0x00, 0xc0, 0x60, 0x30, 0x18, 0x0c, 0x06, 0x03, 0x00,
    0x3c, 0x66, 0x76, 0x6e, 0x66, 0x66, 0x3c, 0x00, 0x18, 0x1c, 0x18, 0x18, 0x18, 0x18, 0x7e, 0x00,
    0x3c, 0x66, 0x30, 0x18, 0x0c, 0x06, 0x7e, 0x00, 0x3c, 0x66, 0x60, 0x38, 0x60, 0x66, 0x3c, 0x00,
    0x38, 0x3c, 0x36, 0x33, 0x7f, 0x30, 0x30, 0x00, 0x7e, 0x06, 0x3e, 0x60, 0x60, 0x66, 0x3c, 0x00,
    0x38, 0x0c, 0x06, 0x3e, 0x66, 0x66, 0x3c, 0x00, 0x7e, 0x60, 0x60, 0x30, 0x18, 0x18, 0x18, 0x00,
    0x3c, 0x66, 0x66, 0x3c, 0x66, 0x66, 0x3c, 0x00, 0x3c, 0x66, 0x66, 0x7c, 0x60, 0x30, 0x1c, 0x00,
    0x00, 0x18, 0x18, 0x00, 0x00, 0x18, 0x18, 0x00, 0x00, 0x18, 0x18, 0x00, 0x00, 0x18, 0x18, 0x0c,
    0x30, 0x18, 0x0c, 0x06, 0x0c, 0x18, 0x30, 0x00, 0x00, 0x00, 0x7e, 0x00, 0x7e, 0x00, 0x00, 0x00,
    0x06, 0x0c, 0x18, 0x30, 0x18, 0x0c, 0x06, 0x00, 0x3c, 0x66, 0x60, 0x30, 0x18, 0x00, 0x18, 0x00,
    0x3e, 0x63, 0x7b, 0x7b, 0x7b, 0x03, 0x3e, 0x00, 0x18, 0x3c, 0x66, 0x66, 0x7e, 0x66, 0x66, 0x00,
    0x3e, 0x66, 0x66, 0x3e, 0x66, 0x66, 0x3e, 0x00, 0x3c, 0x66, 0x06, 0x06, 0x06, 0x66, 0x3c, 0x00,
    0x1e, 0x36, 0x66, 0x66, 0x66, 0x36, 0x1e, 0x00, 0x7e, 0x06, 0x06, 0x3e, 0x06, 0x06, 0x7e, 0x00,
    0x7e, 0x06, 0x06, 0x3e, 0x06, 0x06, 0x06, 0x00, 0x3c, 0x66, 0x06, 0x76, 0x66, 0x66, 0x7c, 0x00,
    0x66, 0x66, 0x66, 0x7e, 0x66, 0x66, 0x66, 0x00, 0x7e, 0x18, 0x18, 0x18, 0x18, 0x18, 0x7e, 0x00,
    0x60, 0x60, 0x60, 0x60, 0x60, 0x66, 0x3c, 0x00, 0x63, 0x33, 0x1b, 0x0f, 0x1b, 0x33, 0x63, 0x00,
    0x06, 0x06, 0x06, 0x06, 0x06, 0x06, 0x7e, 0x00, 0x63, 0x77, 0x7f, 0x6b, 0x63, 0x63, 0x63, 0x00,
    0x63, 0x67, 0x6f, 0x7b, 0x73, 0x63, 0x63, 0x00, 0x3c, 0x66, 0x66, 0x66, 0x66, 0x66, 0x3c, 0x00,
    0x3e, 0x66, 0x66, 0x3e, 0x06, 0x06, 0x06, 0x00, 0x3c, 0x66, 0x66, 0x66, 0x66, 0x36, 0x6c, 0x00,
    0x3e, 0x66, 0x66, 0x3e, 0x36, 0x66, 0x66, 0x00, 0x3c, 0x66, 0x06, 0x3c, 0x60, 0x66, 0x3c, 0x00,
    0x7e, 0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x00, 0x66, 0x66, 0x66, 0x66, 0x66, 0x66, 0x3c, 0x00,
    0x66, 0x66, 0x66, 0x66, 0x66, 0x3c, 0x18, 0x00, 0x63, 0x63, 0x63, 0x6b, 0x7f, 0x77, 0x63, 0x00,
    0xc3, 0x66, 0x3c, 0x18, 0x3c, 0x66, 0xc3, 0x00, 0xc3, 0x66, 0x3c, 0x18, 0x18, 0x18, 0x18, 0x00,
    0x7e, 0x60, 0x30, 0x18, 0x0c, 0x06, 0x7e, 0x00, 0x3c, 0x0c, 0x0c, 0x0c, 0x0c, 0x0c, 0x3c, 0x00,
    0x03, 0x06, 0x0c, 0x18, 0x30, 0x60, 0xc0, 0x00, 0x3c, 0x30, 0x30, 0x30, 0x30, 0x30, 0x3c, 0x00,
    0x08, 0x1c, 0x36, 0x63, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff,
    0x18, 0x30, 0x60, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3c, 0x60, 0x7c, 0x66, 0x7c, 0x00,
    0x06, 0x06, 0x3e, 0x66, 0x66, 0x66, 0x3e, 0x00, 0x00, 0x00, 0x3c, 0x06, 0x06, 0x06, 0x3c, 0x00,
    0x60, 0x60, 0x7c, 0x66, 0x66, 0x66, 0x7c, 0x00, 0x00, 0x00, 0x3c, 0x66, 0x7e, 0x06, 0x3c, 0x00,
    0x38, 0x0c, 0x3e, 0x0c, 0x0c, 0x0c, 0x0c, 0x00, 0x00, 0x00, 0x7c, 0x66, 0x66, 0x7c, 0x60, 0x3e,
    0x06, 0x06, 0x3e, 0x66, 0x66, 0x66, 0x66, 0x00, 0x18, 0x00, 0x1c, 0x18, 0x18, 0x18, 0x78, 0x00,
    0x30, 0x00, 0x30, 0x30, 0x30, 0x30, 0x30, 0x1e, 0x06, 0x06, 0x66, 0x36, 0x1e, 0x36, 0x66, 0x00,
    0x1c, 0x18, 0x18, 0x18, 0x18, 0x18, 0x78, 0x00, 0x00, 0x00, 0x33, 0x7f, 0x6b, 0x6b, 0x63, 0x00,
    0x00, 0x00, 0x3e, 0x66, 0x66, 0x66, 0x66, 0x00, 0x00, 0x00, 0x3c, 0x66, 0x66, 0x66, 0x3c, 0x00,
    0x00, 0x00, 0x3e, 0x66, 0x66, 0x3e, 0x06, 0x06, 0x00, 0x00, 0x7c, 0x66, 0x66, 0x7c, 0x60, 0x60,
    0x00, 0x00, 0x3e, 0x66, 0x06, 0x06, 0x06, 0x00, 0x00, 0x00, 0x7c, 0x06, 0x3c, 0x60, 0x3e, 0x00,
    0x0c, 0x0c, 0x7e, 0x0c, 0x0c, 0x0c, 0x78, 0x00, 0x00, 0x00, 0x66, 0x66, 0x66, 0x66, 0x7c, 0x00,
    0x00, 0x00, 0x66, 0x66, 0x66, 0x3c, 0x18, 0x00, 0x00, 0x00, 0x63, 0x63, 0x6b, 0x3e, 0x36, 0x00,
    0x00, 0x00, 0x63, 0x36, 0x1c, 0x36, 0x63, 0x00, 0x00, 0x00, 0x66, 0x66, 0x66, 0x7c, 0x60, 0x3c,
    0x00, 0x00, 0x7e, 0x30, 0x18, 0x0c, 0x7e, 0x00, 0x70, 0x18, 0x18, 0x0e, 0x18, 0x18, 0x70, 0x00,
    0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x00, 0x0e, 0x18, 0x18, 0x70, 0x18, 0x18, 0x0e, 0x00,
    0x6e, 0x3b, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
};
#ifdef RETRO_A2_LCX
#pragma rodata-name (pop)
#endif

/* The big tables live in the LOWBSS segment: with --start-addr 0x4000 (or 0x6000) the stock cc65 configuration maps it to
 * $0800-$1FFF, the free memory below Hi-Res page 1, so the C program keeps the memory above $4000. That area holds
 * 6 KB; the assertion below fails the build when the tables outgrow it. LOWBSS is not cleared by the start-up code. */
#pragma bss-name(push, "LOWBSS")
static unsigned char tp[2][RETRO_A2_MAX_TILES][8];
static unsigned char tm[RETRO_A2_MAX_TILES][8];
static unsigned char tpal[RETRO_A2_MAX_TILES];
static unsigned rowoff[192];
static unsigned char xb[280], xk[280];
#if PAGEFLIP
/* One dirty bit per HGR byte column per eight rows. Logical tiles can span three HGR bytes. */
#define DIRTY_COLS 40
#include "retro_gfx_dirty.h"
#define MARK(a,b,y0,y1) dirty_rect((a) * 8, (y0), (b) * 8, (y1))
#define DIRTY_SIZE sizeof gfx_dirty
#else
#define MARK(a,b,y0,y1) ((void)0)
#define DIRTY_SIZE 0
#endif
static unsigned char tmpl[2][40];
static unsigned char tmpl_color[2];
static unsigned char *page[2] = {(unsigned char *)0x2000, (unsigned char *)0x4000};
static unsigned char front, is_iie, opened;

typedef struct Sprite
{
    short x, y;
    unsigned char id, w, h;
    unsigned char bx0, nb, ny;
    short y0;
    unsigned off;
    unsigned char saved;
} Sprite;

static Sprite spr[RETRO_GFX_MAX_SPRITES];
static unsigned char pool[SAVE_POOL];
static unsigned pool_used;
static unsigned char sw_drawn, sw_dirty;
#pragma bss-name(pop)
typedef char low_tables_fit[(sizeof tp + sizeof tm + sizeof tpal + sizeof rowoff + sizeof xb + sizeof xk + DIRTY_SIZE +
                             sizeof tmpl + sizeof spr + sizeof pool) <= 0x1700 ? 1 : -1];

#if PAGEFLIP
#define BACK (page[front ^ 1])
#else
#define BACK (page[0])
#endif

#ifdef RETRO_A2_LCX
#pragma code-name (push, "LCX")
#endif
static unsigned char cls7(unsigned char hc, unsigned char bp)
{
    switch (hc)
    {
    case HW: return 0x7f;
    case HV:
    case HB: return bp ? 0x2a : 0x55;
    case HG:
    case HO: return bp ? 0x55 : 0x2a;
    }
    return 0;
}

static unsigned char cls8(unsigned char hc, unsigned char var)
{
    switch (hc)
    {
    case HW: return 0xff;
    case HV:
    case HB: return var ? 0xaa : 0x55;
    case HG:
    case HO: return var ? 0x55 : 0xaa;
    }
    return 0;
}

/* Pattern (7 bits) of colour c for screen byte b on a line of parity yp. */
static unsigned char byte_pat(unsigned char c, unsigned char b, unsigned char yp)
{
    const Recipe *r = &recipe[c];
    unsigned char c0 = c0tab[(unsigned char)(b * 3) & 3], sel = 0;
    if (rank[yp * 2] < r->level) sel |= c0;
    if (rank[yp * 2 + 1] < r->level) sel |= (unsigned char)(~c0) & 0x7f;
    return (unsigned char)((sel & cls7(r->a, b & 1)) | (~sel & 0x7f & cls7(r->b, b & 1)));
}

static void build_template(unsigned char c, unsigned char yp)
{
    unsigned char b, pal = recipe[c].pal == 1 ? 0x80 : 0;
    for (b = 0; b < 40; ++b) tmpl[yp][b] = byte_pat(c, b, yp) | pal;
    tmpl_color[yp] = c;
}

static void apply(unsigned char *p, unsigned char mask, unsigned char pat, unsigned char pal)
{
    unsigned char v = (unsigned char)((*p & ~mask) | (pat & mask));
    if (pal != 2) v = (unsigned char)((v & 0x7f) | (pal ? 0x80 : 0));
    *p = v;
}

static void put_px(unsigned x, unsigned char y, unsigned char c)
{
    unsigned char *p = BACK + rowoff[y] + xb[x];
    unsigned char k = xk[x], pat = byte_pat(c, xb[x], y & 1);
    apply(p, (unsigned char)(1 << k), pat, recipe[c].pal);
}

#if defined(RETRO_A2_LCX) && defined(RETRO_A2_AUX_SPRITES)
#define AUX_SPRITES 1
#pragma code-name (pop)
#include "retro_aux.h"

/* Each phase stores the two screen bytes for the mask and both x parities.
 * All 128 tiles occupy 42 KB of aux RAM; the working record is 48 bytes in main RAM. */
#define AUX_PHASE_BYTES 48u
static unsigned char aux_ready, aux_record[AUX_PHASE_BYTES];
static unsigned char aux_defined[(RETRO_A2_MAX_TILES + 7) / 8];
static unsigned int aux_cached;

static unsigned int aux_sprite_offset(unsigned char id, unsigned char phase)
{
    return ((unsigned int)id * 7u + phase) * AUX_PHASE_BYTES;
}

static void aux_define_sprite(unsigned char id)
{
    unsigned char phase, row, kind, value;
    const unsigned char *src;
    for (phase = 0; phase < 7; ++phase) {
        for (kind = 0; kind < 3; ++kind) {
            src = kind < 2 ? tp[kind][id] : tm[id];
            for (row = 0; row < 8; ++row) {
                value = src[row];
                aux_record[kind * 16 + row * 2] = (unsigned char)(value << phase) & 0x7f;
                aux_record[kind * 16 + row * 2 + 1] = value >> (7 - phase);
            }
        }
        retro_aux_write(aux_sprite_offset(id, phase), aux_record, AUX_PHASE_BYTES);
    }
    aux_defined[id >> 3] |= (unsigned char)(1u << (id & 7));
    aux_cached = 65535u;
}

static int aux_draw_sprite(unsigned char id, unsigned char var, unsigned char r0, unsigned char r1,
                           short y0, unsigned char bx, unsigned char phase)
{
    unsigned char r, *dst, *data, *mask, pal;
    unsigned int offset;
    if (!aux_ready || !(aux_defined[id >> 3] & (1u << (id & 7)))) return 0;
    offset = aux_sprite_offset(id, phase);
    if (offset != aux_cached) {
        retro_aux_read(offset, aux_record, AUX_PHASE_BYTES);
        aux_cached = offset;
    }
    data = aux_record + var * 16;
    mask = aux_record + 32;
    pal = tpal[id];
    for (r = r0; r <= r1; ++r) {
        dst = BACK + rowoff[y0 + r] + bx;
        if (mask[r * 2]) apply(dst, mask[r * 2], data[r * 2], pal);
        if (bx < 39 && mask[r * 2 + 1]) apply(dst + 1, mask[r * 2 + 1], data[r * 2 + 1], pal);
    }
    return 1;
}
#pragma code-name (push, "LCX")
#endif

/* ---------- tiles ---------- */
static void convert(const unsigned char *px, unsigned char *p0, unsigned char *p1, unsigned char *m, unsigned char *palout)
{
    unsigned char kx, ky, c, v0 = 0, v1 = 0, pal, hc, cell, i, mk[8];
    unsigned char row0[8], row1[8];
    memset(row0, 0, 8);
    memset(row1, 0, 8);
    memset(mk, 0, 8);
    for (ky = 0; ky < 8; ++ky)
        for (kx = 0; kx < 8; ++kx)
        {
            c = px[ky * 8 + kx];
            if (c == RETRO_TRANSPARENT || c > 15) continue;
            mk[ky] |= 1 << kx;
            if (recipe[c].pal == 0) ++v0;
            else if (recipe[c].pal == 1) ++v1;
        }
    pal = (v0 == 0 && v1 == 0) ? 2 : (v1 > v0 ? 1 : 0);
    for (ky = 0; ky < 8; ++ky)
        for (kx = 0; kx < 8; ++kx)
        {
            if (!(mk[ky] & (1 << kx))) continue;
            c = px[ky * 8 + kx];
            cell = ((kx >> 1) & 1) + ((ky & 1) << 1);
            hc = rank[cell] < recipe[c].level ? recipe[c].a : recipe[c].b;
            if (pal == 0 && (hc == HB || hc == HO)) hc = hc == HB ? HV : HG;
            else if (pal == 1 && (hc == HV || hc == HG)) hc = hc == HV ? HB : HO;
            if (cls8(hc, 0) & (1 << kx)) row0[ky] |= 1 << kx;
            if (cls8(hc, 1) & (1 << kx)) row1[ky] |= 1 << kx;
        }
    for (i = 0; i < 8; ++i)
    {
        p0[i] = row0[i];
        p1[i] = row1[i];
        m[i] = mk[i];
    }
    *palout = pal;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    if (id >= RETRO_A2_MAX_TILES) return;
    convert(pixels, tp[0][id], tp[1][id], tm[id], &tpal[id]);
#ifdef AUX_SPRITES
    if (aux_ready) aux_define_sprite(id);
#endif
}

#ifdef RETRO_A2_LCX
#pragma code-name (pop)
#endif
/* Draw rows r0..r1 of an 8 x 8 pattern (p[], bit 0 = leftmost pixel, with mask m[]) whose top row is screen line y0,
 * starting at byte bx, pixel phase s (0..6). One expanded case per phase: the shifts are constants, which is several
 * times faster than a variable 16-bit shift on a 6502. pal 0 or 1 sets the palette bit of the bytes touched, 2 keeps it. */
#define PHASE(S) \
    case S: \
        for (r = r0; r <= r1; ++r) \
        { \
            row = base + rowoff[y0 + r] + bx; \
            pv = p[r]; \
            mv = m[r]; \
            m0 = (unsigned char)(mv << S) & 0x7f; \
            if (m0) *row = (unsigned char)((((*row & ~m0) | ((unsigned char)(pv << S) & m0)) & keep) | palbit); \
            m1 = mv >> (7 - S); \
            if (m1 && bx < 39) row[1] = (unsigned char)((((row[1] & ~m1) | ((pv >> (7 - S)) & m1)) & keep) | palbit); \
        } \
        break;

static void blit8(const unsigned char *p, const unsigned char *m, unsigned char r0, unsigned char r1, short y0,
                  unsigned char bx, unsigned char s, unsigned char pal)
{
    unsigned char *base = BACK, *row;
    unsigned char r, pv, mv, m0, m1, keep = pal == 2 ? 0xff : 0x7f, palbit = pal == 1 ? 0x80 : 0;
    switch (s)
    {
    PHASE(0)
    PHASE(1)
    PHASE(2)
    PHASE(3)
    PHASE(4)
    PHASE(5)
    PHASE(6)
    }
}

static const unsigned char m_full[8] = {255, 255, 255, 255, 255, 255, 255, 255};

static unsigned char col_bx[32], col_s[32];

/* ---------- software sprite backing ---------- */
static void sw_restore_all(void)
{
    signed char s;
    unsigned char r;
    if (!sw_drawn) return;
    for (s = RETRO_GFX_MAX_SPRITES - 1; s >= 0; --s)
    {
        Sprite *sp = &spr[(unsigned char)s];
        if (!sp->saved) continue;
        for (r = 0; r < sp->ny; ++r)
            memcpy(BACK + rowoff[sp->y0 + r] + sp->bx0, pool + sp->off + (unsigned)r * sp->nb, sp->nb);
        MARK(sp->bx0, sp->bx0 + sp->nb - 1, sp->y0, sp->y0 + sp->ny - 1);
        sp->saved = 0;
    }
    pool_used = 0;
    sw_drawn = 0;
    sw_dirty = 1;
}

#define UNSPRITE() do { if (sw_drawn) sw_restore_all(); sw_dirty = 1; } while (0)

/* ---------- lifetime ---------- */
extern unsigned char _MAIN_START__;

static void show_page(unsigned char n)
{
    if (n) SW(0xc055) = 0;
    else SW(0xc054) = 0;
}

#ifdef RETRO_A2_LCX
/* Language Card image. The segment LCX (code and tables marked above) is linked to run at $D400-$DFFF, the part of Language
 * Card bank 2 that ProDOS 8 leaves alone, and is stored in its own disk file GAME.LCX instead of in the program file, so it
 * costs no program memory at all. It is read with three ProDOS 8 MLI calls (OPEN, READ, CLOSE: far smaller than the C
 * library's file functions) and copied into the card: reading $C083 twice write-enables RAM bank 2, reading $C080
 * afterwards selects it for reading again with writes protected (the state the cc65 start-up leaves for main). Hi-Res page 1
 * is not shown yet and serves as the MLI I/O buffer ($2000, 1 KB, page aligned) and the transfer buffer ($2400). The MLI is
 * called through a 7-byte stub at $0300 (JSR $BF00, call code, parameter list address), as the ProDOS 8 manual describes. */
static unsigned char mli_stub(unsigned char op, const unsigned char *params)
{
    unsigned char *c = (unsigned char *)0x0300;
    c[0] = 0x20;
    c[1] = 0x00;
    c[2] = 0xbf;
    c[3] = op;
    c[4] = (unsigned char)(unsigned)params;
    c[5] = (unsigned char)((unsigned)params >> 8);
    c[6] = 0x60;
    return ((unsigned char (*)(void))0x0300)();
}

/* A partial pathname needs a ProDOS prefix. When none is set (error $40) take the volume of the last device used ($BF30):
 * ON_LINE ($C5) returns its name, SET_PREFIX ($C6) makes "/NAME" the prefix. $2600 holds the pathname being built. */
static void lcx_prefix(void)
{
    static unsigned char get_pb[3] = {1, 0x00, 0x26};
    static unsigned char line_pb[4] = {2, 0, 0x00, 0x27};
    static unsigned char set_pb[3] = {1, 0x00, 0x26};
    unsigned char *buf = (unsigned char *)0x2600, *rec = (unsigned char *)0x2700;
    unsigned char len, i;
    if (mli_stub(0xc7, get_pb) || buf[0]) return;
    line_pb[1] = *(unsigned char *)0xbf30;
    if (mli_stub(0xc5, line_pb)) return;
    len = rec[0] & 0x0f;
    if (!len) return;
    buf[0] = len + 1;
    buf[1] = '/';
    for (i = 0; i < len; ++i) buf[2 + i] = rec[1 + i];
    mli_stub(0xc6, set_pb);
}

static int lcx_load(void)
{
    static const unsigned char name[] = "\x08GAME.LCX";
    static unsigned char open_pb[6] = {3, 0, 0, 0x00, 0x20, 0};
    static unsigned char read_pb[8] = {4, 0, 0x00, 0x24, 0, 2, 0, 0};
    static unsigned char close_pb[2] = {1, 0};
    unsigned left = (unsigned)_LCX_SIZE__, n;
    unsigned char *dst = _LCX_LOAD__;
    open_pb[1] = (unsigned char)(unsigned)name;
    open_pb[2] = (unsigned char)((unsigned)name >> 8);
    lcx_prefix();
    if (mli_stub(0xc8, open_pb)) return -1;
    read_pb[1] = close_pb[1] = open_pb[5];
    while (left)
    {
        n = left > 512 ? 512 : left;
        read_pb[4] = (unsigned char)n;
        read_pb[5] = (unsigned char)(n >> 8);
        if (mli_stub(0xca, read_pb)) break;
        n = read_pb[6] | ((unsigned)read_pb[7] << 8);
        if (!n) break;
        __asm__("lda $C083");
        __asm__("lda $C083");
        memcpy(dst, (const void *)0x2400, n);
        __asm__("lda $C080");
        dst += n;
        left -= n;
    }
    mli_stub(0xcc, close_pb);
    return left ? -1 : 0;
}
#endif

int retro_gfx_open(const char *title)
{
    unsigned x, y;
    unsigned char b = 0, k = 0;
    (void)title;
    if ((unsigned)&_MAIN_START__ < MIN_START) return -1;
#ifdef RETRO_A2_LCX
    if (lcx_load()) return -1;
#endif
    is_iie = *(unsigned char *)0xfbb3 == 6;
#ifdef AUX_SPRITES
    aux_ready = is_iie && retro_aux_open() >= (RETRO_A2_MAX_TILES * 7u * AUX_PHASE_BYTES + 255u) / 256u;
    memset(aux_defined, 0, sizeof aux_defined);
    aux_cached = 65535u;
#endif
    for (y = 0; y < 192; ++y) rowoff[y] = ((y & 7) << 10) | (((y >> 3) & 7) << 7) | ((y >> 6) * 40);
    for (x = 0; x < 280; ++x)
    {
        xb[x] = b;
        xk[x] = k;
        if (++k == 7)
        {
            k = 0;
            ++b;
        }
    }
    for (x = 0; x < 32; ++x)
    {
        col_bx[x] = xb[X0 + x * 8];
        col_s[x] = xk[X0 + x * 8];
    }
    memset(tp, 0, sizeof tp);
    memset(tm, 0, sizeof tm);
    memset(tpal, 2, sizeof tpal);
    memset(spr, 0, sizeof spr);
    for (x = 0; x < RETRO_GFX_MAX_SPRITES; ++x) spr[x].id = 255;
    pool_used = 0;
    sw_drawn = 0;
    sw_dirty = 1;
    SW(0xc00c) = 0; /* 40 columns; the soft switches answer to writes as well, which the compiler cannot drop */
    SW(0xc000) = 0; /* 80STORE off, so page 2 is main memory */
    SW(0xc05f) = 0; /* double hi-res off */
    SW(0xc050) = 0;
    SW(0xc052) = 0;
    SW(0xc057) = 0;
    front = 0;
    show_page(0);
    memset(page[0], 0, 0x2000);
#if PAGEFLIP
    memset(page[1], 0, 0x2000);
#endif
#if PAGEFLIP
    memset(gfx_dirty, 0, sizeof gfx_dirty);
#endif
    tmpl_color[0] = tmpl_color[1] = 255;
#ifdef RETRO_FPS
    fps_reset(0);
#endif
    opened = 1;
    return 0;
}

void retro_gfx_close(void)
{
    if (!opened) return;
#ifdef AUX_SPRITES
    if (aux_ready) em_uninstall();
    aux_ready = 0;
#endif
    SW(0xc051) = 0;
    SW(0xc054) = 0;
    opened = 0;
    clrscr();
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 280;
    info->native_height = 192;
    info->colors = 6;
    info->scale = 1;
    info->hardware_sprites = 0;
    info->dithered = 1;
    info->pixel_aspect_x100 = 91;
}

/* ---------- drawing ---------- */
static void fill_native(unsigned xa, unsigned xe, unsigned char y0, unsigned char y1, unsigned char color)
{
    /* xa..xe-1 native columns, y0..y1 inclusive */
    unsigned char ba = xb[xa], ka = xk[xa], be = xb[xe - 1], ke = xk[xe - 1], yy, yp, pal = recipe[color].pal;
    unsigned char *row;
    for (yy = y0; yy <= y1; ++yy)
    {
        yp = yy & 1;
        if (tmpl_color[yp] != color) build_template(color, yp);
        row = BACK + rowoff[yy];
        if (ba == be)
        {
            apply(row + ba, (unsigned char)((0x7f << ka) & (0x7f >> (6 - ke))), tmpl[yp][ba], pal);
        }
        else
        {
            if (ka == 0) memcpy(row + ba, tmpl[yp] + ba, 1);
            else apply(row + ba, (unsigned char)((0x7f << ka) & 0x7f), tmpl[yp][ba], pal);
            if (be > ba + 1) memcpy(row + ba + 1, tmpl[yp] + ba + 1, be - ba - 1);
            if (ke == 6) memcpy(row + be, tmpl[yp] + be, 1);
            else apply(row + be, (unsigned char)(0x7f >> (6 - ke)), tmpl[yp][be], pal);
        }
    }
    MARK(ba, be, y0, y1);
}

void retro_gfx_clear(unsigned char color)
{
    unsigned char y, yp, i;
    color &= 15;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) spr[i].saved = 0; /* the saved backgrounds are gone with the clear */
    pool_used = 0;
    sw_drawn = 0;
    sw_dirty = 1;
    build_template(color, 0);
    build_template(color, 1);
    for (y = 0; y < 192; ++y)
    {
        yp = y & 1;
        memcpy(BACK + rowoff[y], tmpl[yp], 40);
    }
#if PAGEFLIP
    memset(gfx_dirty, 255, sizeof gfx_dirty);
#endif
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS || id >= RETRO_A2_MAX_TILES) return;
    UNSPRITE();
    blit8(tp[0][id], tm[id], 0, 7, row << 3, col_bx[col], col_s[col], tpal[id]);
    MARK(col_bx[col], xb[X0 + col * 8 + 7], row << 3, (row << 3) + 7);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x1 = x + w, y1 = y + h;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
    if (x >= x1 || y >= y1) return;
    UNSPRITE();
    fill_native((unsigned)(x + X0), (unsigned)(x1 + X0), (unsigned char)y, (unsigned char)(y1 - 1), color & 15);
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
    short dx = x2 > x1 ? x2 - x1 : x1 - x2, dy, sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1, err, e2;
    color &= 15;
    dy = -(y2 > y1 ? y2 - y1 : y1 - y2);
    err = dx + dy;
    UNSPRITE();
    for (;;)
    {
        if (x1 >= 0 && x1 < RETRO_GFX_WIDTH && y1 >= 0 && y1 < RETRO_GFX_HEIGHT)
        {
            put_px((unsigned)(x1 + X0), (unsigned char)y1, color);
#if PAGEFLIP
            dirty_cell(xb[x1 + X0], (unsigned char)(y1 >> 3));
#endif
        }
        if (x1 == x2 && y1 == y2) break;
        e2 = err << 1;
        if (e2 >= dy)
        {
            err += dy;
            x1 += sx;
        }
        if (e2 <= dx)
        {
            err += dx;
            y1 += sy;
        }
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    const Recipe *r;
    unsigned char ch, ky, yp, sel, pm, g, glyph[8];
    color &= 15;
    r = &recipe[color];
    UNSPRITE();
    for (; *text && col < RETRO_GFX_COLS; ++text, ++col)
    {
        if (row >= RETRO_GFX_ROWS) return;
        ch = (unsigned char)*text;
        g = (ch >= 32 && ch <= 126) ? ch - 32 : '?' - 32;
        for (ky = 0; ky < 8; ++ky)
        {
            yp = ky & 1;
            sel = 0;
            if (rank[yp * 2] < r->level) sel |= 0x33;
            if (rank[yp * 2 + 1] < r->level) sel |= 0xcc;
            pm = (unsigned char)((sel & cls8(r->a, 0)) | (~sel & cls8(r->b, 0)));
            glyph[ky] = font[g * 8 + ky] & pm;
        }
        blit8(glyph, m_full, 0, 7, row << 3, col_bx[col], col_s[col], r->pal);
        MARK(col_bx[col], xb[X0 + col * 8 + 7], row << 3, (row << 3) + 7);
    }
}

/* ---------- sprites ---------- */
void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    Sprite *s;
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    s = &spr[slot];
    if (w == 0) w = 1;
    if (h == 0) h = 1;
    if (w > 4) w = 4;
    if (h > 4) h = 4;
    if (id != 255 && id >= RETRO_A2_MAX_TILES) id = 255;
    if (s->x == x && s->y == y && s->id == id && s->w == w && s->h == h) return;
    s->x = x;
    s->y = y;
    s->id = id;
    s->w = w;
    s->h = h;
    sw_dirty = 1;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

static void sw_draw(unsigned char slot)
{
    Sprite *s = &spr[slot];
    short x0 = s->x + X0, W = s->w * 8, H = s->h * 8, xt, yt, xl, y0c, y1c;
    unsigned char tx, ty, rr, bxa, bxe, var, n, tid, pa[8], ma[8], r0, r1;
    unsigned need;
    if (s->id == 255 || x0 >= 280 || x0 + W <= 0 || s->y >= RETRO_GFX_HEIGHT || s->y + H <= 0) return;
    xl = x0 + W - 1;
    if (xl > 279) xl = 279;
    bxa = x0 < 0 ? 0 : xb[x0];
    bxe = xb[xl];
    y0c = s->y < 0 ? 0 : s->y;
    y1c = s->y + H - 1;
    if (y1c > 191) y1c = 191;
    s->nb = bxe - bxa + 1;
    s->ny = (unsigned char)(y1c - y0c + 1);
    need = (unsigned)s->nb * s->ny;
    if (pool_used + need > SAVE_POOL) return; /* out of backing store: this sprite is not drawn */
    s->bx0 = bxa;
    s->y0 = y0c;
    s->off = pool_used;
    for (rr = 0; rr < s->ny; ++rr) memcpy(pool + pool_used + (unsigned)rr * s->nb, BACK + rowoff[y0c + rr] + bxa, s->nb);
    pool_used += need;
    s->saved = 1;
    sw_drawn = 1;
    for (ty = 0; ty < s->h; ++ty)
        for (tx = 0; tx < s->w; ++tx)
        {
            tid = s->id + ty * s->w + tx;
            if (tid >= RETRO_A2_MAX_TILES) continue;
            xt = x0 + tx * 8;
            yt = s->y + ty * 8;
            if (xt >= 280 || xt <= -8) continue;
            var = (unsigned char)(xt & 1);
            n = 0;
            if (xt < 0)
            {
                n = (unsigned char)(-xt);
                xt = 0;
            }
            r0 = 0;
            r1 = 7;
            while (r0 < 8 && yt + r0 < 0) ++r0;
            while (r1 > r0 && yt + r1 > 191) --r1;
            if (r0 > r1 || yt + r0 > 191) continue;
#ifdef AUX_SPRITES
            if (n == 0 && aux_draw_sprite(tid, var, r0, r1, yt, xb[xt], xk[xt])) continue;
#endif
            for (rr = 0; rr < 8; ++rr)
            {
                pa[rr] = tp[var][tid][rr] >> n;
                ma[rr] = tm[tid][rr] >> n;
            }
            blit8(pa, ma, r0, r1, yt, xb[xt], xk[xt], tpal[tid]);
        }
    MARK(bxa, bxe, y0c, y1c);
}

static void wait_vblank(void)
{
    unsigned n;
    if (is_iie)
    {
        while (!(SW(0xc019) & 0x80)) {}
        while (SW(0xc019) & 0x80) {}
    }
    else
    {
        for (n = 0; n < 700; ++n) {}
    }
}

#if PAGEFLIP
static void sync_cells(short left, short top, short right, short bottom)
{
    unsigned char y;
    for (y = (unsigned char)(top * 8); y < bottom * 8; ++y)
        memcpy(BACK + rowoff[y] + left, page[front] + rowoff[y] + left, right - left);
}
#endif

void retro_gfx_present(void)
{
    unsigned char slot;
#ifdef RETRO_FPS
    fps_draw(0, 0);
#endif
    if (sw_dirty)
    {
        sw_restore_all();
        for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot) sw_draw(slot);
        sw_dirty = 0;
    }
    wait_vblank();
#if PAGEFLIP
    front ^= 1;
    show_page(front);
    dirty_flush(sync_cells);
#endif
}

void retro_gfx_beep(void)
{
    unsigned char i;
    unsigned d;
    for (i = 0; i < 120; ++i)
    {
        SW(0xc030) = 0;
        for (d = 0; d < 40; ++d) {}
    }
}

#ifndef RETRO_NO_SOUND
/* Blocking tone (retro_sound.h, RETRO_GFX_VOICES 0): the program waits about one frame (1/60 s) per call while the
 * speaker is toggled at the pitch of the note; the pitch is approximate (a loop count, not counted cycles). Note 0 and
 * the tune voice do nothing. The tables hold frequency and delay loop count of the notes C..B of octave 5 in MIDI
 * numbering (MIDI 72..83); other octaves shift them. No division: the 6502 has none. */
static const unsigned short apple_hz[12] = { 523, 554, 587, 622, 659, 698, 740, 784, 831, 880, 932, 988 };
static const unsigned char apple_loops[12] = { 40, 38, 36, 34, 32, 30, 28, 27, 25, 24, 23, 21 };

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    static unsigned char seed = 77;
    unsigned hz, loops, d;
    unsigned char octave = 0;
    if (!note || !voice) return;
    while (note >= 12) { note -= 12; ++octave; }
    hz = apple_hz[note];
    loops = apple_loops[note];
    if (octave > 6) { hz <<= octave - 6; loops >>= octave - 6; }
    else { hz >>= 6 - octave; loops <<= 6 - octave; }
    if (!loops) loops = 1;
    for (hz >>= 5; hz; --hz)
    {
        SW(0xc030) = 0;
        d = loops;
        if (noise) { seed = (unsigned char)(seed * 5 + 3); d += seed >> 6; }
        while (d--) {}
    }
}
#endif

/* ---------- input ---------- */
static unsigned char button_prev;

#ifdef RETRO_A2_PADDLES
static unsigned char paddle(unsigned char n)
{
    unsigned char c = 0;
    SW(0xc070) = 0;
    while ((SW(0xc064 + n) & 0x80) && c < 255) ++c;
    return c;
}
#endif

int retro_gfx_input_key(void)
{
    unsigned char key = SW(0xc000);
    if (!(key & 0x80)) return 0;
    SW(0xc010) = 0;
    key &= 0x7f;
    switch (key) {
    case 0x0b: return 272;
    case 0x0a: return 273;
    case 0x08: return 274;
    case 0x15: return 275;
    default: return key;
    }
}

int retro_gfx_poll_key(void)
{
    unsigned char k, b;
    k = SW(0xc000);
    if (k & 0x80)
    {
        SW(0xc010) = 0;
        k &= 0x7f;
        switch (k)
        {
        case 0x08: return 'a';
        case 0x15: return 'd';
        case 0x0a: return 's';
        case 0x0b: return 'w';
        case 0x0d: return ' ';
        case 0x1b: return RETRO_QUIT;
        }
        if (k >= 'A' && k <= 'Z') k += 32;
        return k;
    }
    b = (SW(0xc061) & 0x80 ? 1 : 0) | (SW(0xc062) & 0x80 ? 2 : 0);
    if (b != button_prev)
    {
        button_prev = b;
        if (b & 1) return ' ';
        if (b & 2) return 'e';
    }
#ifdef RETRO_A2_PADDLES
    {
        unsigned char px = paddle(0), py = paddle(1);
        if (px < 255 && py < 255)
        {
            if (px < 64) return 'a';
            if (px > 192) return 'd';
            if (py < 64) return 'w';
            if (py > 192) return 's';
        }
    }
#endif
    return 0;
}
