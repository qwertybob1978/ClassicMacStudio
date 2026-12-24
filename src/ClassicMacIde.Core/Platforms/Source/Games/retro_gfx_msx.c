/* Graphics backend of the portable game layer for MSX1 and MSX2 (Z88DK).
 *
 * MSX1 (default): TMS9918A screen 2, 256 x 192, 15 fixed colours, TWO colours per 8-pixel row of a cell (attribute
 * clash). Each logical colour is mapped to the nearest TMS9918 colour. Sprites are hardware sprites (16 x 16, one
 * colour each): a portable sprite uses up to two of them per 16 x 16 block, and the VDP shows at most four per scan
 * line, so crowded lines flicker.
 * MSX2 (-DRETRO_MSX2=1): V9938 screen 5, 256 x 192 (the logical size), the 16 logical colours as palette entries,
 * no clash; tiles are kept in off-screen VRAM and copied by the VDP, rectangles and lines are VDP commands. Sprites
 * are mode 2 (colour per scan line, up to eight per line).
 *
 * Drawing is retained: clear, whole-cell fills, tiles and text only record what a cell should show and
 * retro_gfx_present() writes the cells that changed, so games that redraw everything every frame do not flicker.
 * Lines and partial fills are written to VRAM at once.
 *
 * Memory: two 768-entry cell maps (3 KB), the tile data and a 32-entry sprite cache (about 1 KB). Tile limit
 * RETRO_MSX_MAX_TILES (default 128). */
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_msx.h"
#include "retro_msx_keys.h"
#include "retro_hgr_font.h"

#ifndef RETRO_MSX_MAX_TILES
#define RETRO_MSX_MAX_TILES 128
#endif

#define CELLS 768
#define KIND_SOLID 0x0000u
#define KIND_TILE  0x4000u
#define KIND_GLYPH 0x8000u
#define KIND_CUSTOM 0xC000u
#define KIND_MASK  0xC000u
#define NO_CELL    0xFFFFu

#define SPRITE_ENTRIES 32
#define SPRITE_NONE 255

static unsigned int want[CELLS];
static unsigned int shown[CELLS];
static unsigned char row_dirty[24];
static unsigned char tile_mask[RETRO_MSX_MAX_TILES][8]; /* set bit = opaque pixel, leftmost pixel in bit 7 */
static unsigned char tiles_changed;

typedef struct MsxSprite { short x, y; unsigned char id, w, h; } MsxSprite;
static MsxSprite sprites[RETRO_GFX_MAX_SPRITES];
static unsigned char sprites_dirty;

typedef struct MsxEntry {
    unsigned char id, w, h, stride, layers;
    unsigned char color[2];
#if RETRO_MSX2
    unsigned char line[2][16];
#endif
} MsxEntry;
static MsxEntry cache[SPRITE_ENTRIES];
static unsigned char cache_next;

#if RETRO_MSX2
#define SAT_ADDRESS     0x7600u
#define COLOUR_ADDRESS  0x7400u
#define PATTERN_ADDRESS 0x7800u
#define SAT_END 216
/* Palette in R, G, B steps of 0..7 for the logical colours of retro_gfx.h. */
static const unsigned char palette[16][3] = {
    {0, 0, 0}, {7, 7, 7}, {5, 2, 2}, {4, 6, 6}, {4, 2, 5}, {3, 5, 2}, {2, 1, 5}, {6, 7, 3},
    {5, 3, 1}, {3, 2, 0}, {6, 4, 4}, {2, 2, 2}, {4, 4, 4}, {5, 7, 4}, {4, 3, 6}, {5, 5, 5}};
#else
#define SAT_ADDRESS     0x1B00u
#define PATTERN_ADDRESS 0x3800u
#define SAT_END 208
/* Nearest TMS9918A colour of each logical colour. */
static const unsigned char tms[16] = {1, 15, 8, 7, 13, 12, 4, 11, 9, 6, 9, 14, 14, 3, 5, 15};
static unsigned char tile_pattern[RETRO_MSX_MAX_TILES][8];
static unsigned char tile_colour[RETRO_MSX_MAX_TILES][8];
static unsigned char flicker;
#endif

