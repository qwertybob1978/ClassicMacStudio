/* Lucky Reels on the graphics layer: three reels of 16 x 16 symbols, three symbols tall, with the pay line in the middle row. */
#define RETRO_ART_REELS
#include "reels_art.h"

#define REEL_COL(reel) (7 + 7 * (reel))
#define REEL_ROW 4

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < REELS_ART_COUNT; ++i) art_define2x((unsigned char)(4 * i), art_reels[i]);
    return 1;
}

/* The frames around the reels and the pay line only have to be drawn once after the screen was cleared (they lie outside the symbol tiles). */
static void draw_reel_frames(void)
{
    unsigned char reel, col;
    for (reel = 0; reel < REELS_REELS; ++reel) {
        col = REEL_COL(reel);
        retro_gfx_frame((short)(col * 8 - 3), REEL_ROW * 8 - 3, 22, 54, RETRO_GREY);
        retro_gfx_frame((short)(col * 8 - 1), (REEL_ROW + 2) * 8 - 1, 18, 18, RETRO_RED);
    }
}

static void draw_reel_window(unsigned char reel, unsigned char top, unsigned char middle, unsigned char bottom)
{
    unsigned char col = REEL_COL(reel);
    if (ui_cleared) {
        draw_reel_frames();
        ui_cleared = 0;
    }
    art_cell2x(col, REEL_ROW, (unsigned char)(4 * top));
    art_cell2x(col, (unsigned char)(REEL_ROW + 2), (unsigned char)(4 * middle));
    art_cell2x(col, (unsigned char)(REEL_ROW + 4), (unsigned char)(4 * bottom));
}
