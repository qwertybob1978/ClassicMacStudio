/* Cellar Chase: a real-time maze chase on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "maze_engine.h"

#if !RETRO_GRAPHICS
#error Cellar Chase needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "game_sound.h"
#include "maze_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char lives_before;
    unsigned short dots_before;
    unsigned long score_before;
    if (!retro_open("Cellar Chase")) return 1;
    retro_music(1);
    maze_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'w': case 'W': want = 0; break;
        case 'd': case 'D': want = 1; break;
        case 's': case 'S': want = 2; break;
        case 'a': case 'A': want = 3; break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': maze_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            lives_before = lives;
            dots_before = dots_left;
            score_before = score;
            maze_tick();
            if (maze_outcome) retro_sfx(maze_outcome > 0 ? SFX_JINGLE_CLEARED : SFX_JINGLE_GAME_OVER);
            else if (lives != lives_before) retro_sfx(SFX_CAUGHT);
            else if (fright == MAZE_FRIGHT_FRAMES - 1) retro_sfx(SFX_POWER);
            else if (score != score_before && dots_left == dots_before) retro_sfx(SFX_BITE);
#if RETRO_GFX_VOICES > 1
            else if (dots_left != dots_before) retro_sfx(SFX_DOT);
#endif
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
