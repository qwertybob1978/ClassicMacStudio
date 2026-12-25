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
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif
/* The grid games draw their map at twice the tile size (16 x 16) wherever the whole 256 x 192 frame is visible; the
 * Game Gear and the Lynx show only a window of it and keep the 8 x 8 layout. EXP_ROW(compact, tall) picks the text row
 * of the matching layout, so the lines below the map never overlap it. */
#if !defined(__GAMEGEAR__) && !defined(__LYNX__)
#define EXPEDITION_TALL 1
#define EXP_ROW(compact, tall) (tall)
#endif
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

#ifndef EXP_ROW
#define EXP_ROW(compact, tall) (compact)
#endif

#ifdef EXPEDITION_CELL_DIFF
#include <string.h>

/* Zero is the clear background. Tiles use 1..256, text uses 0x1000 plus pen and character. */
static unsigned short drawn_cells[RETRO_GFX_ROWS][RETRO_GFX_COLS];
static unsigned short next_cells[RETRO_GFX_ROWS][RETRO_GFX_COLS];
static unsigned char diff_cells, cells_valid;
static unsigned char outline_col, outline_row, outline_size = 1;

static void begin_view(int use_cells)
{
    diff_cells = (unsigned char)use_cells;
    if (diff_cells) {
        memset(next_cells, 0, sizeof next_cells);
        outline_row = RETRO_GFX_ROWS;
    } else {
        cells_valid = 0;
        retro_gfx_clear(0);
    }
}

static void view_text(unsigned char x, unsigned char y, unsigned char color, const char *text)
{
    if (!diff_cells) {
        retro_gfx_text(x, y, color, text);
        return;
    }
    if (y < RETRO_GFX_ROWS)
        while (*text && x < RETRO_GFX_COLS)
            next_cells[y][x++] = (unsigned short)(0x1000u | ((unsigned)color << 8) | (unsigned char)*text++);
}

static void end_view(void)
{
    unsigned char x, y;
    if (!diff_cells) return;
    if (!cells_valid) {
        retro_gfx_clear(0);
        memset(drawn_cells, 0, sizeof drawn_cells);
        cells_valid = 1;
    }
    for (y = 0; y < RETRO_GFX_ROWS; ++y)
        for (x = 0; x < RETRO_GFX_COLS; ++x) {
            unsigned short value = next_cells[y][x];
            if (drawn_cells[y][x] == value) continue;
            drawn_cells[y][x] = value;
            if (value == 0) retro_gfx_fill(x * 8, y * 8, 8, 8, 0);
            else if (value < 0x1000u) retro_gfx_tile(x, y, (unsigned char)(value - 1));
            else {
                char glyph[2];
                glyph[0] = (char)value;
                glyph[1] = 0;
                retro_gfx_text(x, y, (unsigned char)((value >> 8) & 15), glyph);
            }
        }
    if (outline_row < RETRO_GFX_ROWS) {
        retro_gfx_frame(outline_col * 8, outline_row * 8, outline_size * 8, outline_size * 8, 7);
        /* Restore the underlying tiles on the next draw, even if their art is unchanged. */
        for (y = 0; y < outline_size; ++y)
            for (x = 0; x < outline_size; ++x) drawn_cells[outline_row + y][outline_col + x] = 0xffffu;
    }
}

#undef TEXT
#define TEXT(x,y,c,s) view_text(x,y,c,s)
#define BEGIN_VIEW(use_cells) begin_view(use_cells)
#define END_VIEW() end_view()
#else
#define BEGIN_VIEW(use_cells) CLEAR()
#define END_VIEW() ((void)0)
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
#ifdef EXPEDITION_TALL
/* The four tiles of the doubled tile i (ids 64..127): top-left, top-right, bottom-left, bottom-right. */
#define EXP_BIG(i) (64 + 4 * (i))
static void define_big(unsigned char i, const unsigned char *pixels)
{
    unsigned char big[64], quarter, p;
    for (quarter = 0; quarter < 4; ++quarter) {
        for (p = 0; p < 64; ++p)
            big[p] = pixels[(((quarter & 2) * 4 + (p >> 3)) >> 1) * 8 + (((quarter & 1) * 8 + (p & 7)) >> 1)];
        retro_gfx_define_tile((unsigned char)(EXP_BIG(i) + quarter), big);
    }
}
#endif

static void define_art(void)
{
    unsigned char i;
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    for (i = 0; i < ART_COUNT; ++i) {
        retro_gfx_define_tile(i, art_pixels[i]);
#ifdef EXPEDITION_TALL
        if (i < 16) define_big(i, art_pixels[i]);
#endif
    }
}

static void tile(int x, int y, int id)
{
#ifdef EXPEDITION_CELL_DIFF
    if (diff_cells) {
        if (x >= 0 && x < RETRO_GFX_COLS && y >= 0 && y < RETRO_GFX_ROWS)
            next_cells[y][x] = (unsigned short)(id + 1);
        return;
    }
#endif
    retro_gfx_tile((unsigned char)x, (unsigned char)y, (unsigned char)id);
}
#endif

#endif
