/* desk.h on the RISC OS Window Manager (26-bit RISC OS 3.1 and 32-bit RISC OS 5): an icon on the icon bar, a menu, one
 * window, Wimp_PollIdle while there is nothing to do, and a canvas drawn as a scaled sprite. A desk pixel is two OS
 * units. */
#include <string.h>
#include <stdlib.h>
#include "desk.h"
#include "riscos.h"
#include "riscos_wimp.h"
#include "riscos_screen.h"

/* One SWI with r0..r7 in and out; the X form returns errors instead of raising them. */
#define SWI(name, number) \
    static void name(int *r) \
    { \
        register int r0 asm("r0") = r[0]; register int r1 asm("r1") = r[1]; register int r2 asm("r2") = r[2]; \
        register int r3 asm("r3") = r[3]; register int r4 asm("r4") = r[4]; register int r5 asm("r5") = r[5]; \
        register int r6 asm("r6") = r[6]; register int r7 asm("r7") = r[7]; \
        asm volatile("swi " number : "+r"(r0), "+r"(r1), "+r"(r2), "+r"(r3), "+r"(r4), "+r"(r5), "+r"(r6), "+r"(r7) \
                     : : "lr", "cc", "memory"); \
        r[0] = r0; r[1] = r1; r[2] = r2; r[3] = r3; r[4] = r4; r[5] = r5; r[6] = r6; r[7] = r7; \
    }

SWI(swi_create_window, "0x600c1")
SWI(swi_open_window, "0x600c5")
SWI(swi_window_state, "0x600cb")
SWI(swi_poll, "0x600c7")
SWI(swi_poll_idle, "0x600e1")
SWI(swi_pointer, "0x600cf")
SWI(swi_create_menu, "0x600d4")
SWI(swi_set_extent, "0x600d7")
SWI(swi_report, "0x600df")
SWI(swi_send_message, "0x600e7")
SWI(swi_sprite_op, "0x2002e")
SWI(swi_select_table, "0x60740")
SWI(swi_read_time, "0x20042")

static void call(void (*swi)(int *), int a, int b, int c, int d)
{
    int r[8] = { 0 };
    r[0] = a; r[1] = b; r[2] = c; r[3] = d;
    swi(r);
}

#define ROW_H 44                /* menu item height in OS units */
#define CELL_W 8
#define CELL_H 16

static int window, opened, visible_now, pressed, quit_seen;
static int pump(unsigned long until, int forever);
static int screen_w, screen_h, xeig, yeig;
static int view_x0, view_y1, view_w, view_h;       /* visible area: screen OS origin, size in desk pixels */
static int extent_h, scroll_y, scroll_lines, scroll_page;
static int is_scrolling;
static void (*draw_handler)(void);
static int draw_x, draw_y;                          /* screen OS position of work area (0, 0) while drawing */
static char title_text[64], task_name[32];
static desk_event queue[16];
static int queue_head, queue_tail;
static int last_x, last_y;

static void push(const desk_event *event)
{
    int next = (queue_tail + 1) & 15;
    if (next == queue_head) return;
    queue[queue_tail] = *event;
    queue_tail = next;
}

static void push_type(int type, int key, int x, int y, int id)
{
    desk_event e;
    memset(&e, 0, sizeof e);
    e.type = type; e.key = key; e.x = x; e.y = y; e.id = id; e.position = id;
    push(&e);
}

/* ---- canvas ---- */

static const unsigned char *canvas;
static int canvas_w, canvas_h, scale = 2;           /* desk pixels per canvas pixel */
static const unsigned char (*canvas_rgb)[3];
static int *sprite_area;
static unsigned char *sprite_data;
static int sprite_line;
static unsigned char vidc[16];
static unsigned char translation[2048];
static unsigned int source_palette[256];
static int translation_used;
static int dirty_left = 1 << 14, dirty_top = 1 << 14, dirty_right, dirty_bottom;

void desk_canvas(const unsigned char *pixels, int width, int height, const unsigned char (*rgb)[3])
{
    canvas = pixels;
    canvas_w = width;
    canvas_h = height;
    canvas_rgb = rgb;
    dirty_left = dirty_top = 0;
    dirty_right = width;
    dirty_bottom = height;
}

