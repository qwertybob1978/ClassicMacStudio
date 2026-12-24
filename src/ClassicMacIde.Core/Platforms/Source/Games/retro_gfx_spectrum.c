/* ZX Spectrum backend of retro_gfx.h (Z88DK, +zx). The logical screen is the machine's own 256 x 192: 32 x 24 cells,
 * drawn straight into the display file with no scaling.
 *
 * Colour: a Spectrum cell has one ink and one paper. An 8 x 8 tile keeps its two most used colours (black is the paper
 * when the tile has any), other colours join the ink; a sprite takes its own ink and keeps the paper below it, so a
 * sprite crossing a wall may recolour that cell while it is there.
 *
 * Sprites are software sprites: the cells below are saved, then restored before the next frame is drawn. Background
 * drawing lifts the sprites only when it touches one.
 *
 * Sound: the 48K beeper cannot play in the background (effects hold the program for a frame per call, no tune);
 * with RETRO_SPEC_128 (the 128K build) the AY chip plays the tune and the effects.
 *
 * Keys: the keyboard matrix is read directly; CAPS SHIFT + 5 6 7 8 are the cursor keys and a Kempston joystick works
 * as W A S D and Space. */
#include <stdlib.h>
#include <string.h>
#include <intrinsic.h>
#include <sound.h>
#include "retro_gfx.h"
#include "retro_game.h"

#ifndef RETRO_SPEC_MAX_TILES
#define RETRO_SPEC_MAX_TILES 128
#endif
#ifndef SAVE_POOL
#define SAVE_POOL 576
#endif

#define SCREEN ((unsigned char *)16384u)
#define ATTRS ((unsigned char *)22528u)
#define ROM_FONT ((const unsigned char *)0x3D00u)
#define BRIGHT 64
#define BLANK_ATTR 0x47 /* bright white on black */

typedef struct {
    unsigned char bits[8], mask[8], attr, ink;
} SpecTile;

typedef struct {
    short x, y;
    unsigned char id, w, h;
} SpecSprite;

/* A drawn sprite: the cells it covers and where their old contents are. */
typedef struct {
    unsigned char col, row, cols, rows;
    unsigned short at;
} SpecSaved;

static SpecTile tiles[RETRO_SPEC_MAX_TILES];
static SpecSprite wanted[RETRO_GFX_MAX_SPRITES];
static SpecSaved saved[RETRO_GFX_MAX_SPRITES];
static unsigned char save_pool[SAVE_POOL];
static unsigned char saved_count, sprites_dirty;
static unsigned short pool_used;

/* Logical colour -> Spectrum colour (GRB bits) plus the bright bit. */
static const unsigned char colour_map[16] = {
    0, 7 | BRIGHT, 2 | BRIGHT, 5 | BRIGHT, 3 | BRIGHT, 4, 1 | BRIGHT, 6 | BRIGHT,
    6, 2, 3 | BRIGHT, 1, 7, 4 | BRIGHT, 5, 7
};

/* The byte of pixel line y at a column. The whole address is computed as a number: sccz80 scales a column added to the
 * pointer a function returns. */
static unsigned char *screen_at(unsigned char y, unsigned char column)
{
    return (unsigned char *)(16384u + (((unsigned)(y & 0xC0) << 5) | ((unsigned)(y & 7) << 8) | ((y & 0x38) << 2)) + column);
}

/* ---- software sprites ---- */

/* Restores the cells under every drawn sprite, last drawn first. */
static void lift_sprites(void)
{
    unsigned char c, r, line, *p, *a;
    const unsigned char *from;
    SpecSaved *s;
    while (saved_count) {
        s = &saved[--saved_count];
        from = save_pool + s->at;
        for (r = 0; r < s->rows; ++r) {
            a = ATTRS + (unsigned)(s->row + r) * 32 + s->col;
            memcpy(a, from, s->cols);
            from += s->cols;
            for (line = 0; line < 8; ++line) {
                p = screen_at((unsigned char)((s->row + r) * 8 + line), s->col);
                for (c = 0; c < s->cols; ++c) p[c] = *from++;
            }
        }
    }
    pool_used = 0;
    sprites_dirty = 1;
}

/* Lifts the sprites when a change of the cells col0..col1 x row0..row1 would be undone by their restore. */
static void touch_cells(unsigned char col0, unsigned char row0, unsigned char col1, unsigned char row1)
{
    unsigned char i;
    for (i = 0; i < saved_count; ++i)
        if (col0 < saved[i].col + saved[i].cols && col1 >= saved[i].col &&
            row0 < saved[i].row + saved[i].rows && row1 >= saved[i].row) {
            lift_sprites();
            return;
        }
}

