#ifndef CMS_EXPEDITION_GRID_H
#define CMS_EXPEDITION_GRID_H

#include <stdlib.h>
#include "expedition_maps.h"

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
    if (loaded != map) {
        for (x = 0; x < 8; ++x) retro_gfx_define_tile((unsigned char)x, m->pixels[x]);
        loaded = map;
#ifdef EXPEDITION_CELL_DIFF
        cells_valid = 0;
#endif
    }
#endif
    for (y = 0; y < m->height; ++y)
        for (x = 0; x < m->width; ++x) {
            id = terrain(map, x, y);
            cell(x + 1, y + 2, id, glyphs[id]);
        }
}

#endif
