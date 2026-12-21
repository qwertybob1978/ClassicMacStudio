/* Cellar Chase: a real-time maze chase on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "maze_engine.h"

#if !RETRO_GRAPHICS
#error Cellar Chase needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "maze_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    if (!retro_open("Cellar Chase")) return 1;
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
            maze_tick();
            if (fright == MAZE_FRIGHT_FRAMES - 1 || maze_outcome) retro_beep();
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
