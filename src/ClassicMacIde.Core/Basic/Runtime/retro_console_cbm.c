/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Commodore 64, 128, VIC-20, Plus/4, C16 and PET (cc65): conio writes the cells, the KERNAL scrolls. */
#include <conio.h>
#include <cbm.h>
#include <time.h>
#include "retro_console_hw.h"

static unsigned char columns, rows;
static clock_t started;

#if defined(__C64__) || defined(__C128__)
const rcon_panel *rcon_hw_panel;
#define PANEL rcon_hw_panel
#endif

/* ASCII to PETSCII in the lower case character set. */
static char to_machine(char c)
{
    if (c >= 'a' && c <= 'z') return (char)(c - 0x20);
    if (c >= 'A' && c <= 'Z') return (char)(c + 0x80);
    switch (c) {
    case '_': return (char)0xA4;
    case '\\': return '/';
    case '{': return '(';
    case '}': return ')';
    case '|': return '!';
    case '~': return '-';
    case '`': return 0x27;
    }
    return c;
}

void rcon_hw_open(void)
{
    screensize(&columns, &rows);
    cbm_k_chrout(14); /* lower and upper case */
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
#ifdef PANEL
    if (PANEL) return PANEL->rows();
#endif
    return rows;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
#ifdef PANEL
    if (PANEL) {
        PANEL->put(column, row, c);
        return;
    }
#endif
    cputcxy(column, row, to_machine(c));
}

void rcon_hw_newline(unsigned char from_row)
{
#ifdef PANEL
    if (PANEL) {
        if (from_row + 1 >= PANEL->rows()) PANEL->scroll();
        return;
    }
#endif
    if (from_row + 1 >= rows) {
        gotoxy(0, from_row);
        cbm_k_chrout(13);
    }
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    gotoxy(column, row);
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
#ifdef PANEL
    if (PANEL) {
        if (column < columns) PANEL->put(column, row, visible ? '_' : ' ');
        return;
    }
#endif
    if (column < columns) cputcxy(column, row, visible ? (char)0xA4 : ' ');
}

void rcon_hw_clear(void)
{
#ifdef PANEL
    if (PANEL) {
        PANEL->clear();
        return;
    }
#endif
    clrscr();
}

#if defined(__VIC20__)
/* The VIC has eight text colours. */
static const unsigned char rcon_colors[16] = {
    COLOR_BLACK, COLOR_BLUE, COLOR_GREEN, COLOR_CYAN, COLOR_RED, COLOR_PURPLE, COLOR_YELLOW, COLOR_WHITE,
    COLOR_BLACK, COLOR_BLUE, COLOR_GREEN, COLOR_CYAN, COLOR_RED, COLOR_PURPLE, COLOR_YELLOW, COLOR_WHITE
};
#define HAS_COLORS 1
#elif defined(__C64__) || defined(__C128__)
static const unsigned char rcon_colors[16] = {
    COLOR_BLACK, COLOR_BLUE, COLOR_GREEN, COLOR_CYAN, COLOR_RED, COLOR_PURPLE, COLOR_BROWN, COLOR_GRAY3,
    COLOR_GRAY1, COLOR_LIGHTBLUE, COLOR_LIGHTGREEN, COLOR_CYAN, COLOR_LIGHTRED, COLOR_PURPLE, COLOR_YELLOW, COLOR_WHITE
};
#define HAS_COLORS 1
#elif defined(__PLUS4__) || defined(__C16__)
static const unsigned char rcon_colors[16] = {
    COLOR_BLACK, COLOR_BLUE, COLOR_GREEN, COLOR_CYAN, COLOR_RED, COLOR_PURPLE, COLOR_BROWN, COLOR_GRAY2,
    COLOR_GRAY1, COLOR_LIGHTBLUE, COLOR_LIGHTGREEN, COLOR_CYAN, COLOR_LIGHTRED, COLOR_PURPLE, COLOR_YELLOW, COLOR_WHITE
};
#define HAS_COLORS 1
#endif

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
#ifdef PANEL
    if (PANEL) {
        PANEL->color(foreground, background);
        return;
    }
#endif
#ifdef HAS_COLORS
    if (foreground < 16) textcolor(rcon_colors[foreground]);
    if (background < 16) bgcolor(rcon_colors[background]);
#else
    (void)foreground;
    (void)background;
#endif
}

int rcon_hw_key(void)
{
    static unsigned char c;
    if (!kbhit()) return 0;
    c = (unsigned char)cgetc();
    if (c >= 0x41 && c <= 0x5A) return c + 0x20;
    if (c >= 0x61 && c <= 0x7A) return c - 0x20;
    if (c >= 0xC1 && c <= 0xDA) return c - 0x80;
    switch (c) {
    case 13: return RCON_KEY_ENTER;
    case 20: return RCON_KEY_BACKSPACE;
    case 3: case 95: return RCON_KEY_ESCAPE;
    case 145: return RCON_KEY_UP;
    case 17: return RCON_KEY_DOWN;
    case 157: return RCON_KEY_LEFT;
    case 29: return RCON_KEY_RIGHT;
    case 0xA4: return '_';
    }
    return c >= 32 && c < 96 ? c : 0;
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
#if defined(__C64__) || defined(__C128__)
    unsigned char frame;
    SID.v1.freq = 0x2000;
    SID.v1.ad = 0;
    SID.v1.sr = 0xf0;
    SID.amp = 8;
    SID.v1.ctrl = 0x11;
    for (frame = 0; frame < 5; ++frame) waitvsync();
    SID.v1.ctrl = 0;
    SID.amp = 0;
#endif
}