/* ---- VDP ------------------------------------------------------------------------------------------------------- */

#if RETRO_MSX2
static void command_wait(void)
{
    unsigned char status;
    do {
        msx_di();
        msx_vdp_ctrl = 2;
        msx_vdp_ctrl = 0x80 | 15;
        status = msx_vdp_ctrl;
        msx_vdp_ctrl = 0;
        msx_vdp_ctrl = 0x80 | 15;
        msx_ei();
    } while (status & 1);
}

/* A V9938 command: registers 32..46 through the auto-incrementing indirect port. */
static void command(unsigned int sx, unsigned int sy, unsigned int dx, unsigned int dy,
                    unsigned int nx, unsigned int ny, unsigned char colour, unsigned char arg, unsigned char op)
{
    command_wait();
    msx_vdp_reg(17, 32);
    msx_vdp_indirect = (unsigned char)sx; msx_vdp_indirect = (unsigned char)(sx >> 8);
    msx_vdp_indirect = (unsigned char)sy; msx_vdp_indirect = (unsigned char)(sy >> 8);
    msx_vdp_indirect = (unsigned char)dx; msx_vdp_indirect = (unsigned char)(dx >> 8);
    msx_vdp_indirect = (unsigned char)dy; msx_vdp_indirect = (unsigned char)(dy >> 8);
    msx_vdp_indirect = (unsigned char)nx; msx_vdp_indirect = (unsigned char)(nx >> 8);
    msx_vdp_indirect = (unsigned char)ny; msx_vdp_indirect = (unsigned char)(ny >> 8);
    msx_vdp_indirect = colour;
    msx_vdp_indirect = arg;
    msx_vdp_indirect = op;
}

#define CMD_HMMV 0xC0
#define CMD_LMMV 0x80
#define CMD_HMMM 0xD0
#define CMD_LINE 0x70

static unsigned int tile_address(unsigned char id)
{
    return (unsigned int)(0x8000u + (unsigned int)(id >> 5) * 1024u + (unsigned int)(id & 31) * 4u);
}
#endif

static const unsigned char reverse4[16] = {0, 8, 4, 12, 2, 10, 6, 14, 1, 9, 5, 13, 3, 11, 7, 15};

/* The font is stored with the leftmost pixel in bit 0; the VDP wants it in bit 7. */
static unsigned char glyph_row(unsigned char code, unsigned char row)
{
    unsigned char bits = font[(unsigned int)code * 8 + row];
    return (unsigned char)(reverse4[bits & 15] << 4 | reverse4[bits >> 4]);
}

static void draw_cell(unsigned int cell, unsigned int value)
{
    unsigned char row, id = (unsigned char)value, colour = (unsigned char)((value >> 8) & 15);
    unsigned int kind = value & KIND_MASK;
#if RETRO_MSX2
    unsigned int x = (unsigned int)(cell & 31) * 8, y = (unsigned int)(cell >> 5) * 8;
    if (kind == KIND_SOLID) {
        command(0, 0, x, y, 8, 8, (unsigned char)((id & 15) * 17), 0, CMD_HMMV);
    } else if (kind == KIND_TILE) {
        command((unsigned int)(id & 31) * 8, 256u + (unsigned int)(id >> 5) * 8, x, y, 8, 8, 0, 0, CMD_HMMM);
    } else if (kind == KIND_GLYPH) {
        unsigned int address = y * 128u + x / 2;
        command_wait();
        for (row = 0; row < 8; ++row) {
            unsigned char bits = glyph_row((unsigned char)value, row), i;
            msx_vram_write_address(address);
            for (i = 0; i < 4; ++i) {
                msx_vdp_data = (unsigned char)(((bits & 0x80) ? colour << 4 : 0) | ((bits & 0x40) ? colour : 0));
                bits <<= 2;
            }
            address += 128;
        }
    }
#else
    unsigned int address = cell * 8;
    if (kind == KIND_SOLID) {
        msx_vram_fill(address, 0, 8);
        msx_vram_fill(0x2000u + address, (unsigned char)(tms[id & 15] * 17), 8);
    } else if (kind == KIND_TILE) {
        msx_vram_copy(address, tile_pattern[id], 8);
        msx_vram_copy(0x2000u + address, tile_colour[id], 8);
    } else if (kind == KIND_GLYPH) {
        msx_vram_write_address(address);
        for (row = 0; row < 8; ++row) msx_vdp_data = glyph_row((unsigned char)value, row);
        msx_vram_fill(0x2000u + address, (unsigned char)(tms[colour] << 4 | 1), 8);
    }
#endif
}

