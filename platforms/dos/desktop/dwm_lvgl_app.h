#ifndef DWM_LVGL_APP_H
#define DWM_LVGL_APP_H

/*
 * Makes the source of a full-screen DOS LVGL form (gui_task.c, user_events.c, written by the form designer) a program
 * of the DOS desktop, without a change to it. build-desktop.ps1 includes this file first in every source of an "lvgl"
 * program. lv_scr_act() is the program's own form; the desktop owns the screen, the mouse and LVGL's timers.
 */
#include "FreeRTOS.h"
#include "task.h"
#include "lvgl.h"
#include "gui.h"
#include "dos_agent.h"

lv_obj_t *dwm_form_screen(void);
lv_color_t dwm_form_hex(unsigned long rgb);
void dwm_form_open(void);        /* before the form is built: takes the LVGL lock */
void dwm_form_ready(void);       /* the form is built: opens the window around it and releases the lock */
void dwm_form_step(void);        /* one pass of the program: keys, close */

#define lv_scr_act() dwm_form_screen()
#define lv_color_hex(rgb) dwm_form_hex(rgb)
#define lv_color_black() dwm_form_hex(0UL)
#define lv_color_white() dwm_form_hex(0xFFFFFFUL)
#define lv_color_make(r, g, b) dwm_form_hex(((unsigned long)(r) << 16) | ((unsigned)(g) << 8) | (unsigned)(b))
#define gui_initialize() (dwm_form_open(), GUI_OK)
#define gui_clear() ((void)0)
#define gui_mark_form_drawn() dwm_form_ready()
#define gui_process() dwm_form_step()
#define dos_agent_log(level, text) ((void)0)

#endif
