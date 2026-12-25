/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_WINDOW_H
#define CMS_RETRO_WINDOW_H

/* Windows, controls, menus and dialogs for C programs (and RetroBASIC's WINDOW statements).
 *
 * One set of calls on every machine. Add retro_window.c and ONE implementation:
 *   retro_window_cells.c + retro_window_console.c   text windows on the retro_console screen (any machine)
 *   retro_window_cells.c + retro_window_desk.c      a GEM or RISC OS Wimp window (desk.h)
 *   retro_window_cells.c + retro_window_wb.c        an Amiga Workbench window (retro_wb.h)
 *   retro_window_lvgl.c                             real LVGL widgets
 *
 * Positions and sizes are character cells on every implementation, so one layout fits them all.
 *
 * The program numbers its windows from 0 and its controls from 0; both are declared once (rwin_window, rwin_add) and
 * keep their state whether or not their window is shown. rwin_show() shows one window; rwin_wait() then returns what
 * the user does. Items of a menu are controls too (RWIN_MENUITEM): they are added after their RWIN_MENU and report
 * RWIN_CLICK, so they are enabled, checked and renamed like any other control. */

#include "retro_console.h"

#if defined(__CC65__) || defined(__Z88DK) || defined(__SCCZ80) || defined(__SDCC) || defined(RWIN_SMALL)
#ifndef RWIN_MAX_CONTROLS
#define RWIN_MAX_CONTROLS 32
#endif
#ifndef RWIN_TEXT_SIZE
#define RWIN_TEXT_SIZE 33
#endif
#ifndef RWIN_MAX_ITEMS
#define RWIN_MAX_ITEMS 24
#endif
#else
#ifndef RWIN_MAX_CONTROLS
#define RWIN_MAX_CONTROLS 96
#endif
#ifndef RWIN_TEXT_SIZE
#define RWIN_TEXT_SIZE 81
#endif
#ifndef RWIN_MAX_ITEMS
#define RWIN_MAX_ITEMS 128
#endif
#endif
#ifndef RWIN_MAX_WINDOWS
#define RWIN_MAX_WINDOWS 4
#endif
#ifndef RWIN_MAX_BINDINGS
#define RWIN_MAX_BINDINGS RWIN_MAX_CONTROLS
#endif

/* Kinds of control. */
#define RWIN_LABEL    1
#define RWIN_BUTTON   2
#define RWIN_CHECKBOX 3
#define RWIN_RADIO    4   /* radios of one window with the same "maximum" (set by RWIN_P_MAX) form a group */
#define RWIN_TEXTBOX  5
#define RWIN_LISTBOX  6
#define RWIN_SLIDER   7
#define RWIN_PROGRESS 8
#define RWIN_PANEL    9
#define RWIN_MENU     10
#define RWIN_MENUITEM 11

/* Properties of rwin_set() and rwin_get(). Truth values are 0 and 1. */
#define RWIN_P_VALUE     0   /* slider and progress position, chosen list row (from 1, 0 none), checked state */
#define RWIN_P_MIN       1
#define RWIN_P_MAX       2
#define RWIN_P_ENABLED   3
#define RWIN_P_VISIBLE   4
#define RWIN_P_FOCUS     5
#define RWIN_P_X         6
#define RWIN_P_Y         7
#define RWIN_P_WIDTH     8
#define RWIN_P_HEIGHT    9
#define RWIN_P_COLOR     10  /* 0 to 15, as rcon_color(); 255 is the default */
#define RWIN_P_BACKCOLOR 11
#define RWIN_P_COUNT     12  /* number of list rows (read only) */

/* Events. */
#define RWIN_NONE   0
#define RWIN_CLICK  1   /* button, checkbox, radio, menu item or list row used */
#define RWIN_CHANGE 2   /* the user changed a textbox, slider, checkbox, radio or list choice */
#define RWIN_SELECT 3   /* Enter or a second click on a list row */
#define RWIN_KEY    4   /* a key that no control used */
#define RWIN_CLOSE  5   /* the close box or Esc */
#define RWIN_TIMER  6
#define RWIN_QUIT   7   /* rwin_quit() was called */

typedef struct rwin_event {
    unsigned char type;
    int id;       /* the control; the window for RWIN_CLOSE; -1 otherwise */
    int key;      /* RWIN_KEY */
    int handler;  /* the number given to rwin_on() for this event, or 0 */
} rwin_event;

/* A window of `width` x `height` cells with its top left corner at column x, row y of the screen. */
void rwin_window(int window, const char *title, int x, int y, int width, int height);
/* A control of a window. x and y count inside the window's work area; a width or height of 0 takes the natural size. */
void rwin_add(int window, int id, unsigned char kind, const char *text, int x, int y, int width, int height);

void rwin_show(int window);
void rwin_hide(void);
/* Hides the window and gives the screen back. Call before the program ends. */
void rwin_close(void);
/* The shown window, or -1. */
int rwin_shown(void);

void rwin_set(int id, unsigned char property, int value);
int rwin_get(int id, unsigned char property);
void rwin_set_text(int id, const char *text);
const char *rwin_text(int id);
void rwin_set_title(int window, const char *title);

/* List rows, numbered from 1. */
void rwin_add_item(int id, const char *text);
void rwin_clear_items(int id);
const char *rwin_item(int id, int row);

/* Binds a number of your choice to an event of a control (id -1: any; the window number for RWIN_CLOSE).
 * rwin_wait() reports it in .handler. Binding the same event again replaces the number. */
void rwin_on(unsigned char event, int id, int handler);
/* RWIN_TIMER every `seconds` seconds; 0 stops it. A machine without a clock never sends it. */
void rwin_timer(unsigned int seconds);
/* Waits for the next event (block 0: only looks) and returns its type. */
unsigned char rwin_wait(rwin_event *event, unsigned char block);
/* The next rwin_wait() returns RWIN_QUIT. */
void rwin_quit(void);

/* Modal dialogs. They also work before a window is shown. */
void rwin_message(const char *title, const char *text);
/* 1 for Yes (or OK), 0 for No or Esc. */
int rwin_confirm(const char *title, const char *text);
/* Edits a line in `buffer` (size bytes); returns 1 for OK, 0 when cancelled. */
int rwin_input(const char *title, const char *prompt, char *buffer, int size);

#endif
