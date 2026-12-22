/* Ember Ledges: a single-screen platformer on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "ledge_engine.h"

#if !RETRO_GRAPHICS
#error Ember Ledges needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "game_sound.h"
#include "ledge_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char gems, lives, level, jumped;
    unsigned long score;
    if (!retro_open("Ember Ledges")) return 1;
    retro_music(1);
    ledge_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': ledge_move = -1; break;
        case 'd': case 'D': ledge_move = 1; break;
        case 's': case 'S': ledge_move = 0; break;
        case 'w': case 'W': case ' ': case 'e': case 'E': ledge_jump = 1; break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': ledge_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            gems = ledge_gems;
            lives = ledge_lives;
            level = ledge_level;
            score = ledge_score;
            jumped = ledge_jump && ledge_ground;
            ledge_tick();
            if (ledge_outcome) retro_sfx(ledge_outcome > 0 ? SFX_JINGLE_DOOR : SFX_JINGLE_GAME_OVER);
            else if (ledge_lives != lives) retro_sfx(SFX_HURT);
            else if (ledge_level != level) retro_sfx(SFX_JINGLE_DOOR);
            else if (ledge_gems != gems) retro_sfx(SFX_GEM);
            else if (ledge_score != score) retro_sfx(SFX_STOMP);
            else if (jumped) retro_sfx(SFX_JUMP);
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
