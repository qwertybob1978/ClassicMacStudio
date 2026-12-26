/* c64gfx - see c64gfx.h. */
#include <string.h>
#include "c64gfx.h"
#include "splitscreen.h"

#define REG(a) (*(volatile unsigned char *)(a))
#define MATRIX ((unsigned char *)0x8C00)
#define BITMAP ((unsigned char *)0xA000)
#define COLOR  ((unsigned char *)0xD800)
#define CHARSET 0x9800
#ifdef __C128__
#define GRAPHM REG(0x00D8)          /* $FF: the KERNAL editor leaves the VIC alone */
#endif

extern unsigned char _BSS_RUN__[], _BSS_SIZE__[];

static unsigned char mode, split;
static unsigned char back;                  /* the picture's background colour */
static unsigned char ink = 1, panel_back;   /* the panel's colours */
static unsigned char border;
static unsigned char saved[8];
static int width, height;                   /* of the picture, in pixels */
static const unsigned char bits[8] = { 0x80, 0x40, 0x20, 0x10, 0x08, 0x04, 0x02, 0x01 };

static const unsigned char from_cga[16] = { 0, 6, 5, 3, 2, 4, 9, 15, 11, 14, 13, 3, 10, 4, 7, 1 };
static const unsigned char to_cga[16] = { 0, 15, 4, 3, 5, 2, 1, 14, 12, 6, 12, 8, 7, 10, 9, 7 };

unsigned char c64gfx_from_cga(unsigned char color)
{
    return from_cga[color & 15];
}

unsigned char c64gfx_to_cga(unsigned char color)
{
    return to_cga[color & 15];
}

unsigned char c64gfx_screen_code(char c)
{
    unsigned char code = (unsigned char)c;
    if (code >= 'a' && code <= 'z') return (unsigned char)(code - 'a' + 1);
    if (code >= ' ' && code <= '?') return code;
    if (code >= 'A' && code <= 'Z') return code;
    switch (code) {
    case '@': return 0;
    case '[': return 27;
    case ']': return 29;
    case '^': return 30;
    case '_': return 100;
    case '\\': return '/';
    case '{': return '(';
    case '}': return ')';
    case '|': return 93;
    case '~': return '-';
    case '`': return 39;
    }
    return ' ';
}

unsigned char c64gfx_mode(void)
{
    return mode;
}

unsigned char c64gfx_split_row(void)
{
    return split;
}

/* The video registers for a picture that fills the screen. */
static void full(void)
{
    REG(0xDD02) = (unsigned char)(REG(0xDD02) | 3);
    REG(0xDD00) = (unsigned char)((REG(0xDD00) & 0xFC) | 1);      /* bank 2 */
    REG(0xD018) = 0x38;                                            /* matrix $8C00, bitmap $A000 */
    REG(0xD016) = mode == C64GFX_MULTI ? 0x18 : 0x08;
    REG(0xD011) = 0x3B;
    REG(0xD020) = border;
    REG(0xD021) = back;
}

/* (Re)starts the split with the current colours, or shows the full picture. */
static void show(void)
{
    static split_part top, bottom;
    split_stop();
    if (!split) {
        full();
        return;
    }
    top.mode = mode == C64GFX_MULTI ? SPLIT_MULTI : SPLIT_HIRES;
    top.screen = (unsigned int)MATRIX;
    top.data = (unsigned int)BITMAP;
    top.border = border;
    top.background = back;
    bottom.mode = SPLIT_TEXT;
    bottom.screen = (unsigned int)MATRIX;
    bottom.data = CHARSET;
    bottom.border = border;
    bottom.background = panel_back;
    split_start(split, &top, &bottom);
}

void c64gfx_clear_picture(void)
{
    unsigned char rows;
    if (!mode) return;
    rows = split ? split : 25;
    memset(BITMAP, 0, rows * 320u);
    memset(MATRIX, (unsigned char)((back << 4) | back), rows * 40u);
    memset(COLOR, back, rows * 40u);
}

