/*
 * cs_gui in a window on the Workbench screen, built on retro_wb (which a Workbench project carries in src/). It works
 * from Kickstart 1.3 (4 colours) to AGA: LVGL renders RGB332 into a small partial buffer, every value is mapped to the
 * nearest pen of the Workbench screen, turned into bitplanes in an off-screen bitmap and blitted into the window.
 * Project > Quit, the close gadget and Esc end the program.
 */
#include <exec/types.h>
#include <exec/memory.h>
#include <intuition/intuition.h>
#include <graphics/gfx.h>
#include <dos/dos.h>
#include <proto/exec.h>
#include <proto/intuition.h>
#include <proto/graphics.h>
#include <proto/dos.h>
#include <string.h>

#include "cs_gui.h"
#include "c2p.h"
#include "retro_wb.h"

/* libnix start-up code gives the program this much stack */
unsigned long __stack = 65536UL;

#define BUFFER_LINES 16
#define MENU_QUIT 1

static const RwbMenuItem menu[] = { RWB_MENU("Project"), RWB_ITEM("Quit", 'Q', MENU_QUIT), RWB_END };

static RwbWindow *window;
static struct BitMap bitmap;
static int width, height, depth, quit, key_code, key_pending, mouse_x, mouse_y, mouse_down, clicked;
static uint8_t pens[256];
static uint8_t *chunky;                     /* one buffer of rows as pen numbers */
static lv_color_t *pixels;
static lv_disp_draw_buf_t draw_buffer;
static lv_disp_drv_t display_driver;
static lv_indev_drv_t mouse_driver, key_driver;
static lv_disp_t *display;
static uint32_t last_ms;

static void flush(lv_disp_drv_t *driver, const lv_area_t *area, lv_color_t *colors)
{
    int x1 = area->x1 & ~7, x2 = area->x2 | 7, y, x, p, rows = area->y2 - area->y1 + 1;
    int area_width = area->x2 - area->x1 + 1;
    uint8_t *plane[8];
    if (x2 >= width) x2 = width - 1;
    /* the off-screen bitmap holds what was drawn before, so the pixels next to the area stay as they were */
    for (y = 0; y < rows; ++y) {
        int line = area->y1 + y;
        for (p = 0; p < depth; ++p) plane[p] = (uint8_t *)bitmap.Planes[p] + (ULONG)line * bitmap.BytesPerRow + (x1 >> 3);
        p2c_row(plane, chunky, x2 - x1 + 1, depth);
        for (x = 0; x < area_width; ++x) chunky[area->x1 - x1 + x] = pens[colors[x].full];
        colors += area_width;
        c2p_row(chunky, plane, x2 - x1 + 1, depth, NULL);
    }
    BltBitMapRastPort(&bitmap, area->x1, area->y1, window->rp, window->left + area->x1, window->top + area->y1,
                      area_width, rows, 0xC0);
    WaitBlit();
    lv_disp_flush_ready(driver);
}

static void read_mouse(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    (void)driver;
    data->point.x = (lv_coord_t)mouse_x;
    data->point.y = (lv_coord_t)mouse_y;
    /* a press and release between two reads still counts */
    data->state = mouse_down || clicked ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
    clicked = 0;
}

static void read_key(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    (void)driver;
    data->key = (uint32_t)key_code;
    data->state = key_pending ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
    key_pending = 0;
}

static void poll_events(void)
{
    RwbEvent event;
    while (rwb_next_event(window, &event)) {
        switch (event.type) {
        case RWB_EV_CLOSE:
            quit = 1;
            break;
        case RWB_EV_MENU:
            if (event.id == MENU_QUIT) quit = 1;
            break;
        case RWB_EV_MOUSEDOWN:
            mouse_x = event.x; mouse_y = event.y;
            if (event.button == 1) { mouse_down = 1; clicked = 1; }
            break;
        case RWB_EV_MOUSEUP:
            mouse_x = event.x; mouse_y = event.y;
            if (event.button == 1) mouse_down = 0;
            break;
        case RWB_EV_MOVE:
            mouse_x = event.x; mouse_y = event.y;
            break;
        case RWB_EV_REFRESH:
            BltBitMapRastPort(&bitmap, 0, 0, window->rp, window->left, window->top, width, height, 0xC0);
            break;
        case RWB_EV_KEY:
            if (event.raw == RWB_KEY_ESC) { quit = 1; break; }
            key_code = event.raw == RWB_KEY_UP ? LV_KEY_UP : event.raw == RWB_KEY_DOWN ? LV_KEY_DOWN
                : event.raw == RWB_KEY_LEFT ? LV_KEY_LEFT : event.raw == RWB_KEY_RIGHT ? LV_KEY_RIGHT
                : event.raw == RWB_KEY_DEL ? LV_KEY_DEL : event.ascii == 13 ? LV_KEY_ENTER
                : event.ascii == 8 ? LV_KEY_BACKSPACE : event.ascii == 9 ? LV_KEY_NEXT : event.ascii;
            key_pending = key_code != 0;
            break;
        default:
            break;
        }
    }
}

