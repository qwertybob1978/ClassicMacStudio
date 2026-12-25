/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Windows and controls drawn with characters on a surface of cells (retro_window_surface.h): keyboard focus, mouse
 * clicks, menus and dialogs. A focused control shows angle brackets, a disabled one loses its brackets, so the state is
 * visible on a one colour screen too. */
#include <string.h>
#include "retro_window_surface.h"

#define LINE_MAX_CELLS 80

static int origin_x, origin_y, columns, lines;   /* the work area */
static unsigned char opened, full = 1, in_dialog;
static int shown_frame = -1;
static int open_menu = -1, highlighted = -1;
static char line[LINE_MAX_CELLS + 1];
static int line_used;

/* ---- text helpers ---- */

static void start(void)
{
    line_used = 0;
}

static void add(const char *text, int limit)
{
    while (*text && limit-- > 0 && line_used < LINE_MAX_CELLS) line[line_used++] = *text++;
}

static void fill(char c, int cells)
{
    while (cells-- > 0 && line_used < LINE_MAX_CELLS) line[line_used++] = c;
}

static void add_number(int value)
{
    char digits[7];
    int n = 0;
    unsigned int left = value < 0 ? 0u - (unsigned int)value : (unsigned int)value;
    do {
        digits[n++] = (char)('0' + left % 10u);
        left /= 10u;
    } while (left);
    if (value < 0) fill('-', 1);
    while (n) fill(digits[--n], 1);
}

/* Writes the line at a cell of the work area, clipped to it. */
static void put(int x, int y, unsigned char color, unsigned char backcolor)
{
    int length = line_used, skip = 0;
    if (y < 0 || y >= lines || x >= columns) return;
    if (x < 0) {
        skip = -x;
        x = 0;
    }
    length -= skip;
    if (x + length > columns) length = columns - x;
    if (length > 0) rws_text(origin_x + x, origin_y + y, line + skip, length, color, backcolor);
}

/* ---- menus ---- */

static int has_menus(void)
{
    int i;
    for (i = 0; i < rwin_count_controls; ++i)
        if (rwin_controls[i].kind == RWIN_MENU && rwin_controls[i].window == rwin_current &&
            (rwin_controls[i].flags & RWIN_F_VISIBLE))
            return 1;
    return 0;
}

static int bar_height(void)
{
    return !rws_native_menus && has_menus() ? 1 : 0;
}

/* The column of a menu title in the menu bar. */
static int menu_column(int menu)
{
    int i, x = 0;
    for (i = 0; i < menu; ++i)
        if (rwin_controls[i].kind == RWIN_MENU && rwin_controls[i].window == rwin_current &&
            (rwin_controls[i].flags & RWIN_F_VISIBLE))
            x += (int)strlen(rwin_controls[i].text) + 3;
    return x;
}

/* The next visible item of a menu after `after` (-1: the first), or -1. */
static int next_item(int menu, int after)
{
    int i;
    for (i = (after < 0 ? menu : after) + 1; i < rwin_count_controls; ++i) {
        rwin_control *c = &rwin_controls[i];
        if (!(c->flags & RWIN_F_USED) || c->window != rwin_current) continue;
        if (c->kind == RWIN_MENU) break;
        if (c->kind == RWIN_MENUITEM && (c->flags & RWIN_F_VISIBLE)) return i;
    }
    return -1;
}

static int menu_width(int menu)
{
    int i = -1, width = 8, length;
    while ((i = next_item(menu, i)) >= 0) {
        length = (int)strlen(rwin_controls[i].text) + 4;
        if (length > width) width = length;
    }
    return width;
}

static void draw_dropdown(void)
{
    int i = -1, y = 1, x = menu_column(open_menu), width = menu_width(open_menu);
    if (x + width > columns) x = columns - width;
    while ((i = next_item(open_menu, i)) >= 0) {
        rwin_control *c = &rwin_controls[i];
        start();
        fill(i == highlighted ? '>' : '|', 1);
        fill(c->value ? '*' : ' ', 1);
        add(c->flags & RWIN_F_ENABLED ? c->text : "-", width - 3);
        fill(' ', width - 1 - line_used);
        fill(i == highlighted ? '<' : '|', 1);
        put(x, y++, RCON_KEEP, RCON_KEEP);
    }
    start();
    fill('+', 1);
    fill('-', width - 2);
    fill('+', 1);
    put(x, y, RCON_KEEP, RCON_KEEP);
}

