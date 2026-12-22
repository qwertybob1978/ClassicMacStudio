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

/* Lines are cached: a line that has not changed since it was drawn (same column, colour and text, compared by a
 * 16-bit hash) is not drawn again, which keeps the slow machines usable (the 6502 ones draw text pixel by pixel).
 * Games that paint over a text row must call ui_clear() first. */
static unsigned ui_hash[UI_ROWS];
static unsigned char ui_cleared = 1; /* set by ui_clear(): graphical drawing code forgets what it drew */

static void ui_clear(void)
{
#if RETRO_GRAPHICS
    retro_gfx_clear(RETRO_BLACK);
#else
    retro_clear();
#endif
    memset(ui_hash, 0, sizeof ui_hash);
    ui_cleared = 1;
}

/* Draws the text from the column to the right edge and blanks the rest of the line. The colour is only used by the graphics layer. */
static void ui_line(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    char line[UI_COLS + 1];
    unsigned char n = 0, width = (unsigned char)(UI_COLS - col);
    unsigned hash = (unsigned)(col * 256u + color + 1u);
    while (text && *text && n < width) line[n++] = *text++;
    while (n < width) line[n++] = ' ';
    line[n] = 0;
    for (n = 0; n < width; ++n) hash = (unsigned)(hash * 31u + (unsigned char)line[n]);
    if (hash == 0) hash = 1;
    if (ui_hash[row] == hash) return;
    ui_hash[row] = hash;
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
