/*
 * c64gfx - VIC-II bitmap graphics for the Commodore 64, the C64 Ultimate and the Commodore 128 in 40 columns,
 * cc65, C89. Built on the splitscreen library: the picture can fill the screen or share it with a text panel.
 *
 * Memory (VIC bank 2): screen matrix $8C00, character set $9800 (the lower case ROM set), bitmap $A000. The program,
 * its data and the C stack must end below $8C00: link with -Wl -D,__HIMEM__=0x8C00. Link splitscreen.c and
 * splitscreen_irq.s with the program. ClassicStudio does both when a project holds these files.
 *
 * Colours are the VIC colour numbers 0..15 (c64gfx_from_cga translates CGA numbers). Coordinates start at the top
 * left: 320 x 200 in C64GFX_HIRES, 160 x 200 in C64GFX_MULTI. Drawing is clipped to the picture, which ends where
 * the text panel begins. Text is ASCII (this header selects cc65's ASCII character map, so include it before any
 * string or character literal).
 *
 * Hi-res keeps two colours in each 8 x 8 cell (ink and paper): drawing in another ink recolours the cell's set pixels.
 * Multicolour keeps the background colour and three colours per cell: a fourth replaces the third.
 */
#ifndef C64GFX_H
#define C64GFX_H

#include <ascii_charmap.h>

#define C64GFX_HIRES 1
#define C64GFX_MULTI 2

/* Shows an empty picture over the whole screen: mode C64GFX_HIRES or C64GFX_MULTI, all of it in "background".
 * Returns 1, or 0 for an unknown mode or a program that reaches into the screen memory (nothing changes then). */
unsigned char c64gfx_open(unsigned char mode, unsigned char background);

/* Puts the text screen, its colours and the KERNAL interrupt back. Does nothing when no picture is shown. */
void c64gfx_close(void);

/* The mode of the picture, 0 when none is shown. */
unsigned char c64gfx_mode(void);

/* Rows 0..row-1 keep the picture, the rows from "row" (1..24) on become a text panel; 0 gives the picture the whole
 * screen again. The rows that change sides are emptied. Returns 0 for another row or without a picture. */
unsigned char c64gfx_split(unsigned char row);

/* The first row of the text panel, 0 when the picture fills the screen. */
unsigned char c64gfx_split_row(void);

/* Colours of the text panel: the ink of text written from now on, and the panel's background. */
void c64gfx_panel_color(unsigned char ink, unsigned char background);
void c64gfx_border(unsigned char color);

/* Empties the picture (in its background colour) or the text panel. */
void c64gfx_clear_picture(void);
void c64gfx_clear_panel(void);

/* The panel as text: rows count from 0 at the top of the panel, 40 columns. Writing outside it does nothing. */
void c64gfx_panel_put(unsigned char column, unsigned char row, char c);
void c64gfx_panel_print(unsigned char column, unsigned char row, const char *text);
/* Moves the panel's rows up by one; the last row becomes empty. */
void c64gfx_panel_scroll(void);

/* A pixel in a colour; in the background colour it is erased. */
void c64gfx_plot(int x, int y, unsigned char color);
/* Erases a pixel: it shows the background (hi-res: the paper of its cell). */
void c64gfx_unplot(int x, int y);
/* The colour shown at a pixel; the background colour outside the picture. */
unsigned char c64gfx_point(int x, int y);
void c64gfx_line(int x0, int y0, int x1, int y1, unsigned char color);
/* The outline of the rectangle with these corners, and the filled rectangle. */
void c64gfx_box(int x0, int y0, int x1, int y1, unsigned char color);
void c64gfx_bar(int x0, int y0, int x1, int y1, unsigned char color);
void c64gfx_circle(int x, int y, int radius, unsigned char color);
/* Writes text into a hi-res picture at a character cell (column 0..39, row 0..24); paper is the cell's colour behind
 * it. Returns 0 in multicolour, whose double pixels cannot show the character set. */
unsigned char c64gfx_text(unsigned char column, unsigned char row, const char *text, unsigned char ink, unsigned char paper);

/* The screen code (lower case set) of an ASCII character. */
unsigned char c64gfx_screen_code(char c);
/* The VIC colour of a CGA colour number 0..15, and back. */
unsigned char c64gfx_from_cga(unsigned char color);
unsigned char c64gfx_to_cga(unsigned char color);

#endif
