/*
 * desk.h in a window of the DOS desktop: the desktop editions of the word processor and the spreadsheet (wp_desk.c and
 * ss_desk.c) run unchanged. The window is one 1-bit surface: a menu bar (F2 or a click opens it) above the program's
 * work area, text in the BIOS 8 x 8 font, and dialogs drawn in the window. desk.h's canvas is not implemented.
 */
#include <string.h>
#include <i86.h>
#include "desk.h"
#include "dwm.h"

#define KEY_F2 0x13C

static DwmWindow *window;
static unsigned char __far *surface;
static int width, height, stride, line_height, bar_height;
static int surface_width, surface_height;              /* what the surface was allocated for */
static int origin_y;                                    /* top of the work area in the surface */
static int clip_left, clip_top, clip_right, clip_bottom;
static const desk_menu *menu_list;
static void (*painter)(void);
static int dragging, drag_x, drag_y;

/* ---- drawing into the surface (1 = lit = white paper) ------------------------------------------------------ */

static void set_clip(int left, int top, int right, int bottom)
{
    clip_left = left < 0 ? 0 : left;
    clip_top = top < 0 ? 0 : top;
    clip_right = right > width ? width : right;
    clip_bottom = bottom > height ? height : bottom;
}

static void fill(int x, int y, int w, int h, int colour)
{
    int right = x + w, bottom = y + h, row, first, last;
    if (x < clip_left) x = clip_left;
    if (y < clip_top) y = clip_top;
    if (right > clip_right) right = clip_right;
    if (bottom > clip_bottom) bottom = clip_bottom;
    if (surface == NULL || x >= right || y >= bottom) return;
    first = x >> 3;
    last = (right - 1) >> 3;
    for (row = y; row < bottom; ++row) {
        unsigned char __far *line = surface + (unsigned)row * (unsigned)stride;
        unsigned char value = colour == DESK_WHITE ? 0xFF : colour == DESK_GREY ? ((row & 1) ? 0x55 : 0xAA) : 0;
        unsigned char left_mask = (unsigned char)(0xFF >> (x & 7));
        unsigned char right_mask = (unsigned char)(0xFF << (7 - ((right - 1) & 7)));
        if (first == last) {
            unsigned char mask = left_mask & right_mask;
            line[first] = (unsigned char)((line[first] & ~mask) | (value & mask));
            continue;
        }
        line[first] = (unsigned char)((line[first] & ~left_mask) | (value & left_mask));
        if (last - first > 1) _fmemset(line + first + 1, value, (unsigned)(last - first - 1));
        line[last] = (unsigned char)((line[last] & ~right_mask) | (value & right_mask));
    }
}

static void text(int x, int y, const char *string, int length, int colour, int style)
{
    /* The BIOS 8 x 8 font of the first 128 characters. */
    const unsigned char __far *font = (const unsigned char __far *)MK_FP(0xF000, 0xFA6E);
    int white = colour == DESK_WHITE, row, i;
    if (surface == NULL) return;
    if (length < 0) length = (int)strlen(string);
    for (i = 0; i < length && string[i] != 0; ++i, x += 8) {
        unsigned char code = (unsigned char)string[i];
        if (code >= 128) code = '?';
        if (x < clip_left || x + 8 > clip_right) continue;
        for (row = 0; row < 8; ++row) {
            unsigned char bits = font[code * 8u + row];
            unsigned int shifted;
            unsigned char __far *at;
            if (y + row < clip_top || y + row >= clip_bottom) continue;
            if (style & DESK_BOLD) bits |= (unsigned char)(bits >> 1);
            if ((style & DESK_ITALIC) && row < 4) bits >>= 1;
            if ((style & DESK_UNDERLINE) && row == 7) bits = 0xFF;
            shifted = (unsigned int)(bits << 8) >> (x & 7);
            at = surface + (unsigned)(y + row) * (unsigned)stride + (x >> 3);
            if (white) at[0] |= (unsigned char)(shifted >> 8);
            else at[0] &= (unsigned char)~(shifted >> 8);
            if (x & 7) {
                if (white) at[1] |= (unsigned char)shifted;
                else at[1] &= (unsigned char)~shifted;
            }
        }
    }
}