/* ---- controls ---- */

static int focusable(int id)
{
    rwin_control *c;
    if (id < 0 || id >= rwin_count_controls) return 0;
    c = &rwin_controls[id];
    if ((c->flags & (RWIN_F_USED | RWIN_F_ENABLED | RWIN_F_VISIBLE)) != (RWIN_F_USED | RWIN_F_ENABLED | RWIN_F_VISIBLE))
        return 0;
    if (c->window != rwin_current) return 0;
    if (c->kind == RWIN_MENU) return !rws_native_menus;
    return c->kind >= RWIN_BUTTON && c->kind <= RWIN_SLIDER;
}

static void draw_control(int id)
{
    rwin_control *c = &rwin_controls[id];
    unsigned char focus = id == rwin_focus_id && !in_dialog;
    unsigned char on = (c->flags & RWIN_F_ENABLED) != 0;
    unsigned char color = on ? c->color : 8, back = c->backcolor;
    int width = c->width, row, at, length, rows_count, top;
    const char *item;
    int y = c->y + bar_height();
    c->flags &= (unsigned char)~RWIN_F_DIRTY;
    if (c->window != rwin_current || !(c->flags & RWIN_F_VISIBLE)) return;
    start();
    switch (c->kind) {
    case RWIN_LABEL:
        length = (int)strlen(c->text);
        if (width <= 0) {
            /* A label without a width grows with its text; the widest text seen is cleared. */
            if (length > c->minimum) c->minimum = length;
            width = c->minimum;
        }
        add(c->text, width);
        fill(' ', width - line_used);
        put(c->x, y, color, back);
        break;
    case RWIN_BUTTON:
        fill(!on ? ' ' : focus ? '>' : '[', 1);
        length = (int)strlen(c->text);
        fill(' ', (width - 2 - length) / 2);
        add(c->text, width - line_used - 1);
        fill(' ', width - 1 - line_used);
        fill(!on ? ' ' : focus ? '<' : ']', 1);
        for (row = 0; row < c->height; ++row) {
            if (row == c->height / 2) {
                put(c->x, y + row, color, back);
            } else {
                char keep[LINE_MAX_CELLS];
                int used = line_used;
                memcpy(keep, line, (size_t)used);
                start();
                fill(!on ? ' ' : focus ? '>' : '[', 1);
                fill(' ', width - 2);
                fill(!on ? ' ' : focus ? '<' : ']', 1);
                put(c->x, y + row, color, back);
                memcpy(line, keep, (size_t)used);
                line_used = used;
            }
        }
        break;
    case RWIN_CHECKBOX:
    case RWIN_RADIO:
        fill(!on ? ' ' : focus ? '>' : c->kind == RWIN_RADIO ? '(' : '[', 1);
        fill(c->value ? (c->kind == RWIN_RADIO ? 'o' : 'x') : ' ', 1);
        fill(!on ? ' ' : focus ? '<' : c->kind == RWIN_RADIO ? ')' : ']', 1);
        fill(' ', 1);
        add(c->text, width - 4);
        fill(' ', width - line_used);
        put(c->x, y, color, back);
        break;
    case RWIN_TEXTBOX:
        length = (int)strlen(c->text);
        /* The end of a long text is shown. */
        at = length > width - 1 ? length - (width - 1) : 0;
        add(c->text + at, width);
        if (focus) fill('_', 1);
        fill(focus || !on ? ' ' : '.', width - line_used);
        put(c->x, y, color, back);
        break;
    case RWIN_LISTBOX:
        rows_count = rwin_get(id, RWIN_P_COUNT);
        top = c->value > c->height ? c->value - c->height : 0;
        for (row = 0; row < c->height; ++row) {
            start();
            at = top + row + 1;
            fill(at == c->value ? (focus ? '>' : '*') : ' ', 1);
            item = at <= rows_count ? rwin_row_text(id, at) : 0;
            if (item) add(item, width - 2);
            fill(' ', width - 1 - line_used);
            fill(row == 0 && top > 0 ? '^' : row == c->height - 1 && top + c->height < rows_count ? 'v' : '|', 1);
            put(c->x, y + row, color, back);
        }
        break;
    case RWIN_SLIDER:
    case RWIN_PROGRESS:
        length = width - 2;
        if (length < 1) length = 1;
        at = c->maximum > c->minimum
            ? (int)((long)(c->value - c->minimum) * (c->kind == RWIN_SLIDER ? length - 1 : length) / (c->maximum - c->minimum))
            : 0;
        fill(c->kind == RWIN_SLIDER && focus ? '<' : '[', 1);
        if (c->kind == RWIN_SLIDER) {
            fill('-', at);
            fill('O', 1);
            fill('-', length - 1 - at);
        } else {
            fill('#', at);
            fill('.', length - at);
        }
        fill(c->kind == RWIN_SLIDER && focus ? '>' : ']', 1);
        if (c->kind == RWIN_SLIDER) {
            fill(' ', 1);
            add_number(c->value);
            fill(' ', 4);
        }
        put(c->x, y, color, back);
        break;
    case RWIN_PANEL:
        fill('+', 1);
        fill('-', 1);
        add(c->text, width - 3);
        fill('-', width - 1 - line_used);
        fill('+', 1);
        put(c->x, y, color, back);
        for (row = 1; row < c->height - 1; ++row) {
            start();
            fill('|', 1);
            put(c->x, y + row, color, back);
            put(c->x + width - 1, y + row, color, back);
        }
        if (c->height > 1) {
            start();
            fill('+', 1);
            fill('-', width - 2);
            fill('+', 1);
            put(c->x, y + c->height - 1, color, back);
        }
        break;
    case RWIN_MENU:
        if (rws_native_menus) break;
        fill(focus || id == open_menu ? '>' : '[', 1);
        add(c->text, 20);
        fill(focus || id == open_menu ? '<' : ']', 1);
        put(menu_column(id), 0, color, back);
        break;
    default:
        break;
    }
}

