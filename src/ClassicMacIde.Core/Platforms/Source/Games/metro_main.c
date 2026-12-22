/* Metro Planner: zone, build and run a small city. See docs/games/types/strategy/simulation/metro-planner.md. */
#define RETRO_GFX_LINE_CACHE 1
#include "game_sound.h"
#include "retro_gfx_game.h"
#include "metro_engine.h"
#include "metro_gfx.h"
#if defined(__DOS__)
#include "dos_mouse.h"
#endif

#if defined(__DOS__)
/* The pointer moves the cursor over the map; the left button uses the tool, the right button clears. A click in the
 * tool row picks that tool, a click in the help row gives the key printed there. */
static void metro_mouse(void)
{
    RetroGfxMouse mouse;
    unsigned char col, row;
    if (!retro_gfx_mouse(&mouse) || !mouse.inside) return;
    col = (unsigned char)(mouse.x / 8);
    row = (unsigned char)(mouse.y / 8);
    if (row >= MAP_ROW && row < MAP_ROW + MH) {
        if (cx != col || cy != row - MAP_ROW) { cx = col; cy = (unsigned char)(row - MAP_ROW); dirty = 1; }
        if (mouse.pressed & DOSMOUSE_LEFT) metro_key(' ');
        if (mouse.pressed & DOSMOUSE_RIGHT) metro_key('e');
    } else if (mouse.pressed & DOSMOUSE_LEFT) {
        if (row == TOOLBAR_ROW && col < 30) metro_key(col / 3 == 9 ? '0' : '1' + col / 3);
        else if (row == 23) metro_key(ending >= 0 ? (col < 10 ? 'r' : col < 23 ? 'c' : 'q') :
                                      col < 8 ? 'n' : col < 14 ? 'p' : col < 21 ? 'v' : col < 27 ? '+' : 'q');
    }
}
#endif

/* The effect of a UI event; the end of a game plays its jingle once (the M key mutes the sound, see retro_sound.h). */
static void metro_sound(unsigned char event)
{
    static signed char ended = -1;
    if (ending >= 0 && ended < 0) {
        ended = 1;
        if (ending != END_QUIT) retro_sfx(ending == END_WIN ? SFX_JINGLE_CITY_THRIVES : SFX_JINGLE_CITY_FALLS);
        return;
    }
    if (ending < 0) ended = -1;
    if (event == EV_CLICK) retro_sfx(SFX_CLICK);
    else if (event == EV_BUILD) retro_sfx(SFX_BUILD);
    else if (event == EV_ALARM) retro_sfx(SFX_ALARM);
    else if (event == EV_ERROR) retro_sfx(SFX_ERROR);
}

int main(void)
{
    int key;
    unsigned short wait = 0;
    if (!metro_open("Metro Planner")) return 1;
    new_city(0);
    retro_music(1);
    for (;;) {
#if defined(__DOS__)
        metro_mouse();
#endif
        key = retro_gfx_poll_key();
#ifdef RETRO_TEST_HOOKS
        if (key == RETRO_QUIT) break;
#endif
        if (key == RETRO_REDRAW) dirty = 1;
        else if (key) metro_key(key);
        if (running && ending < 0 && ++wait >= TUNE.month_frames) { wait = 0; tick_month(); }
        metro_sound(events);
        events = EV_NONE;
        if (dirty) { dirty = 0; metro_draw(); }
        metro_cursor();
        retro_gfx_present();
#ifdef RETRO_TEST_HOOKS
        if (ending >= 0) break;
#else
        if (quit_flag) break;
#endif
    }
    retro_gfx_close();
    return 0;
}