/* The default 256-colour palette: bit 7 B3, 6 G3, 5 G2, 4 R3, 3 B2, 2 R2, 1 and 0 the shared tint. */
static unsigned char nearest(int r, int g, int b)
{
    int code, best = 0;
    long best_distance = 0x7fffffffL;
    for (code = 0; code < 256; ++code) {
        int t = code & 3;
        int cr = (((code >> 4) & 1) << 3 | ((code >> 2) & 1) << 2 | t) * 17;
        int cg = (((code >> 6) & 1) << 3 | ((code >> 5) & 1) << 2 | t) * 17;
        int cb = (((code >> 7) & 1) << 3 | ((code >> 3) & 1) << 2 | t) * 17;
        long distance = (long)(cr - r) * (cr - r) * 3 + (long)(cg - g) * (cg - g) * 4 + (long)(cb - b) * (cb - b) * 2;
        if (distance < best_distance) { best_distance = distance; best = code; }
    }
    return (unsigned char)best;
}

static void canvas_sprite(void)
{
    int bytes, i, r[8] = { 0 };
    int *sprite;
    sprite_line = (canvas_w + 3) & ~3;
    bytes = 16 + 44 + sprite_line * canvas_h;
    sprite_area = (int *)calloc(1, bytes);
    sprite_area[0] = bytes; sprite_area[1] = 1; sprite_area[2] = 16; sprite_area[3] = bytes;
    sprite = sprite_area + 4;
    sprite[0] = 44 + sprite_line * canvas_h;
    memcpy(sprite + 1, "canvas\0\0\0\0\0\0", 12);
    sprite[4] = sprite_line / 4 - 1;
    sprite[5] = canvas_h - 1;
    sprite[6] = 0;
    sprite[7] = (canvas_w * 8 - 1) & 31;
    sprite[8] = sprite[9] = 44;
    sprite[10] = 28;                                /* a 256-colour mode with square pixels */
    sprite_data = (unsigned char *)sprite + 44;
    for (i = 0; i < 16; ++i) vidc[i] = nearest(canvas_rgb[i][0], canvas_rgb[i][1], canvas_rgb[i][2]);
    /* the sprite's colours in the colours of the current screen mode */
    /* The source palette is spelt out: -1 would mean the screen's current palette, which has only 16 colours on an
     * Archimedes desktop. */
    for (i = 0; i < 256; ++i) {
        int t = i & 3;
        unsigned int red = (((i >> 4) & 1) << 3 | ((i >> 2) & 1) << 2 | t) * 17;
        unsigned int green = (((i >> 6) & 1) << 3 | ((i >> 5) & 1) << 2 | t) * 17;
        unsigned int blue = (((i >> 7) & 1) << 3 | ((i >> 3) & 1) << 2 | t) * 17;
        source_palette[i] = blue << 24 | green << 16 | red << 8;
    }
    r[0] = 28; r[1] = (int)source_palette; r[2] = -1; r[3] = -1; r[4] = (int)translation; r[5] = 0;
    swi_select_table(r);
    translation_used = 1;
}

static void plot_canvas(int ox, int oy)
{
    int r[8] = { 0 }, factors[4];
    factors[0] = scale * 2; factors[1] = scale * 2; factors[2] = 1 << xeig; factors[3] = 1 << yeig;
    r[0] = 512 + 52;
    r[1] = (int)sprite_area;
    r[2] = (int)(sprite_area + 4);
    r[3] = ox;
    r[4] = oy - canvas_h * scale * 2;
    r[5] = 0;
    r[6] = (int)factors;
    r[7] = translation_used ? (int)translation : 0;
    swi_sprite_op(r);
}

/* ---- window ---- */

static void read_state(void)
{
    int block[9], r[8] = { 0 };
    block[0] = window;
    r[1] = (int)block;
    swi_window_state(r);
    view_x0 = block[1];
    view_y1 = block[4];
    view_w = (block[3] - block[1]) / 2;
    view_h = (block[4] - block[2]) / 2;
    scroll_y = block[6];
}

static void char_size(void)
{
    char vdu[10];
    vdu[0] = 23; vdu[1] = 17; vdu[2] = 7; vdu[3] = 6;
    vdu[4] = (char)(CELL_W * 2 >> xeig); vdu[5] = 0; vdu[6] = (char)(CELL_H * 2 >> yeig); vdu[7] = 0; vdu[8] = 0; vdu[9] = 0;
    riscos_write(vdu, 10);
}

