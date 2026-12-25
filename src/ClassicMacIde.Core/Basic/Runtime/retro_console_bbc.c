/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* BBC Micro and Master 128 (cc65, no C library for the machine): MODE 7 through the operating system calls. The last
 * column is left free, so writing the bottom line never scrolls by itself. */
#include "retro_console_hw.h"

static unsigned char at_column, at_row;

static void vdu(unsigned char value)
{
    __A__ = value;
    __asm__("jsr $FFEE"); /* OSWRCH */
}

static unsigned int osbyte(unsigned char a, unsigned char x, unsigned char y)
{
    static unsigned char number, low, high;
    number = a;
    low = x;
    high = y;
    __asm__("lda %v", number);
    __asm__("ldx %v", low);
    __asm__("ldy %v", high);
    __asm__("jsr $FFF4");
    __asm__("stx %v", low);
    __asm__("sty %v", high);
    return ((unsigned int)high << 8) | low;
}

static void move(unsigned char column, unsigned char row)
{
    if (column == at_column && row == at_row) return;
    vdu(31);
    vdu(column);
    vdu(row);
    at_column = column;
    at_row = row;
}

void rcon_hw_open(void)
{
    osbyte(229, 1, 0); /* Escape is an ordinary key */
    osbyte(4, 1, 0);   /* the cursor keys give codes */
    vdu(22);
    vdu(7);
    at_column = 0;
    at_row = 0;
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    move(column, row);
    /* cc65's exit() cannot return to the operating system from here: the output stays until Break. */
    for (;;) {
    }
}

unsigned char rcon_hw_columns(void)
{
    return 39;
}

unsigned char rcon_hw_rows(void)
{
    return 25;
}

static char to_machine(char c)
{
    /* The teletext set shows these ASCII codes as arrows and fractions. */
    switch (c) {
    case '#': return '_';
    case '_': return '`';
    case '`': return '#';
    case '[': case '{': return '(';
    case ']': case '}': return ')';
    case '\\': return '/';
    case '|': return '!';
    case '^': case '~': return '-';
    }
    return c;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    move(column, row);
    vdu((unsigned char)to_machine(c));
    ++at_column;
}

void rcon_hw_newline(unsigned char from_row)
{
    if (from_row >= 24) {
        move(0, 24);
        vdu(10);
        at_column = 255;
    }
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    move(column, row);
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    (void)visible; /* the system cursor marks the position */
    move(column, row);
}

void rcon_hw_clear(void)
{
    vdu(12);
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
    static unsigned int result;
    static unsigned char c;
    result = osbyte(129, 0, 0); /* INKEY with no wait */
    if ((result >> 8) == 27) {
        osbyte(126, 0, 0);
        return RCON_KEY_ESCAPE;
    }
    if (result >> 8) return 0;
    c = (unsigned char)result;
    switch (c) {
    case 13: return RCON_KEY_ENTER;
    case 127: return RCON_KEY_BACKSPACE;
    case 27: return RCON_KEY_ESCAPE;
    case 136: return RCON_KEY_LEFT;
    case 137: return RCON_KEY_RIGHT;
    case 138: return RCON_KEY_DOWN;
    case 139: return RCON_KEY_UP;
    }
    return c >= 32 && c < 127 ? c : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return 0;
}

unsigned int rcon_hw_entropy(void)
{
    return *(volatile unsigned int *)0xFE44; /* a VIA timer */
}

void rcon_hw_beep(void)
{
    vdu(7);
}
