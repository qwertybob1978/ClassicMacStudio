/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* The state of windows and controls, the event queue and the bindings: the same for every implementation. */
#include <string.h>
#include "retro_window_priv.h"

#define QUEUE 8

rwin_control rwin_controls[RWIN_MAX_CONTROLS];
rwin_frame rwin_frames[RWIN_MAX_WINDOWS];
int rwin_count_controls;
int rwin_current = -1;
int rwin_focus_id = -1;

#define ROW_SIZE (RWIN_TEXT_SIZE > 33 ? 49 : RWIN_TEXT_SIZE)
static struct { unsigned char control; char text[ROW_SIZE]; } rows[RWIN_MAX_ITEMS];
static int row_count;

static struct { unsigned char type; int id, key; } queue[QUEUE];
static unsigned char head, count;

static struct { unsigned char type; int id, handler; } bindings[RWIN_MAX_BINDINGS];
static int binding_count;

static unsigned int timer_every, timer_next;
static unsigned char quitting;

static void copy(char *to, const char *from, int size)
{
    int i;
    for (i = 0; i < size - 1 && from[i]; ++i) to[i] = from[i];
    to[i] = 0;
}

static int valid(int id)
{
    return id >= 0 && id < RWIN_MAX_CONTROLS && (rwin_controls[id].flags & RWIN_F_USED);
}

static void changed(int id)
{
    rwin_controls[id].flags |= RWIN_F_DIRTY;
    if (rwin_current >= 0 && rwin_controls[id].window == rwin_current) rwx_changed(id);
}

void rwin_window(int window, const char *title, int x, int y, int width, int height)
{
    rwin_frame *frame;
    if (window < 0 || window >= RWIN_MAX_WINDOWS) return;
    frame = &rwin_frames[window];
    frame->used = 1;
    frame->x = x;
    frame->y = y;
    frame->width = width;
    frame->height = height;
    copy(frame->title, title, RWIN_TEXT_SIZE);
}

void rwin_add(int window, int id, unsigned char kind, const char *text, int x, int y, int width, int height)
{
    rwin_control *c;
    int length = (int)strlen(text);
    if (id < 0 || id >= RWIN_MAX_CONTROLS) return;
    c = &rwin_controls[id];
    memset(c, 0, sizeof *c);
    c->kind = kind;
    c->window = (unsigned char)window;
    c->flags = RWIN_F_USED | RWIN_F_ENABLED | RWIN_F_VISIBLE | RWIN_F_DIRTY;
    c->color = c->backcolor = RCON_KEEP;
    c->x = x;
    c->y = y;
    c->maximum = 100;
    if (width <= 0) {
        width = kind == RWIN_BUTTON ? length + 4 :
                kind == RWIN_CHECKBOX || kind == RWIN_RADIO ? length + 4 :
                kind == RWIN_SLIDER || kind == RWIN_PROGRESS || kind == RWIN_TEXTBOX || kind == RWIN_LISTBOX ? 16 :
                kind == RWIN_PANEL ? length + 4 : length;
    }
    if (height <= 0) height = kind == RWIN_LISTBOX ? 4 : kind == RWIN_PANEL ? 3 : 1;
    c->width = width;
    c->height = height;
    if (kind == RWIN_RADIO) c->maximum = 0;
    copy(c->text, text, RWIN_TEXT_SIZE);
    if (id >= rwin_count_controls) rwin_count_controls = id + 1;
    changed(id);
}

int rwin_shown(void)
{
    return rwin_current;
}

void rwin_show(int window)
{
    int i;
    if (window < 0 || window >= RWIN_MAX_WINDOWS || !rwin_frames[window].used) return;
    rwin_current = window;
    rwin_focus_id = -1;
    for (i = 0; i < rwin_count_controls; ++i) rwin_controls[i].flags |= RWIN_F_DIRTY;
    rwx_show();
}