static void redraw_rectangles(WimpBlock *block, int more)
{
    while (more) {
        /* the drawing does not move with the scroll bar: it is placed on the visible area */
        draw_x = block->w[1];
        draw_y = block->w[4];
        if (canvas) plot_canvas(draw_x, draw_y);
        else if (draw_handler) {
            char_size();
            draw_handler();
        }
        more = wimp_next_rectangle(block);
    }
}

void desk_refresh(int x, int y, int width, int height)
{
    WimpBlock block;
    int ox, oy, more;
    if (!window) return;
    read_state();
    if (!visible_now) return;
    more = wimp_update(window, x * 2, scroll_y - (y + height) * 2, (x + width) * 2, scroll_y - y * 2, &block, &ox, &oy);
    redraw_rectangles(&block, more);
}

static void set_extent(void)
{
    int box[4], extra = scroll_lines > scroll_page ? (scroll_lines - scroll_page) * CELL_H * 2 : 0;
    extent_h = view_h * 2 + extra;
    box[0] = 0; box[1] = -extent_h; box[2] = screen_w; box[3] = 0;
    call(swi_set_extent, window, (int)box, 0, 0);
}

static void open_at(int x0, int y0, int x1, int y1, int scy)
{
    int block[8], r[8] = { 0 };
    block[0] = window; block[1] = x0; block[2] = y0; block[3] = x1; block[4] = y1; block[5] = 0; block[6] = scy; block[7] = -1;
    r[1] = (int)block;
    swi_open_window(r);
    visible_now = 1;
    read_state();
    wimp_caret(window);
}

static int want_w, want_h;

static void show_window(void)
{
    int w = want_w * 2, h = want_h * 2, x = (screen_w - w) / 2 & ~3;
    /* centred above the icon bar (about 136 units), leaving room for the title bar */
    int y = 136 + (screen_h - 180 - h) / 2;
    if (y + h > screen_h - 44) y = screen_h - 44 - h;
    y &= ~3;
    open_at(x, y, x + w, y + h, 0);
}

void desk_title(const char *title)
{
    strncpy(title_text, title, sizeof title_text - 1);
    /* the title is indirected: redraw the title bar (Wimp_ForceRedraw with "TASK" and 3) */
    if (window && visible_now) {
        register int r0 asm("r0") = window;
        register int r1 asm("r1") = 0x4B534154;
        register int r2 asm("r2") = 3;
        asm volatile("swi 0x600d1" : "+r"(r0), "+r"(r1), "+r"(r2) : : "r3", "r4", "lr", "cc", "memory");
    }
}

/* ---- menu ---- */

static int root_menu[7 + 8 * 6], sub_menus[6][7 + 14 * 6];
static const desk_menu *menu_list;
static int menu_count, menu_open;

static void menu_header(int *menu, const char *title, int width)
{
    strncpy((char *)menu, title, 11);
    ((char *)menu)[12] = 7; ((char *)menu)[13] = 2; ((char *)menu)[14] = 7; ((char *)menu)[15] = 0;
    menu[4] = width; menu[5] = ROW_H; menu[6] = 0;
}

static void menu_item(int *item, const char *text, int submenu, int last)
{
    item[0] = last ? 0x80 : 0;
    item[1] = submenu;
    item[2] = 0x07000121;                           /* indirected text, filled, black on white */
    item[3] = (int)text;
    item[4] = -1;
    item[5] = (int)strlen(text) + 1;
}

static void build_menus(void)
{
    int m, i, width, shown;
    menu_count = 0;
    while (menu_list && menu_list[menu_count].title && menu_count < 6) ++menu_count;
    memset(root_menu, 0, sizeof root_menu);
    width = 8 * 16;
    menu_header(root_menu, task_name, 12 * 16);
    for (m = 0; m < menu_count; ++m) {
        const desk_item *items = menu_list[m].items;
        memset(sub_menus[m], 0, sizeof sub_menus[m]);
        width = 160;
        shown = 0;
        for (i = 0; items[i].text && shown < 14; ++i) {
            if (items[i].text[0] == '-') {
                if (shown) sub_menus[m][7 + (shown - 1) * 6] |= 2;          /* a dotted line below */
                continue;
            }
            if ((int)strlen(items[i].text) * 16 + 32 > width) width = (int)strlen(items[i].text) * 16 + 32;
            menu_item(&sub_menus[m][7 + shown * 6], items[i].text, -1, 0);
            ++shown;
        }
        if (shown) sub_menus[m][7 + (shown - 1) * 6] |= 0x80;
        menu_header(sub_menus[m], menu_list[m].title, width);
        menu_item(&root_menu[7 + m * 6], menu_list[m].title, (int)sub_menus[m], 0);
    }
    menu_item(&root_menu[7 + menu_count * 6], "Quit", -1, 1);
}

