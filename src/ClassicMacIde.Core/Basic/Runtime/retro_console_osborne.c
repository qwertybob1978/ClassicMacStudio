/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Osborne 1 (CP/M 2.2, Z88DK): the BIOS console codes on the 52 x 24 screen. Output goes through BDOS direct console
 * I/O, so a waiting ^S or ^C does not stop it. The left arrow sends the Backspace code. */
#include <cpm.h>
#include "retro_console_hw.h"

#define COLUMNS 52
#define ROWS 24

static unsigned char at_column, at_row;

static void out(char c)
{
    bdos(6, c);
}

static void move(unsigned char column, unsigned char row)
{
    if (column == at_column && row == at_row) return;
    out(27);
    out('=');
    out((char)(32 + row));
    out((char)(32 + column));
    at_column = column;
    at_row = row;
}

void rcon_hw_open(void)
{
    rcon_hw_clear();
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    move(column, row);
    out(13);
    out(10);
}

unsigned char rcon_hw_columns(void)
{
    return COLUMNS;
}

unsigned char rcon_hw_rows(void)
{
    return ROWS;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    move(column, row);
    out(c);
    ++at_column;
}

void rcon_hw_newline(unsigned char from_row)
{
    if (from_row + 1 >= ROWS) {
        move(0, ROWS - 1);
        out(10);
        at_column = 255;
    }
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    move(column, row);
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    (void)visible; /* the terminal cursor marks the position */
    move(column, row);
}

void rcon_hw_clear(void)
{
    out(26);
    at_column = 0;
    at_row = 0;
}

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
    (void)foreground;
    (void)background;
}

int rcon_hw_key(void)
{
    unsigned char c = (unsigned char)bdos(6, 0xFF);
    switch (c) {
    case 0: return 0;
    case 13: return RCON_KEY_ENTER;
    case 8: case 127: return RCON_KEY_BACKSPACE;
    case 27: return RCON_KEY_ESCAPE;
    case 11: return RCON_KEY_UP;
    case 10: return RCON_KEY_DOWN;
    case 12: return RCON_KEY_RIGHT;
    }
    return c >= 32 && c < 127 ? c : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return 0;
}

unsigned int rcon_hw_entropy(void)
{
    return 0; /* only the key press timing */
}

void rcon_hw_beep(void)
{
    out(7);
}
