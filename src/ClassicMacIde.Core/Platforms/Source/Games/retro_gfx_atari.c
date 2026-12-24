/* Atari 8-bit backend of retro_gfx.h (cc65, atari target). ANTIC mode E with the narrow playfield: 128 x 192 pixels in
 * 4 colours, the machine's own colour graphics mode (Graphics 15). The 32 x 24 tile screen fills it exactly: an 8 x 8
 * tile is 4 wide pixels (twice as wide as high) by 8 lines, so one byte per tile line.
 *
 * Colours: black, orange, teal and white; the 16 logical colours map to these, the in-between ones as alternating lines.
 * Sprites are software sprites (the bytes below are saved and restored). Text uses a built-in 3 x 5 font (capitals).
 *
 * Memory: the screen is at $A000 and the display list at $B800, so the build reserves $1C20 bytes below $BC20
 * (__RESERVED_MEMORY__) and BASIC must be off.
 *
 * Sound: two POKEY channels (tune and effects). Keys: the keyboard (cursor keys with CTRL) and joystick 1 as W A S D
 * and Space. */
#include <conio.h>
#include <string.h>
#include "retro_gfx.h"
#include "retro_game.h"

#ifndef RETRO_ATARI_MAX_TILES
#define RETRO_ATARI_MAX_TILES 128
#endif
#ifndef SAVE_POOL
#define SAVE_POOL 320
#endif

#define BYTE(address) (*(volatile unsigned char *)(address))
#define SCREEN ((unsigned char *)0xA000)
#define DLIST ((unsigned char *)0xB800)

typedef struct {
    unsigned char bits[8], mask[8];
} AtariTile;

typedef struct {
    short x, y;
    unsigned char id, w, h;
} AtariSprite;

typedef struct {
    unsigned char col, cols, y, lines;
    unsigned short at;
} AtariSaved;

static AtariTile tiles[RETRO_ATARI_MAX_TILES];
static AtariSprite wanted[RETRO_GFX_MAX_SPRITES];
static AtariSaved saved[RETRO_GFX_MAX_SPRITES];
static unsigned char save_pool[SAVE_POOL];
static unsigned char saved_count, sprites_dirty;
static unsigned short pool_used;
static unsigned char *lines[192];
static unsigned char old_dmactl, old_colors[5];
static unsigned short old_dlist;

/* Logical colour -> pixel value (0..3) on even and on odd lines, repeated in all four pixels of a byte. */
static const unsigned char even_fill[16] = {
    0x00, 0xFF, 0x55, 0xAA, 0x55, 0xAA, 0xAA, 0x55, 0x55, 0x55, 0x55, 0x00, 0xFF, 0xAA, 0xAA, 0xFF
};
static const unsigned char odd_fill[16] = {
    0x00, 0xFF, 0x55, 0xFF, 0xAA, 0xAA, 0x00, 0xFF, 0x55, 0x00, 0xFF, 0xAA, 0x00, 0xFF, 0xAA, 0xFF
};
/* Which of two logical colours wins when a wide pixel covers both. */
static const unsigned char weight[16] = {0, 15, 9, 11, 7, 8, 4, 14, 10, 3, 12, 1, 5, 13, 6, 2};
static const unsigned char pixel_mask[4] = {0xC0, 0x30, 0x0C, 0x03};

/* ---- software sprites ---- */

static void lift_sprites(void)
{
    unsigned char line, c;
    unsigned char *p;
    const unsigned char *from;
    AtariSaved *s;
    while (saved_count) {
        s = &saved[--saved_count];
        from = save_pool + s->at;
        for (line = 0; line < s->lines; ++line) {
            p = lines[s->y + line] + s->col;
            for (c = 0; c < s->cols; ++c) p[c] = *from++;
        }
    }
    pool_used = 0;
    sprites_dirty = 1;
}

/* Lifts the sprites when a change of the columns col0..col1, lines y0..y1 would be undone by their restore. */
static void touch(unsigned char col0, unsigned char y0, unsigned char col1, unsigned char y1)
{
    unsigned char i;
    for (i = 0; i < saved_count; ++i)
        if (col0 < saved[i].col + saved[i].cols && col1 >= saved[i].col &&
            y0 < saved[i].y + saved[i].lines && y1 >= saved[i].y) {
            lift_sprites();
            return;
        }
}