static void set_cell(unsigned int cell, unsigned int value)
{
    if (want[cell] != value) {
        want[cell] = value;
        row_dirty[cell >> 5] = 1;
    }
}

/* Draws what a cell should show now and lets pixels be drawn over it. */
static void materialise(unsigned int cell)
{
    if (want[cell] != shown[cell]) draw_cell(cell, want[cell]);
    want[cell] = shown[cell] = KIND_CUSTOM;
}

static void flush_cells(void)
{
    unsigned char r, c;
    unsigned int cell;
    if (tiles_changed) {
        tiles_changed = 0;
        for (cell = 0; cell < CELLS; ++cell)
            if ((shown[cell] & KIND_MASK) == KIND_TILE) { shown[cell] = NO_CELL; row_dirty[cell >> 5] = 1; }
    }
    for (r = 0; r < 24; ++r) {
        if (!row_dirty[r]) continue;
        row_dirty[r] = 0;
        cell = (unsigned int)r * 32;
        for (c = 0; c < 32; ++c, ++cell)
            if (want[cell] != shown[cell]) {
                draw_cell(cell, want[cell]);
                shown[cell] = want[cell];
            }
    }
}

/* ---- Open, close ------------------------------------------------------------------------------------------------ */

static void set_mode(void)
{
    unsigned int i;
#if RETRO_MSX2
    static const unsigned char regs[10] = {0x06, 0x22, 0x1F, 0x80, 0x00, 0xEF, 0x0F, 0x00, 0x28, 0x00};
    for (i = 0; i < 10; ++i) msx_vdp_reg((unsigned char)i, regs[i]);
    msx_vdp_reg(11, 0);
    msx_vdp_reg(23, 0);
    msx_vdp_reg(16, 0);
    for (i = 0; i < 16; ++i) {
        msx_vdp_palette = (unsigned char)(palette[i][0] << 4 | palette[i][2]);
        msx_vdp_palette = palette[i][1];
    }
    command(0, 0, 0, 0, 256, 512, 0, 0, CMD_HMMV);
    command_wait();
    msx_vram_fill(SAT_ADDRESS, SAT_END, 128);
    /* Screen on, frame interrupt, 16 x 16 sprites. */
    msx_vdp_reg(1, 0x62);
#else
    static const unsigned char regs[8] = {0x02, 0xA2, 0x06, 0xFF, 0x03, 0x36, 0x07, 0x01};
    for (i = 0; i < 8; ++i) msx_vdp_reg((unsigned char)i, regs[i]);
    msx_vram_write_address(0x1800u);
    for (i = 0; i < 768; ++i) msx_vdp_data = (unsigned char)i;
    msx_vram_fill(0x0000u, 0, 0x1800u);
    msx_vram_fill(0x2000u, 0x11, 0x1800u);
    msx_vram_fill(SAT_ADDRESS, SAT_END, 128);
    /* Screen on, frame interrupt, 16 x 16 sprites. */
    msx_vdp_reg(1, 0xE2);
#endif
}

int retro_gfx_open(const char *title)
{
    unsigned char i;
    (void)title;
    msx_ei();
    for (i = 0; i < 9; ++i) msx_previous[i] = msx_key_row(i);
    set_mode();
    memset(want, 0, sizeof(want));
    memset(shown, 0, sizeof(shown));
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = SPRITE_NONE;
    for (i = 0; i < SPRITE_ENTRIES; ++i) cache[i].id = SPRITE_NONE;
    msx_psg(7, 0xB8);
    msx_psg(8, 0);
    msx_psg(9, 0);
    msx_psg(10, 0);
    return 0;
}