static void open_menu(int x, int y)
{
    int r[8] = { 0 };
    build_menus();
    r[1] = (int)root_menu; r[2] = x - 64; r[3] = y;
    swi_create_menu(r);
    menu_open = 1;
}

/* The id of the n-th shown entry of a menu (separators are not entries). */
static int menu_id(int m, int n)
{
    const desk_item *items = menu_list[m].items;
    int i;
    for (i = 0; items[i].text; ++i) {
        if (items[i].text[0] == '-') continue;
        if (n-- == 0) return items[i].id;
    }
    return 0;
}

/* ---- events ---- */

static int translate_key(int key)
{
    switch (key) {
    case 0x18c: return DESK_K_LEFT;
    case 0x18d: return DESK_K_RIGHT;
    case 0x18e: return DESK_K_DOWN;
    case 0x18f: return DESK_K_UP;
    case 30: return DESK_K_HOME;
    case 0x18b: return DESK_K_END;
    case 127: return DESK_K_DELETE;
    case 8: return DESK_K_BACKSPACE;
    case 0x1ca: return DESK_K_F1 + 9;
    default: break;
    }
    if (key >= 0x181 && key <= 0x189) return DESK_K_F1 + key - 0x181;
    return key > 0 && key < 256 ? key : 0;
}

static void handle(int code, WimpBlock *block)
{
    int ox, oy, more, key;
    switch (code) {
    case WIMP_REDRAW:
        more = wimp_redraw(block, &ox, &oy);
        redraw_rectangles(block, more);
        break;
    case WIMP_OPEN: {
        int old_w = view_w, old_h = view_h, old_scroll = scroll_y;
        wimp_open(block);
        visible_now = 1;
        read_state();
        if (view_w != old_w || view_h != old_h) {
            push_type(DESK_RESIZE, 0, 0, 0, 0);
            wimp_force_redraw(window, 0, -extent_h - screen_h, screen_w, 0);
        } else if (scroll_y != old_scroll && is_scrolling) {
            push_type(DESK_SCROLL, 0, 0, 0, -scroll_y / (CELL_H * 2));
            wimp_force_redraw(window, 0, -extent_h - screen_h, screen_w, 0);
        }
        break;
    }
    case WIMP_CLOSE:
        wimp_close(window);
        visible_now = 0;
        break;
    case WIMP_CLICK: {
        int mx = block->w[0], my = block->w[1], buttons = block->w[2], target = block->w[3];
        if (target == -2) {                         /* the icon bar */
            if (buttons == 2) open_menu(mx, 96 + (menu_count + 1) * ROW_H);
            else show_window();
        } else if (target == window) {
            if (buttons == 2) open_menu(mx, my);
            else {
                wimp_caret(window);
                read_state();
                pressed = 1;
                last_x = (mx - view_x0) / 2;
                last_y = (view_y1 - my) / 2;
                push_type(DESK_CLICK, 0, last_x, last_y, 0);
                queue[(queue_tail + 15) & 15].shift = buttons == 1 || buttons == 16;
            }
        }
        break;
    }
    case WIMP_KEY:
        key = translate_key(block->w[6]);
        if (key) push_type(DESK_KEY, key, 0, 0, 0);
        else wimp_key_pass(block->w[6]);
        break;
    case WIMP_MENU:
        menu_open = 0;
        if (block->w[0] == menu_count) {
            push_type(DESK_QUIT, 0, 0, 0, 0);
        } else if (block->w[0] >= 0 && block->w[0] < menu_count && block->w[1] >= 0) {
            push_type(DESK_MENU, 0, 0, 0, menu_id(block->w[0], block->w[1]));
        }
        break;
    case WIMP_MESSAGE:
    case 18:
        if (block->w[4] == 0) {                     /* Message_Quit */
            quit_seen = 1;
            push_type(DESK_QUIT, 0, 0, 0, 0);
        } else if (block->w[4] == 3) {              /* Message_DataLoad: a file was dropped on us */
            desk_event e;
            int r[8] = { 0 };
            memset(&e, 0, sizeof e);
            e.type = DESK_DROP;
            strncpy(e.path, block->c + 44, sizeof e.path - 1);
            push(&e);
            block->w[3] = block->w[2];
            block->w[4] = 4;                        /* Message_DataLoadAck */
            r[0] = 17; r[1] = (int)block; r[2] = block->w[1];
            swi_send_message(r);
        }
        break;
    default:
        break;
    }
}

