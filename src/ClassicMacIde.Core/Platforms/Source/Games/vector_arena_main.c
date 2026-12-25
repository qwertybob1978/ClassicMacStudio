
#include "retro_game.h"
#include "retro_gfx.h"
#include "game_sound.h"
#include "vector_arena_engine.h"

static void arena_draw(void)
{
    unsigned char i;
    char hud[] = "Wave 0  Lives 0  Score 0000";
    short focal = mesh_ship_camera.focal;
    retro_gfx_clear(0);
    for (i = 0; i < 29; ++i) retro_gfx_fill((short)((i * 71) & 255), (short)((i * 53) % 192), 1, 1, 12);
    retro_mesh_set_camera(&mesh_ship_camera);
    retro_mesh_draw(&mesh_ship, (short)((ship_x - 128) * 640L / focal), (short)((96 - ship_y) * 640L / focal),
                    640, 64, 0, (unsigned char)(0 - heading), RETRO_MESH_WIRE);
    for (i = 0; i < ROCKS; ++i)
        if (rocks[i].live)
            retro_mesh_draw(&mesh_asteroid, (short)((rocks[i].x - 128) * 590L / focal),
                            (short)((96 - rocks[i].y) * 590L / focal), 590,
                            rocks[i].spin, (unsigned char)(rocks[i].spin / 2), 0, RETRO_MESH_WIRE);
    if (shot_ticks) retro_gfx_fill(shot_x, shot_y, 2, 2, 7);
    hud[5] = (char)('0' + wave); hud[14] = (char)('0' + lives); hud[23] = (char)('0' + score / 1000 % 10); hud[24] = (char)('0' + score / 100 % 10);
    /* The score and message lines are bars of their own: ships and rocks pass under them, never through the text. */
    retro_gfx_fill(0, 0, 256, 8, 0);
    retro_gfx_text(0, 0, 1, hud);
    if (paused || ending >= 0) {
        retro_gfx_fill(0, 184, 256, 8, 0);
        retro_gfx_text(10, 23, 1, ending == 0 ? "Arena cleared" : ending == 1 ? "Ship lost" :
                       ending == 2 ? "Sortie ended" : "Paused");
    }
    retro_gfx_present();
}

/* Sound events from what changed in one step: a shot leaves, a rock breaks, the ship is hit, the wave or the game ends. */
static void arena_sound(unsigned char shot_before, unsigned int score_before, unsigned char lives_before, unsigned char wave_before, int ending_before)
{
    if (ending >= 0 && ending_before < 0) {
        if (ending == 0) retro_sfx(SFX_JINGLE_ARENA_CLEARED);
        else if (ending == 1) retro_sfx(SFX_JINGLE_SHIP_LOST);
    }
    else if (lives != lives_before) retro_sfx(SFX_HIT);
    else if (wave != wave_before) retro_sfx(SFX_JINGLE_WAVE_CLEAR);
    else if (score != score_before) retro_sfx(SFX_EXPLODE);
    else if (shot_ticks && !shot_before) retro_sfx(SFX_SHOT);
}

int main(void)
{
    int key;
    unsigned char shot_before, lives_before, wave_before;
    unsigned int score_before;
    int ending_before;
    if (retro_gfx_open("Vector Arena") != 0) return 1;
#ifdef RETRO_GFX_MONO_ART
    retro_gfx_mono_begin(); /* Hercules and compact Macintosh: the whole native screen, drawn at its own pixels */
#endif
    ship_x = 128; ship_y = 150; heading = 0; lives = 3; wave = 1; score = 0; ending = -1; paused = 0;
    shot_ticks = 0; grace = 0;
    launch_wave();
    retro_music(1);
    do {
        arena_draw();
        key = retro_gfx_poll_key();
#ifdef RETRO_TEST_HOOKS
        if (key == RETRO_QUIT) break;
        if (key == 'z') key = arena_pilot();
#endif
        shot_before = shot_ticks; score_before = score; lives_before = lives; wave_before = wave; ending_before = ending;
        arena_step(key);
        arena_sound(shot_before, score_before, lives_before, wave_before, ending_before);
    } while (ending < 0);
    arena_draw();
#ifndef RETRO_TEST_HOOKS
    if (ending < 2) while ((key = retro_gfx_poll_key()) == 0 || key == RETRO_REDRAW) retro_gfx_present();
#endif
    retro_gfx_close();
    return 0;
}
