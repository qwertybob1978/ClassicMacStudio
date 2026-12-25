/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* ZX Spectrum (Z88DK): 32 x 24 cells drawn with the ROM character set straight into the screen. */
#include <stdlib.h>
#include <string.h>
#include <stdio.h>
#include <conio.h>
#include <sound.h>
#include "retro_console_hw.h"

#define SCREEN ((unsigned char *)16384u)
#define ATTRS ((unsigned char *)22528u)
#define ROM_FONT ((const unsigned char *)0x3D00u)
#define FRAMES (*(volatile unsigned int *)23672u)

static unsigned char attribute = 0x38; /* black ink on white paper, as BASIC starts */
static unsigned int started;
static int last_key;

/* The byte of character row `row`, pixel line `line`, column `column`. The whole address is computed as a number. */
static unsigned char *screen_at(unsigned char row, unsigned char line, unsigned char column)
{
    return (unsigned char *)(16384u + ((unsigned)(row & 0x18) << 8) + ((unsigned)line << 8) + ((row & 7) << 5) + column);
}

static void clear_row(unsigned char row)
{
    unsigned char line;
    for (line = 0; line < 8; ++line) memset(screen_at(row, line, 0), 0, 32);
    memset(ATTRS + (unsigned)row * 32, attribute, 32);
}

void rcon_hw_open(void)
{
    started = FRAMES;
    rcon_hw_clear();
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    (void)column;
    (void)row;
    /* Return to BASIC only after a key, or its report would overwrite the bottom of the output. */
    while (getk()) {
    }
    while (!getk()) {
    }
}

unsigned char rcon_hw_columns(void)
{
    return 32;
}

unsigned char rcon_hw_rows(void)
{
    return 24;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    const unsigned char *glyph = ROM_FONT + (unsigned)((unsigned char)c - 32) * 8;
    unsigned char line;
    for (line = 0; line < 8; ++line) *screen_at(row, line, column) = glyph[line];
    ATTRS[(unsigned)row * 32 + column] = attribute;
}

void rcon_hw_newline(unsigned char from_row)
{
    static unsigned char row, line;
    if (from_row < 23) return;
    for (row = 0; row < 23; ++row) {
        for (line = 0; line < 8; ++line) memcpy(screen_at(row, line, 0), screen_at((unsigned char)(row + 1), line, 0), 32);
    }
    memmove(ATTRS, ATTRS + 32, 736);
    clear_row(23);
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    (void)column;
    (void)row;
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    if (column < 32) rcon_hw_put(column, row, visible ? '_' : ' ');
}

void rcon_hw_clear(void)
{
    unsigned char row;
    for (row = 0; row < 24; ++row) clear_row(row);
}

/* CGA colour to Spectrum colour (bit 6 of the attribute is BRIGHT). */
static const unsigned char rcon_colors[16] = {0, 1, 4, 5, 2, 3, 6, 7, 0, 65, 68, 69, 66, 67, 70, 71};

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
    if (foreground < 16) attribute = (unsigned char)((attribute & 0x38) | (rcon_colors[foreground] & 0x47));
    if (background < 16) {
        attribute = (unsigned char)((attribute & 0x47) | ((rcon_colors[background] & 7) << 3));
        outp(254, rcon_colors[background] & 7);
    }
}

int rcon_hw_key(void)
{
    int key = getk();
    if (key == last_key) return 0;
    last_key = key;
    if (key == 13 || key == 10) return RCON_KEY_ENTER;
    if (key == 12) return RCON_KEY_BACKSPACE;
    return key >= 32 && key < 127 ? key : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return (unsigned int)(FRAMES - started) / 50u;
}

unsigned int rcon_hw_entropy(void)
{
    return FRAMES;
}

void rcon_hw_beep(void)
{
    bit_beep(40, 400);
}