static unsigned long now(void)
{
    int r[8] = { 0 };
    swi_read_time(r);
    return (unsigned long)r[0];
}

/* One Wimp_Poll: until = the time to come back at with a null event (0: at once), or forever. */
static int pump(unsigned long until, int forever)
{
    static WimpBlock block;
    int r[8] = { 0 };
    r[0] = forever ? 1 : 0;
    r[1] = (int)&block;
    r[2] = (int)until;
    r[3] = 0;
    if (forever) swi_poll(r);
    else swi_poll_idle(r);
    if (r[0] != 0) handle(r[0], &block);
    return r[0];
}

static int drag_event(desk_event *event)
{
    int pointer[5], r[8] = { 0 };
    int x, y;
    if (!pressed) return 0;
    r[1] = (int)pointer;
    swi_pointer(r);
    if (!(pointer[2] & 5)) {
        pressed = 0;
        return 0;
    }
    x = (pointer[0] - view_x0) / 2;
    y = (view_y1 - pointer[1]) / 2;
    if (x == last_x && y == last_y) return 0;
    last_x = x; last_y = y;
    event->type = DESK_DRAG;
    event->x = x;
    event->y = y;
    return 1;
}

int desk_wait(desk_event *event, int timeout)
{
    unsigned long until = now() + (unsigned long)(timeout > 0 ? (timeout + 9) / 10 : 0);
    memset(event, 0, sizeof *event);
    for (;;) {
        int forever, code;
        if (queue_head != queue_tail) {
            *event = queue[queue_head];
            queue_head = (queue_head + 1) & 15;
            return event->type;
        }
        if (drag_event(event)) return event->type;
        forever = timeout < 0 && !pressed;
        code = pump(pressed && timeout < 0 ? now() + 2 : until, forever);
        if (code == 0 && timeout >= 0 && (long)(now() - until) >= 0) return event->type = DESK_NONE;
    }
}

unsigned int desk_seconds(void)
{
    static unsigned long first;
    if (!first) first = now();
    return (unsigned int)((now() - first) / 100);
}

void desk_frame(void)
{
    unsigned long until = now() + 2;
    do {
        pump(until, 0);
    } while ((long)(now() - until) < 0 && !quit_seen);
}

int desk_pointer(int *x, int *y)
{
    int pointer[5], r[8] = { 0 };
    r[1] = (int)pointer;
    swi_pointer(r);
    *x = (pointer[0] - view_x0) / 2;
    *y = (view_y1 - pointer[1]) / 2;
    if (pointer[3] != window) return 0;
    return ((pointer[2] & 4) ? 1 : 0) | ((pointer[2] & 3) ? 2 : 0);
}

/* ---- opening ---- */

