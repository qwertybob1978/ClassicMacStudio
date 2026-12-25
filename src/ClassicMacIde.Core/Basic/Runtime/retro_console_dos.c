/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* MS-DOS (Open Watcom): the BIOS video services, in any text mode. */
#include <conio.h>
#include <i86.h>
#include <time.h>
#include "retro_console_hw.h"

static unsigned char columns = 80;
static unsigned char attribute = 7;
static time_t started;

static void video(union REGS *regs)
{
    int86(0x10, regs, regs);
}

static void move(unsigned char column, unsigned char row)
{
    union REGS regs;
    regs.h.ah = 2;
    regs.h.bh = 0;
    regs.h.dh = row;
    regs.h.dl = column;
    video(&regs);
}

static void scroll(unsigned char lines)
{
    union REGS regs;
    regs.h.ah = 6;
    regs.h.al = lines; /* 0 clears the window */
    regs.h.bh = attribute;
    regs.w.cx = 0;
    regs.h.dh = 24;
    regs.h.dl = (unsigned char)(columns - 1);
    video(&regs);
}

void rcon_hw_open(void)
{
    union REGS regs;
    regs.h.ah = 0x0F;
    video(&regs);
    columns = regs.h.ah >= 40 ? regs.h.ah : 80;
    started = time(NULL);
    rcon_hw_clear();
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    move(column, row);
}

unsigned char rcon_hw_columns(void)
{
    return columns;
}

unsigned char rcon_hw_rows(void)
{
    return 25;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    union REGS regs;
    move(column, row);
    regs.h.ah = 9;
    regs.h.al = (unsigned char)c;
    regs.h.bh = 0;
    regs.h.bl = attribute;
    regs.w.cx = 1;
    video(&regs);
}

void rcon_hw_newline(unsigned char from_row)
{
    if (from_row >= 24) scroll(1);
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    move(column, row);
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    (void)visible; /* the BIOS cursor marks the position */
    move(column, row);
}

void rcon_hw_clear(void)
{
    scroll(0);
    move(0, 0);
}

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
    if (foreground < 16) attribute = (unsigned char)((attribute & 0xF0) | foreground);
    if (background < 16) attribute = (unsigned char)((attribute & 0x0F) | ((background & 7) << 4));
}

int rcon_hw_key(void)
{
    int key;
    if (!kbhit()) return 0;
    key = getch();
    if (key == 0 || key == 0xE0) {
        switch (getch()) {
        case 72: return RCON_KEY_UP;
        case 80: return RCON_KEY_DOWN;
        case 75: return RCON_KEY_LEFT;
        case 77: return RCON_KEY_RIGHT;
        }
        return 0;
    }
    return key;
}

unsigned int rcon_hw_seconds(void)
{
    return (unsigned int)(time(NULL) - started);
}

unsigned int rcon_hw_entropy(void)
{
    return *(volatile unsigned short __far *)MK_FP(0x40, 0x6C);
}

void rcon_hw_beep(void)
{
    sound(880);
    delay(150);
    nosound();
}
