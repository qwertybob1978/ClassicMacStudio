/* Starfall Guard: a fixed-screen shooter on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "arcade_engine.h"

#if !RETRO_GRAPHICS
#error Starfall Guard needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "game_sound.h"
#include "arcade_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char lives, wave, shot, saucer;
    unsigned long score;
    if (!retro_open("Starfall Guard")) return 1;
    retro_music(1);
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
            wave = arc_wave;
            shot = arc_shot_on;
            saucer = arc_ufo_on;
            score = arc_score;
            arc_tick();
            if (arc_outcome) retro_sfx(arc_outcome > 0 ? SFX_JINGLE_WAVE_CLEAR : SFX_JINGLE_GAME_OVER);
            else if (arc_lives != lives) retro_sfx(SFX_HIT);
            else if (arc_wave != wave) retro_sfx(SFX_JINGLE_WAVE_CLEAR);
            else if (arc_score != score) retro_sfx(SFX_EXPLODE);
            else if (arc_shot_on && !shot) retro_sfx(SFX_SHOT);
            else if (arc_ufo_on && !saucer) retro_sfx(SFX_SAUCER);
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
