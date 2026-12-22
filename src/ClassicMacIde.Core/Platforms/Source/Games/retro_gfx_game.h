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

/* A game with sound (its game_sound.h defines RETRO_SOUND and includes retro_sound.h before this header) advances the tune
 * on every presented frame, wherever the frame is presented, and lets the M key mute the sound. A macro does not expand
 * itself again, so the call inside still reaches the real function. */
#ifdef RETRO_SOUND
#undef retro_poll_key
#define retro_poll_key() retro_sound_key(retro_gfx_poll_key())
#if RETRO_GFX_VOICES
#define retro_gfx_present() (retro_gfx_present(), retro_sound_tick())
#endif
#endif

/* Text on the 32 x 24 grid, padded with spaces to width so the previous line is overwritten.
 *
 * The Apple II backend draws text pixel by pixel (6 colours dithered from two) and a text draw also lifts the software
 * sprites off the screen, so a HUD line that is redrawn every frame makes the sprites flicker and the game crawl. A game
 * whose HUD lines are never overdrawn by other graphics defines RETRO_GFX_LINE_CACHE before including this header: on the
 * Apple II a line is then drawn only when its text, position or colour changed since the last draw (a 16-bit hash of the padded line, 8
 * lines at most); clearing the screen forgets them. Other backends and other games draw every call, as before. */
#if (defined(__APPLE2__) || defined(__APPLE2ENH__)) && defined(RETRO_GFX_LINE_CACHE)
#define GFX_LINE_CACHE 8
static unsigned gfx_line_hash[GFX_LINE_CACHE];
static unsigned gfx_line_pos[GFX_LINE_CACHE]; /* 0 = free; else (row << 5 | col) + 1 */
static unsigned char gfx_line_color[GFX_LINE_CACHE];

static void gfx_forget(void)
{
    unsigned char i;
    for (i = 0; i < GFX_LINE_CACHE; ++i) gfx_line_pos[i] = 0;
}

#define retro_gfx_clear(color) (gfx_forget(), retro_gfx_clear(color))
#endif

static void gfx_line(unsigned char col, unsigned char row, unsigned char width, unsigned char color, const char *text)
{
    char line[33];
    unsigned char n = 0;
#ifdef GFX_LINE_CACHE
    unsigned char i, slot = 255;
    unsigned pos = (unsigned)(row << 5 | col) + 1;
    unsigned hash = width;
#endif
    if (width > 32) width = 32;
    while (text && *text && n < width) line[n++] = *text++;
    while (n < width) line[n++] = ' ';
    line[n] = 0;
#ifdef GFX_LINE_CACHE
    for (i = 0; i < n; ++i) hash = hash * 31u + (unsigned char)line[i];
    for (i = 0; i < GFX_LINE_CACHE; ++i)
    {
        if (gfx_line_pos[i] == pos) { slot = i; break; }
        if (slot == 255 && gfx_line_pos[i] == 0) slot = i;
    }
    if (slot == 255) slot = 0;
    if (gfx_line_pos[slot] == pos && gfx_line_hash[slot] == hash && gfx_line_color[slot] == color) return;
    gfx_line_pos[slot] = pos;
    gfx_line_hash[slot] = hash;
    gfx_line_color[slot] = color;
#endif
    retro_gfx_text(col, row, color, line);
}

#endif
