#ifndef CMS_RETRO_MONO_CANVAS_H
#define CMS_RETRO_MONO_CANVAS_H

/* The native full screen of the 1-bit machines, for games that bring art drawn for it (retro_gfx_mono_picture()).
 *
 * The game keeps its 32 x 24 grid of logical cells (256 x 192 logical pixels). Here a cell is NAT_CW x 14 native
 * pixels, so the grid covers 704 x 336 of the Hercules page (22 x 14 cells) or 512 x 336 of a compact Macintosh
 * (16 x 14). Pictures are native bitmaps, never a dithered or scaled copy of the colour tiles; frames, fills, lines and
 * text are drawn at native pixels. One bit per pixel, bit 7 of a byte is the leftmost pixel, 1 = lit.
 *
 * Tiles, text, fills and lines go into the background (nat_screen); sprites are put over a copy of it (nat_out) for
 * each frame, so they never damage what is under them.
 *
 * Included by a backend, which first defines NAT_W, NAT_H, NAT_CW, NAT_FAR (pointer qualifier) and
 * NAT_GLYPH(code, row, x): whether pixel x (0 = left) of row 0..7 of the 8 x 8 glyph of ASCII code is set. It
 * allocates two buffers of NAT_SIZE bytes, calls nat_start() and shows rows nat_show_top..nat_show_bottom - 1 of
 * nat_out after each nat_compose(). */

#define NAT_CH 14
#define NAT_STRIDE_BYTES ((NAT_W + 7) / 8)
#define NAT_SIZE ((unsigned)NAT_STRIDE_BYTES * NAT_H)
#define NAT_OX ((NAT_W - 32 * NAT_CW) / 2)
#define NAT_OY ((NAT_H - 24 * NAT_CH) / 2)

typedef struct NatSprite
{
    short x, y;
    unsigned char id, w, h;
} NatSprite;

static unsigned char NAT_FAR *nat_screen;             /* 0 while the portable canvas is in use */
static unsigned char NAT_FAR *nat_out;
static const unsigned char *nat_picture[256];         /* first row of the picture a tile id shows */
static const unsigned char *nat_mask[256];            /* its opaque pixels, 0 = all of them */
static unsigned char nat_picture_bytes[256];          /* bytes per row of that picture */
static unsigned char nat_picture_bit[256];            /* bit column of the tile's left edge in it */
static NatSprite nat_sprites[RETRO_GFX_MAX_SPRITES];
static short nat_top = NAT_H, nat_bottom;             /* background rows changed since the last compose */
static short nat_old_top = NAT_H, nat_old_bottom;     /* rows the sprites covered last time */
static short nat_show_top, nat_show_bottom;           /* rows of nat_out to show */
static short nat_pointer_x = -1, nat_pointer_y;       /* mouse pointer in native pixels, -1 = none */
#ifdef RETRO_HOST_MONO
static unsigned long nat_missing;                     /* cells drawn with an id that has no picture */
#endif

static void nat_touch(short top, short bottom)
{
    if (top < nat_top) nat_top = top;
    if (bottom > nat_bottom) nat_bottom = bottom;
}

/* Up to 24 pixels of row y from column x: the bits of `value` (bit 31 leftmost) where `mask` is set. */
static void nat_bits(unsigned char NAT_FAR *buffer, short x, short y, unsigned long value, unsigned long mask)
{
    unsigned char NAT_FAR *at;
    short byte, i;
    unsigned char m;
    if (y < 0 || y >= NAT_H) return;
    byte = (short)((x + 1024) / 8 - 128);
    value >>= (x + 1024) & 7;
    mask >>= (x + 1024) & 7;
    at = buffer + (unsigned)y * NAT_STRIDE_BYTES;
    for (i = 0; i < 4; ++i, ++byte) {
        m = (unsigned char)(mask >> (24 - 8 * i));
        if (!m || byte < 0 || byte >= NAT_STRIDE_BYTES) continue;
        at[byte] = (unsigned char)((at[byte] & ~m) | ((unsigned char)(value >> (24 - 8 * i)) & m));
    }
}

static void nat_plot(short x, short y, unsigned char lit)
{
    if (x < 0 || x >= NAT_W) return;
    nat_bits(nat_screen, x, y, lit ? 0x80000000UL : 0UL, 0x80000000UL);
}

/* Logical pixel to native pixel. */
static short nat_x(short x) { return (short)(NAT_OX + (long)x * NAT_CW / 8); }
static short nat_y(short y) { return (short)(NAT_OY + (long)y * NAT_CH / 8); }