static void silence(void)
{
    msx_psg(8, 0);
    msx_psg(9, 0);
    msx_psg(10, 0);
}

/* A cartridge program cannot return to BASIC and MSX-DOS would need the screen rebuilt through the BIOS: restart. */
void retro_gfx_close(void)
{
    silence();
    msx_di();
    __asm__("jp 0");
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 256;
    info->native_height = 192;
    info->colors = 16;
    info->scale = 1;
    info->hardware_sprites = 1;
    info->dithered = 0;
    info->pixel_aspect_x100 = 100;
}

/* ---- Tiles, cells, pixels ------------------------------------------------------------------------------------- */

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char row, column, i;
    if (id >= RETRO_MSX_MAX_TILES) return;
    for (row = 0; row < 8; ++row) {
        unsigned char mask = 0;
        for (column = 0; column < 8; ++column)
            if (pixels[row * 8 + column] != RETRO_TRANSPARENT) mask |= (unsigned char)(0x80 >> column);
        tile_mask[id][row] = mask;
    }
#if RETRO_MSX2
    command_wait();
    for (row = 0; row < 8; ++row) {
        const unsigned char *p = pixels + row * 8;
        msx_vram_write_address(tile_address(id) + (unsigned int)row * 128u);
        for (column = 0; column < 4; ++column, p += 2)
            msx_vdp_data = (unsigned char)((p[0] == RETRO_TRANSPARENT ? 0 : p[0] << 4) |
                                           (p[1] == RETRO_TRANSPARENT ? 0 : p[1] & 15));
    }
#else
    for (row = 0; row < 8; ++row) {
        unsigned char count[16], colour[8], a = 0, b = 0, bits = 0;
        const unsigned char *p = pixels + row * 8;
        memset(count, 0, sizeof(count));
        for (column = 0; column < 8; ++column) {
            colour[column] = tms[p[column] == RETRO_TRANSPARENT ? 0 : p[column] & 15];
            ++count[colour[column]];
        }
        for (i = 1; i < 16; ++i) if (count[i] > count[a]) a = i;
        count[a] = 0;
        for (i = 0; i < 16; ++i) if (count[i] > count[b] || (count[b] == 0 && i == a)) b = i;
        for (column = 0; column < 8; ++column) {
            /* The third colour of a row goes to the darker or lighter of the two, whichever is closer. */
            unsigned char c = colour[column];
            if (c == a || (c != b && (c == 1) == (a == 1))) bits |= (unsigned char)(0x80 >> column);
        }
        tile_pattern[id][row] = bits;
        tile_colour[id][row] = (unsigned char)(a << 4 | b);
    }
#endif
    for (i = 0; i < SPRITE_ENTRIES; ++i) cache[i].id = SPRITE_NONE;
    tiles_changed = 1;
    sprites_dirty = 1;
}

void retro_gfx_clear(unsigned char color)
{
    unsigned int cell, value = KIND_SOLID | (color & 15);
    for (cell = 0; cell < CELLS; ++cell) want[cell] = value;
    memset(row_dirty, 1, sizeof(row_dirty));
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    if (col >= 32 || row >= 24 || id >= RETRO_MSX_MAX_TILES) return;
    set_cell((unsigned int)row * 32 + col, KIND_TILE | id);
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned int cell;
    if (row >= 24) return;
    cell = (unsigned int)row * 32 + col;
    for (; *text && col < 32; ++text, ++col, ++cell) {
        unsigned char code = (unsigned char)*text;
        code = (unsigned char)(code < 32 || code > 126 ? 0 : code - 32);
        set_cell(cell, KIND_GLYPH | (unsigned int)(color & 15) << 8 | code);
    }
}

