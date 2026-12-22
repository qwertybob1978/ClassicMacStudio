/* Sunset Circuit: a pseudo-3D racing game on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "race_engine.h"

#if !RETRO_GRAPHICS
#error Sunset Circuit needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "race_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    if (!retro_open("Sunset Circuit")) return 1;
    race_init_tables();
    race_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': if (race_steer > -3) --race_steer; break;
        case 'd': case 'D': if (race_steer < 3) ++race_steer; break;
        case 'w': case 'W': race_throttle = 1; race_brake = 0; break;
        case 's': case 'S': race_brake = 5; break;
        case 'x': case 'X': race_throttle = 0; race_steer = 0; break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': race_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            race_tick();
#ifdef RACE_REDUCED
            race_tick(); /* the slow machines draw every second frame: two steps per picture keep the race moving */
#endif
            if (race_beeps) { --race_beeps; retro_beep(); }
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