void rwin_hide(void)
{
    if (rwin_current < 0) return;
    rwin_current = -1;
    rwin_focus_id = -1;
    rwx_hide();
}

void rwin_close(void)
{
    rwin_current = -1;
    rwin_focus_id = -1;
    rwx_close();
}

void rwin_set(int id, unsigned char property, int value)
{
    rwin_control *c;
    int i;
    if (!valid(id)) return;
    c = &rwin_controls[id];
    switch (property) {
    case RWIN_P_VALUE:
        if (c->kind == RWIN_CHECKBOX || c->kind == RWIN_RADIO || c->kind == RWIN_MENUITEM) {
            value = value != 0;
            if (value && c->kind == RWIN_RADIO) {
                /* One of a group at a time. */
                for (i = 0; i < rwin_count_controls; ++i) {
                    rwin_control *other = &rwin_controls[i];
                    if (i != id && other->kind == RWIN_RADIO && other->window == c->window && other->maximum == c->maximum &&
                        other->value) {
                        other->value = 0;
                        changed(i);
                    }
                }
            }
        } else if (c->kind == RWIN_LISTBOX) {
            if (value < 0 || value > rwin_get(id, RWIN_P_COUNT)) value = 0;
        } else if (c->kind == RWIN_SLIDER || c->kind == RWIN_PROGRESS) {
            if (value < c->minimum) value = c->minimum;
            if (value > c->maximum) value = c->maximum;
        }
        c->value = value;
        break;
    case RWIN_P_MIN: c->minimum = value; break;
    case RWIN_P_MAX: c->maximum = value; break;
    case RWIN_P_ENABLED:
        c->flags = (unsigned char)(value ? c->flags | RWIN_F_ENABLED : c->flags & ~RWIN_F_ENABLED);
        break;
    case RWIN_P_VISIBLE:
        c->flags = (unsigned char)(value ? c->flags | RWIN_F_VISIBLE : c->flags & ~RWIN_F_VISIBLE);
        if (c->window == rwin_current) {
            rwx_show();
            return;
        }
        break;
    case RWIN_P_FOCUS:
        if (value) {
            i = rwin_focus_id;
            rwin_focus_id = id;
            if (i >= 0) changed(i);
        }
        break;
    case RWIN_P_X: c->x = value; break;
    case RWIN_P_Y: c->y = value; break;
    case RWIN_P_WIDTH: c->width = value; break;
    case RWIN_P_HEIGHT: c->height = value; break;
    case RWIN_P_COLOR: c->color = (unsigned char)value; break;
    case RWIN_P_BACKCOLOR: c->backcolor = (unsigned char)value; break;
    default: return;
    }
    if ((property >= RWIN_P_X && property <= RWIN_P_HEIGHT) && c->window == rwin_current) {
        rwx_show();
        return;
    }
    changed(id);
}

int rwin_get(int id, unsigned char property)
{
    rwin_control *c;
    int i, n;
    if (!valid(id)) return 0;
    c = &rwin_controls[id];
    switch (property) {
    case RWIN_P_VALUE: return c->value;
    case RWIN_P_MIN: return c->minimum;
    case RWIN_P_MAX: return c->maximum;
    case RWIN_P_ENABLED: return (c->flags & RWIN_F_ENABLED) != 0;
    case RWIN_P_VISIBLE: return (c->flags & RWIN_F_VISIBLE) != 0;
    case RWIN_P_FOCUS: return rwin_focus_id == id;
    case RWIN_P_X: return c->x;
    case RWIN_P_Y: return c->y;
    case RWIN_P_WIDTH: return c->width;
    case RWIN_P_HEIGHT: return c->height;
    case RWIN_P_COLOR: return c->color;
    case RWIN_P_BACKCOLOR: return c->backcolor;
    case RWIN_P_COUNT:
        for (i = 0, n = 0; i < row_count; ++i)
            if (rows[i].control == id) ++n;
        return n;
    default: return 0;
    }
}