/* Brings the surface up to date. */
static void flush(void)
{
    int i;
    unsigned char drew = 0;
    if (rwin_current < 0 || !opened) return;
    if (rwin_focus_id >= 0 && !focusable(rwin_focus_id)) rwin_focus_id = -1;
    if (rwin_focus_id < 0) {
        /* Controls first: the menu bar has the focus only when the window has nothing else. */
        for (i = 0; i < rwin_count_controls && !(focusable(i) && rwin_controls[i].kind != RWIN_MENU); ++i) {}
        if (i == rwin_count_controls)
            for (i = 0; i < rwin_count_controls && !focusable(i); ++i) {}
        if (i < rwin_count_controls) {
            rwin_focus_id = i;
            rwin_controls[i].flags |= RWIN_F_DIRTY;
        }
    }
    if (full) rws_clear();
    for (i = 0; i < rwin_count_controls; ++i) {
        if (!(rwin_controls[i].flags & RWIN_F_USED) || rwin_controls[i].window != rwin_current) continue;
        if (full || (rwin_controls[i].flags & RWIN_F_DIRTY)) {
            draw_control(i);
            drew = 1;
        }
    }
    if (open_menu >= 0 && (full || drew)) draw_dropdown();
    if (full || drew) rws_present();
    full = 0;
}

static void open_surface(const rwin_frame *frame)
{
    if (opened) rws_close();
    rws_open(frame, &origin_x, &origin_y, &columns, &lines);
    if (columns > LINE_MAX_CELLS) columns = LINE_MAX_CELLS;
    opened = 1;
    full = 1;
}

