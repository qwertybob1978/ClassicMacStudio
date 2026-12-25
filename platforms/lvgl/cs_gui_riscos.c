/*
 * cs_gui on the whole screen of RISC OS: the 320 x 256 canvas of riscos_screen.c (a 256-colour mode, 16 colours),
 * the pointer from the mouse hardware drawn by LVGL, keys from the keyboard. Esc ends the program and returns the
 * old screen mode.
 */
#include "cs_gui.h"
#include "cs_gui_cursor.h"
#include "cs_gui_palette.h"
#include "riscos.h"
#include "riscos_screen.h"

#define WIDTH 320
#define HEIGHT 256
#define BUFFER_LINES 16

static unsigned char canvas[WIDTH * HEIGHT];
static lv_color_t pixels[WIDTH * BUFFER_LINES];
static lv_disp_draw_buf_t draw_buffer;
static lv_disp_drv_t display_driver;
static lv_indev_drv_t mouse_driver, key_driver;
static lv_disp_t *display;
static int quit, key_code, key_pending, changed;
static unsigned long last;
/* The mouse reports OS units; the canvas is centred on the screen. */
static int units_x, units_y, units_high;

static void flush(lv_disp_drv_t *driver, const lv_area_t *area, lv_color_t *colors)
{
    int x, y, width = area->x2 - area->x1 + 1;
    for (y = area->y1; y <= area->y2; ++y) {
        unsigned char *row = canvas + y * WIDTH + area->x1;
        for (x = 0; x < width; ++x) row[x] = cs_nearest[colors[x].full];
        colors += width;
    }
    changed = 1;
    lv_disp_flush_ready(driver);
}

/* How many OS units a canvas pixel is, and where the canvas starts. */
static void measure_screen(void)
{
    static const int wanted[] = { 4, 5, 11, 12, -1 };     /* XEig, YEig, XWindLimit, YWindLimit */
    int values[4];
    riscos_vdu_variables(wanted, values);
    units_x = riscos_screen_scale_x() << values[0];
    units_y = riscos_screen_scale_y() << values[1];
    units_high = (values[3] + 1) << values[1];
    units_high -= ((values[3] + 1 - HEIGHT * riscos_screen_scale_y()) / 2) << values[1];
}

static void read_mouse(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    static const int wanted[] = { 4, 11, -1 };
    int values[2], x, y, buttons, left;
    (void)driver;
    riscos_mouse(&x, &y, &buttons);
    riscos_vdu_variables(wanted, values);
    left = (((values[1] + 1 - WIDTH * riscos_screen_scale_x()) / 2) << values[0]);
    x = (x - left) / units_x;
    y = (units_high - 1 - y) / units_y;
    data->point.x = (lv_coord_t)(x < 0 ? 0 : (x >= WIDTH ? WIDTH - 1 : x));
    data->point.y = (lv_coord_t)(y < 0 ? 0 : (y >= HEIGHT ? HEIGHT - 1 : y));
    data->state = (buttons & 4) ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;   /* Select */
}

static void read_key(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    (void)driver;
    data->key = (uint32_t)key_code;
    data->state = key_pending ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
    key_pending = 0;
}

int cs_gui_open(void)
{
    cs_build_nearest();
    if (!riscos_screen_open(WIDTH, HEIGHT, cs_rgb16)) return 1;
    measure_screen();
    lv_init();
    lv_disp_draw_buf_init(&draw_buffer, pixels, NULL, WIDTH * BUFFER_LINES);
    lv_disp_drv_init(&display_driver);
    display_driver.hor_res = WIDTH;
    display_driver.ver_res = HEIGHT;
    display_driver.draw_buf = &draw_buffer;
    display_driver.flush_cb = flush;
    display = lv_disp_drv_register(&display_driver);
    lv_indev_drv_init(&mouse_driver);
    mouse_driver.type = LV_INDEV_TYPE_POINTER;
    mouse_driver.read_cb = read_mouse;
    cs_add_cursor(lv_indev_drv_register(&mouse_driver));
    lv_group_set_default(lv_group_create());
    lv_indev_drv_init(&key_driver);
    key_driver.type = LV_INDEV_TYPE_KEYPAD;
    key_driver.read_cb = read_key;
    lv_indev_set_group(lv_indev_drv_register(&key_driver), lv_group_get_default());
    last = riscos_time();
    return 0;
}

lv_obj_t *cs_gui_screen(void) { return lv_disp_get_scr_act(display); }
void cs_gui_quit(void) { quit = 1; }
int cs_gui_is_mono(void) { return 0; }

int cs_gui_step(void)
{
    unsigned long now = riscos_time();
    int key = key_pending ? -1 : riscos_inkey();
    if (key >= 0) {
        if (key == 27) quit = 1;
        else {
            /* riscos_screen_open makes the cursor keys return 136..139 */
            key_code = key == 136 ? LV_KEY_LEFT : key == 137 ? LV_KEY_RIGHT : key == 138 ? LV_KEY_DOWN
                : key == 139 ? LV_KEY_UP : key == 13 ? LV_KEY_ENTER : key == 127 || key == 8 ? LV_KEY_BACKSPACE
                : key == 9 ? LV_KEY_NEXT : key;
            key_pending = 1;
        }
    }
    lv_tick_inc((uint32_t)(now - last) * 10U);
    last = now;
    lv_timer_handler();
    if (changed) {
        riscos_screen_show(canvas);
        changed = 0;
    }
    riscos_wait_vsync();
    return !quit;
}

void cs_gui_close(void) { riscos_screen_close(); }
