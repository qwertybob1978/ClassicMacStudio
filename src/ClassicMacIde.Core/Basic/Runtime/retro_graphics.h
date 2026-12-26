/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_GRAPHICS_H
#define CMS_RETRO_GRAPHICS_H

/*
 * Graphics beside the retro_console text console: the base of RetroBASIC's SCREEN, PSET, LINE, CIRCLE, DRAWTEXT and
 * SPLIT, for C programs too. Implemented for the Commodore 64, C64 Ultimate and C128 in 40 columns on top of
 * c64gfx.c (platforms/c64/c64gfx) and splitscreen.c; link those, splitscreen_irq.s, retro_console.c,
 * retro_console_input.c and retro_console_cbm.c.
 *
 * Colours are the sixteen CGA numbers of retro_console.h; RCON_KEEP draws in the last colour used (white at first).
 * With a picture on the whole screen the console's text is not shown; after rgfx_split() it goes to the panel below
 * the picture, which wraps and scrolls on its own.
 */
#include "retro_console.h"

/* 0: the text screen. 1: hi-res, 320 x 200. 2: multicolour, 160 x 200. The picture starts empty in the background
 * colour (RCON_KEEP: black) and fills the screen. Returns 0 for another mode or a program too large for graphics. */
unsigned char rgfx_screen(unsigned char mode, unsigned char background);
/* The first text row of the panel (1 to 24); 0 gives the picture the whole screen. Returns 0 for another row or
 * without a picture. */
unsigned char rgfx_split(unsigned char row);
void rgfx_pset(int x, int y, unsigned char color);
void rgfx_preset(int x, int y);
void rgfx_line(int x0, int y0, int x1, int y1, unsigned char color);
void rgfx_box(int x0, int y0, int x1, int y1, unsigned char color);
void rgfx_bar(int x0, int y0, int x1, int y1, unsigned char color);
void rgfx_circle(int x, int y, int radius, unsigned char color);
/* Text in a hi-res picture at a character cell, rows and columns from 1. Returns 0 without a hi-res picture. */
unsigned char rgfx_text(int row, int column, const char *text, unsigned char color);
/* The colour at a pixel, or -1 without a picture. */
int rgfx_point(int x, int y);
/* 0 empties picture and panel (or the text screen), 1 the picture, 2 the panel. */
void rgfx_cls(unsigned char what);
/* Back to the text screen; does nothing without a picture. */
void rgfx_close(void);

#endif
