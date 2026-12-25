/* retro_game.h (the 40 x 16 character games) in a window of the DOS desktop. Hercules: 8 x 8 cells shown twice their
 * size (640 x 256); CGA 640x200: twice as wide (640 x 128). */
#include <string.h>
#include <i86.h>
#include "retro_game.h"
#include "dwm.h"

#if defined(FREERTOSX86_CGA640)
#define SCALE_Y 1
#else
#define SCALE_Y 2
#endif
#define SURFACE_W 640
#define SURFACE_H (128 * SCALE_Y)
#define STRIDE (SURFACE_W / 8)

static DwmWindow *window;
static unsigned char __far *surface;
static int dirty_top = SURFACE_H, dirty_bottom;
static int click_x = -1, click_y;

static void present(void)
{
    if (dirty_bottom > dirty_top) dwm_present(window, dirty_top, dirty_bottom);
    dirty_top = SURFACE_H;
    dirty_bottom = 0;
}

static void retro_pixel(unsigned short x, unsigned short y, int on)
{
    unsigned char __far *at;
    unsigned char mask;
    int i;
    if (surface == NULL || x >= 320 || y >= 128) return;
    mask = (unsigned char)(0xC0 >> ((x & 3) * 2));
    for (i = 0; i < SCALE_Y; ++i) {
        at = surface + (unsigned)(y * SCALE_Y + i) * STRIDE + (x >> 2);
        if (on) *at |= mask;
        else *at &= (unsigned char)~mask;
    }
    if ((int)y * SCALE_Y < dirty_top) dirty_top = (int)y * SCALE_Y;
    if ((int)(y + 1) * SCALE_Y > dirty_bottom) dirty_bottom = (int)(y + 1) * SCALE_Y;
}

#include "retro_bitmap.h"

int retro_open(const char *title)
{
    window = dwm_open(title != NULL ? title : "Game", SURFACE_W, SURFACE_H);
    if (window == NULL) return 0;
    surface = dwm_surface(window, NULL, SURFACE_W, SURFACE_H, STRIDE);
    dirty_top = SURFACE_H;
    dirty_bottom = 0;
    click_x = -1;
    return surface != NULL;
}

void retro_close(void) { surface = NULL; }

void retro_clear(void)
{
    if (surface == NULL) return;
    _fmemset(surface, 0, (unsigned)STRIDE * SURFACE_H);
    dirty_top = 0;
    dirty_bottom = SURFACE_H;
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    /* The BIOS 8 x 8 font of the first 128 characters. */
    const unsigned char __far *font = (const unsigned char __far *)MK_FP(0xF000, 0xFA6E);
    unsigned char glyph[8], row, code;
    while (*text && x < 40) {
        code = (unsigned char)*text++;
        if (code >= 128) code = '?';
        for (row = 0; row < 8; ++row) glyph[row] = font[code * 8u + row];
        retro_tile(x++, y, glyph, ' ');
    }
}

void retro_wait_frame(void)
{
    present();
    dwm_sleep(40);
}

void retro_beep(void) { dwm_beep(); }

int retro_mouse_click(unsigned char *x, unsigned char *y)
{
    if (click_x < 0) return 0;
    *x = (unsigned char)(click_x < 40 && click_y < 16 ? click_x : 255);
    *y = (unsigned char)(click_x < 40 && click_y < 16 ? click_y : 255);
    click_x = -1;
    return 1;
}

int retro_poll_key(void)
{
    DwmEvent event;
    present();
    switch (dwm_wait(window, &event, 0)) {
    case DWM_EV_CLOSE:
        dwm_sleep(14);
        return RETRO_QUIT;
    case DWM_EV_CLICK:
        if (event.code == 2) return 'e';
        click_x = event.x / 16;
        click_y = event.y / (8 * SCALE_Y);
        return ' ';
    case DWM_EV_KEY:
        if (event.code >= 0x100) return 0;
        return event.code == 27 ? RETRO_QUIT : event.code;
    default:
        return 0;
    }
}
