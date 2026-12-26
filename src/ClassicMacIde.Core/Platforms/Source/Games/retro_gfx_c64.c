/* Graphics backend of the portable game layer for the Commodore 64 (cc65, VIC-II bitmap mode).
 *
 * Mode. The default is MULTICOLOUR bitmap (160 x 200, 4 colours per 8 x 8 cell: black from $D021 plus three colours
 * from screen RAM high/low nybble and colour RAM). Define RETRO_C64_HIRES for HIRES bitmap (320 x 200, 2 colours
 * per cell). Why multicolour is the default: the C64 palette is exactly the 16 logical colours (identity mapping),
 * and a cell can show three colours plus black instead of two, so far fewer pixels have to be recoloured when
 * tiles and sprites overlap; the price is that logical pixels pair up horizontally (a multicolour pixel is two
 * logical pixels wide) and 8-pixel text becomes 4 double-wide columns. Define RETRO_C64_HIRES when text matters
 * more than colour (full 8 x 8 detail, two colours per cell).
 *
 * Attribute clash. Every cell remembers which of its colour slots are in use. Drawing a pixel whose colour is
 * already a slot of the cell uses it; otherwise it takes a free slot; when the cell is full the pixel is drawn in
 * the slot colour of the nearest luminance (no flicker, no error). Tiles are converted at define time to the most
 * frequent colours of the tile (3 in multicolour, bg+fg in hires) and written whole cells at a time.
 *
 * Layout. Logical 256 x 192 starts at native x = 32 (centred) and y = 0 (cell aligned; the spare 8 lines are
 * left at the bottom). VIC bank 2: bitmap $A000, screen RAM $8C00, sprite data $8800. The program, its BSS and
 * the tile tables must end below $8800 (retro_gfx_open checks this and fails with -1). Single buffered: engines
 * should redraw only what changes; sprites never leave trails (software sprites save and restore their cells).
 *
 * Sprites. Slots 0..7 with a size up to 3 x 2 tiles are hardware multicolour sprites (own colour = most frequent
 * colour of the sprite, shared colours are global: the two next most frequent colours of the first hardware
 * sprite, or retro_gfx_c64_set_sprite_colors()); other pixels use the nearest of the three. All other sprites
 * are software blits (slots 8..15 and large sprites); they cost roughly 15k cycles per tile, so keep them small.
 * Hardware sprites are not clipped to the logical screen and may show in the unused margin.
 *
 * Tiles: RETRO_C64_MAX_TILES (default 128, 51 bytes of BSS each; define 256 for all ids when the program is small).
 * Extra function (not in retro_gfx.h): retro_gfx_c64_set_sprite_colors(shared1, shared2).
 * Text is opaque: the glyph in the colour on black, from the ROM character set, converted from PETSCII.
 */
#ifdef __C128__
#include <c128.h>
#else
#include <c64.h>
#endif
#include <conio.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_gfx_fps.h"
#ifdef DUAL_SCREEN
/* Commodore 128D / DCR dual screen: the game on the VIC-II, its manual on the VDC (F5 and F7 turn the pages). */
#include "dualscreen.h"
#include "u64_reu.h"
#endif
#ifdef RETRO_FPS
#include <time.h>
#endif

#ifdef RETRO_HCM
#include "hcm_font.h"
#endif

#ifdef RETRO_C64_HIRES
#define MC 0
#define NS 2
#define NSHIFT 3
#else
#define MC 1
#define NS 4
#define NSHIFT 2
#endif

#define BITMAP ((unsigned char *)0xA000)
#define SCREEN ((unsigned char *)0x8C00)
#define SPRDATA ((unsigned char *)0x8800)
#define COLRAM ((unsigned char *)0xD800)
#define X0 32
#define CELL_X0 4
#ifdef RETRO_HCM
#define SAVE_POOL 4 /* HCM draws no sprites: keep the BSS under $8800 */
#else
#ifndef SAVE_POOL
#ifdef DUAL_SCREEN
#define SAVE_POOL 48 /* the manual and REU code takes part of the memory below the screen */
#else
#define SAVE_POOL 96
#endif
#endif
#endif

#if defined(RETRO_HCM) && !defined(RETRO_C64_MAX_TILES)
#define RETRO_C64_MAX_TILES 1 /* HCM redefines tile 0 for every picture cell */
#endif

#ifndef RETRO_C64_MAX_TILES
#define RETRO_C64_MAX_TILES 128 /* BSS is 51 bytes per tile; the program, BSS and tables must end below $8800 */
#endif

typedef struct SaveCell
{
    unsigned cell;
    unsigned char bm[8];
    unsigned char scr, col, alloc;
} SaveCell;

typedef struct Sprite
{
    short x, y;
    unsigned char id, w, h;
    unsigned char saved_first, saved_count; /* range in the save pool while drawn in software */
} Sprite;