#if !RETRO_MSX2
/* Sets the pixels of `mask` in the 8-pixel row at `address` to a TMS9918 colour, keeping one of the row's two colours. */
static void plot_row(unsigned int address, unsigned char mask, unsigned char colour)
{
    unsigned char pattern, attribute, fg, bg;
    msx_vram_read_address(address);
    pattern = msx_vdp_data;
    msx_vram_read_address(0x2000u + address);
    attribute = msx_vdp_data;
    fg = attribute >> 4;
    bg = attribute & 15;
    if (mask == 0xFF) {
        pattern = 0xFF;
        fg = colour;
    } else if (colour == fg) {
        pattern |= mask;
    } else if (colour == bg) {
        pattern &= (unsigned char)~mask;
    } else if ((pattern & (unsigned char)~mask) == 0) {
        pattern = mask;
        fg = colour;
    } else {
        pattern |= mask;
        fg = colour;
    }
    msx_vram_write_address(address);
    msx_vdp_data = pattern;
    msx_vram_write_address(0x2000u + address);
    msx_vdp_data = (unsigned char)(fg << 4 | bg);
}
#endif

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x2 = x + w, y2 = y + h, cx, cy, left, top, right, bottom;
    unsigned char whole, any = 0;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x2 > 256) x2 = 256;
    if (y2 > 192) y2 = 192;
    if (x >= x2 || y >= y2) return;
    color &= 15;
    for (cy = y >> 3; cy <= (y2 - 1) >> 3; ++cy) {
        top = cy << 3;
        for (cx = x >> 3; cx <= (x2 - 1) >> 3; ++cx) {
            unsigned int cell = (unsigned int)cy * 32 + cx;
            left = cx << 3;
            whole = x <= left && x2 >= left + 8 && y <= top && y2 >= top + 8;
            if (whole) {
                set_cell(cell, KIND_SOLID | color);
                continue;
            }
            materialise(cell);
            any = 1;
#if !RETRO_MSX2
            {
                unsigned char mask = 0xFF, i;
                right = x2 - left;
                bottom = y2 - top;
                if (x > left) mask >>= (unsigned char)(x - left);
                if (right < 8) mask &= (unsigned char)(0xFF << (8 - right));
                for (i = y > top ? (unsigned char)(y - top) : 0; i < 8 && (short)i < bottom; ++i)
                    plot_row(cell * 8 + i, mask, tms[color]);
            }
#endif
        }
    }
#if RETRO_MSX2
    if (any) command(0, 0, (unsigned int)x, (unsigned int)y, (unsigned int)(x2 - x), (unsigned int)(y2 - y),
                     color, 0, CMD_LMMV);
#else
    (void)any; (void)right; (void)bottom;
#endif
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, (short)(y + h - 1), w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill((short)(x + w - 1), y, 1, h, color);
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short dx, dy, sx, sy, err, e2, x, y;
    unsigned int cell, last = NO_CELL;
    /* Lines are drawn only between end points on the screen (the engines clip their own geometry). */
    if (x1 < 0) x1 = 0; if (x1 > 255) x1 = 255;
    if (x2 < 0) x2 = 0; if (x2 > 255) x2 = 255;
    if (y1 < 0) y1 = 0; if (y1 > 191) y1 = 191;
    if (y2 < 0) y2 = 0; if (y2 > 191) y2 = 191;
    color &= 15;
    x = x1; y = y1;
    dx = x2 > x1 ? x2 - x1 : x1 - x2; sx = x1 < x2 ? 1 : -1;
    dy = y2 > y1 ? y1 - y2 : y2 - y1; sy = y1 < y2 ? 1 : -1;
    err = dx + dy;
    for (;;) {
        cell = (unsigned int)(y >> 3) * 32 + (x >> 3);
        if (cell != last) { materialise(cell); last = cell; }
#if !RETRO_MSX2
        plot_row(cell * 8 + (y & 7), (unsigned char)(0x80 >> (x & 7)), tms[color]);
#endif
        if (x == x2 && y == y2) break;
        e2 = 2 * err;
        if (e2 >= dy) { err += dy; x += sx; }
        if (e2 <= dx) { err += dx; y += sy; }
    }
