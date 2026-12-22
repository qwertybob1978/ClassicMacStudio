/* Sunset Circuit: a pseudo-3D racing game on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "race_engine.h"

#if !RETRO_GRAPHICS
#error Sunset Circuit needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "game_sound.h"
#include "race_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char state_before, lap_before, cp_before;
    unsigned short crash_before, bump_before;
    if (!retro_open("Sunset Circuit")) return 1;
    race_init_tables();
    race_reset();
    draw_all();
    retro_music(1);
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': if (race_steer > -3) --race_steer; break;
        case 'd': case 'D': if (race_steer < 3) ++race_steer; break;
        case 'w': case 'W': if (!race_throttle) retro_sfx(SFX_REV); race_throttle = 1; race_brake = 0; break;
        case 's': case 'S': if (race_p.speed > 160) retro_sfx(SFX_BRAKE); race_brake = 5; break;
        case 'x': case 'X': race_throttle = 0; race_steer = 0; break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': race_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            state_before = race_state; lap_before = race_p.lap; cp_before = race_cp; crash_before = race_crash; bump_before = race_bump;
            race_tick();
#ifdef RACE_REDUCED
            race_tick(); /* the slow machines draw every second frame: two steps per picture keep the race moving */
#endif
            /* The effect of what happened in this step (race_beeps says only how many beeps to make). */
            if (race_state == 2 && state_before != 2) retro_sfx(race_outcome == 1 ? SFX_JINGLE_FINISH : SFX_JINGLE_RACE_OVER);
            else if (race_crash && !crash_before) retro_sfx(SFX_CRASH);
            else if (race_p.lap != lap_before) retro_sfx(SFX_JINGLE_LAP);
            else if (race_cp != cp_before) retro_sfx(SFX_CHECKPOINT);
            else if (state_before == 0 && race_state == 1) retro_sfx(SFX_GO);
            else if (race_bump && !bump_before) retro_sfx(SFX_BUMP);
            race_beeps = 0;
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