#ifdef DUAL_SCREEN
/* The dual screen editions have a REU: the converted tiles live there (64 bytes apart, bank 2) and one is held in RAM. */
#define TILE_REU 0x020000UL
#define TILE_BYTES 51
static struct
{
    unsigned char pix[32], mask[8], nat[8], attr[3];
} tc;
static unsigned char tc_id = 255, tc_defined[(RETRO_C64_MAX_TILES + 7) / 8];
#define TPIX(id) tc.pix
#define TMASK(id) tc.mask
#define TNAT(id) tc.nat
#define TATTR(id) tc.attr

static void tile_load(unsigned char id)
{
    if (id == tc_id) return;
    if (tc_defined[id >> 3] & (1 << (id & 7))) reu_fetch(&tc, TILE_REU + ((unsigned)id << 6), TILE_BYTES);
    else memset(&tc, 0, sizeof tc);
    tc_id = id;
}
#else
static unsigned char tpix[RETRO_C64_MAX_TILES][32];
static unsigned char tmask[RETRO_C64_MAX_TILES][8];
static unsigned char tnat[RETRO_C64_MAX_TILES][8];
static unsigned char tattr[RETRO_C64_MAX_TILES][3];
#define TPIX(id) tpix[id]
#define TMASK(id) tmask[id]
#define TNAT(id) tnat[id]
#define TATTR(id) tattr[id]
#define tile_load(id)
#endif
static unsigned char alloc_mask[1000];
#if !defined(RETRO_HCM) && !defined(__C128__)
static unsigned char font[128][8];
#endif
static unsigned rowc[25];
static Sprite spr[RETRO_GFX_MAX_SPRITES];
static SaveCell pool[SAVE_POOL];
static unsigned char pool_used;
static unsigned char sw_drawn;
static unsigned char sw_dirty = 1;
static unsigned char hw_slot_id[8], hw_slot_w[8], hw_slot_h[8];
static unsigned char hw_colors_set;
static unsigned char hw_s1 = RETRO_DARK_GREY, hw_s2 = RETRO_WHITE;
static unsigned char hw_own[8];
static unsigned char saved_d018, saved_dd00, saved_d011, saved_d016;
static unsigned char opened;
#ifdef __C128__
static unsigned char saved_graphm;
#endif

static const unsigned char lum[16] = {0, 255, 80, 160, 100, 140, 60, 200, 110, 70, 140, 80, 120, 190, 130, 175};

static unsigned char dist(unsigned char a, unsigned char b)
{
    return lum[a] > lum[b] ? lum[a] - lum[b] : lum[b] - lum[a];
}

/* ---------- cell colour slots ---------- */
/* Multicolour: slot 0 = black ($D021), 1 = screen high nybble, 2 = screen low nybble, 3 = colour RAM.
 * Hires: slot 0 = background (screen low nybble), 1 = foreground (screen high nybble). */
static unsigned char slot_color(unsigned cell, unsigned char p)
{
#if MC
    if (p == 0) return 0;
    if (p == 1) return SCREEN[cell] >> 4;
    if (p == 2) return SCREEN[cell] & 15;
    return COLRAM[cell] & 15;
#else
    return p ? SCREEN[cell] >> 4 : SCREEN[cell] & 15;
#endif
}

static void set_slot_color(unsigned cell, unsigned char p, unsigned char c)
{
#if MC
    if (p == 1) SCREEN[cell] = (SCREEN[cell] & 0x0f) | (c << 4);
    else if (p == 2) SCREEN[cell] = (SCREEN[cell] & 0xf0) | c;
    else if (p == 3) COLRAM[cell] = c;
#else
    if (p) SCREEN[cell] = (SCREEN[cell] & 0x0f) | (c << 4);
    else SCREEN[cell] = (SCREEN[cell] & 0xf0) | c;
#endif
}

static unsigned char pick_slot(unsigned cell, unsigned char c)
{
    unsigned char mask = alloc_mask[cell], p, best = 0, bd = 255, d;
    for (p = 0; p < NS; ++p)
        if ((mask & (1 << p)) && slot_color(cell, p) == c) return p;
    for (p = 0; p < NS; ++p)
        if (!(mask & (1 << p)))
        {
            set_slot_color(cell, p, c);
            alloc_mask[cell] = mask | (1 << p);
            return p;
        }
    for (p = 0; p < NS; ++p)
    {
        d = dist(slot_color(cell, p), c);
        if (d < bd)
        {
            bd = d;
            best = p;
        }
    }
    return best;
}

static void put_native(unsigned nx, unsigned ny, unsigned char c)
{
    unsigned cell = rowc[ny >> 3] + (nx >> NSHIFT);
    unsigned char p = pick_slot(cell, c);
    register unsigned char *b = BITMAP + (cell << 3) + (ny & 7);
    unsigned char sh;
#if MC
    sh = (3 - (nx & 3)) << 1;
    *b = (unsigned char)((*b & ~(3 << sh)) | (p << sh));
#else
    sh = 7 - (nx & 7);
    *b = (unsigned char)((*b & ~(1 << sh)) | (p << sh));
#endif
}

static void put_logical(short x, short y, unsigned char c)
{
    if (x < 0 || x >= RETRO_GFX_WIDTH || y < 0 || y >= RETRO_GFX_HEIGHT) return;
    put_native((unsigned)(x + X0) >> (3 - NSHIFT), (unsigned)y, c);
}

