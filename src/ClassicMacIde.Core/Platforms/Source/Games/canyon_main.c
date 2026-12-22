/* Canyon Strike: a horizontal scrolling shooter on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "canyon_engine.h"

#if !RETRO_GRAPHICS
#error Canyon Strike needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "canyon_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char lives;
    unsigned long score;
    if (!retro_open("Canyon Strike")) return 1;
    can_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': can_vx = -1; break;
        case 'd': case 'D': can_vx = 1; break;
        case 'w': case 'W': can_vy = -1; break;
        case 's': case 'S': can_vy = 1; break;
        case 'x': case 'X': can_vx = 0; can_vy = 0; break;
        case ' ': case 'e': case 'E': can_fire = 1; break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': can_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            lives = can_lives;
            score = can_score;
            can_tick();
            if (can_lives != lives || can_outcome || can_score / 50 != score / 50) retro_beep();
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
