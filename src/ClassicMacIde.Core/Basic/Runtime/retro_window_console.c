/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Text windows on the retro_console screen: a title bar, the work area below it, the keyboard. */
#include <string.h>
#include "retro_window_surface.h"

const unsigned char rws_native_menus = 0;

static int left, top, width;
static char title_text[RWIN_TEXT_SIZE];
static unsigned char started;

static void draw_title(void)
{
    int i, length = (int)strlen(title_text);
    rcon_locate((unsigned char)left, (unsigned char)top);
    for (i = 0; i < width; ++i) {
        char c = '=';
        if (i >= 2 && i - 2 < length) c = title_text[i - 2];
        else if (i == 1 || i - 2 == length) c = ' ';
        /* The bottom right cell of the screen is left alone: writing it would scroll. */
        if (left + i < rcon_columns() && !(top == rcon_rows() - 1 && left + i == rcon_columns() - 1)) rcon_put(c);
    }
}

void rws_open(const rwin_frame *frame, int *x, int *y, int *columns, int *rows)
{
    int height;
    strncpy(title_text, frame->title, RWIN_TEXT_SIZE - 1);
    left = frame->x >= 0 && frame->x < rcon_columns() ? frame->x : 0;
    top = frame->y >= 0 && frame->y < rcon_rows() ? frame->y : 0;
    width = frame->width > 0 ? frame->width : rcon_columns();
    if (left + width > rcon_columns()) width = rcon_columns() - left;
    height = frame->height > 0 ? frame->height : rcon_rows();
    if (top + height > rcon_rows()) height = rcon_rows() - top;
    *x = left;
    *y = top + 1;
    *columns = width;
    *rows = height - 1;
    started = 1;
}

void rws_close(void)
{
    if (!started) return;
    started = 0;
    rcon_color(7, 0);
    rcon_clear();
}

void rws_title(const char *title)
{
    strncpy(title_text, title, RWIN_TEXT_SIZE - 1);
}

void rws_clear(void)
{
    rcon_color(7, 0);
    rcon_clear();
    draw_title();
}

void rws_text(int x, int y, const char *text, int length, unsigned char color, unsigned char backcolor)
{
    int i;
    if (y >= rcon_rows() || x >= rcon_columns()) return;
    if (color != RCON_KEEP || backcolor != RCON_KEEP)
        rcon_color(color == RCON_KEEP ? 7 : color, backcolor == RCON_KEEP ? 0 : backcolor);
    rcon_locate((unsigned char)x, (unsigned char)y);
    for (i = 0; i < length && x + i < rcon_columns(); ++i) {
        if (y == rcon_rows() - 1 && x + i == rcon_columns() - 1) break;
        rcon_put(text[i]);
    }
    if (color != RCON_KEEP || backcolor != RCON_KEEP) rcon_color(7, 0);
}

void rws_present(void)
{
    rcon_locate(0, (unsigned char)(rcon_rows() - 1));
}

void rws_poll(rws_event *event, unsigned char block)
{
    int key = rcon_key();
    (void)block;
    event->type = RWS_NONE;
    if (key) {
        event->type = RWS_KEY;
        event->key = key;
    }
}

unsigned int rws_seconds(void)
{
    return rcon_seconds();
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
