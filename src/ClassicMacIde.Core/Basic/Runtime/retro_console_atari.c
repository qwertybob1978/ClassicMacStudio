/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Atari 8-bit (cc65): graphics mode 0, 40 x 24. */
#include <conio.h>
#include <string.h>
#include <time.h>
#include "retro_console_hw.h"

static unsigned char columns, rows;
static clock_t started;

void rcon_hw_open(void)
{
    screensize(&columns, &rows);
    cursor(0);
    clrscr();
    started = clock();
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    /* DOS clears the screen when the program ends: keep it until a key is pressed. */
    (void)column;
    (void)row;
    cgetc();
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
    unsigned char *screen;
    if (from_row + 1 < rows) return;
    screen = *(unsigned char **)88; /* SAVMSC */
    memmove(screen, screen + columns, (unsigned)columns * (rows - 1));
    memset(screen + (unsigned)columns * (rows - 1), 0, columns);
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
    case 155: return RCON_KEY_ENTER;
    case 126: return RCON_KEY_BACKSPACE;
    case 27: return RCON_KEY_ESCAPE;
    case 28: return RCON_KEY_UP;
    case 29: return RCON_KEY_DOWN;
    case 30: return RCON_KEY_LEFT;
    case 31: return RCON_KEY_RIGHT;
    }
    return c >= 32 && c < 127 ? c : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return (unsigned int)((clock() - started) / CLOCKS_PER_SEC);
}

unsigned int rcon_hw_entropy(void)
{
    return *(volatile unsigned char *)0xD20A | (unsigned)clock() << 8; /* POKEY RANDOM */
}

void rcon_hw_beep(void)
{
    static unsigned int wait;
    *(volatile unsigned char *)0xD200 = 60;
    *(volatile unsigned char *)0xD201 = 0xA8;
    for (wait = 0; wait < 4000u; ++wait) {
    }
    *(volatile unsigned char *)0xD201 = 0;
}
