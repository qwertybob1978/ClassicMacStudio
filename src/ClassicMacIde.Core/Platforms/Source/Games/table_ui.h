#ifndef CMS_TABLE_UI_H
#define CMS_TABLE_UI_H

/* Drawing shared by the table games (Flip Fields, Twenty-One Table, Lucky Reels): one text line API for the
 * character layer (retro_game.h, 32 of its 40 columns and 16 rows) and the graphics layer (retro_gfx.h, 32 x 24
 * cells). The games keep their own board, card and reel drawing; only lines of text are common. */
#include <string.h>
#include "table_rng.h"

#if RETRO_GRAPHICS
#include "retro_gfx_game.h"
#define UI_ROWS 24
#else
#include "retro_game.h"
#define UI_ROWS 16
#endif
#define UI_COLS 32

#define UI_WHITE 1
#define UI_YELLOW 7
#define UI_GREEN 13
#define UI_GREY 15
#define UI_RED 2
#define UI_CYAN 3

/* Lines are cached: a line that has not changed since it was drawn is not drawn again, which keeps the slow machines
 * (the 6502 ones draw text pixel by pixel) usable. Games that paint over a text row must call ui_clear() first. */
static char ui_screen[UI_ROWS][UI_COLS + 1];
static unsigned char ui_color[UI_ROWS], ui_col[UI_ROWS];
static unsigned char ui_cleared = 1; /* set by ui_clear(): graphical drawing code forgets what it drew */

static void ui_clear(void)
{
#if RETRO_GRAPHICS
    retro_gfx_clear(RETRO_BLACK);
#else
    retro_clear();
#endif
    memset(ui_screen, 0, sizeof ui_screen);
    ui_cleared = 1;
}

/* Draws the text from the column to the right edge and blanks the rest of the line. The colour is only used by the graphics layer. */
static void ui_line(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    char line[UI_COLS + 1];
    unsigned char n = 0, width = (unsigned char)(UI_COLS - col);
    while (text && *text && n < width) line[n++] = *text++;
    while (n < width) line[n++] = ' ';
    line[n] = 0;
    if (ui_screen[row][0] && ui_col[row] == col && ui_color[row] == color && strcmp(ui_screen[row], line) == 0) return;
    strcpy(ui_screen[row], line);
    ui_col[row] = col;
    ui_color[row] = color;
#if RETRO_GRAPHICS
    retro_gfx_text(col, row, color, line);
#else
    retro_text(col, row, line);
#endif
}

#if RETRO_GRAPHICS
#define ui_present() retro_gfx_present()
#else
#define ui_present() ((void)0)
#endif

static int ui_is_confirm(int key)
{
    return key == ' ' || key == 'e' || key == 'E' || key == '\r' || key == '\n';
}

#endif
