/* Starfall Guard: a fixed-screen shooter on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "arcade_engine.h"

#if !RETRO_GRAPHICS
#error Starfall Guard needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "arcade_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char lives, score_low;
    if (!retro_open("Starfall Guard")) return 1;
    arc_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': arc_move = -1; break;
        case 'd': case 'D': arc_move = 1; break;
        case 's': case 'S': arc_move = 0; break;
        case ' ': case 'w': case 'W': case 'e': case 'E': arc_fire = 1; break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': arc_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            lives = arc_lives;
            score_low = (unsigned char)arc_score;
            arc_tick();
            if (arc_lives != lives || arc_outcome || (unsigned char)arc_score != score_low) retro_beep();
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
