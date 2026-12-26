/*
 * The DOS desktop shell: the screen, menu bar, Start menu and windows (LVGL 8.3), and the program tasks (FreeRTOS).
 * See dwm.h for the program interface and docs/dos-multitasking.md for the design. The Amiga build
 * (platforms/amiga/panels) compiles this file too: what belongs to the PC is inside #ifndef __amigaos__.
 */
#include <bios.h>
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <malloc.h>
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "FreeRTOS.h"
#include "task.h"
#include "queue.h"
#include "semphr.h"
#include "lvgl.h"
#include "gui.h"
#include "dwm_internal.h"
#include "dwm_video.h"
#include "dwm_cursor.h"
#include "dwm_icon.h"
#include "dwm_bench.h"
#include "dwm_mono.h"
#if defined(__386__)
#include "port32/flat.h"
#endif

/* ---- state ------------------------------------------------------------------------------------------------ */

DwmSlot dwm_slots[DWM_MAX_TASKS];
DwmSettings dwm_settings = { 0, 1, 0, 0, "auto", 0, { 0 }, "blaster", 0, -1, -1, 0 };

static SemaphoreHandle_t gui_mutex;
static DwmScreen screen_info;
static DwmWindow windows[DWM_MAX_WINDOWS];
static DwmWindow *z_order[DWM_MAX_WINDOWS];      /* back to front */
static int z_count;
static lv_style_t st_box, st_bar, st_inverse, st_plain, st_frame, st_title, st_titleoff;
static lv_obj_t *box(lv_obj_t *parent, int x, int y, int w, int h, lv_style_t *style);

/* A theme colour as an LVGL colour (a palette index). */
static lv_color_t ink(int which)
{
    lv_color_t colour;
    colour.full = dwm_theme[which];
    return colour;
}

/* The raised edge of Windows 95: light above and to the left, shadow below and to the right; pressed the other way
 * round. 1-bit displays get a plain black outline, which the dithered greys would swallow. */
static void on_bevel(lv_event_t *e)
{
    lv_obj_t *obj = lv_event_get_target(e);
    lv_draw_ctx_t *ctx = lv_event_get_draw_ctx(e);
    lv_draw_rect_dsc_t edge;
    lv_area_t a, side;
    int pressed, mono = dwm_video_depth() == 1;
    lv_obj_get_coords(obj, &a);
    pressed = (lv_obj_get_state(obj) & LV_STATE_PRESSED) != 0;
    lv_draw_rect_dsc_init(&edge);
    edge.bg_color = mono ? lv_color_black() : ink(pressed ? DWM_C_SHADOW : DWM_C_LIGHT);
    side = a; side.y2 = a.y1; lv_draw_rect(ctx, &edge, &side);
    side = a; side.x2 = a.x1; lv_draw_rect(ctx, &edge, &side);
    edge.bg_color = mono ? lv_color_black() : ink(pressed ? DWM_C_LIGHT : DWM_C_SHADOW);
    side = a; side.y1 = a.y2; lv_draw_rect(ctx, &edge, &side);
    side = a; side.x1 = a.x2; lv_draw_rect(ctx, &edge, &side);
}

void dwm_bevel(lv_obj_t *obj) { lv_obj_add_event_cb(obj, on_bevel, LV_EVENT_DRAW_POST, NULL); }
static lv_obj_t *menu_bar, *start_button, *start_menu, *clock_label, *close_button;
static lv_obj_t *task_buttons[DWM_MAX_WINDOWS];
static DwmWindow *task_button_window[DWM_MAX_WINDOWS];
static lv_obj_t *menu_items[DWM_MAX_MENU];
static int menu_count, menu_selected;
static int bar_dirty = 1;
static int quitting;
static TaskHandle_t shell_task;

/* ---- far heap ---------------------------------------------------------------------------------------------- */

void *dwm_lv_alloc(size_t size) { return pvPortMalloc(size); }
void dwm_lv_free(void *block) { vPortFree(block); }

void *dwm_lv_realloc(void *block, size_t size)
{
    void *moved;
    vTaskSuspendAll();
    moved = realloc(block, size);
    (void)xTaskResumeAll();
    return moved;
}

#ifndef __amigaos__
/* Free conventional memory in bytes: what the far heap can still hand out, found by allocating and releasing blocks
 * (the heap holds all memory DOS has, so there is no list to ask). */
#if defined(__386__)
unsigned long dwm_free_memory(void) { return flat_free_memory(); }
#else
unsigned long dwm_free_memory(void)
{
    static void __far *blocks[48];
    unsigned long bytes = 0;
    unsigned size = 32768U;
    int count = 0;
    vTaskSuspendAll();
    while (count < 48 && size >= 1024U) {
        blocks[count] = malloc(size);
        if (blocks[count] == NULL) {
            size >>= 1;
            continue;
        }
        bytes += size;
        ++count;
    }
    while (count > 0) free(blocks[--count]);
    (void)xTaskResumeAll();
    return bytes;
}
#endif

/* ---- run time statistics ----------------------------------------------------------------------------------- */

#define PIT_DIVISOR ((unsigned)(1193180UL / configTICK_RATE_HZ))

/* A 32-bit clock of PIT counts / 16 (about 13 us): the tick count plus the current position of timer channel 0. */
unsigned long dwm_run_time_counter(void)
{
    static unsigned short last_tick;
    static unsigned long ticks, last_value;
    unsigned short now, count;
    unsigned long value;

    _asm pushf
    _asm cli
    now = (unsigned short)xTaskGetTickCountFromISR();
    outp(0x43, 0x00);
    count = (unsigned char)inp(0x40);
    count |= (unsigned short)(inp(0x40) << 8);
    _asm popf
    ticks += (unsigned short)(now - last_tick);
    last_tick = now;
    value = ticks * (PIT_DIVISOR >> 4) + ((unsigned short)(PIT_DIVISOR - count) >> 4);
    if ((long)(value - last_value) < 0) value = last_value;   /* a tick is pending and not counted yet */
    last_value = value;
    return value;
}

/* The kernel port programs the timer as a square wave, whose count cannot be read back usefully. */
static void timer_to_rate_generator(void)
{
    _asm pushf
    _asm cli
    outp(0x43, 0x34);
    outp(0x40, PIT_DIVISOR & 0xFF);
    outp(0x40, PIT_DIVISOR >> 8);
    _asm popf
}

void vApplicationStackOverflowHook(TaskHandle_t task, char *name)
{
    (void)task;
    _disable();
    if (dwm_music_halt != NULL) dwm_music_halt();
    dwm_video_shutdown();
    cprintf("DWM: stack overflow in task %s. Please restart the computer.\r\n", name);
    for (;;) { }
}

#endif /* __amigaos__: the Amiga has these in panels_amiga.c */

/* ---- lock, screen ------------------------------------------------------------------------------------------ */

void dwm_lock(void) { (void)xSemaphoreTakeRecursive(gui_mutex, portMAX_DELAY); }
void dwm_unlock(void) { (void)xSemaphoreGiveRecursive(gui_mutex); }
const DwmScreen *dwm_screen(void) { return &screen_info; }

DwmSlot *dwm_self(void)
{
    return (DwmSlot *)pvTaskGetThreadLocalStoragePointer(NULL, 0);
}

/* ---- windows ----------------------------------------------------------------------------------------------- */

DwmWindow *dwm_top_window(void)
{
    int i;
    for (i = z_count - 1; i >= 0; --i)
        if (!z_order[i]->minimised) return z_order[i];
    return NULL;
}

