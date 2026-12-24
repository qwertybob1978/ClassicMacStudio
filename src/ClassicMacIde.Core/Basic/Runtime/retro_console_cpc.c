/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Amstrad CPC (Z88DK): mode 1 through the firmware jump blocks. 39 columns, so the last line never scrolls by
 * itself. */
#include "retro_console_hw.h"

static unsigned char at_column, at_row;
static unsigned int started;

static void vdu(unsigned char value) __naked
{
    (void)value;
#asm
    EXTERN firmware
    ld   hl,2
    add  hl,sp
    ld   a,(hl)
    call firmware
    defw $BB5A          ; TXT OUTPUT
    ret
#endasm
}

static int read_key(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BB09          ; KM READ CHAR
    ld   h,0
    ld   l,a
    ret  c
    ld   l,h
    ret
#endasm
}

/* The low word of the 1/300 second clock. */
static unsigned int ticks(void) __naked
{
#asm
    EXTERN firmware
    call firmware
    defw $BD0D          ; KL TIME PLEASE
    ret
#endasm
}

static void move(unsigned char column, unsigned char row)
{
    if (column == at_column && row == at_row) return;
    vdu(31);
    vdu((unsigned char)(column + 1));
    vdu((unsigned char)(row + 1));
    at_column = column;
    at_row = row;
}

void rcon_hw_open(void)
{
    vdu(4);
    vdu(1);
    vdu(12);
    at_column = 0;
    at_row = 0;
    started = ticks();
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    move(column, row);
    /* Returning would restart the computer: keep the output on the screen. */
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

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    move(column, row);
    vdu((unsigned char)c);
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
    if (column < 39) {
        move(column, row);
        vdu((unsigned char)(visible ? '_' : ' '));
        ++at_column;
    }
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
    int c = read_key();
    switch (c) {
    case 0: return 0;
    case 13: return RCON_KEY_ENTER;
    case 127: return RCON_KEY_BACKSPACE;
    case 252: return RCON_KEY_ESCAPE;
    case 240: return RCON_KEY_UP;
    case 241: return RCON_KEY_DOWN;
    case 242: return RCON_KEY_LEFT;
    case 243: return RCON_KEY_RIGHT;
    }
    return c >= 32 && c < 127 ? c : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return (unsigned int)(ticks() - started) / 300u;
}

unsigned int rcon_hw_entropy(void)
{
    return ticks();
}

void rcon_hw_beep(void)
{
    vdu(7);
}
