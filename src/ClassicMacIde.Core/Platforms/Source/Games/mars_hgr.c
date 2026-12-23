/* IIe HGR tactical display. Each tile lands on one native seven-dot byte. */
#include <apple2enh.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "mars_art_count.h"
#if defined(RETRO_A2_LCX)
#pragma rodata-name(push, "LCX")
#endif
#include "retro_hgr_font.h"
#if defined(RETRO_A2_LCX)
#pragma rodata-name(pop)
#endif
#include "retro_lcx.h"

#define SW(a) (*(volatile unsigned char *)(a))
#define HGR ((unsigned char *)0x2000)
#define LEFT 4
#define KEYBOARD SW(0xC000)

#pragma bss-name(push, "LOWBSS")
static unsigned char tiles[MARS_ART_COUNT][8];
static unsigned int lines[192];
#pragma bss-name(pop)
static unsigned char cursor_x, cursor_y, cursor_active;
extern unsigned char _MAIN_START__;

int retro_gfx_open(const char *title)
{
    unsigned char y;
    (void)title;
    if ((unsigned int)&_MAIN_START__ < 0x4000u) return -1;
#ifdef RETRO_A2_LCX
    if (lcx_load()) return -1;
#endif
    for (y = 0; y < 192; ++y)
        lines[y] = ((unsigned int)(y & 7) << 10) | ((unsigned int)((y >> 3) & 7) << 7) | ((y >> 6) * 40);
    SW(0xC000) = 0; /* 80STORE off, page 1 always refers to main memory. */
    SW(0xC00C) = 0;
    SW(0xC052) = SW(0xC054) = SW(0xC057) = 0;
    retro_gfx_clear(0);
    SW(0xC050) = 0;
    return 0;
}

void retro_gfx_close(void)
{
    SW(0xC051) = 0;
}
void retro_gfx_clear(unsigned char color)
{
    memset(HGR, color ? 0x7F : 0, 0x2000);
    cursor_active = 0;
}
void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char y, x, pen, artifact, row;
    for (y = 0; y < 8; ++y) {
        row = 0;
        for (x = 0; x < 7; ++x) {
            pen = pixels[y * 8 + x];
            artifact = (unsigned char)((x + y) & 1);
            if (pen == 8 || pen == 9) {
                row |= 0x80;
                if (artifact) row |= 1U << x;
            } else if (pen != 0 && pen < 16 && (pen != 2 || !artifact)) {
                if (pen == 3 || pen == 6) {
                    row |= 0x80;
                    if (!artifact) row |= 1U << x;
                } else row |= 1U << x;
            }
        }
        tiles[id][y] = row;
    }
}
void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    unsigned int at = lines[row * 8] + col + LEFT;
    unsigned char y;
    for (y = 0; y < 8; ++y) {
        HGR[at] = tiles[id][y];
        at += 1024;
    }
}
void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned int at = lines[row * 8] + col + LEFT, pos;
    unsigned char c, i;
    const unsigned char *glyph;
    (void)color;
    while (*text && col++ < 32) {
        c = (unsigned char)*text++;
        if (c >= 'a' && c <= 'z') c -= 32;
        if (c < 32 || c > 95) c = '?';
        glyph = font + (unsigned int)(c - 32) * 8;
        pos = at++;
        for (i = 0; i < 8; ++i) {
            HGR[pos] = glyph[i] & 127;
            pos += 1024;
        }
    }
}
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short dx, dy, right = x + w, bottom = y + h;
    unsigned char bit, shift;
    unsigned int at;
    for (dy = y; dy < bottom && dy < 192; ++dy)
        for (dx = x; dx < right && dx < 256; ++dx) {
            shift = (unsigned char)(dx & 7);
            if (shift == 7) shift = 6;
            bit = (unsigned char)(1 << shift);
            at = lines[dy] + (dx >> 3) + LEFT;
            if (color) HGR[at] |= bit;
            else HGR[at] &= (unsigned char)~bit;
        }
}
void retro_gfx_line(short x, short y, short x2, short y2, unsigned char color)
{
    retro_gfx_fill(x, y, x2 - x + 1, y2 - y + 1, color);
}
void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill(x + w - 1, y, 1, h, color);
}
static void invert_cursor(void)
{
    unsigned int at = lines[cursor_y] + cursor_x + LEFT;
    unsigned char y;
    for (y = 0; y < 8; ++y) {
        HGR[at] ^= y == 0 || y == 7 ? 0x7F : 0x41;
        at += 1024;
    }
}
void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    if (slot) return;
    if (cursor_active) invert_cursor();
    cursor_active = id != 255;
    if (cursor_active) {
        cursor_x = (unsigned char)(x >> 3);
        cursor_y = (unsigned char)y;
        invert_cursor();
    }
}
void retro_gfx_present(void)
{
    while (!(SW(0xC019) & 128)) {}
    while (SW(0xC019) & 128) {}
}
int retro_gfx_input_key(void)
{
    unsigned char key = KEYBOARD;
    if (!(key & 128)) return 0;
    SW(0xC010) = 0;
    key &= 127;
    switch (key) {
    case 11: return 272;
    case 10: return 273;
    case 8: return 274;
    case 21: return 275;
    default: return key;
    }
}
void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    unsigned char clicks, wait;
    if (!voice || !note) return;
    for (clicks = 0; clicks < 16; ++clicks) {
        wait = noise ? (clicks * 13 + note) & 31 : (unsigned char)(112 - note);
        SW(0xC030) = 0;
        while (wait--) {}
    }
}
