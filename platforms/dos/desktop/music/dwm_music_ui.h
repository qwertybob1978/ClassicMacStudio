#ifndef DWM_MUSIC_UI_H
#define DWM_MUSIC_UI_H

/* Drawing shared by the Tracker and Tune Deck windows: an area of a window that the program draws itself. Colours are
 * palette indices (the first 16 are the Windows colours, see dwm_color.h). Coordinates are those of the area. */
#include "lvgl.h"
#include "../dwm_internal.h"

typedef struct UiCanvas {
    lv_draw_ctx_t *ctx;
    int x, y, width, height;       /* the area on the screen */
} UiCanvas;

typedef void (*UiPaint)(const UiCanvas *canvas);

/* A self-drawn object in the window; clicks on it reach the window (DWM_EV_CLICK). Call inside dwm_lock(). */
lv_obj_t *ui_area(DwmWindow *window, int x, int y, int width, int height, UiPaint paint);
void ui_fill(const UiCanvas *canvas, int x, int y, int width, int height, unsigned char colour);
void ui_text(const UiCanvas *canvas, int x, int y, const char *text, unsigned char colour);
void ui_circle(const UiCanvas *canvas, int centre_x, int centre_y, int radius, unsigned char colour);
void ui_line(const UiCanvas *canvas, int x1, int y1, int x2, int y2, unsigned char colour);
/* Another icon on a button made with dwm_icon_button(). */
void ui_button_icon(void *button, int icon);
/* 1 on a black and white screen. */
int ui_mono(void);

#endif