#if RETRO_MSX2
    {
        unsigned int major = (unsigned int)dx, minor = (unsigned int)(-dy);
        unsigned char arg = 0;
        if (minor > major) { unsigned int t = major; major = minor; minor = t; arg |= 1; }
        if (sx < 0) arg |= 4;
        if (sy < 0) arg |= 8;
        command(0, 0, (unsigned int)x1, (unsigned int)y1, major, minor, color, arg, CMD_LINE);
    }
#endif
}

/* ---- Sprites ---------------------------------------------------------------------------------------------------- */

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id,
                         unsigned char w_tiles, unsigned char h_tiles)
{
    MsxSprite *s;
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    s = &sprites[slot];
    if (id != SPRITE_NONE && (w_tiles == 0 || h_tiles == 0)) id = SPRITE_NONE;
    if (s->id == id && (id == SPRITE_NONE || (s->x == x && s->y == y && s->w == w_tiles && s->h == h_tiles))) return;
    s->x = x; s->y = y; s->id = id; s->w = w_tiles; s->h = h_tiles;
    sprites_dirty = 1;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

static unsigned char block[16][16];

/* Colour of every pixel of a block of up to 2 x 2 tiles (logical colour on MSX2, TMS9918 on MSX1, 255 = clear). */
static void read_block(unsigned char id, unsigned char bw, unsigned char bh, unsigned char stride)
{
    unsigned char tx, ty, row, column;
    memset(block, 255, sizeof(block));
    for (ty = 0; ty < bh; ++ty)
        for (tx = 0; tx < bw; ++tx) {
            unsigned char tile = (unsigned char)(id + ty * stride + tx);
            if (tile >= RETRO_MSX_MAX_TILES) continue;
            for (row = 0; row < 8; ++row) {
                unsigned char mask = tile_mask[tile][row];
                unsigned char *out = &block[ty * 8 + row][tx * 8];
#if RETRO_MSX2
                unsigned char pixels[4];
                msx_vram_read_address(tile_address(tile) + (unsigned int)row * 128u);
                for (column = 0; column < 4; ++column) pixels[column] = msx_vdp_data;
                for (column = 0; column < 8; ++column, mask <<= 1)
                    if (mask & 0x80)
                        out[column] = (unsigned char)((column & 1) ? pixels[column >> 1] & 15 : pixels[column >> 1] >> 4);
#else
                unsigned char pattern = tile_pattern[tile][row], colour = tile_colour[tile][row];
                for (column = 0; column < 8; ++column, mask <<= 1, pattern <<= 1)
                    if (mask & 0x80)
                        out[column] = (unsigned char)((pattern & 0x80) ? colour >> 4 : colour & 15);
#endif
            }
        }
}

static unsigned char most_frequent(const unsigned int count[16])
{
    unsigned char i, best = 255;
    unsigned int most = 0;
    for (i = 0; i < 16; ++i)
        if (count[i] > most) { most = count[i]; best = i; }
    return best;
}

/* Writes one layer (the pixels equal to `colour`, or all others when `others`) as a 16 x 16 sprite pattern. */
static void write_pattern(unsigned char number, unsigned char colour_of_row[16], unsigned char others)
{
    unsigned char half, row, column, bits, c;
    msx_vram_write_address(PATTERN_ADDRESS + (unsigned int)number * 32u);
    for (half = 0; half < 2; ++half)
        for (row = 0; row < 16; ++row) {
            bits = 0;
            for (column = 0; column < 8; ++column) {
                c = block[row][half * 8 + column];
                if (c != 255 && (c == colour_of_row[row]) != others) bits |= (unsigned char)(0x80 >> column);
            }
            msx_vdp_data = bits;
        }
}

static unsigned char cache_lookup(unsigned char id, unsigned char bw, unsigned char bh, unsigned char stride)
{
    unsigned char i, row, column, c, main_colour[16];
    unsigned int count[16];
    MsxEntry *e;
    for (i = 0; i < SPRITE_ENTRIES; ++i)
        if (cache[i].id == id && cache[i].w == bw && cache[i].h == bh && cache[i].stride == stride) return i;
    i = cache_next;
    cache_next = (unsigned char)((cache_next + 1) % SPRITE_ENTRIES);
    e = &cache[i];
    e->id = id; e->w = bw; e->h = bh; e->stride = stride; e->layers = 1;
    read_block(id, bw, bh, stride);
#if RETRO_MSX2
    /* Mode 2 has a colour per scan line: each row's dominant colour in one sprite, the rest in a second. */
    for (row = 0; row < 16; ++row) {
        memset(count, 0, sizeof(count));
        for (column = 0; column < 16; ++column)
            if ((c = block[row][column]) != 255) ++count[c];
        c = most_frequent(count);
        main_colour[row] = c;
        e->line[0][row] = c == 255 ? 0 : c;
        if (c != 255) count[c] = 0;
        c = most_frequent(count);
        e->line[1][row] = c == 255 ? 0 : c;
        if (c != 255) e->layers = 2;
    }
#else
    memset(count, 0, sizeof(count));
    for (row = 0; row < 16; ++row)
        for (column = 0; column < 16; ++column)
            if ((c = block[row][column]) != 255) ++count[c];
    c = most_frequent(count);
    e->color[0] = c == 255 ? 0 : c;
    memset(main_colour, c, sizeof(main_colour));
    if (c != 255) count[c] = 0;
    c = most_frequent(count);
    e->color[1] = c == 255 ? 0 : c;
    if (c != 255) e->layers = 2;
#endif
    write_pattern((unsigned char)(i * 2), main_colour, 0);
    write_pattern((unsigned char)(i * 2 + 1), main_colour, 1);
    return i;
}

static unsigned char sat[32][4];
static unsigned char sat_entry[32];

static void flush_sprites(void)
{
    signed char slot;
    unsigned char bx, by, count = 0, layer, i;
#if !RETRO_MSX2
    if (!sprites_dirty && !flicker) return;
#else
    if (!sprites_dirty) return;
#endif
    sprites_dirty = 0;
    /* Lower sprite numbers are in front: the higher portable slot is drawn on top. */
    for (slot = RETRO_GFX_MAX_SPRITES - 1; slot >= 0; --slot) {
        const MsxSprite *s = &sprites[slot];
        if (s->id == SPRITE_NONE) continue;
        for (by = 0; by < s->h; by += 2)
            for (bx = 0; bx < s->w; bx += 2) {
                short x = s->x + bx * 8, y = s->y + by * 8;
                unsigned char entry, early = 0;
                if (x <= -16 || x >= 256 || y <= -16 || y >= 192) continue;
                entry = cache_lookup((unsigned char)(s->id + by * s->w + bx), (unsigned char)(s->w - bx > 1 ? 2 : 1),
                                     (unsigned char)(s->h - by > 1 ? 2 : 1), s->w);
                if (x < 0) { x += 32; early = 0x80; }
                for (layer = 0; layer < cache[entry].layers && count < 32; ++layer, ++count) {
                    sat[count][0] = (unsigned char)(y - 1);
                    sat[count][1] = (unsigned char)x;
                    sat[count][2] = (unsigned char)((entry * 2 + layer) * 4);
                    sat[count][3] = (unsigned char)(cache[entry].color[layer] | early);
                    sat_entry[count] = (unsigned char)(entry * 2 + layer);
#if RETRO_MSX2
                    sat[count][3] = early;
#endif
                }
            }
    }
#if RETRO_MSX2
    for (i = 0; i < count; ++i) {
        const unsigned char *line = cache[sat_entry[i] >> 1].line[sat_entry[i] & 1];
        unsigned char row, early = sat[i][3];
        msx_vram_write_address(COLOUR_ADDRESS + (unsigned int)i * 16u);
        for (row = 0; row < 16; ++row) msx_vdp_data = (unsigned char)(line[row] | early);
    }
    msx_vram_write_address(SAT_ADDRESS);
    for (i = 0; i < count; ++i) {
        msx_vdp_data = sat[i][0]; msx_vdp_data = sat[i][1]; msx_vdp_data = sat[i][2]; msx_vdp_data = 0;
    }
#else
    /* Four sprites per line: with more than four on screen the order rotates, so they flicker instead of vanishing. */
    flicker = count > 4;
    {
        static unsigned char first;
        if (flicker) first = (unsigned char)((first + 1) % count);
        else first = 0;
        msx_vram_write_address(SAT_ADDRESS);
        for (i = 0; i < count; ++i) {
            unsigned char n = (unsigned char)(first + i);
            if (n >= count) n -= count;
            msx_vdp_data = sat[n][0]; msx_vdp_data = sat[n][1]; msx_vdp_data = sat[n][2]; msx_vdp_data = sat[n][3];
        }
    }
#endif
    if (count < 32) msx_vdp_data = SAT_END;
}

/* ---- Frame, sound, input ---------------------------------------------------------------------------------------- */

void retro_gfx_present(void)
{
    msx_wait_frame();
    flush_cells();
    flush_sprites();
}

/* Tone periods of MIDI notes 12..23; higher octaves halve them. PSG clock 3579545 / 2 / 16 Hz. */
static const unsigned int periods[12] = {6842, 6458, 6096, 5754, 5431, 5126, 4839, 4567, 4311, 4069, 3841, 3625};

static unsigned char mixer = 0xB8;

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    unsigned char channel = (unsigned char)((voice & 0x7F) % 3), tone_bit, noise_bit;
    unsigned int period;
    tone_bit = (unsigned char)(1 << channel);
    noise_bit = (unsigned char)(8 << channel);
    if (!note) {
        msx_psg((unsigned char)(8 + channel), 0);
        return;
    }
    if (note < 24) note = 24;
    period = periods[note % 12] >> (note / 12 - 1);
    if (period > 4095) period = 4095;
    msx_psg((unsigned char)(channel * 2), (unsigned char)period);
    msx_psg((unsigned char)(channel * 2 + 1), (unsigned char)(period >> 8));
    if (noise) {
        msx_psg(6, (unsigned char)(period >> 4 > 31 ? 31 : period >> 4));
        mixer = (unsigned char)((mixer | tone_bit) & ~noise_bit);
    } else {
        mixer = (unsigned char)((mixer | noise_bit) & ~tone_bit);
    }
    /* Bit 7 (port B output) must stay set and bit 6 (port A input) clear on the MSX. */
    msx_psg(7, (unsigned char)((mixer & 0x3F) | 0x80));
    msx_psg((unsigned char)(8 + channel), noise ? 11 : 12);
}