void rwx_show(void)
{
    if (!opened || shown_frame != rwin_current) {
        open_surface(&rwin_frames[rwin_current]);
        shown_frame = rwin_current;
        open_menu = -1;
    }
    full = 1;
}

void rwx_hide(void)
{
    if (opened) {
        rws_clear();
        rws_present();
    }
    open_menu = -1;
    full = 1;
}

void rwx_close(void)
{
    if (opened) {
        /* Leaves what the window showed behind for one last frame. */
        rws_close();
        opened = 0;
    }
    shown_frame = -1;
}

void rwx_changed(int id)
{
    (void)id;
}

void rwx_title(void)
{
    if (opened && rwin_current >= 0) {
        rws_title(rwin_frames[rwin_current].title);
        full = 1;
    }
}

unsigned int rwx_seconds(void)
{
    return rws_seconds();
}

/* ---- input ---- */

static void dirty(int id)
{
    if (id >= 0) rwin_controls[id].flags |= RWIN_F_DIRTY;
}

static void focus_to(int id)
{
    dirty(rwin_focus_id);
    rwin_focus_id = id;
    dirty(id);
}

static void move_focus(int step)
{
    int i, at = rwin_focus_id;
    for (i = 0; i < rwin_count_controls; ++i) {
        at += step;
        if (at >= rwin_count_controls) at = 0;
        if (at < 0) at = rwin_count_controls - 1;
        if (focusable(at)) {
            focus_to(at);
            return;
        }
    }
}

static void close_menu(void)
{
    open_menu = -1;
    highlighted = -1;
    full = 1;
}

static void show_menu(int menu)
{
    open_menu = menu;
    highlighted = next_item(menu, -1);
    full = 1;
}

static void choose(int item)
{
    close_menu();
    if (item >= 0 && (rwin_controls[item].flags & RWIN_F_ENABLED)) rwin_push(RWIN_CLICK, item, 0);
}

static void set_value(int id, int value)
{
    int before = rwin_controls[id].value;
    rwin_set(id, RWIN_P_VALUE, value);
    if (rwin_controls[id].value != before) rwin_push(RWIN_CHANGE, id, 0);
}

static void use(int id)
{
    rwin_control *c = &rwin_controls[id];
    switch (c->kind) {
    case RWIN_BUTTON:
        rwin_push(RWIN_CLICK, id, 0);
        break;
    case RWIN_CHECKBOX:
        rwin_push(RWIN_CLICK, id, 0);
        set_value(id, !c->value);
        break;
    case RWIN_RADIO:
        rwin_push(RWIN_CLICK, id, 0);
        set_value(id, 1);
        break;
    case RWIN_TEXTBOX:
    case RWIN_LISTBOX:
        rwin_push(RWIN_SELECT, id, 0);
        break;
    case RWIN_MENU:
        show_menu(id);
        break;
    default:
        break;
    }
}

static void next_menu(int step)
{
    int i, at = open_menu;
    for (i = 0; i < rwin_count_controls; ++i) {
        at += step;
        if (at >= rwin_count_controls) at = 0;
        if (at < 0) at = rwin_count_controls - 1;
        if (rwin_controls[at].kind == RWIN_MENU && focusable(at)) {
            focus_to(at);
            show_menu(at);
            return;
        }
    }
}

static void menu_key(int key)
{
    int i, previous = -1;
    if (key == RCON_KEY_ESCAPE) {
        close_menu();
    } else if (key == RCON_KEY_ENTER || key == ' ') {
        choose(highlighted);
    } else if (key == RCON_KEY_DOWN || key == 9) {
        i = next_item(open_menu, highlighted);
        highlighted = i >= 0 ? i : next_item(open_menu, -1);
        full = 1;
    } else if (key == RCON_KEY_UP) {
        for (i = next_item(open_menu, -1); i >= 0 && i != highlighted; i = next_item(open_menu, i)) previous = i;
        if (previous < 0)
            for (i = next_item(open_menu, -1); i >= 0; i = next_item(open_menu, i)) previous = i;
        highlighted = previous;
        full = 1;
    } else if (key == RCON_KEY_LEFT) {
        next_menu(-1);
    } else if (key == RCON_KEY_RIGHT) {
        next_menu(1);
    }
}