/* A rectangle in logical pixels: black, lit, or a half-tone pattern of native pixels for the middle colours. */
static void nat_fill(short x, short y, short w, short h, unsigned char color)
{
    short left = nat_x(x), right = nat_x((short)(x + w)), top = nat_y(y), bottom = nat_y((short)(y + h)), i, j, n;
    unsigned long pattern;
    color &= 15;
    if (left < 0) left = 0;
    if (right > NAT_W) right = NAT_W;
    for (j = top; j < bottom; ++j) {
        /* dots and thin bars stay solid: a half-tone would lose them */
        pattern = color == 1 || color == 7 || color == 13 || (color && (w <= 3 || h <= 3)) ? 0xFFFFFFFFUL : color ? ((j & 1) ? 0xAAAAAAAAUL : 0x55555555UL) : 0UL;
        for (i = (short)(left & ~15); i < right; i += 16) {
            unsigned long mask = 0xFFFF0000UL;
            if (i < left) mask &= 0xFFFFFFFFUL >> (left - i);
            n = (short)(right - i);
            if (n < 16) mask &= 0xFFFFFFFFUL << (32 - n);
            nat_bits(nat_screen, i, j, pattern, mask);
        }
    }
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

/* A line between two logical pixels; two native pixels wide on the Hercules, whose pixels are narrow. */
static void nat_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short x = nat_x(x1), y = nat_y(y1), ex = nat_x(x2), ey = nat_y(y2);
    short dx = (short)(ex > x ? ex - x : x - ex), dy = (short)(ey > y ? y - ey : ey - y);
    short sx = (short)(x < ex ? 1 : -1), sy = (short)(y < ey ? 1 : -1), error = (short)(dx + dy), twice;
    unsigned char lit = (unsigned char)((color & 15) != 0);
    nat_touch((short)(y < ey ? y : ey), (short)((y < ey ? ey : y) + 1));
    for (;;) {
        nat_plot(x, y, lit);
#if NAT_CW == 22
        nat_plot((short)(x + 1), y, lit);
#endif
        if (x == ex && y == ey) break;
        twice = (short)(2 * error);
        if (twice >= dy) { error = (short)(error + dy); x = (short)(x + sx); }
        if (twice <= dx) { error = (short)(error + dx); y = (short)(y + sy); }
    }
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
    short y, x, left, top = (short)(NAT_OY + row * NAT_CH);
    unsigned char code, bit;
    unsigned long wide;
    if (row >= 24) return;
    for (; *text && col < 32; ++text, ++col) {
        code = (unsigned char)*text;
        if (code < 32 || code > 126) code = '?';
        left = (short)(NAT_OX + col * NAT_CW);
        for (y = 0; y < NAT_CH; ++y) {
            wide = 0;
            if ((color & 15) && y > 0 && y < NAT_CH - 1) /* a blank line above and below, so rows of text never touch */
                for (x = 0, bit = 0; x < 8; ++x, bit = (unsigned char)(bit + 2))
                    if (NAT_GLYPH(code, (y - 1) * 8 / (NAT_CH - 2), x)) wide |= 0xC0000000UL >> bit;
            nat_bits(nat_screen, left, (short)(top + y), wide >> ((NAT_CW - 16) / 2), 0xFFFFFFFFUL << (32 - NAT_CW));
        }
    }
    nat_touch(top, (short)(top + NAT_CH));
}

static void nat_register(unsigned char id, const unsigned char *bits, const unsigned char *mask, unsigned char row_bytes,
                         unsigned char cells_wide, unsigned char cells_high)
{
    unsigned char x, y;
    unsigned at;
    for (y = 0; y < cells_high; ++y)
        for (x = 0; x < cells_wide; ++x) {
            unsigned char tile = (unsigned char)(id + y * cells_wide + x);
            at = (unsigned)y * NAT_CH * row_bytes;
            nat_picture[tile] = bits + at;
            nat_mask[tile] = mask ? mask + at : 0;
            nat_picture_bytes[tile] = row_bytes;
            nat_picture_bit[tile] = (unsigned char)(x * NAT_CW);
        }
}

/* NAT_CW bits from column `bit` of a picture row, left aligned in 32 bits. */
static unsigned long nat_load(const unsigned char *row, unsigned char row_bytes, unsigned char bit)
{
    unsigned char byte = (unsigned char)(bit >> 3), i;
    unsigned long value = 0;
    for (i = 0; i < 4; ++i) value = (value << 8) | (byte + i < row_bytes ? row[byte + i] : 0);
    return (value << (bit & 7)) & (0xFFFFFFFFUL << (32 - NAT_CW));
}

/* One cell of the picture of `id` at native (left, top). `opaque` paints the whole cell (background tiles). */
static void nat_cell(unsigned char NAT_FAR *buffer, short left, short top, unsigned char id, unsigned char opaque)
{
    const unsigned char *source = nat_picture[id], *mask = nat_mask[id];
    unsigned long full = 0xFFFFFFFFUL << (32 - NAT_CW);
    short y;
    for (y = 0; y < NAT_CH; ++y) {
        unsigned offset = (unsigned)y * nat_picture_bytes[id];
        unsigned long value = source ? nat_load(source + offset, nat_picture_bytes[id], nat_picture_bit[id]) : 0;
        unsigned long cover = opaque ? full : !source ? 0 :
                              mask ? nat_load(mask + offset, nat_picture_bytes[id], nat_picture_bit[id]) : full;
        nat_bits(buffer, left, (short)(top + y), value, cover);
    }
}

