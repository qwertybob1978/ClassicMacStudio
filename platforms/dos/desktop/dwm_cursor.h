/* The shapes of the mouse pointer (dwm_cursor.c). */
#ifndef DWM_CURSOR_H
#define DWM_CURSOR_H

#include "lvgl.h"

enum {
    DWM_CURSOR_ARROW,
    DWM_CURSOR_MOVE,
    DWM_CURSOR_SIZE_X,
    DWM_CURSOR_SIZE_Y,
    DWM_CURSOR_SIZE_NWSE,
    DWM_CURSOR_SIZE_NESW,
    DWM_CURSOR_COUNT
};

void dwm_cursor_initialize(void);
void dwm_cursor_set(int shape);
int dwm_cursor_shape(void);
/* 0 without a mouse. */
int dwm_cursor_area(lv_area_t *area);
void dwm_cursor_redraw(void);

#endif