static void draw_sprite(const SpecSprite *sprite)
{
    short x0 = sprite->x, y0 = sprite->y, x1 = sprite->x + sprite->w * 8 - 1, y1 = sprite->y + sprite->h * 8 - 1, px, py;
    unsigned char col0, row0, cols, rows, r, c, line, tx, ty, shift, ink, *p, *a, *to;
    const SpecTile *tile;
    unsigned short size;
    if (x1 < 0 || y1 < 0 || x0 > 255 || y0 > 191) return;
    col0 = (unsigned char)((x0 < 0 ? 0 : x0) >> 3);
    row0 = (unsigned char)((y0 < 0 ? 0 : y0) >> 3);
    cols = (unsigned char)(((x1 > 255 ? 255 : x1) >> 3) - col0 + 1);
    rows = (unsigned char)(((y1 > 191 ? 191 : y1) >> 3) - row0 + 1);
    size = (unsigned short)(rows * cols * 9);
    if (pool_used + size > SAVE_POOL) return;
    saved[saved_count].col = col0;
    saved[saved_count].row = row0;
    saved[saved_count].cols = cols;
    saved[saved_count].rows = rows;
    saved[saved_count].at = pool_used;
    ++saved_count;
    to = save_pool + pool_used;
    pool_used += size;
    for (r = 0; r < rows; ++r) {
        a = ATTRS + (unsigned)(row0 + r) * 32 + col0;
        memcpy(to, a, cols);
        to += cols;
        for (line = 0; line < 8; ++line) {
            p = screen_at((unsigned char)((row0 + r) * 8 + line), col0);
            for (c = 0; c < cols; ++c) *to++ = p[c];
        }
    }
    shift = (unsigned char)(x0 & 7);
    for (ty = 0; ty < sprite->h; ++ty)
        for (tx = 0; tx < sprite->w; ++tx) {
            if (sprite->id + ty * sprite->w + tx >= RETRO_SPEC_MAX_TILES) continue;
            tile = &tiles[sprite->id + ty * sprite->w + tx];
            px = x0 + tx * 8;
            ink = tile->ink;
            for (line = 0; line < 8; ++line) {
                unsigned char bits = tile->bits[line], mask = tile->mask[line];
                short column = (px - shift) / 8; /* px - shift is a multiple of 8 */
                py = y0 + ty * 8 + line;
                if (py < 0 || py > 191 || !mask) continue;
                p = screen_at((unsigned char)py, 0);
                a = ATTRS + (unsigned)(py >> 3) * 32;
                if (column >= 0 && column < 32 && (unsigned char)(mask >> shift)) {
                    p[column] = (unsigned char)((p[column] & ~(mask >> shift)) | (bits >> shift));
                    if ((bits >> shift) && ((a[column] >> 3) & 7) != (ink & 7))
                        a[column] = (unsigned char)((a[column] & 0x38) | ink);
                }
                ++column;
                if (shift && column >= 0 && column < 32 && (unsigned char)(mask << (8 - shift))) {
                    unsigned char m = (unsigned char)(mask << (8 - shift)), b = (unsigned char)(bits << (8 - shift));
                    p[column] = (unsigned char)((p[column] & ~m) | b);
                    if (b && ((a[column] >> 3) & 7) != (ink & 7))
                        a[column] = (unsigned char)((a[column] & 0x38) | ink);
                }
            }
        }
}

/* ---- drawing ---- */

int retro_gfx_open(const char *title)
{
    (void)title;
    memset(wanted, 0, sizeof wanted);
    {
        unsigned char i;
        for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) wanted[i].id = 255;
    }
    outp(254, 0);
    retro_gfx_clear(RETRO_BLACK);
    return 0;
}

void retro_gfx_close(void)
{
    saved_count = 0;
    pool_used = 0;
    memset(SCREEN, 0, 6144);
    memset(ATTRS, 0x38, 768); /* back to black on white */
    outp(254, 7);
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 256;
    info->native_height = 192;
    info->colors = 15;
    info->scale = 1;
    info->hardware_sprites = 0;
    info->dithered = 0;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    static unsigned char count[16];
    unsigned char i, x, y, c, paper = 0, ink = 0, best = 0, b, m, clear = 0;
    SpecTile *tile;
    if (id >= RETRO_SPEC_MAX_TILES) return;
    tile = &tiles[id];
    memset(count, 0, sizeof count);
    for (i = 0; i < 64; ++i) {
        if (pixels[i] != RETRO_TRANSPARENT) ++count[pixels[i] & 15];
        else clear = 1;
    }
    /* A picture with transparent pixels is drawn over what is there, so all of its own colours are ink. */
    if (!count[0] && !clear)
        for (c = 1; c < 16; ++c)
            if (count[c] > best) { best = count[c]; paper = c; }
    best = 0;
    for (c = 1; c < 16; ++c)
        if (c != paper && count[c] > best) { best = count[c]; ink = c; }
    if (!best) ink = paper;
    tile->ink = (unsigned char)(colour_map[ink]);
    tile->attr = (unsigned char)((colour_map[ink] & (7 | BRIGHT)) | ((colour_map[paper] & 7) << 3));
    if (!best && !paper) tile->attr = BLANK_ATTR;
    for (y = 0; y < 8; ++y) {
        b = 0;
        m = 0;
        for (x = 0; x < 8; ++x) {
            c = pixels[y * 8 + x];
            if (c == RETRO_TRANSPARENT) continue;
            m |= (unsigned char)(0x80 >> x);
            if ((c & 15) != paper) b |= (unsigned char)(0x80 >> x);
        }
        tile->bits[y] = b;
        tile->mask[y] = m;
    }
}

