/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Oric Atmos and Telestrat (cc65). The screen is at $BB80; line 0 of the hardware screen is the status line. */
#include <conio.h>
#include <string.h>
#include <time.h>
#include "retro_console_hw.h"

#define SCREEN ((unsigned char *)0xBBA8)

static unsigned char columns, rows;
static clock_t started;

void rcon_hw_open(void)
{
    screensize(&columns, &rows);
    if (rows > 27) rows = 27;
    cursor(0);
    clrscr();
    started = clock();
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
    /* Columns 0 and 1 of a line hold its ink and paper attributes, so whole lines of 40 move. */
    memmove(SCREEN, SCREEN + 40, 40u * (rows - 1));
    for (line = 0; line < columns; ++line) cputcxy(line, (unsigned char)(rows - 1), ' ');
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
    c = (unsigned char)cgetc();
    switch (c) {
    case 13: return RCON_KEY_ENTER;
    case 127: return RCON_KEY_BACKSPACE;
    case 27: return RCON_KEY_ESCAPE;
    case 11: return RCON_KEY_UP;
    case 10: return RCON_KEY_DOWN;
    case 8: return RCON_KEY_LEFT;
    case 9: return RCON_KEY_RIGHT;
    }
    return c >= 32 && c < 127 ? c : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return (unsigned int)((clock() - started) / CLOCKS_PER_SEC);
}

unsigned int rcon_hw_entropy(void)
{
    return (unsigned int)clock();
}

void rcon_hw_beep(void)
{
}
