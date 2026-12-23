/* Inclusive dirty cell coordinates. The consumer receives half-open runs. */
#ifndef CMS_RETRO_GFX_DIRTY_H
#define CMS_RETRO_GFX_DIRTY_H

#include <string.h>

#ifndef DIRTY_COLS
#define DIRTY_COLS RETRO_GFX_COLS
#endif
#define DIRTY_BYTES (DIRTY_COLS / 8)

static unsigned char gfx_dirty[RETRO_GFX_ROWS][DIRTY_BYTES];

static void dirty_cell(unsigned char col, unsigned char row)
{
    gfx_dirty[row][col >> 3] |= (unsigned char)(1u << (col & 7));
}

static void dirty_rect(short left, short top, short right, short bottom)
{
    unsigned char a, b, row, last, i, start, end;
    if (left < 0) left = 0;
    if (top < 0) top = 0;
    if (right >= DIRTY_COLS * 8) right = DIRTY_COLS * 8 - 1;
    if (bottom >= RETRO_GFX_HEIGHT) bottom = RETRO_GFX_HEIGHT - 1;
    if (left > right || top > bottom) return;
    a = (unsigned char)(left >> 6);
    b = (unsigned char)(right >> 6);
    start = (unsigned char)(255u << ((left >> 3) & 7));
    end = (unsigned char)(255u >> (7 - ((right >> 3) & 7)));
    last = (unsigned char)(bottom >> 3);
    for (row = (unsigned char)(top >> 3); row <= last; ++row) {
        if (a == b) gfx_dirty[row][a] |= start & end;
        else {
            gfx_dirty[row][a] |= start;
            for (i = a + 1; i < b; ++i) gfx_dirty[row][i] = 255;
            gfx_dirty[row][b] |= end;
        }
    }
}

/* Repeated full-width bands form a single rectangle. Partial bands merge adjacent cells. */
static void dirty_flush(void (*flush)(short, short, short, short))
{
    unsigned char col, first, row, bottom, i, state, bits;
    for (row = 0; row < RETRO_GFX_ROWS; row = bottom) {
        bottom = row + 1;
        state = 0;
        for (i = 0; i < DIRTY_BYTES; ++i) state |= gfx_dirty[row][i];
        if (!state) continue;
        state = 255;
        for (i = 0; i < DIRTY_BYTES; ++i) state &= gfx_dirty[row][i];
        if (state == 255) {
            while (bottom < RETRO_GFX_ROWS && memcmp(gfx_dirty[row], gfx_dirty[bottom], DIRTY_BYTES) == 0) ++bottom;
            flush(0, row, DIRTY_COLS, bottom);
        } else {
            first = DIRTY_COLS;
            for (col = 0; col < DIRTY_COLS; ++col) {
                bits = gfx_dirty[row][col >> 3] & (1u << (col & 7));
                if (bits && first == DIRTY_COLS) first = col;
                if (!bits && first != DIRTY_COLS) {
                    flush(first, row, col, bottom);
                    first = DIRTY_COLS;
                }
            }
            if (first != DIRTY_COLS) flush(first, row, DIRTY_COLS, bottom);
        }
        memset((unsigned char *)gfx_dirty + row * DIRTY_BYTES, 0, (bottom - row) * DIRTY_BYTES);
    }
}

#endif
