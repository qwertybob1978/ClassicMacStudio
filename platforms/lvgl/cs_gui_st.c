/*
 * cs_gui on the whole screen of the Atari ST / STE: low resolution (320 x 200, 16 colours) on a colour monitor, high
 * resolution (640 x 400, one bit) on a monochrome monitor, written straight into screen memory. The mouse is read
 * through the IKBD vector and drawn by LVGL; keys come from the BIOS; time from the 200 Hz timer. Esc ends the
 * program. It starts from the desktop or from the command line.
 */
#include "cs_gui.h"
#include "cs_gui_cursor.h"
#include "st_system.h"

#define MONO (LV_COLOR_DEPTH == 1)
#define WIDTH (MONO ? 640 : 320)
#define HEIGHT (MONO ? 400 : 200)
#define BUFFER_LINES 16

#if !MONO
#include "cs_gui_palette.h"
#endif

/* MiNTLib's start-up gives the program this much stack: the default of a few KB is far too little for LVGL. */
long _stksize = 32768L;

static lv_color_t pixels[640 * BUFFER_LINES];
static lv_disp_draw_buf_t draw_buffer;
static lv_disp_drv_t display_driver;
static lv_indev_drv_t mouse_driver, key_driver;
static lv_disp_t *display;
static unsigned char *screen;
static int quit, key_code, key_pending;
static unsigned long last;

/* One area into screen memory. Low resolution keeps 16 pixels in four words (one per plane), high resolution one bit
 * per pixel with 1 = black. */
static void flush(lv_disp_drv_t *driver, const lv_area_t *area, lv_color_t *colors)
{
    int x, y, width = area->x2 - area->x1 + 1;
    for (y = area->y1; y <= area->y2; ++y) {
#if MONO
        unsigned char *row = screen + (long)y * 80;
        for (x = area->x1; x <= area->x2; ++x, ++colors) {
            unsigned char mask = (unsigned char)(0x80 >> (x & 7));
            if (colors->full) row[x >> 3] &= (unsigned char)~mask;
            else row[x >> 3] |= mask;
        }
        (void)width;
#else
        unsigned short *row = (unsigned short *)(screen + (long)y * 160);
        for (x = area->x1; x <= area->x2; ++x, ++colors) {
            unsigned short *word = row + (x >> 4) * 4;
            unsigned short mask = (unsigned short)(0x8000u >> (x & 15));
            unsigned char colour = cs_nearest[colors->full];
            int plane;
            for (plane = 0; plane < 4; ++plane) {
                if (colour & (1 << plane)) word[plane] |= mask;
                else word[plane] &= (unsigned short)~mask;
            }
        }
        (void)width;
#endif
    }
    lv_disp_flush_ready(driver);
}

static void read_mouse(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    (void)driver;
    data->point.x = st_mouse_x;
    data->point.y = st_mouse_y;
    data->state = (st_mouse_buttons & 1) ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
}

static void read_key(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    (void)driver;
    data->key = (uint32_t)key_code;
    data->state = key_pending ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
    key_pending = 0;
}

static uint32_t map_key(unsigned short key)
{
    int scan = key >> 8, ascii = key & 0xFF;
    switch (scan) {
    case 0x48: return LV_KEY_UP;
    case 0x50: return LV_KEY_DOWN;
    case 0x4B: return LV_KEY_LEFT;
    case 0x4D: return LV_KEY_RIGHT;
    case 0x47: return LV_KEY_HOME;
    case 0x53: return LV_KEY_DEL;
    default: break;
    }
    if (ascii == 13) return LV_KEY_ENTER;
    if (ascii == 8) return LV_KEY_BACKSPACE;
    if (ascii == 9) return LV_KEY_NEXT;
    return (uint32_t)ascii;
}

int cs_gui_open(void)
{
    int i;
    if (!MONO && st_monochrome()) return 2;       /* a colour program needs the colour monitor */
    if (MONO && !st_monochrome()) return 2;
    screen = st_screen_start(0);
#if MONO
    (void)i;
#else
    cs_build_nearest();
    for (i = 0; i < 16; ++i) Setcolor(i, st_color(cs_rgb16[i][0], cs_rgb16[i][1], cs_rgb16[i][2]));
#endif
    st_input_start(1, WIDTH / 2, HEIGHT / 2);
    lv_init();
    lv_disp_draw_buf_init(&draw_buffer, pixels, NULL, (uint32_t)WIDTH * BUFFER_LINES);
    lv_disp_drv_init(&display_driver);
    display_driver.hor_res = WIDTH;
    display_driver.ver_res = HEIGHT;
    display_driver.draw_buf = &draw_buffer;
    display_driver.flush_cb = flush;
    display = lv_disp_drv_register(&display_driver);
    if (MONO) cs_gui_mono_theme(display);
    lv_indev_drv_init(&mouse_driver);
    mouse_driver.type = LV_INDEV_TYPE_POINTER;
    mouse_driver.read_cb = read_mouse;
    cs_add_cursor(lv_indev_drv_register(&mouse_driver));
    lv_group_set_default(lv_group_create());
    lv_indev_drv_init(&key_driver);
    key_driver.type = LV_INDEV_TYPE_KEYPAD;
    key_driver.read_cb = read_key;
    lv_indev_set_group(lv_indev_drv_register(&key_driver), lv_group_get_default());
    last = st_ticks();
    return 0;
}

lv_obj_t *cs_gui_screen(void) { return lv_disp_get_scr_act(display); }
void cs_gui_quit(void) { quit = 1; }
int cs_gui_is_mono(void) { return MONO; }

int cs_gui_step(void)
{
    unsigned long now = st_ticks();
    unsigned short key = key_pending ? 0 : st_read_key();
    if (key) {
        if ((key & 0xFF) == 27) quit = 1;
        else {
            key_code = (int)map_key(key);
            key_pending = key_code != 0;
        }
    }
    lv_tick_inc((uint32_t)(now - last) * 5U);
    last = now;
    lv_timer_handler();
    return !quit;
}

void cs_gui_close(void)
{
    st_input_stop();
    st_screen_stop();
}