int dwm_focused(DwmWindow *window) { return window != NULL && window == dwm_top_window() && start_menu == NULL; }

static void style_title(void)
{
    DwmWindow *top = dwm_top_window();
    int i;
    for (i = 0; i < z_count; ++i) {
        DwmWindow *w = z_order[i];
        if (w->title_bar == NULL) continue;
        lv_obj_remove_style(w->title_bar, &st_title, 0);
        lv_obj_remove_style(w->title_bar, &st_titleoff, 0);
        lv_obj_add_style(w->title_bar, w == top ? &st_title : &st_titleoff, 0);
        lv_obj_invalidate(w->title_bar);
    }
    bar_dirty = 1;
}

static void z_remove(DwmWindow *window)
{
    int i, j = 0;
    for (i = 0; i < z_count; ++i)
        if (z_order[i] != window) z_order[j++] = z_order[i];
    z_count = j;
}

void dwm_focus(DwmWindow *window)
{
    if (window == NULL || !window->used) return;
    if (window == dwm_top_window() && !window->minimised) return;
    z_remove(window);
    z_order[z_count++] = window;
    window->minimised = 0;
    lv_obj_clear_flag(window->frame, LV_OBJ_FLAG_HIDDEN);
    lv_obj_move_foreground(window->frame);
    style_title();
}

static void minimise(DwmWindow *window)
{
    if (window == NULL) return;
    window->minimised = 1;
    lv_obj_add_flag(window->frame, LV_OBJ_FLAG_HIDDEN);
    style_title();
}

void dwm_post(DwmWindow *window, int type, int code, int x, int y)
{
    DwmEvent event;
    if (window == NULL || window->queue == NULL) return;
    event.type = (unsigned char)type;
    event.code = code;
    event.x = x;
    event.y = y;
    if (type == DWM_EV_CLOSE) {
        window->closing = 1;
        window->close_tick = xTaskGetTickCount();
        (void)xQueueSendToFront(window->queue, &event, 0);
        return;
    }
    (void)xQueueSend(window->queue, &event, 0);
}

int dwm_pointer(DwmWindow *window, int *x, int *y)
{
    GuiMouseState mouse;
    lv_area_t area;
    int buttons = -1;
    if (window == NULL || !dwm_focused(window) || gui_mouse_poll(&mouse) != GUI_OK) return -1;
    dwm_lock();
    lv_obj_get_coords(window->client, &area);
    if ((int)mouse.x >= area.x1 && (int)mouse.x <= area.x2 && (int)mouse.y >= area.y1 && (int)mouse.y <= area.y2) {
        *x = (int)mouse.x - area.x1;
        *y = (int)mouse.y - area.y1;
        buttons = mouse.buttons;
    }
    dwm_unlock();
    return buttons;
}

static void on_close(lv_event_t *e) { dwm_post((DwmWindow *)lv_event_get_user_data(e), DWM_EV_CLOSE, 0, 0, 0); }
static void on_minimise(lv_event_t *e) { minimise((DwmWindow *)lv_event_get_user_data(e)); }

/* A dragged window shows its outline only and moves when the button is let go: redrawing a whole window at every step
 * would be far too slow on an 8088. */
static lv_obj_t *outline[4];

static void outline_remove(void)
{
    int i;
    for (i = 0; i < 4; ++i) {
        if (outline[i] != NULL) lv_obj_del(outline[i]);
        outline[i] = NULL;
    }
}

static void outline_show(int x, int y, int width, int height)
{
    int i;
    for (i = 0; i < 4; ++i)
        if (outline[i] == NULL) outline[i] = box(lv_layer_top(), 0, 0, 1, 1, &st_plain);
    for (i = 0; i < 4; ++i) {
        lv_obj_set_pos(outline[i], (lv_coord_t)(i == 3 ? x + width - 2 : x), (lv_coord_t)(i == 1 ? y + height - 2 : y));
        lv_obj_set_size(outline[i], (lv_coord_t)(i < 2 ? width : 2), (lv_coord_t)(i < 2 ? 2 : height));
    }
}

#ifndef __amigaos__
/* Moves a window by copying its picture on the card (S3) and redrawing only what it uncovers, not the whole window
 * twice. 0 when that cannot be done: no engine, the window partly off the screen, or something on top of it. */
static int move_on_card(DwmWindow *window, int x, int y)
{
    lv_disp_t *disp = lv_disp_get_default();
    lv_area_t old, strip;
    lv_point_t pointer = { 0, 0 };
    lv_indev_t *indev = lv_indev_get_act();
    int width, height, dx, dy, i;

    if (!dwm_video_accelerated() || window != dwm_top_window() || start_menu != NULL) return 0;
    lv_obj_get_coords(window->frame, &old);
    width = lv_area_get_width(&old);
    height = lv_area_get_height(&old);
    dx = x - old.x1;
    dy = y - old.y1;
    if (dx == 0 && dy == 0) return 0;
    if (old.x1 < 0 || old.y1 < (int)screen_info.menu_height || old.x2 >= (int)screen_info.width
        || old.y2 >= (int)screen_info.height) return 0;
    if (x < 0 || x + width > (int)screen_info.width || y + height > (int)screen_info.height) return 0;

    outline_remove();
    lv_refr_now(disp);                                   /* the screen without the outline */
    if (!dwm_video_move(old.x1, old.y1, width, height, x, y)) return 0;
    lv_disp_enable_invalidation(disp, false);
    lv_obj_set_pos(window->frame, (lv_coord_t)x, (lv_coord_t)y);
    lv_obj_update_layout(window->frame);
    lv_disp_enable_invalidation(disp, true);
    /* What the window covered and no longer does: a strip beside and one above or below the new place. */
    if (dx != 0) {
        strip = old;
        if (dx > 0) strip.x2 = (lv_coord_t)(LV_MIN(old.x2, x - 1));
        else strip.x1 = (lv_coord_t)(LV_MAX(old.x1, x + width));
        lv_obj_invalidate_area(lv_scr_act(), &strip);
    }
    if (dy != 0) {
        strip = old;
        if (dy > 0) strip.y2 = (lv_coord_t)(LV_MIN(old.y2, y - 1));
        else strip.y1 = (lv_coord_t)(LV_MAX(old.y1, y + height));
        lv_obj_invalidate_area(lv_scr_act(), &strip);
    }
    /* The pointer was part of the picture: redraw where it is and where its copy went. */
    if (indev != NULL) lv_indev_get_point(indev, &pointer);
    for (i = 0; i < 2; ++i) {
        strip.x1 = (lv_coord_t)(pointer.x + i * dx - 16);
        strip.y1 = (lv_coord_t)(pointer.y + i * dy - 16);
        strip.x2 = (lv_coord_t)(strip.x1 + 32);
        strip.y2 = (lv_coord_t)(strip.y1 + 32);
        lv_obj_invalidate_area(lv_scr_act(), &strip);
    }
    return 1;
}
#else
#define move_on_card(window, x, y) 0
#endif

static int sizing_edges;                  /* EDGE_*: a border is being dragged */
static lv_point_t sizing_from;

