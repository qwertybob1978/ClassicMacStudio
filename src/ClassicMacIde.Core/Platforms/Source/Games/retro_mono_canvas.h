#ifndef CMS_RETRO_MONO_CANVAS_H
#define CMS_RETRO_MONO_CANVAS_H

/* The native full screen of the 1-bit machines, for games that bring art drawn for it (retro_gfx_mono_picture()).
 *
 * The game keeps its 32 x 24 grid of logical cells. Here a cell is NAT_CW x 14 native pixels, so the grid covers
 * 704 x 336 of the Hercules page (22 x 14 cells) or 512 x 336 of a compact Macintosh (16 x 14). Pictures are native
 * bitmaps, never a dithered or scaled copy of the colour tiles; frames, fills and text are drawn at native pixels.
 * One bit per pixel, bit 7 of a byte is the leftmost pixel, 1 = lit. Sprites and lines are not drawn: a game that
 * needs them has no native art yet and keeps the portable canvas.
 *
 * Included by a backend, which first defines NAT_W, NAT_H, NAT_CW, NAT_FAR (pointer qualifier) and
 * NAT_GLYPH(code, row, x): whether pixel x (0 = left) of row 0..7 of the 8 x 8 glyph of ASCII code is set. */

#define NAT_CH 14
#define NAT_STRIDE_BYTES ((NAT_W + 7) / 8)
#define NAT_SIZE ((unsigned)NAT_STRIDE_BYTES * NAT_H)
#define NAT_OX ((NAT_W - 32 * NAT_CW) / 2)
#define NAT_OY ((NAT_H - 24 * NAT_CH) / 2)

static unsigned char NAT_FAR *nat_screen;          /* 0 while the portable canvas is in use */
static const unsigned char *nat_picture[256];       /* first row of the picture a tile id shows */
static unsigned char nat_picture_bytes[256];        /* bytes per row of that picture */
static unsigned char nat_picture_bit[256];          /* bit column of the tile's left edge in it */
static short nat_top = NAT_H, nat_bottom;         /* native rows changed since the last flush */

static void nat_touch(short top, short bottom)
{
    if (top < nat_top) nat_top = top;
    if (bottom > nat_bottom) nat_bottom = bottom;
}

static void nat_plot(short x, short y, unsigned char lit)
{
    unsigned char NAT_FAR *at;
    if (x < 0 || y < 0 || x >= NAT_W || y >= NAT_H) return;
    at = nat_screen + (unsigned)y * NAT_STRIDE_BYTES + (x >> 3);
    if (lit) *at |= (unsigned char)(0x80 >> (x & 7));
    else *at &= (unsigned char)~(0x80 >> (x & 7));
}

/* Logical pixel to native pixel. */
static short nat_x(short x) { return (short)(NAT_OX + (long)x * NAT_CW / 8); }
static short nat_y(short y) { return (short)(NAT_OY + (long)y * NAT_CH / 8); }

/* A rectangle in logical pixels: black, lit, or a half-tone pattern of native pixels for the middle colours. */
static void nat_fill(short x, short y, short w, short h, unsigned char color)
{
    short left = nat_x(x), right = nat_x((short)(x + w)), top = nat_y(y), bottom = nat_y((short)(y + h)), i, j;
    color &= 15;
    for (j = top; j < bottom; ++j)
        for (i = left; i < right; ++i)
            nat_plot(i, j, (unsigned char)(color == 1 || color == 7 || color == 13 || (color != 0 && ((i + j) & 1))));
    nat_touch(top, bottom);
}

/* A one pixel frame around the native rectangle of a logical one. */
static void nat_frame(short x, short y, short w, short h, unsigned char color)
{
    short left = nat_x(x), right = (short)(nat_x((short)(x + w)) - 1), top = nat_y(y),
          bottom = (short)(nat_y((short)(y + h)) - 1), i;
    unsigned char lit = (unsigned char)((color & 15) != 0);
    for (i = left; i <= right; ++i) { nat_plot(i, top, lit); nat_plot(i, bottom, lit); }
    for (i = top; i <= bottom; ++i) { nat_plot(left, i, lit); nat_plot(right, i, lit); }
    nat_touch(top, (short)(bottom + 1));
}

static void nat_clear(unsigned char color)
{
    unsigned i;
    for (i = 0; i < NAT_SIZE; ++i) nat_screen[i] = 0;
    if ((color & 15) != 0) nat_fill(0, 0, 256, 192, color);
    nat_touch(0, NAT_H);
}

/* Text in cells: the 8 x 8 font drawn 16 wide and 14 high in the middle of the cell, lit on black. */
static void nat_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    short x, y, left, top = (short)(NAT_OY + row * NAT_CH);
    unsigned char code;
    if (row >= 24) return;
    for (; *text && col < 32; ++text, ++col) {
        code = (unsigned char)*text;
        if (code < 32 || code > 126) code = '?';
        left = (short)(NAT_OX + col * NAT_CW);
        for (y = 0; y < NAT_CH; ++y)
            for (x = 0; x < NAT_CW; ++x) {
                short gx = (short)(x - (NAT_CW - 16) / 2);
                nat_plot((short)(left + x), (short)(top + y), (unsigned char)((color & 15) != 0 && gx >= 0 && gx < 16 &&
                                                                               NAT_GLYPH(code, y * 8 / NAT_CH, gx / 2)));
            }
    }
    nat_touch(top, (short)(top + NAT_CH));
}

static void nat_register(unsigned char id, const unsigned char *bits, unsigned char row_bytes,
                          unsigned char cells_wide, unsigned char cells_high)
{
    unsigned char x, y;
    for (y = 0; y < cells_high; ++y)
        for (x = 0; x < cells_wide; ++x) {
            unsigned char tile = (unsigned char)(id + y * cells_wide + x);
            nat_picture[tile] = bits + (unsigned)y * NAT_CH * row_bytes;
            nat_picture_bytes[tile] = row_bytes;
            nat_picture_bit[tile] = (unsigned char)(x * NAT_CW);
        }
}

/* Opaque; a tile without a native picture is left black. */
static void nat_tile(unsigned char col, unsigned char row, unsigned char id)
{
    const unsigned char *source = nat_picture[id];
    short left, top, x, y;
    unsigned bit;
    if (col >= 32 || row >= 24) return;
    left = (short)(NAT_OX + col * NAT_CW);
    top = (short)(NAT_OY + row * NAT_CH);
    for (y = 0; y < NAT_CH; ++y)
        for (x = 0; x < NAT_CW; ++x) {
            bit = (unsigned)nat_picture_bit[id] + x;
            nat_plot((short)(left + x), (short)(top + y), (unsigned char)(source &&
                (source[(unsigned)y * nat_picture_bytes[id] + (bit >> 3)] & (0x80 >> (bit & 7)))));
        }
    nat_touch(top, (short)(top + NAT_CH));
}

#endif