int desk_open(const char *title, const desk_menu *menus, int width, int height, int scroll)
{
    static const int wanted[] = { 11, 4, 12, 5, -1 };
    static int block[23];
    int values[4], r[8] = { 0 };
    riscos_vdu_variables(wanted, values);
    xeig = values[1];
    yeig = values[3];
    screen_w = (values[0] + 1) << xeig;
    screen_h = (values[2] + 1) << yeig;
    strncpy(task_name, title, sizeof task_name - 1);
    strncpy(title_text, title, sizeof title_text - 1);
    wimp_start(task_name);
    menu_list = menus;
    build_menus();
    wimp_iconbar("application");
    if (canvas) {
        canvas_sprite();
        /* two screen pixels per canvas pixel on a 640 x 480 screen when the window fits, else one */
        scale = canvas_w * 4 <= screen_w && canvas_h * 4 <= screen_h - 140 ? 2 : 1;
        width = canvas_w * scale;
        height = canvas_h * scale;
        riscos_sound_open();
    }
    want_w = width && width * 2 < screen_w - 40 ? width : (canvas ? width : (screen_w - 40) / 2);
    want_h = height && height * 2 < screen_h - 240 ? height : (canvas ? height : (screen_h - 240) / 2);
    is_scrolling = scroll;

    memset(block, 0, sizeof block);
    block[0] = 0; block[1] = -want_h * 2; block[2] = want_w * 2; block[3] = 0;
    block[6] = -1;
    block[7] = scroll ? (int)0xBF000002 : (int)0x87000002;
    ((char *)&block[8])[0] = 7; ((char *)&block[8])[1] = 2; ((char *)&block[8])[2] = 7; ((char *)&block[8])[3] = (char)255;
    ((char *)&block[8])[4] = 3; ((char *)&block[8])[5] = 1; ((char *)&block[8])[6] = 12;
    block[10] = 0; block[11] = scroll ? -screen_h : -want_h * 2;
    block[12] = scroll ? screen_w : want_w * 2; block[13] = 0;
    block[14] = 0x119;                              /* indirected, centred title */
    block[15] = 3 << 12;                            /* clicks are reported */
    block[16] = 1;
    block[18] = (int)title_text; block[19] = -1; block[20] = sizeof title_text;
    r[1] = (int)block;
    swi_create_window(r);
    window = r[0];
    opened = 1;
    show_window();
    return window ? 0 : 1;
}

void desk_close(void)
{
    if (!opened) return;
    if (canvas) {
        riscos_sound(0, 0, 0);
        riscos_sound(1, 0, 0);
    }
    wimp_stop();
    opened = 0;
}

void desk_draw_handler(void (*draw)(void)) { draw_handler = draw; }
void desk_size(int *width, int *height) { *width = view_w; *height = view_h; }
int desk_char_width(void) { return CELL_W; }
int desk_char_height(void) { return CELL_H; }

static int wimp_index(int colour)
{
    static const int colours[6] = { 0, 7, 2, 8, 11, 10 };
    return colours[colour];
}

void desk_fill(int x, int y, int width, int height, int colour)
{
    if (width <= 0 || height <= 0) return;
    wimp_colour(wimp_index(colour));
    wimp_fill(draw_x + x * 2, draw_y - (y + height) * 2, draw_x + (x + width) * 2, draw_y - y * 2);
}

void desk_text(int x, int y, const char *text, int length, int colour, int style)
{
    int n = length < 0 ? (int)strlen(text) : length;
    int left = draw_x + x * 2, top = draw_y - y * 2;
    wimp_colour(style & DESK_ITALIC && colour == DESK_BLACK ? 8 : wimp_index(colour));
    wimp_text(left, top, text, n);
    if (style & DESK_BOLD) wimp_text(left + 2, top, text, n);
    if (style & DESK_UNDERLINE) wimp_fill(left, top - CELL_H * 2, left + n * CELL_W * 2, top - CELL_H * 2 + 4);
}

void desk_scroll_range(int total, int page, int position)
{
    int y;
    if (!window || !is_scrolling) return;
    if (total == scroll_lines && page == scroll_page && -position * CELL_H * 2 == scroll_y) return;
    scroll_lines = total;
    scroll_page = page;
    read_state();
    set_extent();
    y = -position * CELL_H * 2;
    if (visible_now) {
        open_at(view_x0, view_y1 - view_h * 2, view_x0 + view_w * 2, view_y1, y);
    }
}

/* ---- canvas output ---- */

void desk_canvas_dirty(int x, int y, int width, int height)
{
    if (x < dirty_left) dirty_left = x < 0 ? 0 : x;
    if (y < dirty_top) dirty_top = y < 0 ? 0 : y;
    if (x + width > dirty_right) dirty_right = x + width > canvas_w ? canvas_w : x + width;
    if (y + height > dirty_bottom) dirty_bottom = y + height > canvas_h ? canvas_h : y + height;
}