static void on_title_drag(lv_event_t *e)
{
    DwmWindow *window = (DwmWindow *)lv_event_get_user_data(e);
    lv_indev_t *indev = lv_indev_get_act();
    lv_point_t vector;
    lv_coord_t x, y, width;
    lv_event_code_t code = lv_event_get_code(e);
    if (code == LV_EVENT_PRESSED) {
        dwm_focus(window);
        window->drag_x = lv_obj_get_x(window->frame);
        window->drag_y = lv_obj_get_y(window->frame);
        dwm_cursor_set(DWM_CURSOR_MOVE);
        return;
    }
    width = lv_obj_get_width(window->frame);
    if (code == LV_EVENT_PRESSING) {
        if (indev == NULL) return;
        lv_indev_get_vect(indev, &vector);
        if (vector.x == 0 && vector.y == 0) return;
        window->drag_x += vector.x;
        window->drag_y += vector.y;
    }
    y = window->drag_y;
    if (y < screen_info.menu_height) y = (lv_coord_t)screen_info.menu_height;
    if (y > screen_info.height - DWM_TITLE_HEIGHT) y = (lv_coord_t)(screen_info.height - DWM_TITLE_HEIGHT);
    x = window->drag_x;
    if (x > screen_info.width - 24) x = (lv_coord_t)(screen_info.width - 24);
    if (x < 24 - width) x = (lv_coord_t)(24 - width);
    /* Keep the client area on a byte boundary, so its surface can be copied straight to the screen. */
    x = (lv_coord_t)(((x + DWM_BORDER) / 8) * 8 - DWM_BORDER);
    if (code == LV_EVENT_PRESSING) {
        outline_show(x, y, width, lv_obj_get_height(window->frame));
        return;
    }
    if (outline[0] != NULL && !move_on_card(window, x, y))
        lv_obj_set_pos(window->frame, x, y);                                /* released after moving */
    outline_remove();
}

/* Which edges of a window the point is on: its 3 pixel border, and 12 pixels of it at the two lower corners. */
static int edges_at(const DwmWindow *window, const lv_point_t *point)
{
    lv_area_t a;
    int edges = 0;
    lv_obj_get_coords(window->frame, &a);
    if (point->x < a.x1 || point->x > a.x2 || point->y < a.y1 || point->y > a.y2) return 0;
    if (point->x < a.x1 + DWM_BORDER) edges |= EDGE_LEFT;
    if (point->x > a.x2 - DWM_BORDER) edges |= EDGE_RIGHT;
    if (point->y > a.y2 - DWM_BORDER) edges |= EDGE_BOTTOM;
    if ((edges & (EDGE_LEFT | EDGE_RIGHT)) && point->y > a.y2 - DWM_GRIP) edges |= EDGE_BOTTOM;
    if ((edges & EDGE_BOTTOM) && point->x < a.x1 + DWM_GRIP) edges |= EDGE_LEFT;
    if ((edges & EDGE_BOTTOM) && point->x > a.x2 - DWM_GRIP) edges |= EDGE_RIGHT;
    return edges;
}

static int cursor_of(int edges)
{
    if (edges & EDGE_BOTTOM)
        return edges & EDGE_LEFT ? DWM_CURSOR_SIZE_NESW : edges & EDGE_RIGHT ? DWM_CURSOR_SIZE_NWSE : DWM_CURSOR_SIZE_Y;
    return edges ? DWM_CURSOR_SIZE_X : DWM_CURSOR_ARROW;
}

/* The client size (a multiple of 8 wide) that a pointer moved by dx, dy asks for, and the frame's left edge. */
static void sized(const DwmWindow *window, int edges, int dx, int dy, int *x, int *width, int *height)
{
    int left = lv_obj_get_x(window->frame), top = lv_obj_get_y(window->frame);
    int right = left + lv_obj_get_width(window->frame);
    int w = window->client_width, h = window->client_height;
    int most;
    if (edges & EDGE_RIGHT) w += dx;
    if (edges & EDGE_LEFT) w -= dx;
    if (edges & EDGE_BOTTOM) h += dy;
    most = screen_info.width - 2 * DWM_BORDER - 2;
    if (w > most) w = most;
    w = ((w + 4) / 8) * 8;
    if (w < DWM_MIN_WIDTH) w = DWM_MIN_WIDTH;
    most = screen_info.height - top - DWM_TITLE_HEIGHT - DWM_BORDER - 1;
    if (h > most) h = most;
    if (h < DWM_MIN_HEIGHT) h = DWM_MIN_HEIGHT;
    *x = edges & EDGE_LEFT ? right - w - 2 * DWM_BORDER : left;
    *width = w;
    *height = h;
}

static void resize(DwmWindow *window, int x, int width, int height)
{
    if (width == window->client_width && height == window->client_height) return;
    lv_obj_set_x(window->frame, (lv_coord_t)x);
    lv_obj_set_size(window->frame, (lv_coord_t)(width + 2 * DWM_BORDER),
                    (lv_coord_t)(height + DWM_TITLE_HEIGHT + 1 + DWM_BORDER));
    lv_obj_set_width(window->title_bar, (lv_coord_t)width);
    lv_obj_set_width(window->title_label, (lv_coord_t)(width - 43));
    lv_obj_set_x(window->minimise_button, (lv_coord_t)(width - 24));
    lv_obj_set_x(window->close_button, (lv_coord_t)(width - 12));
    lv_obj_set_size(window->client, (lv_coord_t)width, (lv_coord_t)height);
    window->client_width = width;
    window->client_height = height;
    dwm_post(window, DWM_EV_RESIZE, 0, width, height);
}

/* A border being dragged: like a moved window, only the outline follows until the button is let go. */
static void on_frame(lv_event_t *e)
{
    DwmWindow *window = (DwmWindow *)lv_event_get_user_data(e);
    lv_indev_t *indev = lv_indev_get_act();
    lv_point_t point;
    lv_event_code_t code = lv_event_get_code(e);
    int x, width, height;

    if (indev == NULL || lv_event_get_target(e) != window->frame) return;
    lv_indev_get_point(indev, &point);
    if (code == LV_EVENT_PRESSED) {
        dwm_focus(window);
        sizing_edges = edges_at(window, &point);
        sizing_from = point;
        if (sizing_edges) dwm_cursor_set(cursor_of(sizing_edges));
        return;
    }
    if (!sizing_edges) return;
    sized(window, sizing_edges, point.x - sizing_from.x, point.y - sizing_from.y, &x, &width, &height);
    if (code == LV_EVENT_PRESSING) {
        if (outline[0] != NULL || point.x != sizing_from.x || point.y != sizing_from.y)
            outline_show(x, lv_obj_get_y(window->frame), width + 2 * DWM_BORDER,
                         height + DWM_TITLE_HEIGHT + 1 + DWM_BORDER);
        return;
    }
    if (outline[0] != NULL) resize(window, x, width, height);
    outline_remove();
    sizing_edges = 0;
}

static void on_client_press(lv_event_t *e)
{
    DwmWindow *window = (DwmWindow *)lv_event_get_user_data(e);
    lv_indev_t *indev = lv_indev_get_act();
    lv_point_t point;
    lv_area_t area;
    dwm_focus(window);
    if (indev == NULL) return;
    lv_indev_get_point(indev, &point);
    lv_obj_get_coords(window->client, &area);
    dwm_post(window, DWM_EV_CLICK, 1, point.x - area.x1, point.y - area.y1);
}