static void cell_fill(unsigned cell, unsigned char c)
{
#if MC
    if (c == 0)
    {
        memset(BITMAP + (cell << 3), 0, 8);
        SCREEN[cell] = 0;
        COLRAM[cell] = 0;
        alloc_mask[cell] = 1;
    }
    else
    {
        memset(BITMAP + (cell << 3), 0x55, 8);
        SCREEN[cell] = c << 4;
        COLRAM[cell] = 0;
        alloc_mask[cell] = 3;
    }
#else
    memset(BITMAP + (cell << 3), 0, 8);
    SCREEN[cell] = (c << 4) | c;
    alloc_mask[cell] = 1;
#endif
}

/* ---------- software sprite backing ---------- */
static void sw_restore_all(void)
{
    signed char s;
    unsigned char i;
    if (!sw_drawn) return;
    for (s = RETRO_GFX_MAX_SPRITES - 1; s >= 0; --s)
    {
        for (i = spr[s].saved_count; i > 0; --i)
        {
            SaveCell *sc = &pool[spr[s].saved_first + i - 1];
            memcpy(BITMAP + (sc->cell << 3), sc->bm, 8);
            SCREEN[sc->cell] = sc->scr;
            COLRAM[sc->cell] = sc->col;
            alloc_mask[sc->cell] = sc->alloc;
        }
        spr[s].saved_count = 0;
    }
    pool_used = 0;
    sw_drawn = 0;
    sw_dirty = 1;
}

/* Every call that draws background first takes the software sprites off the bitmap. */
#define UNSPRITE() do { if (sw_drawn) sw_restore_all(); sw_dirty = 1; } while (0)

/* ---------- tile conversion ---------- */
static unsigned char tget(unsigned char id, unsigned char x, unsigned char y, unsigned char *opaque)
{
    unsigned char v;
    tile_load(id);
    v = TPIX(id)[(y << 2) + (x >> 1)];
    *opaque = (TMASK(id)[y] & (0x80 >> x)) != 0;
    return (x & 1) ? (v & 15) : (v >> 4);
}

static void top_colors(const unsigned char *hist, unsigned char n, unsigned char *out)
{
    unsigned char h[16], i, k, best, bc;
    memcpy(h, hist, 16);
    for (k = 0; k < n; ++k)
    {
        best = 0;
        bc = 255;
        for (i = 0; i < 16; ++i)
            if (h[i] > best)
            {
                best = h[i];
                bc = i;
            }
        out[k] = bc;
        if (bc != 255) h[bc] = 0;
    }
}

static unsigned char nearest_of(const unsigned char *cols, unsigned char n, unsigned char c)
{
    unsigned char i, best = 0, bd = 255, d;
    for (i = 0; i < n; ++i)
    {
        if (cols[i] == 255) continue;
        d = dist(cols[i], c);
        if (d < bd)
        {
            bd = d;
            best = i;
        }
    }
    return best;
}

#if MC
static unsigned char nz(unsigned char v)
{
    if (v == 255) return 0;
    return v;
}
#endif

static void convert_native(unsigned char id, const unsigned char *px)
{
    unsigned char hist[16], top[3], r, j, c, p, b;
    memset(hist, 0, 16);
#if MC
    {
        unsigned char mc[32], a, bb, i;
        for (r = 0; r < 8; ++r)
            for (j = 0; j < 4; ++j)
            {
                a = px[r * 8 + 2 * j];
                bb = px[r * 8 + 2 * j + 1];
                if (a == bb || bb == 0) c = a;
                else if (a == 0) c = bb;
                else c = a;
                mc[r * 4 + j] = c;
            }
        for (i = 0; i < 32; ++i)
            if (mc[i]) ++hist[mc[i]];
        top_colors(hist, 3, top);
        for (r = 0; r < 8; ++r)
        {
            b = 0;
            for (j = 0; j < 4; ++j)
            {
                c = mc[r * 4 + j];
                if (c == 0) p = 0;
                else if (c == top[0]) p = 1;
                else if (c == top[1]) p = 2;
                else if (c == top[2]) p = 3;
                else p = nearest_of(top, 3, c) + 1;
                b = (b << 2) | p;
            }
            TNAT(id)[r] = b;
        }
        TATTR(id)[0] = (unsigned char)((nz(top[0]) << 4) | nz(top[1]));
        TATTR(id)[1] = nz(top[2]);
        b = 1;
        if (top[0] != 255) b |= 2;
        if (top[1] != 255) b |= 4;
        if (top[2] != 255) b |= 8;
        TATTR(id)[2] = b;
    }
#else
    {
        unsigned char i;
        for (i = 0; i < 64; ++i) ++hist[px[i]];
        top_colors(hist, 2, top);
        for (r = 0; r < 8; ++r)
        {
            b = 0;
            for (j = 0; j < 8; ++j)
            {
                c = px[r * 8 + j];
                if (top[1] != 255 && c == top[1]) p = 1;
                else if (c == top[0]) p = 0;
                else p = nearest_of(top, 2, c);
                b = (b << 1) | p;
            }
            TNAT(id)[r] = b;
        }
        TATTR(id)[0] = (unsigned char)((top[1] == 255 ? top[0] : top[1]) << 4 | top[0]);
        TATTR(id)[1] = 0;
        TATTR(id)[2] = top[1] != 255 ? 3 : 1;
    }
#endif
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char px[64], i, c;
    if (id >= RETRO_C64_MAX_TILES) return;
#ifdef DUAL_SCREEN
    tc_id = id;
#endif
    memset(TPIX(id), 0, 32);
    memset(TMASK(id), 0, 8);
    for (i = 0; i < 64; ++i)
    {
        c = pixels[i];
        if (c == RETRO_TRANSPARENT || c > 15)
        {
            px[i] = 0;
        }
        else
        {
            px[i] = c;
            TMASK(id)[i >> 3] |= 0x80 >> (i & 7);
        }
        TPIX(id)[i >> 1] |= (i & 1) ? px[i] : (px[i] << 4);
    }
    convert_native(id, px);
#ifdef DUAL_SCREEN
    reu_stash(&tc, TILE_REU + ((unsigned)id << 6), TILE_BYTES);
    tc_defined[id >> 3] |= 1 << (id & 7);
#endif
}

