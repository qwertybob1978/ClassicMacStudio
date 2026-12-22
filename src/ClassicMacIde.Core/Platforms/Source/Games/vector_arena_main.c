
#include "retro_game.h"
#include "retro_gfx.h"
#include "vector_arena_engine.h"

static void arena_draw(void)
{
    unsigned char i;
    char hud[] = "Wave 0  Lives 0  Score 000";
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
    hud[5] = (char)('0' + wave); hud[14] = (char)('0' + lives); hud[23] = (char)('0' + score / 100);
    retro_gfx_text(0, 0, 1, hud);
    if (paused) retro_gfx_text(12, 12, 1, "Paused");
    if (ending == 0) retro_gfx_text(10, 12, 1, "Arena cleared");
    if (ending == 1) retro_gfx_text(10, 12, 1, "Ship lost");
    if (ending == 2) retro_gfx_text(10, 12, 1, "Sortie ended");
    retro_gfx_present();
}

int main(void)
{
    int key;
    if (retro_gfx_open("Vector Arena") != 0) return 1;
    ship_x = 128; ship_y = 150; heading = 0; lives = 3; wave = 1; score = 0; ending = -1; paused = 0;
    shot_ticks = 0; grace = 0;
    launch_wave();
    do {
        arena_draw();
        key = retro_gfx_poll_key();
#ifdef RETRO_TEST_HOOKS
        if (key == RETRO_QUIT) break;
#endif
        arena_step(key);
    } while (ending < 0);
    arena_draw();
#ifndef RETRO_TEST_HOOKS
    if (ending < 2) while ((key = retro_gfx_poll_key()) == 0 || key == RETRO_REDRAW) retro_gfx_present();
#endif
    retro_gfx_close();
    return 0;
}
