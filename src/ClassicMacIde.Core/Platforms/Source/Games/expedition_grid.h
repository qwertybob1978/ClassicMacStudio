#ifndef CMS_EXPEDITION_GRID_H
#define CMS_EXPEDITION_GRID_H

#include <stdlib.h>
#include "expedition_maps.h"

/* The widest map that is drawn doubled; a game with a side panel lowers it. */
#ifndef EXP_BIG_WIDTH
#define EXP_BIG_WIDTH 12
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

/* Screen column of the doubled map; a game sets it before including this file. */
#ifndef EXP_BIG_COL
#define EXP_BIG_COL 1
#endif

/* 2 when the current map is drawn with doubled tiles, else 1 (set by draw_grid). */
static unsigned char grid_zoom = 1;

/* The screen column and row of map cell (x, y). */
static int grid_col(int x) { return grid_zoom == 2 ? EXP_BIG_COL + 2 * x : x + 1; }
static int grid_row(int y) { return 2 + y * grid_zoom; }

static void grid_cell(int x, int y, int id, char glyph)
{
#if RETRO_GRAPHICS && defined(EXPEDITION_TALL)
    if (grid_zoom == 2) {
        unsigned char q;
        for (q = 0; q < 4; ++q) tile(grid_col(x) + (q & 1), grid_row(y) + (q >> 1), EXP_BIG(id) + q);
        return;
    }
#endif
    cell(grid_col(x), grid_row(y), id, glyph);
}

static const signed char grid_dx[4] = { 0, 0, -1, 1 };
static const signed char grid_dy[4] = { -1, 1, 0, 0 };

static int direction(unsigned int input)
{
    if (HAS(up)) return 0;
    if (HAS(down)) return 1;
    if (HAS(left)) return 2;
    if (HAS(right)) return 3;
    return -1;
}

static unsigned char terrain(int map, int x, int y)
{
    const ExpeditionMap *m = &expedition_maps[map];
    if (x < 0 || y < 0 || x >= m->width || y >= m->height) return 1;
    return m->cells[y * m->width + x];
}

static void draw_grid(int map, const char *glyphs)
{
    int x, y, id;
    const ExpeditionMap *m = &expedition_maps[map];
#if RETRO_GRAPHICS
    static int loaded = -1;
#ifdef EXPEDITION_TALL
    /* A map is doubled when it fits 24 x 16 cells beside its text; the larger editor maps stay at 8 x 8. */
    grid_zoom = (unsigned char)(m->width <= EXP_BIG_WIDTH && m->height <= 8 ? 2 : 1);
#endif
    if (loaded != map) {
        for (x = 0; x < 8; ++x) {
            retro_gfx_define_tile((unsigned char)x, m->pixels[x]);
#ifdef EXPEDITION_TALL
            define_big((unsigned char)x, m->pixels[x]);
#endif
        }
        loaded = map;
#ifdef EXPEDITION_CELL_DIFF
        cells_valid = 0;
#endif
    }
#endif
    for (y = 0; y < m->height; ++y)
        for (x = 0; x < m->width; ++x) {
            id = terrain(map, x, y);
            grid_cell(x, y, id, glyphs[id]);
        }
}

#endif
