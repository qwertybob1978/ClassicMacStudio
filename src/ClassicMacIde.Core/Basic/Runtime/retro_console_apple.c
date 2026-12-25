/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Apple II (cc65), 40 columns. The text page is interleaved, so scrolling copies it row by row. */
#include <conio.h>
#include <string.h>
#include "retro_console_hw.h"

static unsigned char columns, rows;

static unsigned char *row_address(unsigned char row)
{
    return (unsigned char *)(0x400u + (unsigned)(row & 7) * 128u + (unsigned)(row >> 3) * 40u);
}

void rcon_hw_open(void)
{
    screensize(&columns, &rows);
    if (columns > 40) columns = 40;
    clrscr();
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    gotoxy(column, row);
}

unsigned char rcon_hw_columns(void)
{
    return columns;
}

unsigned char rcon_hw_rows(void)
{
    return rows;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    cputcxy(column, row, c);
}

void rcon_hw_newline(unsigned char from_row)
{
    static unsigned char line;
    if (from_row + 1 < rows) return;
    for (line = 0; line + 1 < rows; ++line) memcpy(row_address(line), row_address((unsigned char)(line + 1)), 40);
    cclearxy(0, (unsigned char)(rows - 1), 40);
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    gotoxy(column, row);
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    if (column < columns) cputcxy(column, row, visible ? '_' : ' ');
}

void rcon_hw_clear(void)
{
    clrscr();
}

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
    (void)foreground;
    (void)background;
}

int rcon_hw_key(void)
{
    static unsigned char c;
    if (!kbhit()) return 0;
    c = (unsigned char)(cgetc() & 0x7F);
    switch (c) {
    case 127: case 8: return RCON_KEY_BACKSPACE; /* Delete, and the left arrow */
    case 21: return RCON_KEY_RIGHT;
    case 11: return RCON_KEY_UP;
    case 10: return RCON_KEY_DOWN;
    case 13: return RCON_KEY_ENTER;
    case 27: return RCON_KEY_ESCAPE;
    }
    return c >= 32 ? c : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return 0;
}

unsigned int rcon_hw_entropy(void)
{
    return *(volatile unsigned int *)0x4E; /* the Monitor's RNDL, counted while waiting for keys */
}

void rcon_hw_beep(void)
{
    __asm__("jsr $FBDD"); /* BELL1 */
}