void c64gfx_clear_panel(void)
{
    if (!mode || !split) return;
    memset(MATRIX + split * 40u, ' ', (25 - split) * 40u);
    memset(COLOR + split * 40u, ink, (25 - split) * 40u);
}

unsigned char c64gfx_open(unsigned char new_mode, unsigned char background)
{
    if (new_mode != C64GFX_HIRES && new_mode != C64GFX_MULTI) return 0;
    if ((unsigned int)_BSS_RUN__ + (unsigned int)_BSS_SIZE__ > 0x8C00u) return 0;
    if (!mode) {
        saved[0] = REG(0xD011);
        saved[1] = REG(0xD016);
        saved[2] = REG(0xD018);
        saved[3] = REG(0xD020);
        saved[4] = REG(0xD021);
        saved[5] = REG(0xDD00);
        border = (unsigned char)(saved[3] & 15);
        panel_back = (unsigned char)(saved[4] & 15);
#ifdef __C128__
        saved[6] = GRAPHM;
        GRAPHM = 0xFF;
#endif
    } else {
        split_stop();
    }
    mode = new_mode;
    back = (unsigned char)(background & 15);
    split = 0;
    width = new_mode == C64GFX_MULTI ? 160 : 320;
    height = 200;
    c64gfx_clear_picture();
    show();
    return 1;
}

void c64gfx_close(void)
{
    if (!mode) return;
    split_stop();
    mode = 0;
    split = 0;
    REG(0xDD00) = saved[5];
    REG(0xD011) = (unsigned char)(saved[0] & 0x7F);
    REG(0xD016) = saved[1];
    REG(0xD018) = saved[2];
    REG(0xD020) = saved[3];
    REG(0xD021) = saved[4];
#ifdef __C128__
    GRAPHM = saved[6];
#endif
}

unsigned char c64gfx_split(unsigned char row)
{
    unsigned char old;
    if (!mode || row >= 25) return 0;
    old = split;
    if (row == old) return 1;
    split_stop();
    split = row;
    height = row ? row * 8 : 200;
    if (row && (!old || row < old)) {
        /* Rows leave the picture for the panel. */
        unsigned char end = old ? old : 25;
        memset(MATRIX + row * 40u, ' ', (end - row) * 40u);
        memset(COLOR + row * 40u, ink, (end - row) * 40u);
    } else {
        /* Rows leave the panel for the picture. */
        unsigned char end = row ? row : 25;
        memset(BITMAP + old * 320u, 0, (end - old) * 320u);
        memset(MATRIX + old * 40u, (unsigned char)((back << 4) | back), (end - old) * 40u);
        memset(COLOR + old * 40u, back, (end - old) * 40u);
    }
    show();
    return 1;
}

void c64gfx_panel_color(unsigned char new_ink, unsigned char background)
{
    ink = (unsigned char)(new_ink & 15);
    background &= 15;
    if (background != panel_back) {
        panel_back = background;
        if (mode && split) show();
    }
}

void c64gfx_border(unsigned char color)
{
    border = (unsigned char)(color & 15);
    if (mode) show();
}

void c64gfx_panel_put(unsigned char column, unsigned char row, char c)
{
    unsigned int at;
    if (!mode || !split || column >= 40 || row >= 25 - split) return;
    at = (split + row) * 40u + column;
    MATRIX[at] = c64gfx_screen_code(c);
    COLOR[at] = ink;
}

void c64gfx_panel_print(unsigned char column, unsigned char row, const char *text)
{
    while (*text && column < 40) c64gfx_panel_put(column++, row, *text++);
}

void c64gfx_panel_scroll(void)
{
    unsigned int start, size;
    if (!mode || !split) return;
    start = split * 40u;
    size = (24 - split) * 40u;
    memmove(MATRIX + start, MATRIX + start + 40, size);
    memmove(COLOR + start, COLOR + start + 40, size);
    memset(MATRIX + start + size, ' ', 40);
    memset(COLOR + start + size, ink, 40);
}

/* ---- the picture ---- */

static unsigned int cell_of(int x, int y)
{
    return (unsigned int)(y >> 3) * 40u + (unsigned int)(mode == C64GFX_MULTI ? x >> 2 : x >> 3);
}

