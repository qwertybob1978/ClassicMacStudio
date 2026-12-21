#ifndef CMS_RETRO_GFX_GAME_H
#define CMS_RETRO_GFX_GAME_H

/* Lets a game's main loop run on the graphics layer (retro_gfx.h) when it is built with -DRETRO_GRAPHICS=1.
 * The loops keep calling retro_poll_key(), retro_wait_frame(), retro_beep() and retro_close(); each game's
 * <game>_gfx.h supplies retro_open() because it also defines the art. */
#include "retro_gfx.h"

/* The event codes of retro_game.h. That header is not included here: its character-cell functions would clash with
 * the games' own drawing code. */
#ifndef RETRO_REDRAW
#define RETRO_REDRAW 256
#define RETRO_QUIT   257
#endif

#define retro_close() retro_gfx_close()
#define retro_poll_key() retro_gfx_poll_key()
#define retro_wait_frame() retro_gfx_present()
#define retro_beep() retro_gfx_beep()

/* Text on the 32 x 24 grid, padded with spaces to width so the previous line is overwritten. */
static void gfx_line(unsigned char col, unsigned char row, unsigned char width, unsigned char color, const char *text)
{
    char line[33];
    unsigned char n = 0;
    if (width > 32) width = 32;
    while (text && *text && n < width) line[n++] = *text++;
    while (n < width) line[n++] = ' ';
    line[n] = 0;
    retro_gfx_text(col, row, color, line);
}

#endif
