/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* retro_window on a native desktop through desk.h: a GEM window on the Atari ST, a Wimp window on RISC OS, with the
 * desktop's own menus, alerts and text dialog. The work area is a grid of character cells. */
#include <string.h>
#include "desk.h"
#include "retro_window_surface.h"

#define COLUMNS 80
#define ROWS 50

const unsigned char rws_native_menus = 1;

extern unsigned char rcon_desk_taken; /* retro_console_desk.c */

static char cells[ROWS][COLUMNS];
static unsigned char inks[ROWS][COLUMNS], papers[ROWS][COLUMNS];
static int columns, rows, cell_width = 8, cell_height = 16;
static unsigned char started;

static desk_menu menus[7];
static desk_item items[6][15];

/* The menus of the shown window, as desk.h wants them: at most 6 of 14 items. The id of an item is its control + 1. */
static void build_menus(void)
{
    int i, menu = -1, item = 0;
    memset(menus, 0, sizeof menus);
    memset(items, 0, sizeof items);
    for (i = 0; i < rwin_count_controls; ++i) {
        rwin_control *c = &rwin_controls[i];
        if (!(c->flags & RWIN_F_USED) || c->window != rwin_current || !(c->flags & RWIN_F_VISIBLE)) continue;
        if (c->kind == RWIN_MENU) {
            if (menu >= 5) break;
            ++menu;
            item = 0;
            menus[menu].title = c->text;
            menus[menu].items = items[menu];
        } else if (c->kind == RWIN_MENUITEM && menu >= 0 && item < 14) {
            items[menu][item].text = c->text;
            items[menu][item].id = i + 1;
            ++item;
        }
    }
}

static int desk_colour(unsigned char colour, int fallback)
{
    static const unsigned char map[16] = { DESK_BLACK, DESK_BLUE, DESK_GREEN, DESK_BLUE, DESK_RED, DESK_RED, DESK_RED, DESK_GREY,
                                           DESK_GREY, DESK_BLUE, DESK_GREEN, DESK_BLUE, DESK_RED, DESK_RED, DESK_GREY, DESK_WHITE };
    return colour < 16 ? map[colour] : fallback;
}

static void paint(void)
{
    int x, y, end, width, height;
    desk_size(&width, &height);
    desk_fill(0, 0, width, height, DESK_WHITE);
    for (y = 0; y < rows; ++y) {
        for (x = 0; x < columns; x = end) {
            for (end = x + 1; end < columns && inks[y][end] == inks[y][x] && papers[y][end] == papers[y][x]; ++end) {}
            if (papers[y][x] != DESK_WHITE) desk_fill(x * cell_width, y * cell_height, (end - x) * cell_width, cell_height, papers[y][x]);
            desk_text(x * cell_width, y * cell_height, cells[y] + x, end - x, inks[y][x], 0);
        }
    }
}

void rws_clear(void)
{
    memset(cells, ' ', sizeof cells);
    memset(inks, DESK_BLACK, sizeof inks);
    memset(papers, DESK_WHITE, sizeof papers);
}

void rws_open(const rwin_frame *frame, int *x, int *y, int *wide, int *high)
{
    desk_close(); /* the console window, or the window shown before */
    started = 0;
    rcon_desk_taken = 1;
    columns = frame->width > 0 && frame->width < COLUMNS ? frame->width : COLUMNS;
    rows = frame->height > 0 && frame->height < ROWS ? frame->height : 25;
    rws_clear();
    if (rwin_current >= 0) build_menus();
    else memset(menus, 0, sizeof menus);
    desk_draw_handler(paint);
    desk_open(frame->title, menus[0].title ? menus : 0, columns * cell_width, rows * cell_height, 0);
    cell_width = desk_char_width();
    cell_height = desk_char_height();
    started = 1;
    *x = 0;
    *y = 0;
    *wide = columns;
    *high = rows;
}

void rws_close(void)
{
    if (!started) return;
    desk_close();
    started = 0;
}

void rws_title(const char *title)
{
    desk_title(title);
}

void rws_text(int x, int y, const char *text, int length, unsigned char color, unsigned char backcolor)
{
    int i;
    if (y < 0 || y >= rows) return;
    for (i = 0; i < length && x + i < columns; ++i) {
        if (x + i < 0) continue;
        cells[y][x + i] = text[i];
        inks[y][x + i] = (unsigned char)desk_colour(color, DESK_BLACK);
        papers[y][x + i] = (unsigned char)desk_colour(backcolor, DESK_WHITE);
    }
}

void rws_present(void)
{
    int width, height;
    if (!started) return;
    desk_size(&width, &height);
    desk_refresh(0, 0, width, height);
}

void rws_poll(rws_event *event, unsigned char block)
{
    desk_event e;
    event->type = RWS_NONE;
    if (!started) return;
    switch (desk_wait(&e, block ? 100 : 0)) {
    case DESK_KEY:
        event->type = RWS_KEY;
        event->key = e.key == DESK_K_UP ? RCON_KEY_UP : e.key == DESK_K_DOWN ? RCON_KEY_DOWN :
            e.key == DESK_K_LEFT ? RCON_KEY_LEFT : e.key == DESK_K_RIGHT ? RCON_KEY_RIGHT :
            e.key == DESK_K_DELETE ? RCON_KEY_BACKSPACE : e.key;
        if (event->key > 255) event->type = RWS_NONE;
        break;
    case DESK_CLICK:
        event->type = RWS_CLICK;
        event->x = e.x / cell_width;
        event->y = e.y / cell_height;
        break;
    case DESK_MENU:
        event->type = RWS_MENU;
        event->id = e.id - 1;
        break;
    case DESK_QUIT:
        event->type = RWS_CLOSE;
        break;
    case DESK_RESIZE:
        event->type = RWS_REDRAW;
        break;
    default:
        break;
    }
}

unsigned int rws_seconds(void)
{
    return desk_seconds();
}

int rws_message(const char *title, const char *text, unsigned char yes_no)
{
    (void)title;
    if (!started) return -2;
    if (yes_no) return desk_alert(text, "Yes|No") == 0;
    desk_alert(text, "OK");
    return 1;
}

int rws_input(const char *title, const char *prompt, char *buffer, int size)
{
    (void)title;
    if (!started) return -2;
    return desk_ask_text(prompt, buffer, size);
}