static unsigned char *byte_of(int x, int y)
{
    unsigned int column = mode == C64GFX_MULTI ? ((unsigned int)x << 1) & 0x1F8 : (unsigned int)x & 0x1F8;
    return BITMAP + (unsigned int)(y >> 3) * 320u + column + (y & 7);
}

/* Whether any pixel of a multicolour cell uses the colour source "slot" (1..3). */
static unsigned char slot_used(unsigned char *cell, unsigned char slot)
{
    unsigned char i, value;
    for (i = 0; i < 8; ++i) {
        value = cell[i];
        while (value) {
            if ((value & 3) == slot) return 1;
            value >>= 2;
        }
    }
    return 0;
}

/* The multicolour pixel value for a colour in a cell, taking a free colour source when the cell lacks it. */
static unsigned char slot_of(unsigned int cell, unsigned char *first, unsigned char color)
{
    if (color == back) return 0;
    if ((MATRIX[cell] >> 4) == color) return 1;
    if ((MATRIX[cell] & 15) == color) return 2;
    if ((COLOR[cell] & 15) == color) return 3;
    if (!slot_used(first, 1)) {
        MATRIX[cell] = (unsigned char)((MATRIX[cell] & 0x0F) | (color << 4));
        return 1;
    }
    if (!slot_used(first, 2)) {
        MATRIX[cell] = (unsigned char)((MATRIX[cell] & 0xF0) | color);
        return 2;
    }
    COLOR[cell] = color;
    return 3;
}

void c64gfx_plot(int x, int y, unsigned char color)
{
    unsigned char *byte;
    unsigned int cell;
    unsigned char shift, value;
    if (!mode || x < 0 || y < 0 || x >= width || y >= height) return;
    color &= 15;
    byte = byte_of(x, y);
    cell = cell_of(x, y);
    if (mode == C64GFX_HIRES) {
        if (color == back && (MATRIX[cell] & 15) == back) {
            *byte &= (unsigned char)~bits[x & 7];
        } else {
            MATRIX[cell] = (unsigned char)((MATRIX[cell] & 0x0F) | (color << 4));
            *byte |= bits[x & 7];
        }
        return;
    }
    value = slot_of(cell, byte - (y & 7), color);
    shift = (unsigned char)(6 - ((x & 3) << 1));
    *byte = (unsigned char)((*byte & ~(3 << shift)) | (value << shift));
}

void c64gfx_unplot(int x, int y)
{
    unsigned char *byte;
    if (!mode || x < 0 || y < 0 || x >= width || y >= height) return;
    byte = byte_of(x, y);
    if (mode == C64GFX_HIRES) *byte &= (unsigned char)~bits[x & 7];
    else *byte &= (unsigned char)~(0xC0 >> ((x & 3) << 1));
}

unsigned char c64gfx_point(int x, int y)
{
    unsigned char value;
    unsigned int cell;
    if (!mode || x < 0 || y < 0 || x >= width || y >= height) return back;
    value = *byte_of(x, y);
    cell = cell_of(x, y);
    if (mode == C64GFX_HIRES) {
        return (value & bits[x & 7]) ? (unsigned char)(MATRIX[cell] >> 4) : (unsigned char)(MATRIX[cell] & 15);
    }
    value = (unsigned char)((value >> (6 - ((x & 3) << 1))) & 3);
    if (value == 0) return back;
    if (value == 1) return (unsigned char)(MATRIX[cell] >> 4);
    if (value == 2) return (unsigned char)(MATRIX[cell] & 15);
    return (unsigned char)(COLOR[cell] & 15);
}

void c64gfx_line(int x0, int y0, int x1, int y1, unsigned char color)
{
    int dx = x1 > x0 ? x1 - x0 : x0 - x1;
    int dy = y1 > y0 ? y0 - y1 : y1 - y0;     /* negative */
    int sx = x0 < x1 ? 1 : -1;
    int sy = y0 < y1 ? 1 : -1;
    int error = dx + dy, twice;
    for (;;) {
        c64gfx_plot(x0, y0, color);
        if (x0 == x1 && y0 == y1) break;
        twice = error << 1;
        if (twice >= dy) {
            error += dy;
            x0 += sx;
        }
        if (twice <= dx) {
            error += dx;
            y0 += sy;
        }
    }
}