/* Copies the program's surface into the LVGL draw buffer (used when the window is covered or first drawn). */
static void on_client_draw(lv_event_t *e)
{
    DwmWindow *window = (DwmWindow *)lv_event_get_user_data(e);
    lv_draw_ctx_t *ctx = lv_event_get_draw_ctx(e);
    lv_area_t area, clip;
    lv_coord_t x, y, buffer_width;

    if (window->bits == NULL) return;
    dwm_memory_map(window->slot);              /* the surface may be in the program's EMS pages */
    lv_obj_get_coords(window->client, &area);
    clip = *ctx->clip_area;
    if (clip.x1 < area.x1) clip.x1 = area.x1;
    if (clip.y1 < area.y1) clip.y1 = area.y1;
    if (clip.x2 > area.x2) clip.x2 = area.x2;
    if (clip.y2 > area.y2) clip.y2 = area.y2;
    if (clip.x2 - area.x1 >= window->surface_width) clip.x2 = (lv_coord_t)(area.x1 + window->surface_width - 1);
    if (clip.y2 - area.y1 >= window->surface_height) clip.y2 = (lv_coord_t)(area.y1 + window->surface_height - 1);
    buffer_width = lv_area_get_width(ctx->buf_area);
    if (clip.x1 > clip.x2) return;
    for (y = clip.y1; y <= clip.y2; ++y) {
        const unsigned char __far *row = window->bits + (unsigned)(y - area.y1) * (unsigned)window->stride;
        lv_color_t *out = (lv_color_t *)ctx->buf + (unsigned)(y - ctx->buf_area->y1) * (unsigned)buffer_width +
                          (unsigned)(clip.x1 - ctx->buf_area->x1);
        if (dwm_mono) {
            dwm_mono_bits(ctx, y, clip.x1, clip.x2, row, area.x1);
            continue;
        }
        for (x = (lv_coord_t)(clip.x1 - area.x1); x <= clip.x2 - area.x1; ++x, ++out)
            out->full = (unsigned char)(((row[x >> 3] >> (7 - (x & 7))) & 1) ? 255 : 0);
    }
}

static lv_obj_t *box(lv_obj_t *parent, int x, int y, int w, int h, lv_style_t *style)
{
    lv_obj_t *obj = lv_obj_create(parent);
    lv_obj_remove_style_all(obj);
    lv_obj_add_style(obj, style, 0);
    lv_obj_set_pos(obj, (lv_coord_t)x, (lv_coord_t)y);
    lv_obj_set_size(obj, (lv_coord_t)w, (lv_coord_t)h);
    lv_obj_clear_flag(obj, LV_OBJ_FLAG_SCROLLABLE);
    return obj;
}

static lv_obj_t *text_at(lv_obj_t *parent, int x, int y, const char *text)
{
    lv_obj_t *label = lv_label_create(parent);
    lv_label_set_text(label, text);
    lv_obj_set_pos(label, (lv_coord_t)x, (lv_coord_t)y);
    return label;
}

static lv_obj_t *button_at(lv_obj_t *parent, int x, int y, int w, int h, const char *text, lv_event_cb_t cb, void *data)
{
    lv_obj_t *button = lv_btn_create(parent);
    lv_obj_t *label;
    lv_obj_remove_style_all(button);
    lv_obj_add_style(button, &st_box, 0);
    lv_obj_add_style(button, &st_inverse, LV_STATE_PRESSED);
    lv_obj_set_pos(button, (lv_coord_t)x, (lv_coord_t)y);
    lv_obj_set_size(button, (lv_coord_t)w, (lv_coord_t)h);
    label = lv_label_create(button);
    lv_label_set_long_mode(label, LV_LABEL_LONG_CLIP);
    lv_label_set_text(label, text);
    lv_obj_set_width(label, (lv_coord_t)(strlen(text) * 8 < (unsigned)w - 2 ? strlen(text) * 8 : w - 2));
    lv_obj_center(label);
    if (cb != NULL) lv_obj_add_event_cb(button, cb, LV_EVENT_CLICKED, data);
    dwm_bevel(button);
    return button;
}

DwmWindow *dwm_open(const char *title, int width, int height)
{
    static int cascade;
    DwmSlot *slot = dwm_self();
    DwmWindow *window = NULL;
    int i, x, y, outer_w, outer_h, work_h = screen_info.height - screen_info.menu_height, framed;

    for (i = 0; i < DWM_MAX_WINDOWS; ++i)
        if (!windows[i].used) { window = &windows[i]; break; }
    if (window == NULL || slot == NULL) return NULL;
    memset(window, 0, sizeof *window);
    window->queue = xQueueCreate(12, sizeof(DwmEvent));
    if (window->queue == NULL) return NULL;
    window->used = 1;
    window->slot = slot;
    strncpy(window->title, title, sizeof window->title - 1);
    if (width <= 0 || width > screen_info.width) width = screen_info.width;
    if (height <= 0 || height > work_h) height = work_h;
    framed = width + 2 * DWM_BORDER <= screen_info.width && height + 1 + DWM_BORDER + DWM_TITLE_HEIGHT <= work_h;
    outer_w = framed ? width + 2 * DWM_BORDER : width;
    outer_h = framed ? height + 1 + DWM_BORDER + DWM_TITLE_HEIGHT : height;
    if (framed) {
        /* Beside the open windows while there is room, then in a cascade. */
        int right = 0;
        for (i = 0; i < z_count; ++i) {
            int edge = lv_obj_get_x(z_order[i]->frame) + lv_obj_get_width(z_order[i]->frame);
            if (edge > right) right = edge;
        }
        x = (right ? ((right + 8) / 8) * 8 : 0) + 8 - DWM_BORDER;
        y = screen_info.menu_height + 4;
        if (x + outer_w > screen_info.width) {
            x = 16 - DWM_BORDER + (cascade % 6) * 40;
            y = screen_info.menu_height + 16 + (cascade % 6) * 14;
            ++cascade;
        }
        if (x + outer_w > screen_info.width)
            x = ((screen_info.width - outer_w + DWM_BORDER) / 8) * 8 - DWM_BORDER;
        if (x < -DWM_BORDER) x = -DWM_BORDER;
        if (y + outer_h > screen_info.height) y = screen_info.height - outer_h;
    } else {
        x = ((screen_info.width - width) / 2) & ~7;
        y = screen_info.menu_height;
    }

    dwm_lock();
    window->frame = box(lv_scr_act(), x, y, outer_w, outer_h, framed ? &st_frame : &st_plain);
    window->title_bar = NULL;
    if (framed) {
        dwm_bevel(window->frame);
        lv_obj_set_style_pad_top(window->frame, 1, 0);
        lv_obj_set_style_pad_left(window->frame, DWM_BORDER, 0);
        lv_obj_set_style_pad_right(window->frame, DWM_BORDER, 0);
        lv_obj_set_style_pad_bottom(window->frame, DWM_BORDER, 0);
        lv_obj_add_event_cb(window->frame, on_frame, LV_EVENT_PRESSED, window);
        lv_obj_add_event_cb(window->frame, on_frame, LV_EVENT_PRESSING, window);
        lv_obj_add_event_cb(window->frame, on_frame, LV_EVENT_RELEASED, window);
        lv_obj_add_event_cb(window->frame, on_frame, LV_EVENT_PRESS_LOST, window);
    }
    if (framed) {
        window->title_bar = box(window->frame, 0, 0, width, DWM_TITLE_HEIGHT, &st_bar);
        lv_obj_add_flag(window->title_bar, LV_OBJ_FLAG_CLICKABLE);
        lv_obj_add_event_cb(window->title_bar, on_title_drag, LV_EVENT_PRESSED, window);
        lv_obj_add_event_cb(window->title_bar, on_title_drag, LV_EVENT_PRESSING, window);
        lv_obj_add_event_cb(window->title_bar, on_title_drag, LV_EVENT_RELEASED, window);
        lv_obj_add_event_cb(window->title_bar, on_title_drag, LV_EVENT_PRESS_LOST, window);
        (void)dwm_icon_create(window->title_bar, 1, 0, slot->app->icon, DWM_ICON_SMALL);
        window->title_label = text_at(window->title_bar, 16, 2, window->title);
        lv_label_set_long_mode(window->title_label, LV_LABEL_LONG_CLIP);
        lv_obj_set_width(window->title_label, (lv_coord_t)(width - 43));
        window->minimise_button = button_at(window->title_bar, width - 24, 0, 12, 11, "_", on_minimise, window);
        window->close_button = button_at(window->title_bar, width - 12, 0, 12, 11, "x", on_close, window);
    }
    window->client = box(window->frame, 0, framed ? DWM_TITLE_HEIGHT : 0, width, height, &st_plain);
    lv_obj_add_flag(window->client, LV_OBJ_FLAG_CLICKABLE);
    lv_obj_add_event_cb(window->client, on_client_press, LV_EVENT_PRESSED, window);
    lv_obj_add_event_cb(window->client, on_client_draw, LV_EVENT_DRAW_MAIN_END, window);
    window->client_width = width;
    window->client_height = height;
    z_order[z_count++] = window;
    slot->window = window;
    style_title();
    dwm_unlock();
    return window;
}

