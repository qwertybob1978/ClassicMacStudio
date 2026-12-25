/* Depot Shift on the graphics layer: 16 x 16 cells built from the 8 x 8 art in retro_art.h. */
#define RETRO_ART_DEPOT
#include "retro_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define DEPOT_BOARD_COL 7
#define DEPOT_BOARD_ROW 4

#if defined(__DOS__)
/* With a mouse the help lines are clickable: each hotspot stands for the key printed there. */
static const RetroGfxHotspot depot_hotspots[] = {
    RETRO_GFX_HOT(1, 19, 1, 'w'), RETRO_GFX_HOT(2, 19, 1, 'a'), RETRO_GFX_HOT(3, 19, 1, 's'), RETRO_GFX_HOT(4, 19, 1, 'd'),
    RETRO_GFX_HOT(12, 19, 6, 'u'), RETRO_GFX_HOT(20, 19, 7, 'r'), RETRO_GFX_HOT(1, 20, 6, 'q'),
    RETRO_GFX_HOT(1, 22, 30, 'n') };
#endif

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
#if defined(__DOS__)
    retro_gfx_mouse_hotspots(depot_hotspots, (unsigned char)(sizeof depot_hotspots / sizeof depot_hotspots[0]));
#endif
    for (i = 0; i < ART_DEPOT_COUNT; ++i) art_define2x((unsigned char)(4 * i), art_depot[i]);
#ifdef RETRO_GFX_MONO_ART
    /* Hercules and compact Macintosh: the whole native screen with pictures drawn for it (mono_art.h). */
    for (i = 0; i < ART_DEPOT_COUNT; ++i)
        retro_gfx_mono_picture((unsigned char)(4 * i), mono_art[i], MONO_ART_ROW_BYTES, 2, 2);
#endif
    return 1;
}

static void clear_screen(void)
{
    retro_gfx_clear(RETRO_BLACK);
    retro_gfx_frame(DEPOT_BOARD_COL * 8 - 5, DEPOT_BOARD_ROW * 8 - 5, DEPOT_WIDTH * 16 + 10, DEPOT_HEIGHT * 16 + 10, RETRO_GREY);
    retro_gfx_frame(DEPOT_BOARD_COL * 8 - 3, DEPOT_BOARD_ROW * 8 - 3, DEPOT_WIDTH * 16 + 6, DEPOT_HEIGHT * 16 + 6, RETRO_DARK_GREY);
}

static void line_at(unsigned char row, const char *text)
{
    gfx_line(1, row, 30, RETRO_WHITE, text);
}

static void draw(void)
{
    char text[40];
    unsigned char cell, tile;
    gfx_line(1, 0, 30, RETRO_YELLOW, "DEPOT SHIFT");
    sprintf(text, "LEVEL %u/%u  %s", (unsigned)level_index + 1, (unsigned)LEVELS_COUNT, levels[level_index].name);
    gfx_line(1, 1, 30, RETRO_LIGHT_GREEN, text);
    sprintf(text, "MOVES %lu  PUSHES %lu", moves, pushes);
    gfx_line(1, 2, 30, RETRO_WHITE, text);
    for (cell = 0; cell < DEPOT_CELLS; ++cell) {
        if (cell == player) tile = (board[cell] & DEPOT_GOAL) ? ART_DEPOT_WORKER_GOAL : ART_DEPOT_WORKER;
        else if (board[cell] == DEPOT_WALL) tile = ART_DEPOT_WALL;
        else if (board[cell] == (DEPOT_CRATE | DEPOT_GOAL)) tile = ART_DEPOT_CRATE_DONE;
        else if (board[cell] == DEPOT_CRATE) tile = ART_DEPOT_CRATE;
        else tile = (board[cell] & DEPOT_GOAL) ? ART_DEPOT_GOAL : ART_DEPOT_FLOOR;
        art_cell2x((unsigned char)(DEPOT_BOARD_COL + 2 * (cell % DEPOT_WIDTH)), (unsigned char)(DEPOT_BOARD_ROW + 2 * (cell / DEPOT_WIDTH)), (unsigned char)(4 * tile));
    }
    gfx_line(1, 19, 30, RETRO_LIGHT_GREY, "WASD MOVE  U UNDO  R RESET");
    gfx_line(1, 20, 30, RETRO_LIGHT_GREY, "Q QUIT");
    gfx_line(1, 22, 30, RETRO_YELLOW, solved() ? (level_index + 1 == LEVELS_COUNT ? "ALL LEVELS CLEAR!" : "LEVEL CLEAR! N FOR NEXT LEVEL") : notice);
    retro_gfx_present();
}
