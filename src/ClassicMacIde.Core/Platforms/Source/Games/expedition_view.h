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
#else
#define OPEN(title) retro_open(title)
#define TEXT(x,y,c,s) retro_text(x,y,s)
#define CLEAR() retro_clear()
#define PRESENT() retro_wait_frame()
#define CLOSE() retro_close()
#endif

#define ACTION(name) (1U << cfg_controls_action_##name)
#define HAS(name) ((input & ACTION(name)) != 0)

#ifdef RETRO_TEST_HOOKS
static const char *const test_endings[] = { "win", "lose", "quit" };
static int test_ending(void) { return ending; }
#endif

static int greater(int a, int b) { return a > b ? a : b; }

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

#endif