static void destroy_window(DwmWindow *window)
{
    if (window == NULL || !window->used) return;
    if (dwm_music_released != NULL) dwm_music_released(window->slot);
    z_remove(window);
    dwm_form_release(window->slot);
    lv_obj_del(window->frame);
    vQueueDelete(window->queue);
    window->queue = NULL;
    window->used = 0;
    style_title();
}

void dwm_title(DwmWindow *window, const char *title)
{
    if (window == NULL) return;
    dwm_lock();
    strncpy(window->title, title, sizeof window->title - 1);
    if (window->title_label != NULL) lv_label_set_text(window->title_label, window->title);
    bar_dirty = 1;
    dwm_unlock();
}

void *dwm_client(DwmWindow *window) { return window->client; }

void *dwm_label(DwmWindow *window, int x, int y, const char *text) { return text_at(window->client, x, y, text); }

static void on_command(lv_event_t *e)
{
    lv_obj_t *button = lv_event_get_target(e);
    DwmWindow *window = (DwmWindow *)lv_event_get_user_data(e);
    dwm_focus(window);
    dwm_post(window, DWM_EV_COMMAND, (int)(long)lv_obj_get_user_data(button), 0, 0);
}

void *dwm_button(DwmWindow *window, int x, int y, int width, int height, const char *text, int id)
{
    lv_obj_t *button = button_at(window->client, x, y, width, height, text, on_command, window);
    lv_obj_set_user_data(button, (void *)(long)id);
    return button;
}

void *dwm_icon_button(DwmWindow *window, int x, int y, int width, int height, int icon, int id)
{
    lv_obj_t *button = (lv_obj_t *)dwm_button(window, x, y, width, height, "", id);
    (void)dwm_icon_create(button, (width - DWM_ICON_LARGE) / 2, (height - DWM_ICON_LARGE) / 2, icon, DWM_ICON_LARGE);
    return button;
}

void *dwm_icon_label(DwmWindow *window, int x, int y, int icon, int size)
{
    return dwm_icon_create(window->client, x, y, icon, size);
}

void dwm_set_text(void *label, const char *text)
{
    if (strcmp(lv_label_get_text((lv_obj_t *)label), text) != 0) lv_label_set_text((lv_obj_t *)label, text);
}

int dwm_wait(DwmWindow *window, DwmEvent *event, long milliseconds)
{
    TickType_t ticks = milliseconds < 0 ? portMAX_DELAY
                       : (TickType_t)((milliseconds * (long)configTICK_RATE_HZ + 999L) / 1000L);
    event->type = DWM_EV_NONE;
    if (window == NULL) { event->type = DWM_EV_CLOSE; return DWM_EV_CLOSE; }
    if (xQueueReceive(window->queue, event, ticks) != pdTRUE) event->type = DWM_EV_NONE;
    /* Once asked to close, a window keeps saying so: programs with nested loops all get out. */
    if (window->closing) event->type = DWM_EV_CLOSE;
    return event->type;
}

void dwm_close_refuse(DwmWindow *window)
{
    if (window != NULL) window->closing = 0;
}

void dwm_sleep(unsigned milliseconds)
{
    vTaskDelay((TickType_t)(((long)milliseconds * configTICK_RATE_HZ + 999L) / 1000L));
}

/* ---- surfaces ---------------------------------------------------------------------------------------------- */

unsigned char __far *dwm_surface(DwmWindow *window, unsigned char __far *bits, int width, int height, int stride)
{
    if (window == NULL) return NULL;
    if (bits == NULL) {
        bits = (unsigned char __far *)dwm_alloc((unsigned)stride * (unsigned)height);
        if (bits == NULL) return NULL;
        _fmemset(bits, 0, (unsigned)stride * (unsigned)height);
    }
    dwm_lock();
    window->bits = bits;
    window->surface_width = width;
    window->surface_height = height;
    window->stride = stride;
    lv_obj_invalidate(window->client);
    dwm_unlock();
    return bits;
}

static int shown_width(const DwmWindow *window)
{
    return window->surface_width < window->client_width ? window->surface_width : window->client_width;
}

static void copy_rows(DwmWindow *window, int left, int top, int bottom)
{
    int y, row;
    unsigned bytes = (unsigned)(shown_width(window) >> 3);
    if (bottom > window->client_height) bottom = window->client_height;
    for (row = top; row < bottom; ++row) {
        const unsigned char __far *source = window->bits + (unsigned)row * (unsigned)window->stride;
        y = lv_obj_get_y(window->frame) + lv_obj_get_y(window->client) + (window->title_bar != NULL ? 1 : 0) + row;
        if (y < screen_info.menu_height || y >= screen_info.height) continue;
        dwm_video_copy_row((unsigned short)y, (unsigned short)(left >> 3), source, bytes);
    }
}

void dwm_present(DwmWindow *window, int top, int bottom)
{
    lv_area_t area;
    if (window == NULL || window->bits == NULL || window->closing) return;
    if (top < 0) top = 0;
    if (bottom > window->surface_height) bottom = window->surface_height;
    if (top >= bottom) return;
    dwm_lock();
    if (!window->minimised) {
        lv_obj_get_coords(window->client, &area);
        if (window == dwm_top_window() && start_menu == NULL && (area.x1 & 7) == 0 && area.x1 >= 0 &&
            (window->surface_width & 7) == 0 && area.x1 + shown_width(window) <= screen_info.width) {
            /* The front window is not covered: its rows go straight to the screen. */
            lv_area_t cursor;
            copy_rows(window, area.x1, top, bottom);
            dwm_bench_presented();
            if (dwm_cursor_area(&cursor) && cursor.x2 >= area.x1 && cursor.x1 <= area.x2 &&
                cursor.y2 >= area.y1 + top && cursor.y1 <= area.y1 + bottom)
                dwm_cursor_redraw();
        } else {
            lv_area_t changed = area;
            changed.y1 = (lv_coord_t)(area.y1 + top);
            changed.y2 = (lv_coord_t)(area.y1 + bottom - 1);
            lv_obj_invalidate_area(window->client, &changed);
        }
    }
    dwm_unlock();
}

