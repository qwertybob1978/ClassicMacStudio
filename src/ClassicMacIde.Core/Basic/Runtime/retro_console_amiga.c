/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Amiga: the console window of the Shell the program was started from, with ANSI control sequences. */
#include <dos/dos.h>
#include <proto/dos.h>
#include "retro_console_hw.h"

#define COLUMNS 76
#define ROWS 22
#define CSI 0x9B

static BPTR in, out;
static unsigned char at_column, at_row;
static struct DateStamp started;

static void send(const char *bytes, int length)
{
    Write(out, (APTR)bytes, length);
}

static int digits(char *to, unsigned int value)
{
    int length = 0;
    if (value >= 10) length = digits(to, value / 10);
    to[length] = (char)('0' + value % 10);
    return length + 1;
}

static void move(unsigned char column, unsigned char row)
{
    char text[12];
    int length = 0;
    if (column == at_column && row == at_row) return;
    text[length++] = (char)CSI;
    length += digits(text + length, row + 1);
    text[length++] = ';';
    length += digits(text + length, column + 1);
    text[length++] = 'H';
    send(text, length);
    at_column = column;
    at_row = row;
}

void rcon_hw_open(void)
{
    in = Input();
    out = Output();
    SetMode(in, 1); /* raw: keys arrive one at a time, without echo */
    DateStamp(&started);
    rcon_hw_clear();
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    move(column, row);
    send("\n", 1);
    SetMode(in, 0);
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
    send(&c, 1);
    ++at_column;
}

void rcon_hw_newline(unsigned char from_row)
{
    if (from_row + 1 >= ROWS) {
        move(0, ROWS - 1);
        send("\n", 1);
        at_column = 255;
    }
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    move(column, row);
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    (void)visible; /* the console cursor marks the position */
    move(column, row);
}

void rcon_hw_clear(void)
{
    send("\f", 1);
    at_column = 0;
    at_row = 0;
}

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
    (void)foreground;
    (void)background;
}

static int read_byte(long wait)
{
    unsigned char c;
    if (!WaitForChar(in, wait)) return 0;
    return Read(in, &c, 1) == 1 ? c : 0;
}

int rcon_hw_key(void)
{
    int c = read_byte(1000);
    if (c == CSI) {
        c = read_byte(1000);
        while (c >= '0' && c <= '9') c = read_byte(1000);
        switch (c) {
        case 'A': return RCON_KEY_UP;
        case 'B': return RCON_KEY_DOWN;
        case 'C': return RCON_KEY_RIGHT;
        case 'D': return RCON_KEY_LEFT;
        }
        return 0;
    }
    if (c == 13 || c == 10) return RCON_KEY_ENTER;
    return c == 8 || c == 27 || (c >= 32 && c < 127) ? c : 0;
}

unsigned int rcon_hw_seconds(void)
{
    struct DateStamp now;
    DateStamp(&now);
    return (unsigned int)((now.ds_Days - started.ds_Days) * 86400L + (now.ds_Minute - started.ds_Minute) * 60L +
                          (now.ds_Tick - started.ds_Tick) / TICKS_PER_SECOND);
}

unsigned int rcon_hw_entropy(void)
{
    return (unsigned int)(started.ds_Tick + started.ds_Minute * 3000);
}

void rcon_hw_beep(void)
{
    send("\007", 1);
}
