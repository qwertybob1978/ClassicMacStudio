/*
 * cs_gui.h - the common C interface of the ClassicStudio LVGL (v8.3) programs.
 *
 * A program provides
 *     void form_create(lv_obj_t *screen);        builds the widgets (the IDE generates it into src/form.c)
 * and, optionally,
 *     void form_ready(void);                     called once the widgets exist
 *     void <Handler>(void);                      one per click handler named in the designer
 *
 * The platform driver (display, mouse, keyboard, time) implements the functions below. cs_gui_main.c is the usual
 * main(): open, form_create(), step until the user leaves, close. A program with its own main() (for example a
 * language runtime) leaves cs_gui_main.c out and calls the functions itself.
 *
 * Drivers: platforms/lvgl/cs_gui_st.c (Atari ST / STE, full screen), cs_gui_riscos.c (RISC OS, full screen),
 * cs_gui_desk.c (a GEM or Wimp window), platforms/amiga/runtime/amiga_gui.c (Amiga screen) and amiga_gui_wb.c
 * (Workbench window), platforms/mac/runtime/mac_gui.c (Macintosh).
 */
#ifndef CS_GUI_H
#define CS_GUI_H

#include "lvgl.h"

/* Opens the display and the input devices and starts LVGL. Returns 0, or a code above 0 when it cannot. */
int cs_gui_open(void);
/* The LVGL screen to put the widgets on; valid after cs_gui_open(). */
lv_obj_t *cs_gui_screen(void);
/* Reads the input, runs LVGL's timers and shows what changed. Returns 0 once the program should end. */
int cs_gui_step(void);
/* Ends the program: the next cs_gui_step() returns 0. */
void cs_gui_quit(void);
/* Gives the screen, the window and the memory back. */
void cs_gui_close(void);
/* 1 on a one bit per pixel display (Macintosh Plus/SE, Atari monochrome monitor). */
int cs_gui_is_mono(void);

/* The 1-bit theme: LVGL's mono theme with crisp bitmap fonts. Drivers of 1-bit displays call it (cs_gui_theme.c). */
void cs_gui_mono_theme(lv_disp_t *disp);

void form_create(lv_obj_t *screen);

#endif
