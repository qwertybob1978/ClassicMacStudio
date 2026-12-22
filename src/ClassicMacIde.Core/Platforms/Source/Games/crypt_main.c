/* Torchlight Crypt: a top-down action adventure on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "crypt_engine.h"

#if !RETRO_GRAPHICS
#error Torchlight Crypt needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

#include "game_sound.h"
#include "crypt_gfx.h"

int main(void)
{
    int key, paused = 0, running = 1;
    unsigned char hp, room, keys, swinging;
    unsigned long score;
    if (!retro_open("Torchlight Crypt")) return 1;
    retro_music(1);
    td_reset();
    draw_all();
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': td_vx = -1; td_vy = 0; break;
        case 'd': case 'D': td_vx = 1; td_vy = 0; break;
        case 'w': case 'W': td_vy = -1; td_vx = 0; break;
        case 's': case 'S': td_vy = 1; td_vx = 0; break;
        case 'x': case 'X': td_vx = 0; td_vy = 0; break;
        case ' ': case 'e': case 'E': td_swing = 1; break;
        case 'p': case 'P': paused = !paused; break;
        case 'r': case 'R': td_reset(); draw_all(); paused = 0; break;
        case RETRO_REDRAW: draw_all(); break;
        case 'q': case 'Q': case RETRO_QUIT: running = 0; break;
        default: break;
        }
        if (!running) break;
        if (!paused) {
            hp = td_hp;
            room = td_room;
            score = td_score;
            keys = td_key;
            swinging = td_attack;
            td_tick();
            if (td_outcome) retro_sfx(td_outcome > 0 ? SFX_JINGLE_VAULT : SFX_JINGLE_YOU_DIED);
            else if (td_hp < hp) retro_sfx(SFX_HURT);
            else if (td_room != room) retro_sfx(SFX_DOOR);
            else if (td_key > keys) retro_sfx(SFX_JINGLE_KEY);
            else if (td_score != score) retro_sfx(SFX_HIT);
            else if (td_attack && !swinging) retro_sfx(SFX_SWING);
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