void c64gfx_box(int x0, int y0, int x1, int y1, unsigned char color)
{
    c64gfx_line(x0, y0, x1, y0, color);
    c64gfx_line(x1, y0, x1, y1, color);
    c64gfx_line(x1, y1, x0, y1, color);
    c64gfx_line(x0, y1, x0, y0, color);
}

void c64gfx_bar(int x0, int y0, int x1, int y1, unsigned char color)
{
    int x, y, t;
    if (!mode) return;
    if (x0 > x1) { t = x0; x0 = x1; x1 = t; }
    if (y0 > y1) { t = y0; y0 = y1; y1 = t; }
    if (x0 < 0) x0 = 0;
    if (y0 < 0) y0 = 0;
    if (x1 >= width) x1 = width - 1;
    if (y1 >= height) y1 = height - 1;
    for (y = y0; y <= y1; ++y) {
        x = x0;
        while (x <= x1) {
            /* A whole byte of a hi-res row in one write. */
            if (mode == C64GFX_HIRES && !(x & 7) && x + 7 <= x1 && color != back) {
                unsigned int cell = cell_of(x, y);
                MATRIX[cell] = (unsigned char)((MATRIX[cell] & 0x0F) | ((color & 15) << 4));
                *byte_of(x, y) = 0xFF;
                x += 8;
            } else {
                c64gfx_plot(x, y, color);
                ++x;
            }
        }
    }
}

void c64gfx_circle(int cx, int cy, int radius, unsigned char color)
{
    int x = radius, y = 0, error = 1 - radius;
    /* A multicolour pixel is twice as wide: half the x distances keep the circle round. */
    unsigned char half = mode == C64GFX_MULTI;
    int hx, hy;
    if (radius < 0) return;
    while (x >= y) {
        hx = half ? x >> 1 : x;
        hy = half ? y >> 1 : y;
        c64gfx_plot(cx + hx, cy + y, color);
        c64gfx_plot(cx - hx, cy + y, color);
        c64gfx_plot(cx + hx, cy - y, color);
        c64gfx_plot(cx - hx, cy - y, color);
        c64gfx_plot(cx + hy, cy + x, color);
        c64gfx_plot(cx - hy, cy + x, color);
        c64gfx_plot(cx + hy, cy - x, color);
        c64gfx_plot(cx - hy, cy - x, color);
        ++y;
        if (error < 0) {
            error += (y << 1) + 1;
        } else {
            --x;
            error += ((y - x) << 1) + 1;
        }
    }
}

/* The eight rows of a screen code, read from the character ROM with the I/O area banked out. */
static void glyph(unsigned char code, unsigned char *to)
{
    const unsigned char *rom = (const unsigned char *)0xD800 + code * 8u;
    unsigned char old, i;
    __asm__("php");
    __asm__("sei");
#ifdef __C128__
    old = REG(0xFF00);
    REG(0xFF00) = (unsigned char)(old | 1);
#else
    old = REG(0x01);
    REG(0x01) = (unsigned char)(old & 0xFB);
#endif
    for (i = 0; i < 8; ++i) to[i] = rom[i];
#ifdef __C128__
    REG(0xFF00) = old;
#else
    REG(0x01) = old;
#endif
    __asm__("plp");
}

unsigned char c64gfx_text(unsigned char column, unsigned char row, const char *text, unsigned char color, unsigned char paper)
{
    unsigned int cell;
    if (mode != C64GFX_HIRES) return 0;
    while (*text && column < 40 && row < height / 8) {
        cell = row * 40u + column;
        glyph(c64gfx_screen_code(*text++), BITMAP + cell * 8u);
        MATRIX[cell] = (unsigned char)(((color & 15) << 4) | (paper & 15));
        ++column;
    }
    return 1;
}