/* ---- program memory and tasks ------------------------------------------------------------------------------ */

void __far *dwm_alloc(unsigned size)
{
    DwmSlot *slot = dwm_self();
    void __far *block;
    if (slot == NULL) return NULL;
    block = dwm_memory_alloc(slot, size);
    return block;
}

static void program_task(void *parameter)
{
    DwmSlot *slot = (DwmSlot *)parameter;
    vTaskSetThreadLocalStoragePointer(NULL, 0, slot);
    dwm_memory_open(slot);
    slot->app->entry();
    dwm_exit();
}

void dwm_exit(void)
{
    DwmSlot *slot = dwm_self();
    dwm_tone(0, 0, 0);
    dwm_tone(1, 0, 0);
    dwm_lock();
    destroy_window(slot->window);
    slot->window = NULL;
    dwm_memory_close(slot);
    slot->task = NULL;
    slot->app = NULL;
    bar_dirty = 1;
    dwm_unlock();
    vTaskDelete(NULL);
}

DwmSlot *dwm_running(const DwmApp *app)
{
    int i;
    for (i = 0; i < DWM_MAX_TASKS; ++i)
        if (dwm_slots[i].app == app) return &dwm_slots[i];
    return NULL;
}

int dwm_launch(const DwmApp *app)
{
    DwmSlot *slot = dwm_running(app);
    int i;
    if (slot != NULL) {          /* one copy of each program: bring it to the front */
        dwm_focus(slot->window);
        return 1;
    }
    for (i = 0; i < DWM_MAX_TASKS; ++i)
        if (dwm_slots[i].app == NULL) { slot = &dwm_slots[i]; break; }
    if (slot == NULL) return 0;
    slot->app = app;
    slot->window = NULL;
    if (xTaskCreate(program_task, app->id, app->stack_words, slot, 1, &slot->task) != pdPASS) {
        slot->app = NULL;
        slot->task = NULL;
        dwm_message("Not enough memory to start the program.");
        return 0;
    }
    bar_dirty = 1;
    return 1;
}

/* End a program: ask it to close; one that does not answer within three seconds is deleted. */
void dwm_end(DwmSlot *slot)
{
    if (slot == NULL || slot->app == NULL) return;
    if (slot->window != NULL && !slot->window->closing) {
        dwm_post(slot->window, DWM_EV_CLOSE, 0, 0, 0);
        return;
    }
}

static void reap(void)
{
    int i;
    TickType_t now = xTaskGetTickCount();
    for (i = 0; i < DWM_MAX_TASKS; ++i) {
        DwmSlot *slot = &dwm_slots[i];
        if (slot->app == NULL || slot->window == NULL || !slot->window->closing) continue;
        if ((TickType_t)(now - slot->window->close_tick) < (TickType_t)(3 * configTICK_RATE_HZ)) continue;
        /* The shell holds the lock here, so the program cannot be inside LVGL while it is deleted. */
        vTaskDelete(slot->task);
        destroy_window(slot->window);
        slot->window = NULL;
        dwm_memory_close(slot);
        slot->task = NULL;
        slot->app = NULL;
        bar_dirty = 1;
    }
}

/* ---- menu bar and Start menu ------------------------------------------------------------------------------- */

static lv_obj_t *message_box;
static TickType_t message_tick;

void dwm_message(const char *text)
{
    dwm_lock();
    if (message_box != NULL) lv_obj_del(message_box);
    message_box = box(lv_layer_top(), (screen_info.width - 376) / 2, screen_info.height / 2 - 12, 376, 24, &st_box);
    lv_obj_center(text_at(message_box, 0, 0, text));
    message_tick = xTaskGetTickCount();
    dwm_unlock();
}

static void close_menu(void)
{
    if (start_menu == NULL) return;
    lv_obj_del(start_menu);
    start_menu = NULL;
}

static void select_item(int index)
{
    if (start_menu == NULL || menu_count == 0) return;
    lv_obj_remove_style(menu_items[menu_selected], &st_inverse, 0);
    menu_selected = (index + menu_count) % menu_count;
    lv_obj_add_style(menu_items[menu_selected], &st_inverse, 0);
}

static void run_item(int index)
{
    int apps = menu_count - 1;
    close_menu();
    if (index < apps) (void)dwm_launch(&dwm_apps[index]);
    else quitting = 1;
}

static void on_item(lv_event_t *e) { run_item((int)(long)lv_event_get_user_data(e)); }

#ifdef __amigaos__
#define EXIT_TITLE "Exit to AmigaDOS"
#else
#define EXIT_TITLE "Exit to DOS"
#endif

static void open_menu(void)
{
    int i, apps = 0;
    if (start_menu != NULL) { close_menu(); return; }
    while (dwm_apps[apps].id != NULL && apps < DWM_MAX_MENU - 1) ++apps;
    menu_count = apps + 1;
    start_menu = box(lv_layer_top(), 0, screen_info.menu_height, 202, menu_count * DWM_ITEM_HEIGHT + 2, &st_box);
    dwm_bevel(start_menu);
    for (i = 0; i < menu_count; ++i) {
        menu_items[i] = box(start_menu, 0, i * DWM_ITEM_HEIGHT, 200, DWM_ITEM_HEIGHT, &st_plain);
        lv_obj_add_flag(menu_items[i], LV_OBJ_FLAG_CLICKABLE);
        lv_obj_add_event_cb(menu_items[i], on_item, LV_EVENT_CLICKED, (void *)(long)i);
        (void)dwm_icon_create(menu_items[i], 3, 0, i < apps ? dwm_apps[i].icon : DWM_ICON_EXIT, DWM_ICON_SMALL);
        text_at(menu_items[i], 19, 2, i < apps ? dwm_apps[i].title : EXIT_TITLE);
    }
    menu_selected = 0;
    select_item(0);
}

static void on_start(lv_event_t *e) { (void)e; open_menu(); }

static void on_task_button(lv_event_t *e)
{
    int index = (int)(long)lv_event_get_user_data(e);
    DwmWindow *window = task_button_window[index];
    close_menu();
    if (window == NULL || !window->used) return;
    if (window == dwm_top_window()) minimise(window);
    else dwm_focus(window);
}

static void on_bar_close(lv_event_t *e)
{
    DwmWindow *top = dwm_top_window();
    (void)e;
    if (top != NULL) dwm_post(top, DWM_EV_CLOSE, 0, 0, 0);
}

/* The running programs, in the order of their task slots. */
static void rebuild_bar(void)
{
    DwmWindow *top = dwm_top_window();
    int i, count = 0, room = screen_info.width - 52 - 64, width;
    for (i = 0; i < DWM_MAX_WINDOWS; ++i) {
        if (task_buttons[i] != NULL) lv_obj_del(task_buttons[i]);
        task_buttons[i] = NULL;
        task_button_window[i] = NULL;
    }
    for (i = 0; i < DWM_MAX_TASKS; ++i)
        if (dwm_slots[i].app != NULL && dwm_slots[i].window != NULL) task_button_window[count++] = dwm_slots[i].window;
    width = count ? room / count : 0;
    if (width > 96) width = 96;
    for (i = 0; i < count; ++i) {
        task_buttons[i] = button_at(menu_bar, 52 + i * width, 0, width - 2, screen_info.menu_height - 1,
                                    task_button_window[i]->title, on_task_button, (void *)(long)i);
        if (task_button_window[i] == top) lv_obj_add_style(task_buttons[i], &st_inverse, 0);
    }
    if (top != NULL && top->title_bar == NULL) lv_obj_clear_flag(close_button, LV_OBJ_FLAG_HIDDEN);
    else lv_obj_add_flag(close_button, LV_OBJ_FLAG_HIDDEN);
    bar_dirty = 0;
}

