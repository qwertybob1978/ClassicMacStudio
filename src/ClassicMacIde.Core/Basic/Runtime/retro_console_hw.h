/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_CONSOLE_HW_H
#define CMS_RETRO_CONSOLE_HW_H

/* The interface between retro_console.c and the backend of one machine. Programs use retro_console.h. */

#include "retro_console.h"

void rcon_hw_open(void);
/* Leaves the screen; column and row are where the next text would appear. */
void rcon_hw_close(unsigned char column, unsigned char row);
unsigned char rcon_hw_columns(void);
unsigned char rcon_hw_rows(void);
void rcon_hw_put(unsigned char column, unsigned char row, char c);
/* The output moves from a row to the start of the next; a screen backend scrolls when the row is the last one. */
void rcon_hw_newline(unsigned char from_row);
void rcon_hw_locate(unsigned char column, unsigned char row);
/* Shows or hides an input cursor at a position. */
void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible);
void rcon_hw_clear(void);
void rcon_hw_color(unsigned char foreground, unsigned char background);
int rcon_hw_key(void);
unsigned int rcon_hw_seconds(void);
unsigned int rcon_hw_entropy(void);
void rcon_hw_beep(void);

/* Keys read so far plus polls: part of the entropy. */
extern unsigned int rcon_polls;

/* Reads the size from the backend again and moves to the top left: after the text area changed. */
void rcon_resize(void);

/* A text area another library owns, replacing the whole screen: retro_graphics' panel under a picture. Only the
 * Commodore 64 and 128 backend uses it. */
typedef struct rcon_panel {
    unsigned char (*rows)(void);                                        /* at least 1 */
    void (*put)(unsigned char column, unsigned char row, char c);       /* ASCII */
    void (*scroll)(void);
    void (*clear)(void);
    void (*color)(unsigned char foreground, unsigned char background);  /* CGA numbers or RCON_KEEP */
} rcon_panel;

extern const rcon_panel *rcon_hw_panel;

#endif