static void blit_tile(unsigned cell, unsigned char id)
{
    tile_load(id);
    memcpy(BITMAP + (cell << 3), TNAT(id), 8);
    SCREEN[cell] = TATTR(id)[0];
    COLRAM[cell] = TATTR(id)[1];
    alloc_mask[cell] = TATTR(id)[2];
}

/* ---------- lifetime ---------- */
extern unsigned char _BSS_RUN__;
extern unsigned char _BSS_SIZE__;

static unsigned char petscii_to_screen(unsigned char b)
{
    if (b >= 0x41 && b <= 0x5a) return b - 0x40;
    if (b >= 0xc1 && b <= 0xda) return b - 0x80;
    if (b >= 0x20 && b <= 0x3f) return b;
    if (b == 0x40) return 0;
    if (b >= 0x5b && b <= 0x5f) return b - 0x40;
    if (b == 0x7c) return 93;
    return 32;
}

#ifndef RETRO_HCM
#ifdef __C128__
/* The C128 reads each glyph from the character ROM instead of keeping a 1 KB copy. The MMU, not the processor port,
 * shows the ROM to the CPU: I/O off at $D000. */
static unsigned char glyph[8];

static void load_glyph(unsigned char code)
{
    const unsigned char *rom = (const unsigned char *)0xd800 + ((unsigned)code << 3);
    unsigned char *mmu = (unsigned char *)0xFF00;
    unsigned char hold, i;
    __asm__("sei");
    hold = *mmu;
    *mmu = hold | 1;
    for (i = 0; i < 8; ++i) glyph[i] = rom[i];
    *mmu = hold;
    __asm__("cli");
}
#else
static void load_font(void)
{
    unsigned char *rom = (unsigned char *)0xd800; /* lower case + upper case character set, screen codes 0..127 */
    unsigned i;
    unsigned char hold;
    unsigned char *port = (unsigned char *)1;
    unsigned char *dst = &font[0][0];
    __asm__("sei");
    hold = *port;
    *port = hold & ~4; /* CHAREN low: character ROM replaces I/O at $D000 */
    for (i = 0; i < 1024; ++i) dst[i] = rom[i];
    *port = hold;
    __asm__("cli");
}
#endif
#endif

int retro_gfx_open(const char *title)
{
    unsigned char r;
    (void)title;
    if ((unsigned)&_BSS_RUN__ + (unsigned)&_BSS_SIZE__ > 0x8800u) return -1;
#ifdef DUAL_SCREEN
    videomode(VIDEOMODE_40COL);
    if (ds_start(DS_MANUAL_VDC) == DS_NO_REU) return -1;
#endif
#ifdef __C128__
    /* The KERNAL screen editor would set the VIC back to text on every frame. */
    saved_graphm = *(unsigned char *)0x00D8;
    *(unsigned char *)0x00D8 = 0xFF;
#endif
    for (r = 0; r < 25; ++r) rowc[r] = r * 40;
#if !defined(RETRO_HCM) && !defined(__C128__)
    load_font();
#endif
    saved_d018 = VIC.addr;
    saved_d011 = VIC.ctrl1;
    saved_d016 = VIC.ctrl2;
    saved_dd00 = CIA2.pra;
    memset(spr, 0, sizeof spr);
    for (r = 0; r < RETRO_GFX_MAX_SPRITES; ++r) spr[r].id = 255;
    memset(hw_slot_id, 255, sizeof hw_slot_id);
    VIC.spr_ena = 0;
    CIA2.pra = (CIA2.pra & 0xfc) | 1; /* VIC bank 2: $8000-$BFFF */
    VIC.addr = 0x38;                  /* screen RAM $8C00, bitmap $A000 */
    VIC.bordercolor = 0;
    VIC.bgcolor0 = 0;
    VIC.ctrl1 = 0x3b;
#if MC
    VIC.ctrl2 = 0xd8;
#else
    VIC.ctrl2 = 0xc8;
#endif
    VIC.spr_mcolor = 0xff;
    VIC.spr_bg_prio = 0;
    VIC.spr_exp_x = 0;
    VIC.spr_exp_y = 0;
    VIC.spr_mcolor0 = hw_s1;
    VIC.spr_mcolor1 = hw_s2;
    opened = 1;
    retro_gfx_clear(RETRO_BLACK);
    return 0;
}

