/* Cellar Chase for the Game Boy: collect every dot while two ghosts hunt you. The rules are maze_engine.h and the
 * maze is maze.cmlevel (Level editor); the picture is maze.cmsprites (Sprites editor). The 27 x 17 maze is wider
 * than the screen, so the view scrolls with the keeper. */
#include <string.h>
#include "retro_gb.h"
#include "gb_art.h"
#include "maze_engine.h"
#include "game_sound.h"

static uint8_t keeper_cell_x, keeper_cell_y;
static uint16_t best;

static void draw_cell(uint8_t x, uint8_t y)
{
    uint8_t c = maze_cells[y * MAZE_W + x];
    gb_tile(x, y, c == MAZE_WALL_CELL ? ART_WALL : c == MAZE_DOT_CELL ? ART_DOT : c == MAZE_PELLET_CELL ? ART_PELLET : ART_FLOOR);
}

static void draw_maze(void)
{
    uint8_t x, y;
    gb_cls();
    for (y = 0; y < MAZE_H; ++y)
        for (x = 0; x < MAZE_W; ++x) draw_cell(x, y);
    gb_status("SCORE       LIVES");
}

static uint8_t camera(void)
{
    int16_t x = keeper_actor.x + 4 - 80;
    if (x < 0) x = 0;
    if (x > MAZE_W * 8 - 160) x = MAZE_W * 8 - 160;
    return (uint8_t)x;
}

static void draw_actors(void)
{
    uint8_t scroll = camera(), i, tile;
    gb_scroll(scroll, 0);
    tile = (frame_count & 8) && keeper_actor.dir >= 0 ? ART_OBJ_KEEPER_SHUT : ART_OBJ_KEEPER_OPEN;
    gb_sprite(0, keeper_actor.x - scroll, keeper_actor.y, tile);
    for (i = 0; i < MAZE_GHOSTS; ++i) {
        if (fright) tile = (frame_count & 16) ? ART_OBJ_FRIGHT_B : ART_OBJ_FRIGHT_A;
        else if (i == 0) tile = (frame_count & 16) ? ART_OBJ_GHOST_A_B : ART_OBJ_GHOST_A_A;
        else tile = (frame_count & 16) ? ART_OBJ_GHOST_B_B : ART_OBJ_GHOST_B_A;
        gb_sprite((uint8_t)(1 + i), ghost_actor[i].x - scroll, ghost_actor[i].y, tile);
    }
}

static void title(void)
{
    gb_cls();
    gb_center(2, "CELLAR CHASE");
    gb_tile(6, 5, ART_DOT);
    gb_tile(8, 5, ART_DOT);
    gb_tile(12, 5, ART_PELLET);
    gb_center(8, "EAT EVERY DOT");
    gb_center(9, "DODGE THE GHOSTS");
    gb_center(12, "A START");
    gb_text(4, 15, "BEST");
    gb_number(10, 15, best, 5);
    gb_sprite(0, 56, 38, ART_OBJ_KEEPER_OPEN);
    gb_sprite(1, 88, 38, ART_OBJ_GHOST_A_A);
}

void main(void)
{
    uint8_t held, lives_shown, was_fright;
    uint16_t dots_before;
    unsigned long score_shown;
    uint8_t level_shown;
    gb_open();
    if (!gb_load(&best, sizeof best)) best = 0;
    retro_music(1);
    for (;;) {
        title();
        while (retro_gfx_poll_key() != ' ') retro_gfx_present();
        maze_reset();
        draw_maze();
        level_shown = 0;
        score_shown = 1;
        lives_shown = 0;
        while (!maze_outcome) {
            (void)retro_gfx_poll_key(); /* Select mutes */
            held = gb_held();
            want = (held & J_UP) ? 0 : (held & J_RIGHT) ? 1 : (held & J_DOWN) ? 2 : (held & J_LEFT) ? 3 : want;
            dots_before = dots_left;
            was_fright = fright != 0;
            keeper_cell_x = (uint8_t)((keeper_actor.x + 4) / 8);
            keeper_cell_y = (uint8_t)((keeper_actor.y + 4) / 8);
            {
                uint8_t lives_before = lives;
                unsigned long score_before = score;
                maze_tick();
                if (lives != lives_before) retro_sfx(SFX_CAUGHT);
                else if (score >= score_before + 200) retro_sfx(SFX_BITE);
                else if (fright && !was_fright) retro_sfx(SFX_POWER);
                else if (dots_left != dots_before && !(dots_left & 1)) retro_sfx(SFX_DOT);
            }
            if (maze_level != level_shown) {
                level_shown = maze_level;
                draw_maze();
                score_shown = 1;
                lives_shown = 0;
                retro_sfx(SFX_JINGLE_CLEARED);
            }
            draw_actors();
            if (dots_left != dots_before) draw_cell(keeper_cell_x, keeper_cell_y);
            if (score != score_shown) { score_shown = score; gb_status_number(6, score_shown, 5); }
            else if (lives != lives_shown) { lives_shown = lives; gb_status_number(18, lives_shown, 1); }
            retro_gfx_present();
        }
        retro_sfx(maze_outcome > 0 ? SFX_JINGLE_CLEARED : SFX_JINGLE_GAME_OVER);
        if (score > best) {
            best = score > 65535ul ? 65535u : (uint16_t)score;
            gb_save(&best, sizeof best);
        }
        gb_status(maze_outcome > 0 ? "CLEARED!    A: AGAIN" : "GAME OVER   A: AGAIN");
        while (retro_gfx_poll_key() != ' ') retro_gfx_present();
    }
}
