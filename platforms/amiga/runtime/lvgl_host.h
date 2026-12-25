/*
 * The runtime that hosts LVGL, for code that runs its own loop instead of returning from form_create(): a program
 * that waits for events calls lvgl_host_step() while it waits (retro_window_lvgl.c does).
 */
#ifndef CMS_LVGL_HOST_H
#define CMS_LVGL_HOST_H

/* One turn of the main loop: input, tick, LVGL timers and drawing, then a wait of about one frame. */
void lvgl_host_step(void);
/* 1 once when the user asked to close the program (Esc), then 0 until the next time. */
int lvgl_host_take_quit(void);
/* Ends the main loop after form_create() returns. */
void lvgl_host_quit(void);
/* Gives the screen back; safe to call twice. For a program that ends with exit() inside form_create(). */
void lvgl_host_shutdown(void);

#endif