static void draw_sprite(const AtariSprite *sprite)
{
    static short sx, x0, x1, y0, y1, column, py;
    static unsigned char col0, cols, rows, line, c, tx, ty, shift, m, b, id;
    static unsigned char *p, *to;
    static const AtariTile *tile;
    static AtariSaved *s;
    x0 = sprite->x >> 1; /* in wide pixels */
    x1 = x0 + sprite->w * 4 - 1;
    y0 = sprite->y;
    y1 = y0 + sprite->h * 8 - 1;
    if (x1 < 0 || y1 < 0 || x0 > 127 || y0 > 191) return;
    col0 = (unsigned char)((x0 < 0 ? 0 : x0) >> 2);
    cols = (unsigned char)(((x1 > 127 ? 127 : x1) >> 2) - col0 + 1);
    py = y0 < 0 ? 0 : y0;
    rows = (unsigned char)((y1 > 191 ? 191 : y1) - py + 1);
    if (pool_used + (unsigned short)cols * rows > SAVE_POOL) return;
    s = &saved[saved_count++];
    s->col = col0;
    s->cols = cols;
    s->y = (unsigned char)py;
    s->lines = rows;
    s->at = pool_used;
    to = save_pool + pool_used;
    pool_used += (unsigned short)cols * rows;
    for (line = 0; line < rows; ++line) {
        p = lines[s->y + line] + col0;
        for (c = 0; c < cols; ++c) *to++ = p[c];
    }
    shift = (unsigned char)((x0 & 3) << 1);
    for (ty = 0; ty < sprite->h; ++ty)
        for (tx = 0; tx < sprite->w; ++tx) {
            id = (unsigned char)(sprite->id + ty * sprite->w + tx);
            if (id >= RETRO_ATARI_MAX_TILES) continue;
            tile = &tiles[id];
            sx = x0 + tx * 4;
            column = sx >= 0 ? sx >> 2 : -((3 - sx) >> 2);
            for (line = 0; line < 8; ++line) {
                py = y0 + ty * 8 + line;
                if (py < 0 || py > 191 || !(m = tile->mask[line])) continue;
                b = tile->bits[line];
                p = lines[py];
                if (column >= 0 && column < 32) p[column] = (unsigned char)((p[column] & ~(m >> shift)) | (b >> shift));
                if (shift && column >= -1 && column < 31)
                    p[column + 1] = (unsigned char)((p[column + 1] & ~(m << (8 - shift))) | (b << (8 - shift)));
            }
        }
}

/* ---- drawing ---- */

int retro_gfx_open(const char *title)
{
    unsigned char i, *d = DLIST;
    unsigned short y;
    (void)title;
    for (y = 0; y < 192; ++y) lines[y] = SCREEN + y * 32;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) wanted[i].id = 255;
    memset(SCREEN, 0, 6144);
    *d++ = 0x70; *d++ = 0x70; *d++ = 0x70;
    *d++ = 0x4E; *d++ = 0x00; *d++ = 0xA0;
    for (i = 0; i < 127; ++i) *d++ = 0x0E;
    *d++ = 0x4E; *d++ = 0x00; *d++ = 0xB0; /* the second half starts on the next 4K page */
    for (i = 0; i < 63; ++i) *d++ = 0x0E;
    *d++ = 0x41; *d++ = 0x00; *d++ = 0xB8;
    old_dmactl = BYTE(0x22F);
    old_dlist = (unsigned short)(BYTE(0x230) | (BYTE(0x231) << 8));
    memcpy(old_colors, (const void *)0x2C4, 5);
    BYTE(0x14) = 0;
    while (!BYTE(0x14)) {}
    BYTE(0x22F) = 0x21; /* display list DMA, narrow playfield */
    BYTE(0x230) = 0x00;
    BYTE(0x231) = 0xB8;
    BYTE(0x2C4) = 0x28; /* 01: orange */
    BYTE(0x2C5) = 0x96; /* 10: blue-teal */
    BYTE(0x2C6) = 0x0E; /* 11: white */
    BYTE(0x2C8) = 0x00; /* background and border */
    BYTE(0xD208) = 0;
    BYTE(0xD20F) = 3;
    return 0;
}

void retro_gfx_close(void)
{
    unsigned char i;
    for (i = 0; i < 4; ++i) BYTE(0xD201 + 2 * i) = 0;
    BYTE(0x230) = (unsigned char)old_dlist;
    BYTE(0x231) = (unsigned char)(old_dlist >> 8);
    BYTE(0x22F) = old_dmactl;
    memcpy((void *)0x2C4, old_colors, 5);
    clrscr();
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 128;
    info->native_height = 192;
    info->colors = 4;
    info->scale = 1;
    info->hardware_sprites = 0;
    info->dithered = 1;
    info->pixel_aspect_x100 = 200;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char x, y, a, c, pick, m;
    AtariTile *tile;
    if (id >= RETRO_ATARI_MAX_TILES) return;
    tile = &tiles[id];
    for (y = 0; y < 8; ++y) {
        tile->bits[y] = 0;
        m = 0;
        for (x = 0; x < 4; ++x) {
            a = pixels[y * 8 + 2 * x];
            c = pixels[y * 8 + 2 * x + 1];
            if (a == RETRO_TRANSPARENT && c == RETRO_TRANSPARENT) continue;
            if (a == RETRO_TRANSPARENT) pick = c;
            else if (c == RETRO_TRANSPARENT) pick = a;
            else pick = weight[a & 15] >= weight[c & 15] ? a : c;
            m |= pixel_mask[x];
            tile->bits[y] |= (unsigned char)(((y & 1) ? odd_fill[pick & 15] : even_fill[pick & 15]) & pixel_mask[x]);
        }
        tile->mask[y] = m;
    }
}