static void key_press(int key)
{
    rwin_control *c;
    int id = rwin_focus_id, length, step;
    char text[RWIN_TEXT_SIZE];
    if (open_menu >= 0) {
        menu_key(key);
        return;
    }
    if (key == RCON_KEY_ESCAPE) {
        rwin_push(RWIN_CLOSE, rwin_current, 0);
        return;
    }
    if (key == 9) {
        move_focus(1);
        return;
    }
    if (id < 0) {
        rwin_push(RWIN_KEY, -1, key);
        return;
    }
    c = &rwin_controls[id];
    if (c->kind == RWIN_TEXTBOX) {
        length = (int)strlen(c->text);
        if (key == RCON_KEY_BACKSPACE || key == 127) {
            if (!length) return;
            c->text[length - 1] = 0;
        } else if (key >= 32 && key <= 126) {
            if (length >= RWIN_TEXT_SIZE - 1) return;
            memcpy(text, c->text, (size_t)length);
            text[length] = (char)key;
            text[length + 1] = 0;
            memcpy(c->text, text, (size_t)length + 2);
        } else {
            goto navigation;
        }
        dirty(id);
        rwin_push(RWIN_CHANGE, id, 0);
        return;
    }
    if (c->kind == RWIN_LISTBOX && (key == RCON_KEY_UP || key == RCON_KEY_DOWN)) {
        step = c->value + (key == RCON_KEY_DOWN ? 1 : -1);
        if (step >= 1 && step <= rwin_get(id, RWIN_P_COUNT)) set_value(id, step);
        return;
    }
    if (c->kind == RWIN_SLIDER && (key == RCON_KEY_LEFT || key == RCON_KEY_RIGHT)) {
        step = (c->maximum - c->minimum) / 10;
        if (step < 1) step = 1;
        set_value(id, c->value + (key == RCON_KEY_RIGHT ? step : -step));
        return;
    }
    if (c->kind == RWIN_MENU && key == RCON_KEY_DOWN) {
        show_menu(id);
        return;
    }
    if (key == RCON_KEY_ENTER || key == ' ') {
        use(id);
        return;
    }
navigation:
    if (key == RCON_KEY_ENTER) use(id);
    else if (key == RCON_KEY_DOWN || key == RCON_KEY_RIGHT) move_focus(1);
    else if (key == RCON_KEY_UP || key == RCON_KEY_LEFT) move_focus(-1);
    else rwin_push(RWIN_KEY, -1, key);
}

static void click(int x, int y)
{
    int i, width, row, left, value;
    x -= origin_x;
    y -= origin_y;
    if (open_menu >= 0) {
        left = menu_column(open_menu);
        width = menu_width(open_menu);
        if (left + width > columns) left = columns - width;
        for (i = next_item(open_menu, -1), row = 1; i >= 0; i = next_item(open_menu, i), ++row) {
            if (row == y && x >= left && x < left + width) {
                choose(i);
                return;
            }
        }
        close_menu();
        return;
    }
    for (i = rwin_count_controls - 1; i >= 0; --i) {
        rwin_control *c;
        int cx, cy, height;
        if (!focusable(i)) continue;
        c = &rwin_controls[i];
        cx = c->kind == RWIN_MENU ? menu_column(i) : c->x;
        cy = c->kind == RWIN_MENU ? 0 : c->y + bar_height();
        width = c->kind == RWIN_MENU ? (int)strlen(c->text) + 2 : c->width;
        height = c->kind == RWIN_MENU ? 1 : c->height;
        if (x < cx || x >= cx + width || y < cy || y >= cy + height) continue;
        focus_to(i);
        if (c->kind == RWIN_LISTBOX) {
            row = (c->value > c->height ? c->value - c->height : 0) + (y - cy) + 1;
            if (row <= rwin_get(i, RWIN_P_COUNT)) {
                if (row == c->value) {
                    rwin_push(RWIN_SELECT, i, 0);
                } else {
                    set_value(i, row);
                    rwin_push(RWIN_CLICK, i, 0);
                }
            }
        } else if (c->kind == RWIN_SLIDER) {
            value = width > 3
                ? c->minimum + (int)((long)(x - cx - 1) * (c->maximum - c->minimum) / (width - 3))
                : c->value;
            set_value(i, value);
        } else if (c->kind != RWIN_TEXTBOX) {
            use(i);
        }
        return;
    }
}

