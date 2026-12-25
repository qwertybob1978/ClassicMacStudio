/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_WINDOW_H
#define CMS_RB_WINDOW_H

/* How RetroBASIC's event statements use retro_window. */

#include "rb_core.h"
#include "retro_window.h"

extern rb_i16 rb_sender;   /* SENDER */
extern rb_i16 rb_keycode;  /* KEYCODE */

void rb_window_start(void);
/* The number of the handler to run, 0 for an event without one, -1 when the program's events have ended and -2
 * (block 0 only) when there is no event. */
rb_i16 rb_window_next(unsigned char block);
/* INPUTBOX$: out holds the answer, or is empty when cancelled. */
void rb_window_input(char *out, int capacity, const char *prompt, const char *initial, const char *title);

#endif