void desk_fill(int x, int y, int w, int h, int colour) { fill(x, y + origin_y, w, h, colour); }

void desk_text(int x, int y, const char *string, int length, int colour, int style)
{
    text(x, y + origin_y, string, length, colour, style);
}

static int menu_x(int index)
{
    int i, x = 4;
    for (i = 0; i < index; ++i) x += (int)strlen(menu_list[i].title) * 8 + 16;
    return x;
}

static void draw_bar(int open)
{
    int i;
    set_clip(0, 0, width, height);
    fill(0, 0, width, bar_height - 1, DESK_WHITE);
    fill(0, bar_height - 1, width, 1, DESK_BLACK);
    for (i = 0; menu_list != NULL && menu_list[i].title != NULL; ++i) {
        int x = menu_x(i), w = (int)strlen(menu_list[i].title) * 8;
        if (i == open) fill(x - 4, 0, w + 8, bar_height - 1, DESK_BLACK);
        text(x, 1, menu_list[i].title, -1, i == open ? DESK_WHITE : DESK_BLACK, 0);
    }
}

static void paint(int left, int top, int right, int bottom)
{
    set_clip(left, top < origin_y ? origin_y : top, right, bottom);
    if (painter != NULL) painter();
    set_clip(0, 0, width, height);
}

static void repaint_all(void)
{
    draw_bar(-1);
    paint(0, origin_y, width, height);
    dwm_present(window, 0, height);
}

/* The window has a new size: the work area follows it, up to what the surface holds. */
static void resized(int new_width, int new_height)
{
    width = new_width < surface_width ? new_width : surface_width;
    height = new_height < surface_height ? new_height : surface_height;
    set_clip(0, 0, width, height);
    fill(0, 0, width, height, DESK_WHITE);
    (void)dwm_surface(window, surface, width, surface_height, stride);
}

/* ---- the window -------------------------------------------------------------------------------------------- */

int desk_open(const char *title, const desk_menu *menus, int wanted_width, int wanted_height, int scroll)
{
    const DwmScreen *screen = dwm_screen();
    (void)scroll;
    width = wanted_width > 0 && wanted_width < screen->width - 16 ? (wanted_width + 7) & ~7 : screen->width - 64;
    height = screen->height - screen->menu_height - 20;
    if (wanted_height > 0 && wanted_height < height) height = wanted_height;
    surface_width = (screen->width - 8) & ~7;
    surface_height = screen->height - screen->menu_height - 16;
    if (width > surface_width) width = surface_width;
    if (height > surface_height) height = surface_height;
    stride = surface_width / 8;
    line_height = screen->height > 300 ? 10 : 9;
    bar_height = line_height + 1;
    menu_list = menus;
    origin_y = menus != NULL ? bar_height : 0;
    dragging = 0;
    window = dwm_open(title, width, height);
    if (window == NULL) return -1;
    surface = dwm_surface(window, NULL, width, surface_height, stride);
    if (surface == NULL) return -1;
    /* The program's draw handler needs the character size it reads after this call: it paints on its first refresh. */
    draw_bar(-1);
    fill(0, origin_y, width, height - origin_y, DESK_WHITE);
    dwm_present(window, 0, height);
    return 0;
}

void desk_close(void) { surface = NULL; }
void desk_title(const char *title) { dwm_title(window, title); }
void desk_draw_handler(void (*draw)(void)) { painter = draw; }

void desk_size(int *w, int *h)
{
    *w = width;
    *h = height - origin_y;
}

int desk_char_width(void) { return 8; }
int desk_char_height(void) { return line_height; }