void rwx_poll(unsigned char block)
{
    rws_event event;
    flush();
    rws_poll(&event, block);
    switch (event.type) {
    case RWS_KEY:
        if (rwin_current >= 0) key_press(event.key);
        break;
    case RWS_CLICK:
        if (rwin_current >= 0) click(event.x, event.y);
        break;
    case RWS_CLOSE:
        if (rwin_current >= 0) rwin_push(RWIN_CLOSE, rwin_current, 0);
        break;
    case RWS_MENU:
        rwin_push(RWIN_CLICK, event.id, 0);
        break;
    case RWS_REDRAW:
        full = 1;
        break;
    default:
        break;
    }
    flush();
}

/* ---- dialogs ---- */

#define DIALOG_OK 0
#define DIALOG_YES_NO 1
#define DIALOG_INPUT 2

static unsigned char temporary;
static rwin_frame temporary_frame;

static int box_x, box_y, box_width;

static void box_line(int y, const char *text, int length, char side)
{
    start();
    fill(side, 1);
    fill(' ', 1);
    add(text, length);
    fill(' ', box_width - 1 - line_used);
    fill(side, 1);
    put(box_x, box_y + y, RCON_KEEP, RCON_KEEP);
}

static void box_edge(int y, const char *title)
{
    start();
    fill('+', 1);
    fill('=', 1);
    add(title, box_width - 4);
    fill('=', box_width - 1 - line_used);
    fill('+', 1);
    put(box_x, box_y + y, RCON_KEEP, RCON_KEEP);
}

/* Draws the box, then the buttons or the input field; returns the number of text rows. */
static int draw_box(const char *title, const char *text)
{
    int y = 1, width, length, rows_count = 0;
    const char *at = text;
    box_width = columns > 40 ? 40 : columns;
    box_x = (columns - box_width) / 2;
    width = box_width - 4;
    /* The text is cut into rows at spaces. */
    while (*at) {
        for (length = 0; at[length] && at[length] != '\n' && length <= width; ++length) {}
        if (length > width) {
            for (length = width; length > 0 && at[length] != ' '; --length) {}
            if (!length) length = width;
        }
        at += length;
        while (*at == ' ') ++at;
        if (*at == '\n') ++at;
        ++rows_count;
        if (rows_count >= 8) break;
    }
    if (!rows_count) rows_count = 1;
    box_y = (lines - rows_count - 4) / 2;
    if (box_y < 0) box_y = 0;
    box_edge(0, title);
    at = text;
    for (y = 1; y <= rows_count; ++y) {
        for (length = 0; at[length] && at[length] != '\n' && length <= width; ++length) {}
        if (length > width) {
            for (length = width; length > 0 && at[length] != ' '; --length) {}
            if (!length) length = width;
        }
        box_line(y, at, length, '|');
        at += length;
        while (*at == ' ') ++at;
        if (*at == '\n') ++at;
    }
    return rows_count;
}

static void dialog_begin(const char *title)
{
    temporary = 0;
    if (!opened) {
        temporary_frame.used = 1;
        temporary_frame.width = 40;
        temporary_frame.height = 12;
        strncpy(temporary_frame.title, title, RWIN_TEXT_SIZE - 1);
        open_surface(&temporary_frame);
        temporary = 1;
        rws_clear();
    } else {
        flush();
    }
    in_dialog = 1;
}

static void dialog_end(void)
{
    in_dialog = 0;
    full = 1;
    if (temporary) {
        rws_close();
        opened = 0;
        shown_frame = -1;
    } else {
        flush();
    }
}

