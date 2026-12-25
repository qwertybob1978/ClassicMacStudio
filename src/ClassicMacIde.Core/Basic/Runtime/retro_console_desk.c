/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* The text console in a desktop window through desk.h (GEM on the Atari ST, the Wimp on RISC OS). The window opens at
 * the first text or key; when the program ends it stays until a key is pressed. */
#include <stdlib.h>
#include <string.h>
#include "desk.h"
#include "retro_console_hw.h"
#if defined(__MINT__) || defined(__atarist__)
#include <osbind.h>
#endif

#define COLUMNS 76
#define ROWS 22

/* Set by retro_window_desk.c when the program's own window has taken the desktop: console text is then dropped. */
unsigned char rcon_desk_taken;

static char cells[ROWS][COLUMNS];
static int columns = COLUMNS, cell_width = 8, cell_height = 16;
static unsigned char opened, waiting_key;

static void paint(void)
{
    int y, width, height;
    desk_size(&width, &height);
    desk_fill(0, 0, width, height, DESK_WHITE);
    for (y = 0; y < ROWS; ++y) desk_text(0, y * cell_height, cells[y], columns, DESK_BLACK, 0);
}

static void refresh(int row, int count)
{
    int width, height;
    desk_size(&width, &height);
    desk_refresh(0, row * cell_height, width, count * cell_height);
}

static void leave(void)
{
    desk_close();
    exit(0);
}

static unsigned char ready(void)
{
    if (rcon_desk_taken) return 0;
    if (!opened) {
        opened = 1;
        desk_draw_handler(paint);
        desk_open("RetroBASIC", 0, columns * 8, ROWS * 16, 0);
        cell_width = desk_char_width();
        cell_height = desk_char_height();
    }
    return 1;
}

/* One desk event; a key is kept for rcon_hw_key. */
static void poll(int timeout)
{
    desk_event e;
    switch (desk_wait(&e, timeout)) {
    case DESK_QUIT:
        leave();
        break;
    case DESK_KEY:
        if (e.key == DESK_K_UP) waiting_key = RCON_KEY_UP;
        else if (e.key == DESK_K_DOWN) waiting_key = RCON_KEY_DOWN;
        else if (e.key == DESK_K_LEFT) waiting_key = RCON_KEY_LEFT;
        else if (e.key == DESK_K_RIGHT) waiting_key = RCON_KEY_RIGHT;
        else if (e.key == DESK_K_DELETE) waiting_key = RCON_KEY_BACKSPACE;
        else if (e.key > 0 && e.key < 127) waiting_key = (unsigned char)e.key;
        break;
    default:
        break;
    }
}

void rcon_hw_open(void)
{
#if defined(__MINT__) || defined(__atarist__)
    if (Getrez() == 0) columns = 38; /* ST low resolution */
#endif
    memset(cells, ' ', sizeof cells);
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    (void)column;
    (void)row;
    if (!opened || rcon_desk_taken) return;
    desk_title("Press a key to close");
    waiting_key = 0;
    while (!waiting_key) poll(-1);
    desk_close();
}

unsigned char rcon_hw_columns(void)
{
    return (unsigned char)columns;
}

unsigned char rcon_hw_rows(void)
{
    return ROWS;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    if (!ready() || row >= ROWS || column >= columns) return;
    cells[row][column] = c;
    refresh(row, 1);
}

void rcon_hw_newline(unsigned char from_row)
{
    if (from_row + 1 < ROWS) return;
    memmove(cells[0], cells[1], (ROWS - 1) * COLUMNS);
    memset(cells[ROWS - 1], ' ', COLUMNS);
    if (ready()) refresh(0, ROWS);
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    (void)column;
    (void)row;
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    if (!ready() || row >= ROWS || column >= columns) return;
    cells[row][column] = visible ? '_' : ' ';
    refresh(row, 1);
}

void rcon_hw_clear(void)
{
    memset(cells, ' ', sizeof cells);
    if (opened && !rcon_desk_taken) refresh(0, ROWS);
}

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
    (void)foreground;
    (void)background;
}

int rcon_hw_key(void)
{
    int key;
    if (!ready()) return 0;
    if (!waiting_key) poll(20);
    key = waiting_key;
    waiting_key = 0;
    return key;
}

unsigned int rcon_hw_seconds(void)
{
    return desk_seconds();
}

unsigned int rcon_hw_entropy(void)
{
    return desk_seconds() * 251u + rcon_polls;
}

void rcon_hw_beep(void)
{
}
