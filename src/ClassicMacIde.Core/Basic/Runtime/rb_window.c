/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include <stdio.h>
#include <string.h>
#include "rb_window.h"

rb_i16 rb_sender;
rb_i16 rb_keycode;

/* A run time error of a window program is shown as a message, not only on the console under the window. */
static void show_error(const char *what, int line, const char *file)
{
    static char message[80];
    sprintf(message, "%.20s in line %d (%.40s)", what, line, file);
    rwin_message("Program error", message);
    rwin_close();
}

void rb_window_start(void)
{
    rb_exit_hook = rwin_close;
    rb_error_hook = show_error;
}

rb_i16 rb_window_next(unsigned char block)
{
    rwin_event event;
    unsigned char type;
    if (rwin_shown() < 0) return -1;
    type = rwin_wait(&event, block);
    if (type == RWIN_NONE) return -2;
    if (type != RWIN_QUIT) {
        rb_sender = (rb_i16)event.id;
        rb_keycode = (rb_i16)event.key;
        if (event.handler) return (rb_i16)event.handler;
        if (type != RWIN_CLOSE) return 0;
    }
    rwin_close();
    return -1;
}

void rb_window_input(char *out, int capacity, const char *prompt, const char *initial, const char *title)
{
    int length = 0;
    while (initial[length] && length < capacity) {
        out[length] = initial[length];
        ++length;
    }
    out[length] = 0;
    if (!rwin_input(title, prompt, out, capacity + 1)) out[0] = 0;
}