void retro_gfx_close(void)
{
    if (!opened) return;
    VIC.spr_ena = 0;
    SID.v1.ctrl = 0;
    SID.v2.ctrl = 0;
    SID.amp = 0;
    VIC.ctrl1 = saved_d011;
    VIC.ctrl2 = saved_d016;
    VIC.addr = saved_d018;
    CIA2.pra = saved_dd00;
#ifdef __C128__
    *(unsigned char *)0x00D8 = saved_graphm;
#endif
    opened = 0;
#ifdef DUAL_SCREEN
    ds_close();
#endif
    clrscr();
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 320;
    info->native_height = 200;
    info->colors = 16;
    info->scale = 1;
    info->hardware_sprites = 1;
    info->dithered = 0;
    info->pixel_aspect_x100 = 94; /* PAL; NTSC is about 109 */
}

/* ---------- drawing ---------- */
void retro_gfx_clear(unsigned char color)
{
    color &= 15;
    UNSPRITE();
    memset(alloc_mask, 0, sizeof alloc_mask);
#if MC
    memset(BITMAP, color ? 0x55 : 0, 8000);
    memset(SCREEN, color << 4, 1000);
    memset(COLRAM, 0, 1000);
    memset(alloc_mask, color ? 3 : 1, 1000);
#else
    memset(BITMAP, 0, 8000);
    memset(SCREEN, (color << 4) | color, 1000);
    memset(alloc_mask, 1, 1000);
#endif
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS || id >= RETRO_C64_MAX_TILES) return;
    UNSPRITE();
    blit_tile(rowc[row] + col + CELL_X0, id);
}

#ifdef RETRO_C64_SPANS
static void fill_native_span(unsigned left, unsigned right, unsigned y, unsigned char color)
{
    /* A VIC bitmap byte is one cell row. The first pixel allocates the same slot
     * that the old loop uses for all other pixels of the same colour in this cell. */
    unsigned cell = rowc[y >> 3] + (left >> NSHIFT);
    unsigned char *dst = BITMAP + (cell << 3) + (y & 7);
    unsigned char offset = (unsigned char)(left & ((1u << NSHIFT) - 1));
    unsigned char count, mask, pen, pattern;
    while (left < right) {
        count = (unsigned char)((1u << NSHIFT) - offset);
        if (count > right - left) count = (unsigned char)(right - left);
        mask = (unsigned char)((255u >> (offset << MC)) &
               (255u << (8 - ((offset + count) << MC))));
        pen = pick_slot(cell, color);
#if MC
        pattern = (unsigned char)(pen * 0x55u);
#else
        pattern = pen ? 255 : 0;
#endif
        *dst = (unsigned char)((*dst & ~mask) | (pattern & mask));
        left += count;
        offset = 0;
        ++cell;
        dst += 8;
    }
}
#endif

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x1 = x + w, y1 = y + h, xx, yy;
    color &= 15;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
    if (x >= x1 || y >= y1) return;
    UNSPRITE();
    if (!(x & 7) && !(y & 7) && !(x1 & 7) && !(y1 & 7))
    {
        for (yy = y >> 3; yy < (y1 >> 3); ++yy)
            for (xx = x >> 3; xx < (x1 >> 3); ++xx) cell_fill(rowc[yy] + xx + CELL_X0, color);
        return;
    }
#if defined(RETRO_C64_SPANS)
#if MC
    for (yy = y; yy < y1; ++yy)
        fill_native_span((unsigned)(x + X0) >> 1, ((unsigned)(x1 + X0) + 1) >> 1, (unsigned)yy, color);
#else
    for (yy = y; yy < y1; ++yy)
        fill_native_span((unsigned)(x + X0), (unsigned)(x1 + X0), (unsigned)yy, color);
#endif
#elif MC
    {
        unsigned nx0 = (unsigned)(x + X0) >> 1, nx1 = ((unsigned)(x1 + X0) + 1) >> 1, nx;
        for (yy = y; yy < y1; ++yy)
            for (nx = nx0; nx < nx1; ++nx) put_native(nx, yy, color);
    }
#else
    for (yy = y; yy < y1; ++yy)
        for (xx = x; xx < x1; ++xx) put_native(xx + X0, yy, color);
