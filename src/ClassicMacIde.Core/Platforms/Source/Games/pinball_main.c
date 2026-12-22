/* Orbit Pinball: a vertically scrolling pinball table on the portable graphics layer (retro_gfx.h). */
#include <stdio.h>
#include <string.h>
#include "pinball_engine.h"

#if !RETRO_GRAPHICS
#error Orbit Pinball needs the graphics layer: build it with -DRETRO_GRAPHICS=1 and a retro_gfx_<platform>.c backend
#endif

/* M is a flipper key here, so the sound is muted with X. */
#define RETRO_SOUND_MUTE_KEY 'x'
#include "game_sound.h"
#include "pinball_gfx.h"

/* The table events (PIN_SFX_*) in the order of the effects of pinball.cmsound. */
static const unsigned char pin_sound[10] = { 0, SFX_FLIPPER, SFX_BUMPER, SFX_SLING, SFX_TARGET, SFX_LANE, SFX_LAUNCH, SFX_DRAIN, SFX_BONUS, SFX_TILT };

int main(void)
{
    int key, paused = 0, running = 1;
    if (!retro_open("Orbit Pinball")) return 1;
    pin_reset();
    draw_all();
    retro_music(1);
    while (running) {
        key = retro_poll_key();
        switch (key) {
        case 'a': case 'A': case 'z': case 'Z': pin_flip_left(); retro_sfx(SFX_FLIPPER); break;
        case 'd': case 'D': case 'm': case 'M': pin_flip_right(); retro_sfx(SFX_FLIPPER); break;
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
            /* The effect of the event, from the Sound editor's pinball.cmsound. */
            if (pin_sfx != PIN_SFX_NONE) retro_sfx(pin_sound[pin_sfx]);
            pin_sfx = PIN_SFX_NONE;
        }
        draw_frame(paused);
    }
    retro_close();
    return 0;
}