static uint32_t now_ms(void)
{
    struct DateStamp ds;
    DateStamp(&ds);
    return (uint32_t)(ds.ds_Minute * 60000UL + ds.ds_Tick * 20UL);
}

int cs_gui_open(void)
{
    RwbSpec spec;
    int i, p;
    memset(&spec, 0, sizeof spec);
    spec.title = "LVGL form";
    spec.flags = RWB_MOUSEMOVE;
    spec.menu = menu;
    window = rwb_open(&spec);
    if (!window) return 21;
    width = window->width & ~15;
    height = window->height;
    for (depth = 1; depth < 8 && (1 << depth) < window->colors; ++depth) {}
    InitBitMap(&bitmap, depth, width, height);
    for (p = 0; p < depth; ++p) {
        bitmap.Planes[p] = AllocRaster(width, height);
        if (!bitmap.Planes[p]) { cs_gui_close(); return 23; }
        memset(bitmap.Planes[p], 0, RASSIZE(width, height));
    }
    for (i = 0; i < 256; ++i) {
        lv_color_t value;
        value.full = (uint8_t)i;
        pens[i] = (uint8_t)rwb_match_pen(window, value.ch.red * 255 / 7, value.ch.green * 255 / 7, value.ch.blue * 255 / 3);
    }
    chunky = (uint8_t *)AllocMem((ULONG)width + 16, MEMF_ANY);
    pixels = (lv_color_t *)AllocMem((ULONG)width * BUFFER_LINES, MEMF_ANY);
    if (!chunky || !pixels) { cs_gui_close(); return 23; }

    lv_init();
    lv_disp_draw_buf_init(&draw_buffer, pixels, NULL, (uint32_t)width * BUFFER_LINES);
    lv_disp_drv_init(&display_driver);
    display_driver.hor_res = (lv_coord_t)width;
    display_driver.ver_res = (lv_coord_t)height;
    display_driver.draw_buf = &draw_buffer;
    display_driver.flush_cb = flush;
    display = lv_disp_drv_register(&display_driver);
    lv_indev_drv_init(&mouse_driver);
    mouse_driver.type = LV_INDEV_TYPE_POINTER;
    mouse_driver.read_cb = read_mouse;
    lv_indev_drv_register(&mouse_driver);
    lv_group_set_default(lv_group_create());
    lv_indev_drv_init(&key_driver);
    key_driver.type = LV_INDEV_TYPE_KEYPAD;
    key_driver.read_cb = read_key;
    lv_indev_set_group(lv_indev_drv_register(&key_driver), lv_group_get_default());
    last_ms = now_ms();
    return 0;
}

lv_obj_t *cs_gui_screen(void) { return lv_disp_get_scr_act(display); }
void cs_gui_quit(void) { quit = 1; }
int cs_gui_is_mono(void) { return 0; }

int cs_gui_step(void)
{
    uint32_t now = now_ms();
    poll_events();
    if (now != last_ms) {
        lv_tick_inc(now - last_ms);
        last_ms = now;
    }
    lv_timer_handler();
    Delay(1);
    return !quit;
}

void cs_gui_close(void)
{
    int p;
    if (chunky) FreeMem(chunky, (ULONG)width + 16);
    if (pixels) FreeMem(pixels, (ULONG)width * BUFFER_LINES);
    for (p = 0; p < depth; ++p)
        if (bitmap.Planes[p]) FreeRaster(bitmap.Planes[p], width, height);
    if (window) rwb_close(window);
    chunky = 0; pixels = 0; window = 0;
}
