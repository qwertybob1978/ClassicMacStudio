/* Depot Shift on the graphics layer: 16 x 16 cells built from the 8 x 8 art in retro_art.h. */
#define RETRO_ART_DEPOT
#include "retro_art.h"
#include "retro_gfx_game.h"

#define DEPOT_BOARD_COL 7
#define DEPOT_BOARD_ROW 4

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < ART_DEPOT_COUNT; ++i) art_define2x((unsigned char)(4 * i), art_depot[i]);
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
