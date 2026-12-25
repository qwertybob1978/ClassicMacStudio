/* Depot Shift for the Game Boy: push the crates onto the marked floor. The rules are depot_engine.h and the levels
 * depot.cmdata (Data editor); the picture is depot.cmsprites (Sprites editor). */
#include <string.h>
#include "retro_gb.h"
#include "gb_art.h"
#include "depot_engine.h"
#include "game_sound.h"

#define BOARD_X 1
#define BOARD_Y 2

static uint8_t saved_level;
static uint8_t shown[DEPOT_CELLS];

static void draw_cell(uint8_t cell)
{
    uint8_t tile, flags = board[cell];
    if (cell == player) tile = flags & DEPOT_GOAL ? ART_WORKER_GOAL : ART_WORKER;
    else if (flags & DEPOT_WALL) tile = ART_WALL;
    else if (flags & DEPOT_CRATE) tile = flags & DEPOT_GOAL ? ART_CRATE_HOME : ART_CRATE;
    else tile = flags & DEPOT_GOAL ? ART_GOAL : ART_FLOOR;
    if (shown[cell] == tile) return;
    shown[cell] = tile;
    gb_tile16((uint8_t)(BOARD_X + 2 * (cell % DEPOT_WIDTH)), (uint8_t)(BOARD_Y + 2 * (cell / DEPOT_WIDTH)), tile);
}

static void draw(void)
{
    uint8_t cell;
    for (cell = 0; cell < DEPOT_CELLS; ++cell) draw_cell(cell);
    gb_text(1, 16, "MOVES");
    gb_number(7, 16, moves, 4);
    gb_text(12, 16, "PUSH");
    gb_number(16, 16, pushes, 3);
}

static void show_level(uint8_t index)
{
    gb_cls();
    memset(shown, 0, sizeof shown);
    load_level(index);
    gb_text(1, 0, "DEPOT SHIFT");
    gb_text(13, 0, "LV");
    gb_number(15, 0, (uint32_t)index + 1, 2);
    gb_text(1, 17, "B UNDO  START RESET");
    draw();
}

static void title(void)
{
    gb_cls();
    gb_center(2, "DEPOT SHIFT");
    gb_tile16(6, 5, ART_WORKER);
    gb_tile16(9, 5, ART_CRATE);
    gb_tile16(12, 5, ART_GOAL);
    gb_center(9, "PUSH THE CRATES");
    gb_center(10, "ONTO THE MARKS");
    gb_center(13, "A START");
    if (saved_level) {
        gb_text(3, 14, "B FROM LEVEL");
        gb_number(16, 14, (uint32_t)saved_level + 1, 2);
    }
    gb_center(16, "SELECT: MUSIC");
}

void main(void)
{
    int key;
    uint8_t level = 0;
    gb_open();
    if (!gb_load(&saved_level, 1) || saved_level >= LEVELS_COUNT) saved_level = 0;
    title();
    retro_music(1);
    for (;;) {
        key = retro_gfx_poll_key();
        if (key == ' ') break;
        if (key == 'e' && saved_level) { level = saved_level; break; }
        retro_gfx_present();
    }
    show_level(level);
    for (;;) {
        key = retro_gfx_poll_key();
        if (key == 'w' || key == 's' || key == 'a' || key == 'd') {
            unsigned long before = pushes;
            if (move_worker(key == 'a' ? -1 : key == 'd' ? 1 : 0, key == 'w' ? -1 : key == 's' ? 1 : 0)) {
                if (pushes != before) retro_sfx(SFX_PUSH);
                draw();
                if (solved()) {
                    retro_sfx(SFX_JINGLE_LEVEL_CLEAR);
                    saved_level = (uint8_t)(level + 1 < LEVELS_COUNT ? level + 1 : 0);
                    gb_save(&saved_level, 1);
                    gb_center(17, level + 1 < LEVELS_COUNT ? "  LEVEL CLEAR: A    " : "    ALL HOME! A     ");
                    for (;;) {
                        key = retro_gfx_poll_key();
                        if (key == ' ') break;
                        retro_gfx_present();
                    }
                    if (level + 1 < LEVELS_COUNT) show_level(++level);
                    else { level = 0; title(); while (retro_gfx_poll_key() != ' ') retro_gfx_present(); show_level(level); }
                }
            }
        } else if (key == 'e') {
            if (undo_move()) { retro_sfx(SFX_UNDO); draw(); }
        } else if (key == 'p') {
            retro_sfx(SFX_RESET);
            show_level(level);
        }
        retro_gfx_present();
    }
}