void retro_gfx_clear(unsigned char color)
{
    unsigned char y, i;
    saved_count = 0;
    pool_used = 0;
    sprites_dirty = 1;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) wanted[i].id = 255;
    for (y = 0; y < 192; ++y) memset(lines[y], (y & 1) ? odd_fill[color & 15] : even_fill[color & 15], 32);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    unsigned char line, *p;
    const AtariTile *tile;
    if (col >= 32 || row >= 24 || id >= RETRO_ATARI_MAX_TILES) return;
    touch(col, (unsigned char)(row * 8), col, (unsigned char)(row * 8 + 7));
    tile = &tiles[id];
    p = lines[row * 8] + col;
    for (line = 0; line < 8; ++line, p += 32) *p = (unsigned char)((*p & ~tile->mask[line]) | tile->bits[line]);
}

/* Columns x0..x1 (wide pixels) of one line. */
static void span(unsigned char y, unsigned char x0, unsigned char x1, unsigned char value)
{
    unsigned char *p = lines[y];
    unsigned char first = x0 >> 2, last = x1 >> 2, lead, tail;
    lead = (unsigned char)(0xFF >> ((x0 & 3) << 1));
    tail = (unsigned char)(0xFF << ((3 - (x1 & 3)) << 1));
    if (first == last) {
        lead &= tail;
        p[first] = (unsigned char)((p[first] & ~lead) | (value & lead));
        return;
    }
    p[first] = (unsigned char)((p[first] & ~lead) | (value & lead));
    if (last > first + 1) memset(p + first + 1, value, last - first - 1);
    p[last] = (unsigned char)((p[last] & ~tail) | (value & tail));
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    unsigned char x0, x1, y0, y1;
    if (x < 0) { w += x; x = 0; }
    if (y < 0) { h += y; y = 0; }
    if (x + w > 256) w = 256 - x;
    if (y + h > 192) h = 192 - y;
    if (w <= 0 || h <= 0) return;
    x0 = (unsigned char)(x >> 1);
    x1 = (unsigned char)((x + w - 1) >> 1);
    y0 = (unsigned char)y;
    y1 = (unsigned char)(y + h - 1);
    touch(x0 >> 2, y0, x1 >> 2, y1);
    for (;;) {
        span(y0, x0, x1, (y0 & 1) ? odd_fill[color & 15] : even_fill[color & 15]);
        if (y0 == y1) break;
        ++y0;
    }
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill(x + w - 1, y, 1, h, color);
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short dx, dy, error, doubled;
    signed char sx, sy;
    unsigned char value = even_fill[color & 15], mask;
    lift_sprites();
    x1 >>= 1;
    x2 >>= 1;
    dx = x2 > x1 ? x2 - x1 : x1 - x2;
    dy = y2 > y1 ? y1 - y2 : y2 - y1;
    sx = x1 < x2 ? 1 : -1;
    sy = y1 < y2 ? 1 : -1;
    error = dx + dy;
    for (;;) {
        if (x1 >= 0 && y1 >= 0 && x1 < 128 && y1 < 192) {
            mask = pixel_mask[x1 & 3];
            lines[y1][x1 >> 2] = (unsigned char)((lines[y1][x1 >> 2] & ~mask) | (value & mask));
        }
        if (x1 == x2 && y1 == y2) break;
        doubled = error + error;
        if (doubled >= dy) { error += dy; x1 += sx; }
        if (doubled <= dx) { error += dx; y1 += sy; }
    }
}

