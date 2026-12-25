/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_WINDOW_SURFACE_H
#define CMS_RETRO_WINDOW_SURFACE_H

/* A surface of character cells for retro_window_cells.c: the screen of a console, or the work area of a desktop
 * window. A new desktop implements these functions. */

#include "retro_window_priv.h"

/* Keys are ASCII or RCON_KEY_*. */
#define RWS_NONE  0
#define RWS_KEY   1
#define RWS_CLICK 2   /* x, y in cells */
#define RWS_CLOSE 3
#define RWS_MENU  4   /* id of a RWIN_MENUITEM (native menus only) */
#define RWS_REDRAW 5  /* the surface lost its content */

typedef struct rws_event {
    unsigned char type;
    int key, x, y, id;
} rws_event;

/* The surface has its own menu bar (1) or retro_window_cells.c draws the menus itself (0). */
extern const unsigned char rws_native_menus;

/* Opens a surface for the window `frame` and gives its size in cells; origin of the work area is (x, y). */
void rws_open(const rwin_frame *frame, int *x, int *y, int *columns, int *rows);
void rws_close(void);
void rws_title(const char *title);
void rws_clear(void);
/* Writes `length` cells of text (no wrapping); 255 keeps the default colour. */
void rws_text(int x, int y, const char *text, int length, unsigned char color, unsigned char backcolor);
void rws_present(void);
/* One event; block 1 waits a short while for one. */
void rws_poll(rws_event *event, unsigned char block);
unsigned int rws_seconds(void);
/* Native dialogs return the answer; -2 lets retro_window_cells.c draw the dialog. */
int rws_message(const char *title, const char *text, unsigned char yes_no);
int rws_input(const char *title, const char *prompt, char *buffer, int size);

#endif
