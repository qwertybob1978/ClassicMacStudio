/* Orbit Pinball: a vertically scrolling pinball table on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "pinball_engine.h"

#if !RETRO_GRAPHICS
#error Orbit Pinball needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "pinball_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    if (!retro_open("Orbit Pinball")) return 1;
    pin_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': case 'z': case 'Z': pin_flip_left(); break;
        case 'd': case 'D': case 'm': case 'M': pin_flip_right(); break;
        case ' ': case 'e': case 'E': pin_plunge(); break;
        case 'w': case 'W': case 's': case 'S': pin_nudge(); break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': pin_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': pin_quit = 1; running = 0; break;
        case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            pin_tick();
            /* One short beep for the events that matter; the music and effects of the Sound editor play elsewhere. */
            if (pin_sfx == PIN_SFX_LAUNCH || pin_sfx == PIN_SFX_DRAIN || pin_sfx == PIN_SFX_TILT || pin_sfx == PIN_SFX_TARGET) retro_beep();
            pin_sfx = PIN_SFX_NONE;
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