/* ASCII 32..95, five rows of three pixels each (octal digit = row, top first). */
static const unsigned short font[64] = {
    000000, 022202, 055000, 057575, 036736, 041241, 025357, 022000, 012221, 042224, 005250, 002720, 000024, 000700, 000002, 011244,
    075557, 026227, 071747, 071717, 055711, 074717, 074757, 071111, 075757, 075717, 002020, 002024, 012421, 007070, 042124, 071202,
    025543, 025755, 065656, 034443, 065556, 074647, 074644, 034553, 055755, 072227, 011152, 056465, 044447, 057755, 065555, 025552,
    065644, 025563, 065655, 034216, 072222, 055557, 055552, 055775, 055255, 055222, 071247, 064446, 044211, 031113, 025000, 000007
};

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    static unsigned char glyph, line, bits, out, ink, *p;
    static unsigned short rows;
    static const unsigned char order[8] = {255, 0, 1, 1, 2, 3, 3, 4}; /* a blank line, then five rows on seven lines */
    if (row >= 24 || col >= 32 || !*text) return;
    touch(col, (unsigned char)(row * 8), 31, (unsigned char)(row * 8 + 7));
    /* Text is one solid colour: the line-dithered pairs of the fills make a 3 x 5 font hard to read. */
    ink = even_fill[color & 15];
    if (!ink) ink = odd_fill[color & 15];
    if (!ink) ink = 0x55;
    while (*text && col < 32) {
        glyph = (unsigned char)*text++;
#if '_' == 0x5F && 'a' == 0x61
        if (glyph >= 'a' && glyph <= 'z') glyph -= 32;
#endif
        if (glyph < 32 || glyph > 95) glyph = '?';
        rows = font[glyph - 32];
        p = lines[row * 8] + col;
        for (line = 0; line < 8; ++line, p += 32) {
            out = 0;
            if (order[line] != 255) {
                bits = (unsigned char)((rows >> (3 * (4 - order[line]))) & 7);
                if (bits & 4) out = 0xC0;
                if (bits & 2) out |= 0x30;
                if (bits & 1) out |= 0x0C;
            }
            *p = (unsigned char)(out & ink);
        }
        ++col;
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    AtariSprite *s;
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    s = &wanted[slot];
    if (s->x == x && s->y == y && s->id == id && s->w == w && s->h == h) return;
    s->x = x;
    s->y = y;
    s->id = id;
    s->w = w;
    s->h = h;
    sprites_dirty = 1;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

void retro_gfx_present(void)
{
    unsigned char i, frame = BYTE(0x14);
    while (BYTE(0x14) == frame) {}
    if (!sprites_dirty) return;
    lift_sprites();
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i)
        if (wanted[i].id != 255) draw_sprite(&wanted[i]);
    sprites_dirty = 0;
}

/* ---- sound ---- */

/* POKEY dividers of MIDI notes 48..59 at the 64 kHz base clock; higher octaves halve them. */
static const unsigned char divider[12] = {243, 230, 217, 204, 193, 182, 172, 163, 153, 145, 137, 129};

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    unsigned char octave, value;
    voice &= 0x7F;
    if (voice > 1) return;
    if (!note) {
        BYTE(0xD201 + 2 * voice) = 0;
        return;
    }
    while (note < 48) note += 12;
    value = divider[note % 12];
    for (octave = (unsigned char)(note / 12 - 4); octave; --octave) value >>= 1;
    BYTE(0xD200 + 2 * voice) = value;
    BYTE(0xD201 + 2 * voice) = noise ? 0x86 : voice ? 0xA8 : 0xA5;
}

void retro_gfx_beep(void)
{
    unsigned char frame;
    retro_gfx_tone(1, 72, 0);
    for (frame = 0; frame < 5; ++frame) {
        unsigned char now = BYTE(0x14);
        while (BYTE(0x14) == now) {}
    }
    retro_gfx_tone(1, 0, 0);
}

/* ---- input ---- */

int retro_gfx_input_key(void)
{
    static unsigned char last_stick, wait;
    unsigned char stick;
    if (kbhit()) {
        unsigned char key = (unsigned char)cgetc();
        switch (key) {
        case CH_CURS_UP: return 272;
        case CH_CURS_DOWN: return 273;
        case CH_CURS_LEFT: return 274;
        case CH_CURS_RIGHT: return 275;
        case CH_ENTER: return 13;
        default: return key;
        }
    }
    stick = (unsigned char)(~BYTE(0xD300) & 15);
    if (!BYTE(0xD010)) stick |= 16;
    if (!stick) {
        last_stick = 0;
        return 0;
    }
    if (stick == last_stick) {
        if (wait) {
            --wait;
            return 0;
        }
        wait = 2;
    } else {
        last_stick = stick;
        wait = 12;
    }
    if (stick & 16) return ' ';
    if (stick & 1) return 272;
    if (stick & 2) return 273;
    if (stick & 4) return 274;
    return 275;
}

int retro_gfx_poll_key(void)
{
    int key = retro_gfx_input_key();
    if (key == 272) return 'w';
    if (key == 273) return 's';
    if (key == 274) return 'a';
    if (key == 275) return 'd';
    return key;
}