void desk_canvas_present(void)
{
    int x, y;
    /* A closed window pauses the game: it waits on the icon bar until it is opened again or quit. */
    while (opened && !visible_now && !quit_seen && queue_head == queue_tail) pump(0, 1);
    if (!sprite_data || dirty_right <= dirty_left || dirty_bottom <= dirty_top) return;
    for (y = dirty_top; y < dirty_bottom; ++y) {
        const unsigned char *from = canvas + y * canvas_w;
        unsigned char *to = sprite_data + y * sprite_line;
        for (x = dirty_left; x < dirty_right; ++x) to[x] = vidc[from[x] & 15];
    }
    desk_refresh(dirty_left * scale, dirty_top * scale, (dirty_right - dirty_left) * scale, (dirty_bottom - dirty_top) * scale);
    dirty_left = dirty_top = 1 << 14;
    dirty_right = dirty_bottom = 0;
}

void desk_canvas_pointer(int *x, int *y)
{
    *x /= scale;
    *y /= scale;
}

/* ---- dialogs ---- */

static const char *dialog_question;
static char dialog_value[128];

static void draw_dialog(void)
{
    int w = view_w, top = view_h / 2 - 3 * CELL_H, left = w / 2 - 20 * CELL_W;
    if (left < 0) left = 0;
    desk_fill(left, top, 40 * CELL_W, 6 * CELL_H, DESK_BLACK);
    desk_fill(left + 2, top + 2, 40 * CELL_W - 4, 6 * CELL_H - 4, DESK_WHITE);
    desk_text(left + CELL_W, top + CELL_H / 2, dialog_question, -1, DESK_BLACK, 0);
    desk_fill(left + CELL_W, top + 2 * CELL_H, 38 * CELL_W, CELL_H + 4, DESK_GREY);
    {
        int n = (int)strlen(dialog_value), skip = n > 36 ? n - 36 : 0;
        desk_text(left + CELL_W + 4, top + 2 * CELL_H + 2, dialog_value + skip, -1, DESK_WHITE, 0);
        desk_fill(left + CELL_W + 4 + (n - skip) * CELL_W, top + 2 * CELL_H + 2, 2, CELL_H, DESK_WHITE);
    }
    desk_text(left + CELL_W, top + 4 * CELL_H, "Return: OK    Escape: cancel", -1, DESK_BLACK, 0);
}

/* A panel inside the window with a text field. */
int desk_ask_text(const char *question, char *value, int size)
{
    void (*before)(void) = draw_handler;
    const unsigned char *picture = canvas;
    desk_event e;
    int done = 0, ok = 0, n;
    dialog_question = question;
    strncpy(dialog_value, value, sizeof dialog_value - 1);
    canvas = 0;
    draw_handler = draw_dialog;
    desk_refresh(0, 0, view_w, view_h);
    while (!done) {
        desk_wait(&e, -1);
        if (e.type == DESK_QUIT) {
            push(&e);
            break;
        }
        if (e.type == DESK_RESIZE) desk_refresh(0, 0, view_w, view_h);
        if (e.type != DESK_KEY) continue;
        n = (int)strlen(dialog_value);
        if (e.key == DESK_K_ENTER) { done = 1; ok = 1; }
        else if (e.key == DESK_K_ESC) done = 1;
        else if ((e.key == DESK_K_BACKSPACE || e.key == DESK_K_DELETE) && n) dialog_value[n - 1] = 0;
        else if (e.key >= 32 && e.key < 127 && n < size - 1 && n < (int)sizeof dialog_value - 1) {
            dialog_value[n] = (char)e.key;
            dialog_value[n + 1] = 0;
        }
        desk_refresh(0, 0, view_w, view_h);
    }
    draw_handler = before;
    canvas = picture;
    desk_refresh(0, 0, view_w, view_h);
    if (!ok) return 0;
    strncpy(value, dialog_value, size - 1);
    value[size - 1] = 0;
    return 1;
}

int desk_ask_file(const char *title, char *path, int size, int save)
{
    (void)save;
    return desk_ask_text(title, path, size) && path[0];
}

int desk_alert(const char *message, const char *buttons)
{
    static struct { int number; char text[200]; } error;
    int r[8] = { 0 };
    strncpy(error.text, message, sizeof error.text - 1);
    r[0] = (int)&error;
    r[1] = strchr(buttons, '|') ? 3 : 1;            /* OK and Cancel boxes */
    r[2] = (int)task_name;
    swi_report(r);
    return r[1] == 2 ? 1 : 0;
}

void desk_tone(int voice, int note, int noise)
{
    (void)noise;
    riscos_sound(voice ? 1 : 0, note, 255);
}