void rwin_set_text(int id, const char *text)
{
    if (!valid(id)) return;
    copy(rwin_controls[id].text, text, RWIN_TEXT_SIZE);
    changed(id);
}

const char *rwin_text(int id)
{
    return valid(id) ? rwin_controls[id].text : "";
}

void rwin_set_title(int window, const char *title)
{
    if (window < 0 || window >= RWIN_MAX_WINDOWS) return;
    copy(rwin_frames[window].title, title, RWIN_TEXT_SIZE);
    if (window == rwin_current) rwx_title();
}

void rwin_add_item(int id, const char *text)
{
    if (!valid(id) || row_count >= RWIN_MAX_ITEMS) return;
    rows[row_count].control = (unsigned char)id;
    copy(rows[row_count].text, text, ROW_SIZE);
    ++row_count;
    changed(id);
}

void rwin_clear_items(int id)
{
    int i, to;
    if (!valid(id)) return;
    for (i = 0, to = 0; i < row_count; ++i)
        if (rows[i].control != id) memcpy(&rows[to++], &rows[i], sizeof rows[0]);
    row_count = to;
    rwin_controls[id].value = 0;
    changed(id);
}

const char *rwin_row_text(int id, int row)
{
    int i;
    for (i = 0; i < row_count; ++i)
        if (rows[i].control == id && --row == 0) return rows[i].text;
    return 0;
}

const char *rwin_item(int id, int row)
{
    const char *text = rwin_row_text(id, row);
    return text ? text : "";
}

void rwin_on(unsigned char event, int id, int handler)
{
    int i;
    for (i = 0; i < binding_count; ++i) {
        if (bindings[i].type == event && bindings[i].id == id) {
            bindings[i].handler = handler;
            return;
        }
    }
    if (binding_count >= RWIN_MAX_BINDINGS) return;
    bindings[binding_count].type = event;
    bindings[binding_count].id = id;
    bindings[binding_count].handler = handler;
    ++binding_count;
}

void rwin_push(unsigned char type, int id, int key)
{
    unsigned char at;
    if (count >= QUEUE) return;
    at = (unsigned char)((head + count) % QUEUE);
    queue[at].type = type;
    queue[at].id = id;
    queue[at].key = key;
    ++count;
}

void rwin_timer(unsigned int seconds)
{
    timer_every = seconds;
    timer_next = rwx_seconds() + seconds;
}

void rwin_quit(void)
{
    quitting = 1;
}

unsigned char rwin_wait(rwin_event *event, unsigned char block)
{
    int i, exact;
    event->type = RWIN_NONE;
    event->id = -1;
    event->key = 0;
    event->handler = 0;
    for (;;) {
        if (quitting) {
            quitting = 0;
            event->type = RWIN_QUIT;
            return RWIN_QUIT;
        }
        if (count) break;
        if (timer_every && rwx_seconds() >= timer_next) {
            timer_next = rwx_seconds() + timer_every;
            rwin_push(RWIN_TIMER, -1, 0);
            continue;
        }
        rwx_poll(block);
        if (!count && !block) return RWIN_NONE;
    }
    event->type = queue[head].type;
    event->id = queue[head].id;
    event->key = queue[head].key;
    head = (unsigned char)((head + 1) % QUEUE);
    --count;
    /* A binding for this control wins over one for any control. */
    exact = 0;
    for (i = 0; i < binding_count; ++i) {
        if (bindings[i].type != event->type) continue;
        if (bindings[i].id == event->id) {
            event->handler = bindings[i].handler;
            exact = 1;
        } else if (bindings[i].id == -1 && !exact) {
            event->handler = bindings[i].handler;
        }
    }
    return event->type;
}

void rwin_message(const char *title, const char *text)
{
    rwx_message(title, text);
}

int rwin_confirm(const char *title, const char *text)
{
    return rwx_confirm(title, text);
}

int rwin_input(const char *title, const char *prompt, char *buffer, int size)
{
    return rwx_input(title, prompt, buffer, size);
}