void desk_refresh(int x, int y, int w, int h)
{
    int top = y + origin_y, bottom = top + h;
    if (bottom > height) bottom = height;
    paint(x, top, x + w, bottom);
    dwm_present(window, top, bottom);
}

void desk_scroll_range(int total, int page, int position) { (void)total; (void)page; (void)position; }

/* ---- events ------------------------------------------------------------------------------------------------ */

static int shift_held(void) { return *(volatile unsigned char __far *)MK_FP(0x40, 0x17) & 3; }

static int desk_key(int code)
{
    if (code < 0x100) return code;
    switch (code & 0xFF) {
    case 0x48: return DESK_K_UP;
    case 0x50: return DESK_K_DOWN;
    case 0x4B: return DESK_K_LEFT;
    case 0x4D: return DESK_K_RIGHT;
    case 0x47: return DESK_K_HOME;
    case 0x4F: return DESK_K_END;
    case 0x53: return DESK_K_DELETE;
    default:
        return (code & 0xFF) >= 0x3B && (code & 0xFF) <= 0x44 ? DESK_K_F1 + (code & 0xFF) - 0x3B : 0;
    }
}

/* A drop-down menu; returns the chosen id or 0. Arrows move, Enter chooses, Esc or a click elsewhere closes. */
static int run_menu(int menu)
{
    DwmEvent event;
    int item = 0, count, menus_count = 0, i, x, w, h, chosen = 0;
    while (menu_list[menus_count].title != NULL) ++menus_count;
    for (;;) {
        const desk_item *items = menu_list[menu].items;
        for (count = 0; items[count].text != NULL; ++count) {}
        w = 0;
        for (i = 0; i < count; ++i)
            if ((int)strlen(items[i].text) * 8 > w) w = (int)strlen(items[i].text) * 8;
        w += 16;
        h = count * line_height + 4;
        x = menu_x(menu) - 4;
        if (x + w > width) x = width - w;
        repaint_all();
        draw_bar(menu);
        fill(x, bar_height - 1, w, h, DESK_BLACK);
        fill(x + 1, bar_height, w - 2, h - 2, DESK_WHITE);
        for (i = 0; i < count; ++i) {
            int y = bar_height + 1 + i * line_height;
            if (items[i].text[0] == '-') { fill(x + 4, y + line_height / 2, w - 8, 1, DESK_BLACK); continue; }
            if (i == item) fill(x + 1, y, w - 2, line_height, DESK_BLACK);
            text(x + 8, y + 1, items[i].text, -1, i == item ? DESK_WHITE : DESK_BLACK, 0);
        }
        dwm_present(window, 0, height);
        /* The highlight follows the pointer while it moves over the list. */
        {
            int px, py, last_item = item;
            while (dwm_wait(window, &event, 60) == DWM_EV_NONE) {
                if (dwm_pointer(window, &px, &py) < 0 || px < x || px >= x + w || py <= bar_height) continue;
                i = (py - bar_height - 1) / line_height;
                if (i >= 0 && i < count && items[i].text[0] != '-' && i != last_item) { item = i; break; }
            }
        }
        if (event.type == DWM_EV_NONE) continue;
        if (event.type == DWM_EV_RESIZE) resized(event.x, event.y);
        if (event.type == DWM_EV_CLOSE) { dwm_close_refuse(window); break; }
        if (event.type == DWM_EV_CLICK) {
            if (event.y >= bar_height && event.y < bar_height + h - 2 && event.x >= x && event.x < x + w) {
                i = (event.y - bar_height - 1) / line_height;
                if (i >= 0 && i < count && items[i].text[0] != '-') chosen = items[i].id;
            }
            break;
        }
        if (event.type != DWM_EV_KEY) continue;
        if (event.code == 27 || event.code == KEY_F2) break;
        if (event.code == 13) { chosen = items[item].id; break; }
        if (event.code == DWM_KEY_UP || event.code == DWM_KEY_DOWN) {
            do item = (item + (event.code == DWM_KEY_UP ? count - 1 : 1)) % count;
            while (items[item].text[0] == '-');
        } else if (event.code == DWM_KEY_LEFT || event.code == DWM_KEY_RIGHT) {
            menu = (menu + (event.code == DWM_KEY_LEFT ? menus_count - 1 : 1)) % menus_count;
            item = 0;
        }
    }
    repaint_all();
    return chosen;
}

