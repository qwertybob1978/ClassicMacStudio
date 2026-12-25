/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_WINDOW_PRIV_H
#define CMS_RETRO_WINDOW_PRIV_H

/* Between retro_window.c (state, events) and an implementation (retro_window_cells.c or retro_window_lvgl.c).
 * Programs use retro_window.h. A new toolkit implements the rwx_ functions. */

#include "retro_window.h"

#define RWIN_F_USED     1
#define RWIN_F_ENABLED  2
#define RWIN_F_VISIBLE  4
#define RWIN_F_DIRTY    8

typedef struct rwin_control {
    unsigned char kind, window, flags, color, backcolor;
    int x, y, width, height;
    int value, minimum, maximum;
    char text[RWIN_TEXT_SIZE];
} rwin_control;

typedef struct rwin_frame {
    unsigned char used;
    int x, y, width, height;
    char title[RWIN_TEXT_SIZE];
} rwin_frame;

extern rwin_control rwin_controls[RWIN_MAX_CONTROLS];
extern rwin_frame rwin_frames[RWIN_MAX_WINDOWS];
extern int rwin_count_controls;   /* highest used id + 1 */
extern int rwin_current;          /* the shown window or -1 */
extern int rwin_focus_id;         /* the control with the focus or -1 */

/* Adds an event to the queue; extra events are dropped when it is full. */
void rwin_push(unsigned char type, int id, int key);
/* The text of list row `row` (from 1) of a control, or 0. */
const char *rwin_row_text(int id, int row);

/* The implementation. */
void rwx_show(void);                 /* rwin_current has just been set */
void rwx_hide(void);
void rwx_close(void);
void rwx_changed(int id);            /* a property, the text or the rows of a control changed */
void rwx_title(void);
void rwx_poll(unsigned char block);  /* handles input once, pushing events; returns at latest after about a tick */
unsigned int rwx_seconds(void);
void rwx_message(const char *title, const char *text);
int rwx_confirm(const char *title, const char *text);
int rwx_input(const char *title, const char *prompt, char *buffer, int size);

#endif
