/*
 * cs_gui on a native desktop through desk.h: a GEM window on the Atari ST / STE, a Wimp window on RISC OS. LVGL
 * renders into the window's canvas; the desktop's pointer and keys drive it; File > Quit and the close box end the
 * program. The title of the window is CS_GUI_TITLE.
 */
#include <string.h>
#include "cs_gui.h"
#include "desk.h"
#ifdef __riscos__
#include "riscos.h"
#else
#include <mint/osbind.h>
#endif

#ifndef CS_GUI_TITLE
#define CS_GUI_TITLE "LVGL form"
#endif
/* The canvas: the size of the designer's screen, less what a small screen needs for menu and title bars. */
#ifndef CS_GUI_WIDTH
#define CS_GUI_WIDTH 320
#endif
#ifndef CS_GUI_HEIGHT
#define CS_GUI_HEIGHT 256
#endif
#define BUFFER_LINES 16
#define MENU_QUIT 1

#if LV_COLOR_DEPTH != 1
#include "cs_gui_palette.h"
#endif

static const desk_item file_items[] = { { "Quit", MENU_QUIT }, { 0, 0 } };
static const desk_menu menus[] = { { "File", file_items }, { 0, 0 } };
static unsigned char canvas[CS_GUI_WIDTH * CS_GUI_HEIGHT];
static lv_color_t pixels[CS_GUI_WIDTH * BUFFER_LINES];
static lv_disp_draw_buf_t draw_buffer;
static lv_disp_drv_t display_driver;
static lv_indev_drv_t mouse_driver, key_driver;
static lv_disp_t *display;
static int quit, key_code, key_pending, click_x, click_y, clicked;
static unsigned long last;

#ifndef __riscos__
/* MiNTLib's start-up gives the program this much stack: the default of a few KB is far too little for LVGL. */
long _stksize = 32768L;

static long hz200;
static long read_hz200(void) { hz200 = *(volatile long *)0x4BA; return 0; }
#endif

static unsigned long milliseconds(void)
{
#ifdef __riscos__
    return riscos_time() * 10UL;
#else
    Supexec(read_hz200);
    return (unsigned long)hz200 * 5UL;
#endif
}

static void flush(lv_disp_drv_t *driver, const lv_area_t *area, lv_color_t *colors)
{
    int x, y, width = area->x2 - area->x1 + 1;
    for (y = area->y1; y <= area->y2; ++y) {
        unsigned char *row = canvas + y * CS_GUI_WIDTH + area->x1;
#if LV_COLOR_DEPTH == 1
        for (x = 0; x < width; ++x) row[x] = colors[x].full ? 0 : 1;
#else
        for (x = 0; x < width; ++x) row[x] = cs_nearest[colors[x].full];
#endif
        colors += width;
    }
    desk_canvas_dirty(area->x1, area->y1, width, area->y2 - area->y1 + 1);
    lv_disp_flush_ready(driver);
}

static void read_mouse(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    static int x, y;
    int px, py;
    (void)driver;
    if (desk_pointer(&px, &py) & 1) {
        desk_canvas_pointer(&px, &py);
        x = px; y = py;
        data->state = LV_INDEV_STATE_PRESSED;
    } else if (clicked) {
        /* pressed and released between two reads */
        x = click_x; y = click_y;
        data->state = LV_INDEV_STATE_PRESSED;
    } else {
        data->state = LV_INDEV_STATE_RELEASED;
    }
    clicked = 0;
    data->point.x = (lv_coord_t)x;
    data->point.y = (lv_coord_t)y;
}

static void read_key(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    (void)driver;
    data->key = (uint32_t)key_code;
    data->state = key_pending ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
    key_pending = 0;
}

static uint32_t map_key(int key)
{
    switch (key) {
    case DESK_K_UP: return LV_KEY_UP;
    case DESK_K_DOWN: return LV_KEY_DOWN;
    case DESK_K_LEFT: return LV_KEY_LEFT;
    case DESK_K_RIGHT: return LV_KEY_RIGHT;
    case DESK_K_ENTER: return LV_KEY_ENTER;
    case DESK_K_BACKSPACE: return LV_KEY_BACKSPACE;
    case DESK_K_DELETE: return LV_KEY_DEL;
    case DESK_K_TAB: return LV_KEY_NEXT;
    case DESK_K_ESC: return LV_KEY_ESC;
    case DESK_K_HOME: return LV_KEY_HOME;
    case DESK_K_END: return LV_KEY_END;
    default: return key > 0 && key < 0x100 ? (uint32_t)key : 0;
    }
}

int cs_gui_open(void)
{
    static const unsigned char two[16][3] = { { 255, 255, 255 }, { 0, 0, 0 } };
#if LV_COLOR_DEPTH == 1
    desk_canvas(canvas, CS_GUI_WIDTH, CS_GUI_HEIGHT, two);
#else
    (void)two;
    cs_build_nearest();
    desk_canvas(canvas, CS_GUI_WIDTH, CS_GUI_HEIGHT, cs_rgb16);
#endif
    if (desk_open(CS_GUI_TITLE, menus, 0, 0, 0)) return 1;
    lv_init();
    lv_disp_draw_buf_init(&draw_buffer, pixels, NULL, CS_GUI_WIDTH * BUFFER_LINES);
    lv_disp_drv_init(&display_driver);
    display_driver.hor_res = CS_GUI_WIDTH;
    display_driver.ver_res = CS_GUI_HEIGHT;
    display_driver.draw_buf = &draw_buffer;
    display_driver.flush_cb = flush;
    display = lv_disp_drv_register(&display_driver);
    if (cs_gui_is_mono()) cs_gui_mono_theme(display);
    lv_indev_drv_init(&mouse_driver);
    mouse_driver.type = LV_INDEV_TYPE_POINTER;
    mouse_driver.read_cb = read_mouse;
    lv_indev_drv_register(&mouse_driver);
    lv_group_set_default(lv_group_create());
    lv_indev_drv_init(&key_driver);
    key_driver.type = LV_INDEV_TYPE_KEYPAD;
    key_driver.read_cb = read_key;
    lv_indev_set_group(lv_indev_drv_register(&key_driver), lv_group_get_default());
    last = milliseconds();
    return 0;
}

lv_obj_t *cs_gui_screen(void) { return lv_disp_get_scr_act(display); }
void cs_gui_quit(void) { quit = 1; }
int cs_gui_is_mono(void) { return LV_COLOR_DEPTH == 1; }

int cs_gui_step(void)
{
    desk_event event;
    unsigned long now;
    int wait = 20;
    while (desk_wait(&event, wait) != DESK_NONE) {
        wait = 0;
        if (event.type == DESK_QUIT || (event.type == DESK_MENU && event.id == MENU_QUIT)) quit = 1;
        else if (event.type == DESK_KEY) {
            key_code = (int)map_key(event.key);
            key_pending = key_code != 0;
        } else if (event.type == DESK_CLICK) {
            click_x = event.x; click_y = event.y;
            desk_canvas_pointer(&click_x, &click_y);
            clicked = 1;
        }
        if (quit || key_pending || clicked) break;
    }
    now = milliseconds();
    lv_tick_inc((uint32_t)(now - last));
    last = now;
    lv_timer_handler();
    desk_canvas_present();
    return !quit;
}

void cs_gui_close(void) { desk_close(); }