static void update_clock(void)
{
    static TickType_t last;
    static char text[12];
    char now[12];
    struct dostime_t time;
    TickType_t ticks = xTaskGetTickCount();
    if (text[0] && (TickType_t)(ticks - last) < configTICK_RATE_HZ) return;
    last = ticks;
    /* BIOS time (int 1Ah): DOS itself is not re-entrant and programs may be using it. */
    {
        unsigned long count;
        unsigned seconds, minutes, hours;
        _bios_timeofday(_TIME_GETCLOCK, (long *)&count);
        count = (unsigned long)((count * 10UL) / 182UL);
        seconds = (unsigned)(count % 60UL);
        minutes = (unsigned)((count / 60UL) % 60UL);
        hours = (unsigned)((count / 3600UL) % 24UL);
        time.hour = (unsigned char)hours;
        time.minute = (unsigned char)minutes;
        time.second = (unsigned char)seconds;
    }
    if (dwm_settings.clock12)
        sprintf(now, "%2u:%02u%c", time.hour % 12 ? time.hour % 12 : 12, time.minute, time.hour < 12 ? 'a' : 'p');
    else
        sprintf(now, " %02u:%02u", time.hour, time.minute);
    if (strcmp(now, text) != 0) {
        strcpy(text, now);
        lv_label_set_text(clock_label, text);
    }
}

/* The desktop: black, a sparse grid of dots, or grey (every other pixel). */
static void on_desktop_draw(lv_event_t *e)
{
    lv_draw_ctx_t *ctx = lv_event_get_draw_ctx(e);
    lv_coord_t x, y, width;
    int step, row_step;
    if (dwm_settings.pattern == 0) return;
    step = dwm_settings.pattern == 1 ? 8 : 2;
    row_step = dwm_settings.pattern == 1 ? 6 : 1;
    width = lv_area_get_width(ctx->buf_area);
    for (y = ctx->clip_area->y1; y <= ctx->clip_area->y2; ++y) {
        lv_color_t *row = (lv_color_t *)ctx->buf + (unsigned)(y - ctx->buf_area->y1) * (unsigned)width;
        if (y % row_step) continue;
        if (dwm_mono) {
            dwm_mono_dots(ctx, y, ctx->clip_area->x1, ctx->clip_area->x2,
                          ink(dwm_settings.pattern == 1 ? DWM_C_LIGHT : DWM_C_SHADOW),
                          (unsigned char)(dwm_settings.pattern == 1 ? 0x80 : y & 1 ? 0x55 : 0xAA));
            continue;
        }
        x = (lv_coord_t)((ctx->clip_area->x1 / step) * step + (dwm_settings.pattern == 2 ? (y & 1) : 0));
        if (x < ctx->clip_area->x1) x = (lv_coord_t)(x + step);
        for (; x <= ctx->clip_area->x2; x = (lv_coord_t)(x + step))
            row[x - ctx->buf_area->x1] = ink(dwm_settings.pattern == 1 ? DWM_C_LIGHT : DWM_C_SHADOW);
    }
}

void dwm_refresh_screen(void)
{
    dwm_lock();
    bar_dirty = 1;
    lv_obj_invalidate(lv_scr_act());
    dwm_unlock();
}

static void fill(lv_style_t *style, int back, int text)
{
    lv_style_set_bg_opa(style, LV_OPA_COVER);
    lv_style_set_bg_color(style, ink(back));
    lv_style_set_text_color(style, ink(text));
    lv_style_set_border_width(style, 0);
    lv_style_set_pad_all(style, 0);
}

void dwm_apply_colours(void)
{
    int i;
    dwm_theme_set(dwm_settings.scheme, dwm_video_depth());
    for (i = 0; i < DWM_COLOURS; ++i)
        if (dwm_settings.colour[i] >= 0) dwm_theme[i] = (unsigned char)dwm_settings.colour[i];
    fill(&st_box, DWM_C_FACE, DWM_C_TEXT);
    fill(&st_frame, DWM_C_FACE, DWM_C_TEXT);
    fill(&st_plain, DWM_C_FACE, DWM_C_TEXT);
    fill(&st_bar, DWM_C_FACE, DWM_C_TEXT);
    fill(&st_title, DWM_C_TITLE, DWM_C_TITLETEXT);
    fill(&st_titleoff, DWM_C_TITLEOFF, DWM_C_TITLEOFFTEXT);
    fill(&st_inverse, DWM_C_SELECT, DWM_C_SELECTTEXT);
    lv_obj_set_style_bg_color(lv_scr_act(), ink(DWM_C_DESKTOP), 0);
    lv_obj_report_style_change(NULL);
}

static void build_desktop(void)
{
    lv_obj_t *root = lv_scr_act();

    dwm_lvgl_initialize();
    lv_style_init(&st_box);
    lv_style_init(&st_frame);
    lv_style_init(&st_plain);
    lv_style_init(&st_bar);
    lv_style_init(&st_title);
    lv_style_init(&st_titleoff);
    lv_style_init(&st_inverse);

    lv_obj_remove_style_all(root);
    lv_obj_set_style_bg_opa(root, LV_OPA_COVER, 0);
    dwm_apply_colours();
    lv_obj_add_event_cb(root, on_desktop_draw, LV_EVENT_DRAW_MAIN_END, NULL);

    menu_bar = box(lv_layer_top(), 0, 0, screen_info.width, screen_info.menu_height, &st_bar);
    start_button = button_at(menu_bar, 0, 0, 48, screen_info.menu_height - 1, "Start", on_start, NULL);
    close_button = button_at(menu_bar, screen_info.width - 64, 0, 12, screen_info.menu_height - 1, "x", on_bar_close, NULL);
    clock_label = text_at(menu_bar, screen_info.width - 50, 2, "");
}

/* ---- input ------------------------------------------------------------------------------------------------- */

void dwm_key(int key)
{
    DwmWindow *top = dwm_top_window();
    if (start_menu != NULL) {
        if (key == DWM_KEY_UP) select_item(menu_selected - 1);
        else if (key == DWM_KEY_DOWN) select_item(menu_selected + 1);
        else if (key == 13) run_item(menu_selected);
        else if (key == 27 || key == DWM_KEY_F10) close_menu();
        return;
    }
    switch (key) {
    case DWM_KEY_F10: open_menu(); return;
    case DWM_KEY_F6:
        if (z_count > 1 || (z_count == 1 && z_order[0]->minimised)) dwm_focus(z_order[0]);
        return;
    case DWM_KEY_F9: minimise(top); return;
    case DWM_KEY_ALT_F4: if (top != NULL) dwm_post(top, DWM_EV_CLOSE, 0, 0, 0); return;
    default: break;
    }
    if (top != NULL) dwm_post(top, DWM_EV_KEY, key, 0, 0);
    else if (key == 13) open_menu();
}

/* What the pointer is over: the cursor shape, the highlighted Start menu entry, and closing the menu or a message by
 * clicking elsewhere. */