void retro_gfx_clear(unsigned char color)
{
    unsigned char mapped = colour_map[color & 15];
    unsigned char i;
    saved_count = 0;
    pool_used = 0;
    sprites_dirty = 1;
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) wanted[i].id = 255;
    memset(SCREEN, 0, 6144);
    memset(ATTRS, (color & 15) ? ((mapped & (7 | BRIGHT)) | ((mapped & 7) << 3)) : BLANK_ATTR, 768);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    unsigned char line, *p;
    const SpecTile *tile;
    if (col >= 32 || row >= 24 || id >= RETRO_SPEC_MAX_TILES) return;
    touch_cells(col, row, col, row);
    tile = &tiles[id];
    p = screen_at((unsigned char)(row * 8), col);
    for (line = 0; line < 8; ++line, p += 256)
        *p = (unsigned char)((*p & ~tile->mask[line]) | tile->bits[line]);
    ATTRS[(unsigned)row * 32 + col] = tile->attr;
}

/* One pixel in the colour; black clears it. */
static void plot(short x, short y, unsigned char mapped)
{
    unsigned char *p, bit, *a;
    if (x < 0 || y < 0 || x > 255 || y > 191) return;
    p = screen_at((unsigned char)y, (unsigned char)(x >> 3));
    bit = (unsigned char)(0x80 >> (x & 7));
    if (mapped) {
        *p |= bit;
        a = ATTRS + (unsigned)(y >> 3) * 32 + (x >> 3);
        *a = (unsigned char)((*a & 0x38) | mapped);
    } else {
        *p &= (unsigned char)~bit;
    }
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    unsigned char mapped = colour_map[color & 15], col, row, line, *p;
    short i, j, x1, y1;
    if (x < 0) { w += x; x = 0; }
    if (y < 0) { h += y; y = 0; }
    if (x + w > 256) w = 256 - x;
    if (y + h > 192) h = 192 - y;
    if (w <= 0 || h <= 0) return;
    x1 = x + w - 1;
    y1 = y + h - 1;
    touch_cells((unsigned char)(x >> 3), (unsigned char)(y >> 3), (unsigned char)(x1 >> 3), (unsigned char)(y1 >> 3));
    if (!((x | y | w | h) & 7)) {
        unsigned char attr = (color & 15) ? (unsigned char)((mapped & (7 | BRIGHT)) | ((mapped & 7) << 3)) : BLANK_ATTR;
        for (row = (unsigned char)(y >> 3); row <= (unsigned char)(y1 >> 3); ++row) {
            for (line = 0; line < 8; ++line) {
                p = screen_at((unsigned char)(row * 8 + line), (unsigned char)(x >> 3));
                memset(p, 0, w >> 3);
            }
            col = (unsigned char)(x >> 3);
            memset(ATTRS + (unsigned)row * 32 + col, attr, w >> 3);
        }
        return;
    }
    for (j = y; j <= y1; ++j)
        for (i = x; i <= x1; ++i) plot(i, j, mapped);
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
    short dx = x2 > x1 ? x2 - x1 : x1 - x2, dy = y2 > y1 ? y1 - y2 : y2 - y1;
    short sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
    short error = dx + dy, doubled;
    unsigned char mapped = colour_map[color & 15];
    lift_sprites();
    for (;;) {
        plot(x1, y1, mapped);
        if (x1 == x2 && y1 == y2) break;
        doubled = (short)(error + error);
        if (doubled >= dy) { error += dy; x1 += sx; }
        if (doubled <= dx) { error += dx; y1 += sy; }
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned char glyph, line, *p, attr = colour_map[color & 15];
    const unsigned char *from;
    if (row >= 24 || col >= 32 || !*text) return;
    touch_cells(col, row, 31, row);
    if (!attr) attr = 7;
    while (*text && col < 32) {
        glyph = (unsigned char)*text++;
        if (glyph < 32 || glyph > 126) glyph = '?';
        from = ROM_FONT + (unsigned)(glyph - 32) * 8;
        p = screen_at((unsigned char)(row * 8), col);
        for (line = 0; line < 8; ++line, p += 256) *p = from[line];
        ATTRS[(unsigned)row * 32 + col] = attr;
        ++col;
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    SpecSprite *s;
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
    unsigned char i;
    intrinsic_halt();
    if (!sprites_dirty) return;
    lift_sprites();
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i)
        if (wanted[i].id != 255) draw_sprite(&wanted[i]);
    sprites_dirty = 0;
}

/* ---- sound ---- */

#ifdef RETRO_SPEC_128
static void ay(unsigned char reg, unsigned char value)
{
    outp(0xFFFDu, reg);
    outp(0xBFFDu, value);
}
#endif

/* Frequencies of MIDI notes 60..71; other octaves by shifting. */
static const unsigned int octave4[12] = {262, 277, 294, 311, 330, 349, 370, 392, 415, 440, 466, 494};

static unsigned int frequency(unsigned char note)
{
    unsigned int f;
    signed char octave;
    if (note < 36) note = (unsigned char)(36 + note % 12);
    if (note > 107) note = (unsigned char)(96 + note % 12);
    f = octave4[note % 12];
    for (octave = (signed char)(note / 12) - 5; octave > 0; --octave) f <<= 1;
    for (; octave < 0; ++octave) f >>= 1;
    return f;
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    unsigned int f;
    voice &= 0x7F;
#ifdef RETRO_SPEC_128
    if (voice > 1) return;
    if (!note) {
        ay((unsigned char)(8 + voice), 0);
        return;
    }
    if (noise) {
        ay(6, (unsigned char)(note & 31));
        ay(7, voice ? 0x2E : 0x35); /* noise on this channel, tone on the other */
    } else {
        ay(7, 0x38);
    }
    f = (unsigned int)(110837UL / frequency(note));
    ay((unsigned char)(2 * voice), (unsigned char)f);
    ay((unsigned char)(2 * voice + 1), (unsigned char)(f >> 8));
    ay((unsigned char)(8 + voice), voice ? 12 : 9);
#else
    (void)noise;
    (void)voice;
    if (!note) return;
    f = frequency(note);
    bit_beep((int)(f / 50), (int)(437500UL / f) - 30);
#endif
}

void retro_gfx_beep(void)
{
    bit_beep(40, 400);
}

/* ---- keyboard ---- */

static const unsigned int key_ports[8] = {0xFEFEu, 0xFDFEu, 0xFBFEu, 0xF7FEu, 0xEFFEu, 0xDFFEu, 0xBFFEu, 0x7FFEu};
static const char key_chars[8][5] = {
    {0, 'z', 'x', 'c', 'v'}, {'a', 's', 'd', 'f', 'g'}, {'q', 'w', 'e', 'r', 't'}, {'1', '2', '3', '4', '5'},
    {'0', '9', '8', '7', '6'}, {'p', 'o', 'i', 'u', 'y'}, {'\r', 'l', 'k', 'j', 'h'}, {' ', 0, 'm', 'n', 'b'}
};

/* The key held now: a character, 272..275 for the cursor keys, 27 for BREAK (CAPS SHIFT + SPACE), 0 for none. */
static int held_key(void)
{
    unsigned char row, bit, bits, shifted = (unsigned char)(!(inp(0xFEFEu) & 1)), stick;
    for (row = 0; row < 8; ++row) {
        bits = (unsigned char)(~inp(key_ports[row]) & 31);
        for (bit = 0; bits; ++bit, bits >>= 1) {
            char c;
            if (!(bits & 1)) continue;
            c = key_chars[row][bit];
            if (!c) continue;
            if (shifted) {
                if (c == '5') return 274;
                if (c == '6') return 273;
                if (c == '7') return 272;
                if (c == '8') return 275;
                if (c == ' ') return 27;
            }
            return c;
        }
    }
    stick = (unsigned char)inp(31);
    if (!(stick & 0xE0)) {
        if (stick & 16) return ' ';
        if (stick & 8) return 272;
        if (stick & 4) return 273;
        if (stick & 2) return 274;
        if (stick & 1) return 275;
    }
    return 0;
}

/* One event per press, then repeating while the key is held. */
int retro_gfx_input_key(void)
{
    static int last;
    static unsigned char wait;
    int key = held_key();
    if (!key) {
        last = 0;
        return 0;
    }
    if (key != last) {
        last = key;
        wait = 12;
        return key;
    }
    if (wait) {
        --wait;
        return 0;
    }
    wait = 2;
    return key;
}

int retro_gfx_poll_key(void)
{
    int key = retro_gfx_input_key();
    if (key == 272) return 'w';
    if (key == 273) return 's';
    if (key == 274) return 'a';
    if (key == 275) return 'd';
    if (key == 27) return 'q';
    return key;
}