int desk_wait(desk_event *out, int timeout)
{
    DwmEvent event;
    int x, y, i;
    memset(out, 0, sizeof *out);
    for (;;) {
        if (dragging) {
            if (dwm_pointer(window, &x, &y) != 1) dragging = 0;
            else if (x != drag_x || y != drag_y) {
                drag_x = x;
                drag_y = y;
                out->type = DESK_DRAG;
                out->x = x;
                out->y = y - origin_y;
                return out->type;
            }
        }
        dwm_wait(window, &event, dragging ? 40 : timeout);
        switch (event.type) {
        case DWM_EV_CLOSE:
            dwm_close_refuse(window);          /* the program asks about unsaved changes and then returns */
            out->type = DESK_QUIT;
            return out->type;
        case DWM_EV_KEY:
            if (event.code == KEY_F2 && menu_list != NULL) {
                out->id = run_menu(0);
                if (out->id == 0) break;
                out->type = DESK_MENU;
                return out->type;
            }
            out->key = desk_key(event.code);
            if (out->key == 0) break;
            out->shift = shift_held();
            out->type = DESK_KEY;
            return out->type;
        case DWM_EV_RESIZE:
            resized(event.x, event.y);
            repaint_all();
            out->type = DESK_RESIZE;
            return out->type;
        case DWM_EV_CLICK:
            if (event.y < origin_y) {
                for (i = 0; menu_list[i].title != NULL; ++i)
                    if (event.x >= menu_x(i) - 4 && event.x < menu_x(i) + (int)strlen(menu_list[i].title) * 8 + 8) {
                        out->id = run_menu(i);
                        if (out->id == 0) break;
                        out->type = DESK_MENU;
                        return out->type;
                    }
                break;
            }
            dragging = event.code == 1;
            drag_x = event.x;
            drag_y = event.y;
            out->type = DESK_CLICK;
            out->x = event.x;
            out->y = event.y - origin_y;
            out->shift = shift_held();
            return out->type;
        default:
            break;
        }
        if (timeout >= 0 && !dragging) {
            out->type = DESK_NONE;
            return out->type;
        }
    }
}

void desk_frame(void) { dwm_sleep(40); }

int desk_pointer(int *x, int *y)
{
    int buttons = dwm_pointer(window, x, y);
    if (buttons < 0) return 0;
    *y -= origin_y;
    return buttons;
}

/* ---- dialogs ----------------------------------------------------------------------------------------------- */

static void dialog_box(const char *message, int *x, int *y, int *w, int rows)
{
    int length = (int)strlen(message), columns = (width - 48) / 8, lines, i, h;
    if (length < 32) length = 32;
    if (length > columns) length = columns;
    lines = ((int)strlen(message) + length - 1) / length;
    *w = length * 8 + 24;
    *x = ((width - *w) / 2) & ~7;
    h = (lines + rows) * line_height + 12;
    *y = (height - h) / 2;
    set_clip(0, 0, width, height);
    fill(*x, *y, *w, h, DESK_BLACK);
    fill(*x + 2, *y + 2, *w - 4, h - 4, DESK_WHITE);
    for (i = 0; i < lines; ++i)
        text(*x + 12, *y + 6 + i * line_height, message + i * length, length, DESK_BLACK, 0);
    *y += 6 + lines * line_height;
}

