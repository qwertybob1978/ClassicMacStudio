/* Comet Courier: a side-scrolling platformer on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "comet_engine.h"

#if !RETRO_GRAPHICS
#error Comet Courier needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "game_sound.h"
#include "comet_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char lives, hp, ammo, gems, haskey, ground;
    unsigned short score;
    if (!retro_open("Comet Courier")) return 1;
    comet_reset();
    draw_all();
    retro_music(1);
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
            lives = cm.lives; hp = cm.hp; ammo = cm.ammo; gems = cm.gems; haskey = cm.key; score = cm.score; ground = cm.on_ground;
            comet_tick();
            /* The effect of what changed in this step. */
            if (cm.outcome) retro_sfx(cm.outcome > 0 ? SFX_JINGLE_WIN : SFX_JINGLE_LOSE);
            else if (cm.lives < lives || cm.hp < hp) retro_sfx(SFX_HURT);
            else if (cm.gems != gems) retro_sfx(SFX_GEM);
            else if (haskey && !cm.key) retro_sfx(SFX_DOOR);
            else if (cm.key > haskey || cm.ammo > ammo || cm.hp > hp) retro_sfx(SFX_PICKUP);
            else if (cm.ammo < ammo) retro_sfx(SFX_FIRE);
            else if (cm.score != score) retro_sfx(SFX_ZAP);
            else if (ground && !cm.on_ground && cm.vy < 0) retro_sfx(SFX_JUMP);
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
