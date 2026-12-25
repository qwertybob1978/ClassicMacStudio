/* Cellar Chase on the graphics layer: opaque 8 x 8 map tiles drawn once and patched when a dot is eaten, and
 * three 8 x 8 sprites (the keeper and two ghosts) moved every frame. */
#include "retro_art.h"
#include "maze_art.h"
#include "retro_gfx_game.h"
#ifdef RETRO_GFX_MONO_ART
#include "mono_art.h"
#endif

#define MAZE_COL 2
#define MAZE_ROW 3
#define MAZE_X (MAZE_COL * 8)
#define MAZE_Y (MAZE_ROW * 8)

static int retro_open(const char *title)
{
    unsigned char i;
    if (retro_gfx_open(title)) return 0;
    for (i = 0; i < MAZE_ART_COUNT; ++i) art_define(i, art_maze[i]);
#ifdef RETRO_GFX_MONO_ART
    mono_art_register(); /* Hercules and compact Macintosh: the whole native screen with its own pictures */
#endif
    return 1;
}

static void draw_cell(unsigned char x, unsigned char y)
{
    unsigned char kind = maze_cells[y * MAZE_W + x];
    retro_gfx_tile((unsigned char)(MAZE_COL + x), (unsigned char)(MAZE_ROW + y),
                   kind == MAZE_WALL_CELL ? MAZE_WALL : kind == MAZE_DOT_CELL ? MAZE_DOT : kind == MAZE_PELLET_CELL ? MAZE_PELLET : MAZE_FLOOR);
}

static unsigned char drawn_cells[MAZE_W * MAZE_H];

static void draw_maze(void)
{
    unsigned char x, y;
    for (y = 0; y < MAZE_H; ++y) {
        for (x = 0; x < MAZE_W; ++x) {
            if (drawn_cells[y * MAZE_W + x] == maze_cells[y * MAZE_W + x] + 1) continue;
            drawn_cells[y * MAZE_W + x] = (unsigned char)(maze_cells[y * MAZE_W + x] + 1);
            draw_cell(x, y);
        }
    }
}

static void draw_all(void)
{
    retro_gfx_clear(RETRO_BLACK);
    memset(drawn_cells, 0, sizeof drawn_cells);
    gfx_line(0, 0, 32, RETRO_YELLOW, "CELLAR CHASE");
    gfx_line(0, 23, 32, RETRO_LIGHT_GREY, "WASD STEER P PAUSE R NEW Q QUIT");
}

static void draw_frame(int paused)
{
    char text[40];
    unsigned char i, animation = (unsigned char)((frame_count >> 3) & 1);
    draw_maze();
    sprintf(text, "SCORE %06lu  LIVES %u", score, (unsigned)lives);
    gfx_line(0, 1, 32, RETRO_WHITE, text);
    gfx_line(0, 21, 32, RETRO_YELLOW, maze_outcome > 0 ? "CELLAR CLEARED! R FOR ANOTHER" :
             maze_outcome < 0 ? "THE GHOSTS WIN. R TO RETRY" : paused ? "PAUSED" : ready ? "READY!" : fright ? "GHOSTS FLEE!" : "");
    retro_gfx_sprite(0, (short)(MAZE_X + keeper_actor.x), (short)(MAZE_Y + keeper_actor.y), animation ? MAZE_PLAYER_OPEN : MAZE_PLAYER_CLOSED);
    for (i = 0; i < MAZE_GHOSTS; ++i)
        retro_gfx_sprite((unsigned char)(1 + i), (short)(MAZE_X + ghost_actor[i].x), (short)(MAZE_Y + ghost_actor[i].y),
                         (unsigned char)(fright && (fright > 90 || animation) ? MAZE_FRIGHT0 + animation :
                                         (i ? MAZE_GHOST_B0 : MAZE_GHOST_A0) + animation));
    retro_gfx_present();
}
