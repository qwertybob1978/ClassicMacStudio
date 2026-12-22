/* Comet Courier: a side-scrolling platformer on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "comet_engine.h"

#if !RETRO_GRAPHICS
#error Comet Courier needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "comet_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char lives, hp, gems, ammo;
    unsigned long score;
    if (!retro_open("Comet Courier")) return 1;
    comet_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': comet_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: cmt_key(key); break;
        }
        if (!running) break;
        if (!paused) {
            lives = cm.lives;
            hp = cm.hp;
            gems = cm.gems;
            ammo = cm.ammo;
            score = cm.score;
            comet_tick();
            if (cm.lives != lives || cm.hp != hp || cm.gems != gems || cm.ammo > ammo || cm.outcome || cm.score / 100 != score / 100) retro_beep();
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
