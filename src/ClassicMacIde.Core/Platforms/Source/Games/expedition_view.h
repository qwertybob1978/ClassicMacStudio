#ifndef CMS_EXPEDITION_VIEW_H
#define CMS_EXPEDITION_VIEW_H

#include <stdio.h>
#include "retro_game.h"
#include "cfg_controls.h"

enum { GAME_WIN, GAME_LOSE, GAME_QUIT };
static int ending = -1;

#if RETRO_GRAPHICS
#include "retro_gfx.h"
#include "expedition_art.h"
#define OPEN(title) (retro_gfx_open(title) == 0)
#define TEXT(x,y,c,s) retro_gfx_text(x,y,c,s)
#define CLEAR() retro_gfx_clear(0)
#define PRESENT() retro_gfx_present()
#define CLOSE() retro_gfx_close()
#define BEEP() retro_gfx_beep()
#else
#define OPEN(title) retro_open(title)
#define TEXT(x,y,c,s) retro_text(x,y,s)
#define CLEAR() retro_clear()
#define PRESENT() retro_wait_frame()
#define CLOSE() retro_close()
#define BEEP() retro_beep()
#endif

#define ACTION(name) (1U << cfg_controls_action_##name)
#define HAS(name) ((input & ACTION(name)) != 0)

#ifdef RETRO_TEST_HOOKS
static const char *const test_endings[] = { "win", "lose", "quit" };
static int test_ending(void) { return ending; }
#define SFX(event) ((void)0)
#define SOUND_TICK() ((void)0)
#else
#include "expedition_audio.h"
/* The backends currently offer a beep. This adapter schedules the authored
 * rhythm and event cues until a pitched portable player is available. */
static unsigned char cue, sound_tick;
static unsigned short note_at;
static unsigned char note_tick;

static void sound_event(unsigned char event)
{
    if (event >= cue || sound_tick == 0) {
        cue = event;
        sound_tick = 0;
    }
}

static void sound_frame(void)
{
    if (!cfg_controls_values[cfg_controls_setting_sound]) return;
    if (cue) {
        if (sound_tick == 0 || (sound_tick == cue_gap[cue - 1] && cue_gap[cue - 1]))
            BEEP();
        if (++sound_tick >= cue_length[cue - 1]) cue = sound_tick = 0;
    } else if (ending < 0) {
        if (note_tick == 0 && tune[note_at]) BEEP();
        if (++note_tick >= TUNE_TICKS) {
            note_tick = 0;
            if (++note_at == sizeof tune) note_at = TUNE_LOOP;
        }
    }
}

#define SFX(event) sound_event(event)
#define SOUND_TICK() sound_frame()
#endif

enum { UI = 1, HIT, PICKUP, ALARM, VICTORY, DEFEAT };

static int lesser(int a, int b) { return a < b ? a : b; }
static int greater(int a, int b) { return a > b ? a : b; }
static int magnitude(int n) { return n < 0 ? -n : n; }

static unsigned short random16(unsigned short *seed)
{
    *seed = (unsigned short)((*seed * 25173UL + 13849UL) & 65535UL);
    return *seed;
}

/* Small HUD numbers without pulling a formatted I/O library into the guest. */
static void number(unsigned char x, unsigned char y, int value)
{
    char line[5];
    int i = 4;
    line[i] = 0;
    do {
        line[--i] = (char)('0' + value % 10);
        value /= 10;
    } while (value && i);
    TEXT(x, y, 1, line + i);
}

#if RETRO_GRAPHICS
static void define_art(void)
{
    unsigned char i;
    for (i = 0; i < ART_COUNT; ++i)
        retro_gfx_define_tile(i, art_pixels[i]);
}

static void tile(int x, int y, int id)
{
    retro_gfx_tile((unsigned char)x, (unsigned char)y, (unsigned char)id);
}
#endif

static void cell(int x, int y, int id, char glyph)
{
#if RETRO_GRAPHICS
    (void)glyph;
    tile(x, y, id);
#else
    char line[2];
    (void)id;
    line[0] = glyph;
    line[1] = 0;
    TEXT(x, y, 1, line);
#endif
}

#endif