#endif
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
    short dx = x2 > x1 ? x2 - x1 : x1 - x2, dy;
    short sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1, err, e2;
    color &= 15;
    dy = -(y2 > y1 ? y2 - y1 : y1 - y2);
    err = dx + dy;
    UNSPRITE();
    for (;;)
    {
        put_logical(x1, y1, color);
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
    unsigned cell;
    unsigned char r, g, b;
    color &= 15;
    UNSPRITE();
    for (; *text && col < RETRO_GFX_COLS; ++text, ++col)
    {
        if (row >= RETRO_GFX_ROWS) return;
        cell = rowc[row] + col + CELL_X0;
#ifndef RETRO_HCM
        g = petscii_to_screen((unsigned char)*text);
#ifdef __C128__
        load_glyph(g);
#endif
#endif
        for (r = 0; r < 8; ++r)
        {
#ifdef RETRO_HCM
            b = hcm_glyph_row((unsigned char)*text, r);
#else
#ifdef __C128__
            b = glyph[r];
#else
            b = font[g][r];
#endif
#if MC
            b = ((b & 0xc0) ? 0x40 : 0) | ((b & 0x30) ? 0x10 : 0) | ((b & 0x0c) ? 0x04 : 0) | ((b & 0x03) ? 0x01 : 0);
#endif
#endif
            BITMAP[(cell << 3) + r] = b;
        }
#if MC
        SCREEN[cell] = color << 4;
        COLRAM[cell] = 0;
        alloc_mask[cell] = 3;
#else
        SCREEN[cell] = color << 4;
        alloc_mask[cell] = 3;
#endif
    }
}

/* ---------- sprites ---------- */
void retro_gfx_c64_set_sprite_colors(unsigned char shared1, unsigned char shared2)
{
    hw_s1 = shared1 & 15;
    hw_s2 = shared2 & 15;
    hw_colors_set = 1;
    VIC.spr_mcolor0 = hw_s1;
    VIC.spr_mcolor1 = hw_s2;
    memset(hw_slot_id, 255, sizeof hw_slot_id); /* reconvert */
}