static int ask(const char *question, char *value, int size)
{
    DwmEvent event;
    int x, y, w, length = (int)strlen(value), shown, done = -1;
    while (done < 0) {
        dialog_box(question, &x, &y, &w, 3);
        shown = (w - 32) / 8;
        fill(x + 12, y + 2, w - 24, line_height + 2, DESK_BLACK);
        fill(x + 13, y + 3, w - 26, line_height, DESK_WHITE);
        if (length >= shown) shown = length - shown + 1;
        else shown = 0;
        text(x + 16, y + 4, value + shown, -1, DESK_BLACK, 0);
        fill(x + 16 + (length - shown) * 8, y + 4, 2, 8, DESK_BLACK);
        text(x + 16, y + 2 * line_height, "OK", -1, DESK_BLACK, 0);
        text(x + 64, y + 2 * line_height, "Cancel", -1, DESK_BLACK, 0);
        dwm_present(window, 0, height);
        dwm_wait(window, &event, -1);
        if (event.type == DWM_EV_CLOSE) { dwm_close_refuse(window); done = 0; }
        if (event.type == DWM_EV_RESIZE) resized(event.x, event.y);
        if (event.type == DWM_EV_CLICK && event.y >= y + 2 * line_height - 2 && event.y < y + 3 * line_height) {
            if (event.x >= x + 12 && event.x < x + 36) done = 1;
            else if (event.x >= x + 60 && event.x < x + 116) done = 0;
        }
        if (event.type != DWM_EV_KEY) continue;
        if (event.code == 13) done = 1;
        else if (event.code == 27) done = 0;
        else if (event.code == 8 && length) value[--length] = 0;
        else if (event.code >= 32 && event.code < 127 && length < size - 1) { value[length++] = (char)event.code; value[length] = 0; }
    }
    repaint_all();
    return done;
}

int desk_ask_text(const char *question, char *value, int size) { return ask(question, value, size); }

int desk_ask_file(const char *title, char *path, int size, int save)
{
    (void)save;
    return ask(title, path, size);
}

int desk_alert(const char *message, const char *buttons)
{
    DwmEvent event;
    int x, y, w, count = 1, chosen = 0, i, at, done = -1;
    const char *p;
    for (p = buttons; *p; ++p)
        if (*p == '|') ++count;
    while (done < 0) {
        dialog_box(message, &x, &y, &w, 2);
        for (p = buttons, i = 0, at = x + 16; i < count; ++i) {
            const char *end = strchr(p, '|');
            int length = end != NULL ? (int)(end - p) : (int)strlen(p);
            if (i == chosen) fill(at - 4, y + 2, length * 8 + 8, line_height + 2, DESK_BLACK);
            text(at, y + 4, p, length, i == chosen ? DESK_WHITE : DESK_BLACK, 0);
            at += length * 8 + 32;
            p += length + (end != NULL);
        }
        dwm_present(window, 0, height);
        dwm_wait(window, &event, -1);
        if (event.type == DWM_EV_CLOSE) { dwm_close_refuse(window); done = count - 1; }
        if (event.type == DWM_EV_RESIZE) resized(event.x, event.y);
        if (event.type == DWM_EV_CLICK) {
            for (p = buttons, i = 0, at = x + 16; i < count; ++i) {
                const char *end = strchr(p, '|');
                int length = end != NULL ? (int)(end - p) : (int)strlen(p);
                if (event.x >= at - 4 && event.x < at + length * 8 + 4 && event.y >= y && event.y < y + line_height + 4) done = i;
                at += length * 8 + 32;
                p += length + (end != NULL);
            }
        }
        if (event.type != DWM_EV_KEY) continue;
        if (event.code == 13) done = chosen;
        else if (event.code == 27) done = count - 1;
        else if (event.code == DWM_KEY_LEFT || event.code == 9 || event.code == DWM_KEY_RIGHT) chosen = (chosen + 1) % count;
    }
    repaint_all();
    return done;
}

void desk_tone(int voice, int note, int noise) { dwm_tone(voice, note, noise); }
