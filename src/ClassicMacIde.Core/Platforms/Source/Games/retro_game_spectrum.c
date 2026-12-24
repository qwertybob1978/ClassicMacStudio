/* Text backend of retro_game.h for the ZX Spectrum (Z88DK). The 40 x 16 grid needs narrower cells than the 32-column
 * ROM screen: each cell is 6 x 8 pixels (the middle six pixels of the ROM character set, whose outer columns are
 * blank), so 40 columns are 240 pixels. Tiles and sprites keep the middle six pixels of their rows. */
#include <stdlib.h>
#include <string.h>
#include <intrinsic.h>
#include <sound.h>
#include "retro_game.h"

#define SCREEN ((unsigned char *)16384u)
#define ATTRS ((unsigned char *)22528u)
#define ROM_FONT ((const unsigned char *)0x3D00u)
#define LEFT 8
#define TOP 32

/* The byte of pixel line y at a column. The whole address is computed as a number: sccz80 scales a column added to the
 * pointer a function returns. */
static unsigned char *screen_at(unsigned char y, unsigned char column)
{
    return (unsigned char *)(16384u + (((unsigned)(y & 0xC0) << 5) | ((unsigned)(y & 7) << 8) | ((y & 0x38) << 2)) + column);
}

/* Writes six pixels (bits 5..0 of value) at the cell; keep selects the pixels of the screen that stay. */
static void six(unsigned char x, unsigned char y, const unsigned char rows[8], int transparent)
{
    unsigned char line, shift, *p;
    unsigned int px, bits, cell;
    if (x >= 40 || y >= 16) return;
    px = LEFT + x * 6u;
    shift = (unsigned char)(px & 7);
    for (line = 0; line < 8; ++line) {
        p = screen_at((unsigned char)(TOP + y * 8 + line), (unsigned char)(px >> 3));
        cell = (unsigned int)((rows[line] >> 1) & 0x3F);
        bits = (cell << 10) >> shift;
        if (!transparent) {
            unsigned int area = 0xFC00u >> shift;
            p[0] &= (unsigned char)~(area >> 8);
            if (area & 0xFF) p[1] &= (unsigned char)~area;
        }
        p[0] |= (unsigned char)(bits >> 8);
        if (bits & 0xFF) p[1] |= (unsigned char)bits;
    }
}

void retro_clear(void)
{
    memset(SCREEN, 0, 6144);
    memset(ATTRS, 0x47, 768);
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    unsigned char glyph;
    while (*text && x < 40) {
        glyph = (unsigned char)*text++;
        if (glyph < 32 || glyph > 126) glyph = '?';
        six(x++, y, ROM_FONT + (unsigned)(glyph - 32) * 8, 0);
    }
}

void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)fallback;
    six(x, y, rows, 0);
}

void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)fallback;
    six(x, y, rows, 1);
}

int retro_open(const char *title)
{
    (void)title;
    outp(254, 0);
    retro_clear();
    return 1;
}

void retro_close(void)
{
    memset(SCREEN, 0, 6144);
    memset(ATTRS, 0x38, 768);
    outp(254, 7);
}

void retro_wait_frame(void)
{
    intrinsic_halt();
}

void retro_beep(void)
{
    bit_beep(40, 400);
}

static const unsigned int key_ports[8] = {0xFEFEu, 0xFDFEu, 0xFBFEu, 0xF7FEu, 0xEFFEu, 0xDFFEu, 0xBFFEu, 0x7FFEu};
static const char key_chars[8][5] = {
    {0, 'z', 'x', 'c', 'v'}, {'a', 's', 'd', 'f', 'g'}, {'q', 'w', 'e', 'r', 't'}, {'1', '2', '3', '4', '5'},
    {'0', '9', '8', '7', '6'}, {'p', 'o', 'i', 'u', 'y'}, {'\r', 'l', 'k', 'j', 'h'}, {' ', 0, 'm', 'n', 'b'}
};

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
                if (c == '5') return 'a';
                if (c == '6') return 's';
                if (c == '7') return 'w';
                if (c == '8') return 'd';
                if (c == ' ') return 'q';
            }
            return c;
        }
    }
    stick = (unsigned char)inp(31);
    if (!(stick & 0xE0)) {
        if (stick & 16) return ' ';
        if (stick & 8) return 'w';
        if (stick & 4) return 's';
        if (stick & 2) return 'a';
        if (stick & 1) return 'd';
    }
    return 0;
}

/* One event per press, then repeating while the key is held. */
int retro_poll_key(void)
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
        wait = 15;
        return key;
    }
    if (wait) {
        --wait;
        return 0;
    }
    wait = 4;
    return key;
}