static unsigned char is_hw(unsigned char slot)
{
    return slot < 8 && spr[slot].w <= 3 && spr[slot].h <= 2;
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    Sprite *s;
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    s = &spr[slot];
    if (w == 0) w = 1;
    if (h == 0) h = 1;
    if (w > 4) w = 4;
    if (h > 4) h = 4;
    if (id != 255 && id >= RETRO_C64_MAX_TILES) id = 255;
    if (s->x == x && s->y == y && s->id == id && s->w == w && s->h == h) return;
    if (!is_hw(slot) || slot >= 8 || w > 3 || h > 2) sw_dirty = 1;
    s->x = x;
    s->y = y;
    s->id = id;
    s->w = w;
    s->h = h;
    if (slot < 8) sw_dirty = 1; /* a hardware slot may have turned software or back */
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

static void hw_convert(unsigned char slot)
{
    Sprite *s = &spr[slot];
    unsigned char hist[16], top[3], cols[3], bytes[64], tx, ty, py, j, a, b, oa, ob, c, p, id;
    unsigned char *dst = SPRDATA + (slot << 6);
    memset(hist, 0, 16);
    memset(bytes, 0, 64);
    for (ty = 0; ty < s->h; ++ty)
        for (tx = 0; tx < s->w; ++tx)
        {
            id = s->id + ty * s->w + tx;
            for (py = 0; py < 8; ++py)
                for (j = 0; j < 8; ++j)
                {
                    c = tget(id, j, py, &oa);
                    if (oa) ++hist[c];
                }
        }
    top_colors(hist, 3, top);
    cols[0] = top[0] == 255 ? 0 : top[0];
    if (!hw_colors_set)
    {
        if (top[1] != 255) hw_s1 = top[1];
        if (top[2] != 255) hw_s2 = top[2];
        hw_colors_set = 1;
        VIC.spr_mcolor0 = hw_s1;
        VIC.spr_mcolor1 = hw_s2;
    }
    hw_own[slot] = cols[0];
    cols[1] = hw_s1; /* pattern 01 */
    cols[2] = hw_s2; /* pattern 11 */
    for (ty = 0; ty < s->h; ++ty)
        for (py = 0; py < 8; ++py)
            for (j = 0; j < s->w * 4; ++j)
            {
                id = s->id + ty * s->w + (j >> 2);
                a = tget(id, (j & 3) << 1, py, &oa);
                b = tget(id, ((j & 3) << 1) + 1, py, &ob);
                if (!oa && !ob) continue;
                c = oa ? a : b;
                if (oa && ob && a == 0) c = b;
                if (c == cols[0]) p = 2;
                else if (c == cols[1]) p = 1;
                else if (c == cols[2]) p = 3;
                else
                {
                    unsigned char bd = dist(cols[0], c), d;
                    p = 2;
                    d = dist(cols[1], c);
                    if (d < bd) { bd = d; p = 1; }
                    d = dist(cols[2], c);
                    if (d < bd) p = 3;
                }
                bytes[((ty << 3) + py) * 3 + (j >> 2)] |= p << ((3 - (j & 3)) << 1);
            }
    memcpy(dst, bytes, 63);
    dst[63] = 0;
    hw_slot_id[slot] = s->id;
    hw_slot_w[slot] = s->w;
    hw_slot_h[slot] = s->h;
}

static void sw_draw(unsigned char slot)
{
    Sprite *s = &spr[slot];
    short nx0, ny0, cx0, cx1, cy0, cy1, cx, cy;
    unsigned char tx, ty, py, px, id, op, c, i;
    unsigned cell;
    short w = s->w * 8, h = s->h * 8;
    if (s->id == 255 || s->x >= RETRO_GFX_WIDTH || s->y >= RETRO_GFX_HEIGHT || s->x + w <= 0 || s->y + h <= 0) return;
    nx0 = s->x < 0 ? 0 : s->x;
    ny0 = s->y < 0 ? 0 : s->y;
    cx0 = (nx0 + X0) >> 3;
    cx1 = (s->x + w - 1 + X0) >> 3;
    if (cx1 > CELL_X0 + RETRO_GFX_COLS - 1) cx1 = CELL_X0 + RETRO_GFX_COLS - 1;
    cy0 = ny0 >> 3;
    cy1 = (s->y + h - 1) >> 3;
    if (cy1 > RETRO_GFX_ROWS - 1) cy1 = RETRO_GFX_ROWS - 1;
    s->saved_first = pool_used;
    s->saved_count = 0;
    for (cy = cy0; cy <= cy1; ++cy)
        for (cx = cx0; cx <= cx1; ++cx)
        {
            SaveCell *sc;
            if (pool_used >= SAVE_POOL) return; /* out of backing store: the rest of the sprite is not drawn */
            cell = rowc[cy] + cx;
            sc = &pool[pool_used++];
            sc->cell = cell;
            memcpy(sc->bm, BITMAP + (cell << 3), 8);
            sc->scr = SCREEN[cell];
            sc->col = COLRAM[cell];
            sc->alloc = alloc_mask[cell];
            ++s->saved_count;
        }
    for (ty = 0; ty < s->h; ++ty)
        for (tx = 0; tx < s->w; ++tx)
        {
            id = s->id + ty * s->w + tx;
            for (py = 0; py < 8; ++py)
                for (px = 0; px < 8; ++px)
                {
                    c = tget(id, px, py, &op);
                    if (op) put_logical(s->x + tx * 8 + px, s->y + ty * 8 + py, c);
                }
        }
    (void)i;
}

static void wait_vblank(void)
{
    while (VIC.rasterline == 251) {}
    while (VIC.rasterline != 251) {}
}

void retro_gfx_present(void)
{
    unsigned char slot, ena = 0, hi = 0;
    short sx, sy;
    Sprite *s;
#ifdef RETRO_FPS
    fps_draw((unsigned long)clock(), CLOCKS_PER_SEC);
#endif
    if (sw_dirty)
    {
        sw_restore_all();
        for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot)
            if (!is_hw(slot))
            {
                sw_draw(slot);
                sw_drawn = 1;
            }
        sw_dirty = 0;
    }
    for (slot = 0; slot < 8; ++slot)
    {
        s = &spr[slot];
        if (!is_hw(slot) || s->id == 255 || s->x >= RETRO_GFX_WIDTH || s->y >= RETRO_GFX_HEIGHT ||
            s->x + s->w * 8 <= 0 || s->y + s->h * 8 <= 0) continue;
        if (hw_slot_id[slot] != s->id || hw_slot_w[slot] != s->w || hw_slot_h[slot] != s->h) hw_convert(slot);
        ena |= 1 << slot;
    }
    wait_vblank();
    for (slot = 0; slot < 8; ++slot)
    {
        s = &spr[slot];
        if (!(ena & (1 << slot))) continue;
        sx = s->x + 24 + X0;
        sy = s->y + 50;
        VIC.spr_pos[slot].x = (unsigned char)sx;
        VIC.spr_pos[slot].y = (unsigned char)sy;
        if (sx > 255) hi |= 1 << slot;
        VIC.spr_color[slot] = hw_own[slot];
        SCREEN[0x3f8 + slot] = 32 + slot;
    }
    VIC.spr_hi_x = hi;
    VIC.spr_ena = ena;
}

void retro_gfx_beep(void)
{
    unsigned char frame;
    SID.v1.freq = 0x2000;
    SID.v1.ad = 0;
    SID.v1.sr = 0xf0;
    SID.amp = 8;
    SID.v1.ctrl = 0x11;
    for (frame = 0; frame < 5; ++frame) wait_vblank();
    SID.v1.ctrl = 0;
    SID.amp = 0;
}

#ifndef RETRO_NO_SOUND
/* Background tones (retro_sound.h): voice 0 plays on SID voice 1, voice 1 on SID voice 2. sid_c6 holds the PAL SID
 * frequency of the notes C..B of octave 7 in MIDI numbering (MIDI 84..95); other octaves shift it. */
static const unsigned short sid_c6[12] = { 17820u, 18880u, 20003u, 21192u, 22452u, 23787u, 25202u, 26700u, 28288u, 29970u, 31752u, 33640u };

#ifdef RETRO_SOUND_MULTI
/* Full music edition: voice n is voice n % 3 of SID n / 3. Base addresses follow the Commodore 64 Ultimate's UltiSID address
 * editor ($D400, $D420 for two SIDs; four SIDs split on A6; eight on A7 and A8: verify on hardware); on a stock C64
 * RETRO_C64_SIDS stays 1. Voice 0 is the lead (pulse), the other tune voices a softer triangle and a pulse pad; a voice
 * flagged RETRO_GFX_VOICE_FX plays an effect: a quick pulse or noise. The SID has no per-voice volume: the levels are the
 * sustain nibbles, chosen so that all voices at once stay below full scale and effects stay audible. */