void retro_gfx_beep(void)
{
    unsigned char i;
    retro_gfx_tone(2, 81, 0);
    for (i = 0; i < 4; ++i) msx_wait_frame();
    retro_gfx_tone(2, 0, 0);
}

int retro_gfx_input_key(void)
{
    unsigned int key = msx_read_event();
    if (key == MSX_KEY_STOP) return RETRO_QUIT;
    return (int)key;
}

int retro_gfx_poll_key(void)
{
    static unsigned char joy_previous, joy_hold;
    static unsigned int joy_at;
    unsigned char joy;
    unsigned int key = msx_read_event();
    if (key) {
        switch (key) {
        case MSX_KEY_UP: return 'w';
        case MSX_KEY_DOWN: return 's';
        case MSX_KEY_LEFT: return 'a';
        case MSX_KEY_RIGHT: return 'd';
        case MSX_KEY_STOP: return RETRO_QUIT;
        case 13: return ' ';
        default: return (int)key;
        }
    }
    if (joy_at == MSX_JIFFY) return 0;
    joy_at = MSX_JIFFY;
    joy = msx_joystick(0);
    if (!joy) {
        joy_previous = 0;
        return 0;
    }
    if (joy == joy_previous) {
        if (++joy_hold < 8) return 0;
        joy_hold = 4;
    } else {
        joy_previous = joy;
        joy_hold = 0;
    }
    if (joy & 1) return 'w';
    if (joy & 2) return 's';
    if (joy & 4) return 'a';
    if (joy & 8) return 'd';
    if (joy & 16) return ' ';
    return 'e';
}
