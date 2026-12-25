/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* retro_window in an Amiga Workbench window through retro_wb.h: Topaz 8 cells, the Workbench menus and requesters. */
#include <proto/dos.h>
#include <dos/dos.h>
#include <string.h>
#include "retro_wb.h"
#include "retro_window_surface.h"

#define COLUMNS 80
#define ROWS 30

const unsigned char rws_native_menus = 1;

static RwbWindow *window;
static char cells[ROWS][COLUMNS];
static unsigned char inks[ROWS][COLUMNS], papers[ROWS][COLUMNS];
static int columns, rows;
static struct DateStamp started_at;
static RwbMenuItem strip[64];

/* The menus of the shown window; the id of an item is its control + 1. */
static int build_menus(void)
{
    int i, n = 0, any = 0;
    for (i = 0; i < rwin_count_controls && n < 62; ++i) {
        rwin_control *c = &rwin_controls[i];
        if (!(c->flags & RWIN_F_USED) || c->window != rwin_current || !(c->flags & RWIN_F_VISIBLE)) continue;
        if (c->kind == RWIN_MENU) {
            strip[n].label = c->text;
            strip[n].key = 0;
            strip[n++].id = -1;
            any = 1;
        } else if (c->kind == RWIN_MENUITEM) {
            strip[n].label = c->text;
            strip[n].key = 0;
            strip[n++].id = i + 1;
        }
    }
    strip[n].label = 0;
    strip[n].key = 0;
    strip[n].id = 0;
    return any;
}

/* CGA colour numbers to the pens of the running Workbench. */
static int pen(unsigned char colour, int fallback)
{
    static const unsigned char rgb[16][3] = {
        { 0, 0, 0 }, { 0, 0, 170 }, { 0, 170, 0 }, { 0, 170, 170 }, { 170, 0, 0 }, { 170, 0, 170 }, { 170, 85, 0 },
        { 170, 170, 170 }, { 85, 85, 85 }, { 85, 85, 255 }, { 85, 255, 85 }, { 85, 255, 255 }, { 255, 85, 85 },
        { 255, 85, 255 }, { 255, 255, 85 }, { 255, 255, 255 } };
    if (colour >= 16 || !window) return fallback;
    return rwb_match_pen(window, rgb[colour][0], rgb[colour][1], rgb[colour][2]);
}

static void paint_row(int y, int from, int to)
{
    int x, end;
    for (x = from; x < to; x = end) {
        for (end = x + 1; end < to && inks[y][end] == inks[y][x] && papers[y][end] == papers[y][x]; ++end) {}
        rwb_text(window, (short)(x * 8), (short)(y * 8), cells[y] + x, end - x, inks[y][x], papers[y][x]);
    }
}

static void paint(void)
{
    int y;
    if (!window) return;
    rwb_fill(window, 0, 0, window->width, window->height, window->pens.background);
    for (y = 0; y < rows; ++y) paint_row(y, 0, columns);
}

void rws_clear(void)
{
    int y, x;
    memset(cells, ' ', sizeof cells);
    for (y = 0; y < ROWS; ++y)
        for (x = 0; x < COLUMNS; ++x) {
            inks[y][x] = window ? window->pens.text : 1;
            papers[y][x] = window ? window->pens.background : 0;
        }
    if (window) rwb_fill(window, 0, 0, window->width, window->height, window->pens.background);
}

void rws_open(const rwin_frame *frame, int *x, int *y, int *wide, int *high)
{
    static RwbSpec spec;
    rws_close();
    columns = frame->width > 0 && frame->width < COLUMNS ? frame->width : COLUMNS;
    rows = frame->height > 0 && frame->height < ROWS ? frame->height : 24;
    spec.title = frame->title;
    spec.width = (short)(columns * 8);
    spec.height = (short)(rows * 8);
    spec.min_width = spec.width;
    spec.min_height = spec.height;
    spec.flags = 0;
    spec.menu = rwin_current >= 0 && build_menus() ? strip : 0;
    window = rwb_open(&spec);
    DateStamp(&started_at);
    if (window) {
        columns = window->width / 8 < columns ? window->width / 8 : columns;
        rows = window->height / 8 < rows ? window->height / 8 : rows;
    }
    rws_clear();
    *x = 0;
    *y = 0;
    *wide = columns;
    *high = rows;
}

void rws_close(void)
{
    if (!window) return;
    rwb_close(window);
    window = 0;
}

void rws_title(const char *title)
{
    if (window) rwb_set_title(window, title);
}

void rws_text(int x, int y, const char *text, int length, unsigned char color, unsigned char backcolor)
{
    int i;
    if (!window || y < 0 || y >= rows) return;
    for (i = 0; i < length && x + i < columns; ++i) {
        if (x + i < 0) continue;
        cells[y][x + i] = text[i];
        inks[y][x + i] = (unsigned char)pen(color, window->pens.text);
        papers[y][x + i] = (unsigned char)pen(backcolor, window->pens.background);
    }
    paint_row(y, x < 0 ? 0 : x, x + length < columns ? x + length : columns);
}

void rws_present(void)
{
}

void rws_poll(rws_event *event, unsigned char block)
{
    RwbEvent e;
    event->type = RWS_NONE;
    if (!window) return;
    if (!rwb_next_event(window, &e)) {
        /* A tick of rest, so the other programs get their time and the timer can be looked at. */
        if (block) Delay(2);
        return;
    }
    switch (e.type) {
    case RWB_EV_CLOSE:
        event->type = RWS_CLOSE;
        break;
    case RWB_EV_KEY:
        event->type = RWS_KEY;
        event->key = e.raw == RWB_KEY_UP ? RCON_KEY_UP : e.raw == RWB_KEY_DOWN ? RCON_KEY_DOWN :
            e.raw == RWB_KEY_LEFT ? RCON_KEY_LEFT : e.raw == RWB_KEY_RIGHT ? RCON_KEY_RIGHT :
            e.raw == RWB_KEY_DEL ? RCON_KEY_BACKSPACE : e.ascii;
        if (!event->key) event->type = RWS_NONE;
        break;
    case RWB_EV_MOUSEDOWN:
        if (e.button == 1 && e.x >= 0 && e.y >= 0) {
            event->type = RWS_CLICK;
            event->x = e.x / 8;
            event->y = e.y / 8;
        }
        break;
    case RWB_EV_MENU:
        event->type = RWS_MENU;
        event->id = e.id - 1;
        break;
    case RWB_EV_REFRESH:
    case RWB_EV_RESIZE:
        paint();
        break;
    default:
        break;
    }
}

unsigned int rws_seconds(void)
{
    struct DateStamp now;
    DateStamp(&now);
    return (unsigned int)((now.ds_Days - started_at.ds_Days) * 86400L + (now.ds_Minute - started_at.ds_Minute) * 60L +
                          (now.ds_Tick - started_at.ds_Tick) / TICKS_PER_SECOND);
}

int rws_message(const char *title, const char *text, unsigned char yes_no)
{
    if (!window) return -2;
    if (yes_no) return rwb_message(window, title, text, "Yes|No") == 0;
    rwb_message(window, title, text, "OK");
    return 1;
}

int rws_input(const char *title, const char *prompt, char *buffer, int size)
{
    if (!window) return -2;
    return rwb_ask(window, title, prompt, buffer, size);
}