#if RETRO_C64_SIDS == 4
static const unsigned short sid_base[4] = { 0xD400u, 0xD420u, 0xD440u, 0xD460u };
#elif RETRO_C64_SIDS == 8
static const unsigned short sid_base[8] = { 0xD400u, 0xD420u, 0xD480u, 0xD4A0u, 0xD500u, 0xD520u, 0xD580u, 0xD5A0u };
#elif RETRO_C64_SIDS == 2
static const unsigned short sid_base[2] = { 0xD400u, 0xD420u };
#else
static const unsigned short sid_base[1] = { 0xD400u };
#endif
static unsigned char sid_ready;

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    volatile unsigned char *r;
    unsigned freq;
    unsigned char octave, fx = voice & RETRO_GFX_VOICE_FX;
    voice &= 0x7F;
    if (!sid_ready) {
        unsigned char i;
        sid_ready = 1;
        for (i = 0; i < RETRO_C64_SIDS; ++i) *(volatile unsigned char *)(sid_base[i] + 0x18) = 15;
    }
    r = (volatile unsigned char *)(sid_base[voice / 3] + 7 * (voice % 3));
    r[4] = 0x40;
    if (!note) return;
    octave = 0;
    while (note >= 12) { note -= 12; ++octave; }
    freq = sid_c6[note];
    if (octave < 7) freq >>= 7 - octave;
    while (octave > 7) { freq = freq > 32767u ? 65535u : freq << 1; --octave; }
    r[0] = (unsigned char)freq;
    r[1] = (unsigned char)(freq >> 8);
    r[2] = 0x00;
    r[3] = voice == 0 || fx ? 0x08 : 0x04;
    r[5] = fx ? 0x00 : voice == 0 ? 0x05 : voice % 3 == 1 ? 0x04 : 0x06;
    r[6] = fx ? 0xA3 : voice == 0 ? 0x96 : voice % 3 == 1 ? 0x78 : 0x65;
    r[4] = noise ? 0x81 : fx || voice == 0 || voice % 3 == 2 ? 0x41 : 0x11;
}
#else
void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    struct __sid_voice *v = voice ? &SID.v2 : &SID.v1;
    unsigned freq;
    unsigned char octave;
    v->ctrl = 0x40;
    if (!note) return;
    octave = 0;
    while (note >= 12) { note -= 12; ++octave; }
    freq = sid_c6[note];
    if (octave < 7) freq >>= 7 - octave;
    while (octave > 7) { freq = freq > 32767u ? 65535u : freq << 1; --octave; }
    SID.amp = 12;
    v->freq = freq;
    v->pw = 0x0800;
    v->ad = voice ? 0x00 : 0x05;
    v->sr = voice ? 0xA3 : 0x96;
    v->ctrl = noise ? 0x81 : 0x41;
}
#endif
#endif

/* ---------- input ---------- */
static unsigned char joy_prev, joy_hold;

int retro_gfx_input_key(void)
{
    int key;
    if (!kbhit()) return 0;
    key = cgetc();
#ifdef DUAL_SCREEN
    if (ds_key((unsigned char)key) != DS_IGNORED) return 0;
#endif
    switch (key) {
    case 0x91: return 272;
    case 0x11: return 273;
    case 0x9d: return 274;
    case 0x1d: return 275;
    case 0x85: return 276;
    case 0x89: return 277;
    case 0x86: return 278;
    case 0x8a: return 279;
    case 0x87: return 280;
    case 0x8b: return 281;
    case 0x88: return 282;
    case 0x8c: return 283;
    case 3: return RETRO_QUIT;
    default: return key;
    }
}

int retro_gfx_poll_key(void)
{
    unsigned char joy, bits;
    int key;
    if (kbhit())
    {
        key = cgetc();
#ifdef DUAL_SCREEN
        if (ds_key((unsigned char)key) != DS_IGNORED) return 0;
#endif
        switch (key)
        {
        case 0x91: return 'w';
        case 0x11: return 's';
        case 0x9d: return 'a';
        case 0x1d: return 'd';
        case 13: return ' ';
        case 3: return RETRO_QUIT;
        default: return key;
        }
    }
    __asm__("sei");
#ifdef RETRO_FPS
    fps_reset((unsigned long)clock());
#endif
    CIA1.pra = 0xff; /* no keyboard column selected so the joystick lines are clean */
    joy = (unsigned char)~CIA1.pra;
    __asm__("cli");
    bits = joy & 0x1f; /* up down left right fire */
    if (bits == 0)
    {
        joy_prev = 0;
        return 0;
    }
    if (bits == joy_prev)
    {
        if (++joy_hold < 6) return 0;
        joy_hold = 3;
    }
    else
    {
        joy_prev = bits;
        joy_hold = 0;
    }
    if (bits & 1) return 'w';
    if (bits & 2) return 's';
    if (bits & 4) return 'a';
    if (bits & 8) return 'd';
    return ' ';
}
