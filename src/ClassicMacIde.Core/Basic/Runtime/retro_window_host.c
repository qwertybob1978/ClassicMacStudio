/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* A surface for tests (with retro_console_stdio.c): a screen of 40 x 16 cells that is written to the output when the
 * window closes. Keys come from retro_console; "@x,y;" in the key script is a mouse click at a cell. */
#include <string.h>
#include "retro_window_surface.h"

#define COLUMNS 40
#define ROWS 16

const unsigned char rws_native_menus = 0;

static char screen[ROWS][COLUMNS + 1];
static char title_text[RWIN_TEXT_SIZE];
static unsigned char started;

void rws_open(const rwin_frame *frame, int *x, int *y, int *columns, int *rows)
{
    strncpy(title_text, frame->title, RWIN_TEXT_SIZE - 1);
    *x = 0;
    *y = 0;
    *columns = frame->width > 0 && frame->width < COLUMNS ? frame->width : COLUMNS;
    *rows = frame->height > 0 && frame->height < ROWS ? frame->height : ROWS;
    started = 1;
    rws_clear();
}

static void dump(void)
{
    int y, x, last = 0;
    rcon_write("--- ");
    rcon_write(title_text);
    rcon_write(" ---\n");
    for (y = 0; y < ROWS; ++y)
        for (x = 0; x < COLUMNS; ++x)
            if (screen[y][x] != ' ') last = y + 1;
    for (y = 0; y < last; ++y) {
        int end = COLUMNS;
        while (end > 0 && screen[y][end - 1] == ' ') --end;
        for (x = 0; x < end; ++x) rcon_put(screen[y][x]);
        rcon_put('\n');
    }
    rcon_write("---\n");
}

void rws_close(void)
{
    if (!started) return;
    dump();
    started = 0;
}

void rws_title(const char *title)
{
    strncpy(title_text, title, RWIN_TEXT_SIZE - 1);
}

void rws_clear(void)
{
    int y;
    for (y = 0; y < ROWS; ++y) {
        memset(screen[y], ' ', COLUMNS);
        screen[y][COLUMNS] = 0;
    }
}

void rws_text(int x, int y, const char *text, int length, unsigned char color, unsigned char backcolor)
{
    int i;
    (void)color;
    (void)backcolor;
    if (y < 0 || y >= ROWS) return;
    for (i = 0; i < length && x + i < COLUMNS; ++i)
        if (x + i >= 0) screen[y][x + i] = text[i];
}

void rws_present(void)
{
}

static int number(void)
{
    int n = 0, key;
    while ((key = rcon_wait_key()) >= '0' && key <= '9') n = n * 10 + (key - '0');
    return n;
}

void rws_poll(rws_event *event, unsigned char block)
{
    int key = rcon_key();
    (void)block;
    event->type = RWS_NONE;
    if (key == '@') {
        event->type = RWS_CLICK;
        event->x = number();
        event->y = number();
    } else if (key == '`') {
        dump();
    } else if (key) {
        event->type = RWS_KEY;
        event->key = key == '^' ? RCON_KEY_UP : key == '_' ? RCON_KEY_DOWN : key == '{' ? RCON_KEY_LEFT :
            key == '}' ? RCON_KEY_RIGHT : key == '~' ? RCON_KEY_ESCAPE : key == '|' ? 9 : key == '<' ? RCON_KEY_BACKSPACE : key;
    }
}

unsigned int rws_seconds(void)
{
    static unsigned int ticks;
    return ++ticks / 64u;
}

int rws_message(const char *title, const char *text, unsigned char yes_no)
{
    (void)title;
    (void)text;
    (void)yes_no;
    return -2;
}

int rws_input(const char *title, const char *prompt, char *buffer, int size)
{
    (void)title;
    (void)prompt;
    (void)buffer;
    (void)size;
    return -2;
}