static int dialog(unsigned char kind, const char *title, const char *text, char *buffer, int size)
{
    rws_event event;
    int rows_count, choice = 1, length, result = -1, answer_x[2], answer_y, width, at;
    answer_x[0] = answer_x[1] = 0;
    dialog_begin(title);
    rows_count = draw_box(title, text);
    length = buffer ? (int)strlen(buffer) : 0;
    while (result < 0) {
        start();
        box_line(rows_count + 1, "", 0, '|');
        width = box_width - 4;
        answer_y = rows_count + 2;
        if (kind == DIALOG_INPUT) {
            at = length > width - 1 ? length - (width - 1) : 0;
            start();
            fill('|', 1);
            fill(' ', 1);
            add(buffer + at, width - 1);
            fill('_', 1);
            fill('.', width - (line_used - 2));
            fill(' ', 1);
            fill('|', 1);
            put(box_x, box_y + answer_y, RCON_KEEP, RCON_KEEP);
        } else {
            start();
            fill('|', 1);
            fill(' ', 1);
            answer_x[0] = box_x + line_used;
            fill(choice == 1 ? '>' : '[', 1);
            add(kind == DIALOG_YES_NO ? " Yes " : " OK ", 6);
            fill(choice == 1 ? '<' : ']', 1);
            answer_x[1] = box_x + line_used + 1;
            if (kind == DIALOG_YES_NO) {
                fill(' ', 1);
                fill(choice == 0 ? '>' : '[', 1);
                add(" No ", 4);
                fill(choice == 0 ? '<' : ']', 1);
            }
            fill(' ', box_width - 1 - line_used);
            fill('|', 1);
            put(box_x, box_y + answer_y, RCON_KEEP, RCON_KEEP);
        }
        box_edge(answer_y + 1, "");
        rws_present();
        do {
            rws_poll(&event, 1);
        } while (event.type == RWS_NONE);
        if (event.type == RWS_CLOSE) {
            result = 0;
        } else if (event.type == RWS_CLICK) {
            int x = event.x - origin_x, y = event.y - origin_y;
            if (y == box_y + answer_y && kind != DIALOG_INPUT) {
                if (x >= answer_x[0] && x < answer_x[1]) result = 1;
                else if (kind == DIALOG_YES_NO && x >= answer_x[1] && x < answer_x[1] + 6) result = 0;
            }
        } else if (event.type == RWS_REDRAW) {
            rows_count = draw_box(title, text);
        } else if (event.type == RWS_KEY) {
            if (event.key == RCON_KEY_ESCAPE) {
                result = kind == DIALOG_OK;
            } else if (event.key == RCON_KEY_ENTER) {
                result = kind == DIALOG_YES_NO ? choice : 1;
            } else if (kind == DIALOG_INPUT) {
                if ((event.key == RCON_KEY_BACKSPACE || event.key == 127) && length) {
                    buffer[--length] = 0;
                } else if (event.key >= 32 && event.key <= 126 && length < size - 1) {
                    buffer[length++] = (char)event.key;
                    buffer[length] = 0;
                }
            } else if (event.key == ' ') {
                result = kind == DIALOG_YES_NO ? choice : 1;
            } else if (kind == DIALOG_YES_NO) {
                if (event.key == 'y' || event.key == 'Y') result = 1;
                else if (event.key == 'n' || event.key == 'N') result = 0;
                else choice = !choice;
            }
        }
    }
    dialog_end();
    return result;
}

void rwx_message(const char *title, const char *text)
{
    if (rws_message(title, text, 0) == -2) dialog(DIALOG_OK, title, text, 0, 0);
    else full = 1;
}

int rwx_confirm(const char *title, const char *text)
{
    int result = rws_message(title, text, 1);
    if (result == -2) return dialog(DIALOG_YES_NO, title, text, 0, 0);
    full = 1;
    return result;
}

int rwx_input(const char *title, const char *prompt, char *buffer, int size)
{
    int result = rws_input(title, prompt, buffer, size);
    if (result == -2) return dialog(DIALOG_INPUT, title, prompt, buffer, size);
    full = 1;
    return result;
}