static void track_pointer(const GuiMouseState *mouse, int pressed)
{
    static lv_point_t last;
    lv_point_t point;
    lv_obj_t *over;
    int i;
    point.x = (lv_coord_t)mouse->x;
    point.y = (lv_coord_t)mouse->y;
    if (pressed && message_box != NULL) {
        lv_obj_del(message_box);
        message_box = NULL;
    }
    if (start_menu != NULL) {
        lv_area_t a;
        lv_obj_get_coords(start_menu, &a);
        if (point.x >= a.x1 && point.x <= a.x2 && point.y > a.y1 && point.y < a.y2) {
            i = (point.y - a.y1 - 1) / DWM_ITEM_HEIGHT;
            if ((point.x != last.x || point.y != last.y) && i < menu_count && i != menu_selected) select_item(i);
        } else if (pressed && point.y >= screen_info.menu_height) {
            close_menu();
        }
    }
    last = point;
    if (mouse->buttons & GUI_MOUSE_LEFT) return;      /* a drag keeps its cursor */
    over = lv_indev_search_obj(lv_layer_top(), &point);
    if (over == NULL || over == lv_layer_top()) over = lv_indev_search_obj(lv_scr_act(), &point);
    for (i = 0; i < z_count; ++i)
        if (z_order[i]->frame == over && z_order[i]->title_bar != NULL) {
            dwm_cursor_set(cursor_of(edges_at(z_order[i], &point)));
            return;
        }
    dwm_cursor_set(DWM_CURSOR_ARROW);
}

static void read_keyboard(void)
{
    static unsigned char last_buttons;
    GuiMouseState mouse;
    while (_bios_keybrd(_KEYBRD_READY) != 0) {
        unsigned value = _bios_keybrd(_KEYBRD_READ);
        unsigned ascii = value & 0xFF, scan = value >> 8;
        dwm_key((ascii == 0 || ascii == 0xE0) ? (int)(0x100 | scan) : (int)ascii);
    }
    if (gui_mouse_poll(&mouse) == GUI_OK) {
        track_pointer(&mouse, (mouse.buttons & ~last_buttons) != 0);
        if ((mouse.buttons & GUI_MOUSE_RIGHT) && !(last_buttons & GUI_MOUSE_RIGHT)) {
            DwmWindow *top = dwm_top_window();
            if (top != NULL && top->used) {
                lv_area_t area;
                lv_obj_get_coords(top->client, &area);
                if ((int)mouse.x >= area.x1 && (int)mouse.x <= area.x2 && (int)mouse.y >= area.y1 && (int)mouse.y <= area.y2)
                    dwm_post(top, DWM_EV_CLICK, 2, (int)mouse.x - area.x1, (int)mouse.y - area.y1);
            }
        }
        last_buttons = mouse.buttons;
    }
}

/* ---- the shell task ---------------------------------------------------------------------------------------- */

static void shell(void *parameter)
{
    TickType_t last;
    unsigned long remainder = 0;
    int i, open, waited = 0;
    (void)parameter;

#ifndef __amigaos__
    timer_to_rate_generator();
#endif
    dwm_lock();
    for (i = 0; dwm_apps[i].id != NULL; ++i)
        if (dwm_apps[i].flags & DWM_APP_AUTOSTART) (void)dwm_launch(&dwm_apps[i]);
    dwm_unlock();
    last = xTaskGetTickCount();
    for (;;) {
        TickType_t now;
        dwm_lock();
        now = xTaskGetTickCount();
        remainder += (unsigned long)(TickType_t)(now - last) * 1000UL;
        last = now;
        lv_tick_inc((uint32_t)(remainder / configTICK_RATE_HZ));
        remainder %= configTICK_RATE_HZ;
        read_keyboard();
        dwm_script_step();
        reap();
        if (message_box != NULL && (TickType_t)(now - message_tick) > 3 * configTICK_RATE_HZ) {
            lv_obj_del(message_box);
            message_box = NULL;
        }
        if (bar_dirty) rebuild_bar();
        update_clock();
        lv_timer_handler();
        if (quitting) {
            open = 0;
            for (i = 0; i < DWM_MAX_TASKS; ++i)
                if (dwm_slots[i].app != NULL) {
                    ++open;
                    if (dwm_slots[i].window != NULL && !dwm_slots[i].window->closing) dwm_end(&dwm_slots[i]);
                }
            if (open == 0 || ++waited > 10 * configTICK_RATE_HZ) {
                dwm_unlock();
                vTaskEndScheduler();
            }
        }
        dwm_unlock();
        vTaskDelay(1);
    }
}

void dwm_quit(void) { quitting = 1; }

#ifndef __amigaos__
/* A drive without a disk must not ask "Abort, Retry, Fail?" across the graphics screen: the call just fails. */
static int __far no_critical_prompt(unsigned device_error, unsigned error_code, unsigned __far *header)
{
    (void)device_error;
    (void)error_code;
    (void)header;
    return _HARDERR_FAIL;
}
#endif

int main(int argc, char **argv)
{
    const char *video = NULL;
    int i;
#if defined(__386__)
    void (__interrupt __far *critical)() = _dos_getvect(0x24);   /* put back at the end: the extender checks it */
#endif
#ifndef __amigaos__
    _harderr(no_critical_prompt);
   /* Ctrl-C and Ctrl-Break would leave DOS in the middle of a sound card's transfer and interrupt. */
    signal(SIGINT, SIG_IGN);
    signal(SIGBREAK, SIG_IGN);
#endif
    dwm_settings_load();
    for (i = 1; i < argc; ++i) {
        if (argv[i][0] != '/' && argv[i][0] != '-') continue;
        if ((argv[i][1] == 's' || argv[i][1] == 'S') && i + 1 < argc) dwm_script_open(argv[++i]);
        else if ((argv[i][1] == 'v' || argv[i][1] == 'V') && argv[i][2] == ':') video = argv[i] + 3;
#ifndef __amigaos__
        else if (stricmp(argv[i] + 1, "noaccel") == 0) dwm_video_no_acceleration = 1;
#endif
    }
    if (!dwm_video_select(video != NULL ? video : dwm_settings.video)) {
        puts("DWM: no graphics display. MDA is text only; otherwise use /v:hercules, cga, olivetti, t3100, ega,");
        puts("     vga, svga800, svga256, svga256-800, genius or wyse700.");
        return 1;
    }
    dwm_memory_initialize();
    dwm_sound_initialize();
    dwm_palette_load("PANELS.PAL");
    if (gui_initialize() != GUI_OK) {
        gui_shutdown();
        dwm_memory_shutdown();
        puts("DWM: the display could not be initialised.");
        return 1;
    }
    dwm_video_palette();
    dwm_mono_install();
    screen_info.width = GUI_WIDTH;
    screen_info.height = GUI_HEIGHT;
    screen_info.display = dwm_video_title();
    screen_info.menu_height = DWM_MENU_HEIGHT;
    gui_set_escape_exits(0);
    gui_mutex = xSemaphoreCreateRecursiveMutex();
    build_desktop();
    dwm_cursor_initialize();
    if (gui_mutex == NULL || xTaskCreate(shell, "Shell", 3072, NULL, 2, &shell_task) != pdPASS) {
        gui_shutdown();
        puts("DWM: not enough memory.");
        return 1;
    }
    vTaskStartScheduler();
    dwm_sound_shutdown();
    gui_shutdown();
    dwm_memory_shutdown();
    dwm_script_close();
#if defined(__386__)
    _dos_setvect(0x24, critical);
#endif
    puts("Panels closed.");
    return 0;
}