/* Opaque: what the picture leaves transparent is black. */
static void nat_tile(unsigned char col, unsigned char row, unsigned char id)
{
    short top;
    if (col >= 32 || row >= 24) return;
#ifdef RETRO_HOST_MONO
    if (!nat_picture[id]) ++nat_missing;
#endif
    top = (short)(NAT_OY + row * NAT_CH);
    nat_cell(nat_screen, (short)(NAT_OX + col * NAT_CW), top, id, 1);
    nat_touch(top, (short)(top + NAT_CH));
}

static void nat_sprite(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    nat_sprites[slot].x = x;
    nat_sprites[slot].y = y;
    nat_sprites[slot].id = id;
    nat_sprites[slot].w = (unsigned char)(w < 1 ? 1 : w > 4 ? 4 : w);
    nat_sprites[slot].h = (unsigned char)(h < 1 ? 1 : h > 4 ? 4 : h);
}

static void nat_start(unsigned char NAT_FAR *screen, unsigned char NAT_FAR *out)
{
    unsigned char slot;
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot) nat_sprites[slot].id = 255;
    nat_screen = screen;
    nat_out = out;
    nat_clear(0);
}

/* The mouse pointer: an arrow with a black edge, 12 rows. */
static void nat_draw_pointer(short x, short y)
{
    static const unsigned short lit[12] = { 0x0000, 0x4000, 0x6000, 0x7000, 0x7800, 0x7C00, 0x7E00, 0x7C00, 0x6C00, 0x0600, 0x0600, 0x0000 };
    static const unsigned short cover[12] = { 0xC000, 0xE000, 0xF000, 0xF800, 0xFC00, 0xFE00, 0xFF00, 0xFF00, 0xFE00, 0xEF00, 0x0F00, 0x0F00 };
    unsigned char row;
    for (row = 0; row < 12; ++row)
        nat_bits(nat_out, x, (short)(y + row), (unsigned long)lit[row] << 16, (unsigned long)cover[row] << 16);
}

/* Builds the visible image of the rows that changed: the background, then the sprites, then the pointer. */
static void nat_compose(void)
{
    short top = nat_top, bottom = nat_bottom, sprite_top = NAT_H, sprite_bottom = 0, y0, y1;
    unsigned char slot, tx, ty;
    unsigned at, end;
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot) {
        const NatSprite *s = &nat_sprites[slot];
        if (s->id == 255) continue;
        y0 = nat_y(s->y);
        y1 = (short)(y0 + s->h * NAT_CH);
        if (y0 < sprite_top) sprite_top = y0;
        if (y1 > sprite_bottom) sprite_bottom = y1;
    }
    if (nat_pointer_x >= 0) {
        if (nat_pointer_y < sprite_top) sprite_top = nat_pointer_y;
        if (nat_pointer_y + 12 > sprite_bottom) sprite_bottom = (short)(nat_pointer_y + 12);
    }
    if (nat_old_top < top) top = nat_old_top;
    if (nat_old_bottom > bottom) bottom = nat_old_bottom;
    if (sprite_top < top) top = sprite_top;
    if (sprite_bottom > bottom) bottom = sprite_bottom;
    if (top < 0) top = 0;
    if (bottom > NAT_H) bottom = NAT_H;
    nat_old_top = sprite_top;
    nat_old_bottom = sprite_bottom;
    nat_top = NAT_H;
    nat_bottom = 0;
    nat_show_top = top;
    nat_show_bottom = bottom > top ? bottom : top;
    if (bottom <= top) return;
    end = (unsigned)bottom * NAT_STRIDE_BYTES;
    for (at = (unsigned)top * NAT_STRIDE_BYTES; at < end; ++at) nat_out[at] = nat_screen[at];
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot) {
        const NatSprite *s = &nat_sprites[slot];
        if (s->id == 255) continue;
        for (ty = 0; ty < s->h; ++ty)
            for (tx = 0; tx < s->w; ++tx) {
                unsigned tile = (unsigned)s->id + (unsigned)ty * s->w + tx;
                if (tile > 255u) continue;
#ifdef RETRO_HOST_MONO
                if (!nat_picture[tile]) ++nat_missing;
#endif
                nat_cell(nat_out, (short)(nat_x(s->x) + tx * NAT_CW), (short)(nat_y(s->y) + ty * NAT_CH), (unsigned char)tile, 0);
            }
    }
    if (nat_pointer_x >= 0) nat_draw_pointer(nat_pointer_x, nat_pointer_y);
}

#endif
