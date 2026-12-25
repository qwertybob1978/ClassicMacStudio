/* Ember Ledges for the Game Boy: collect every gem, then step through the door. The rules and the three levels are
 * ledge_engine.h, the tuning is ledge.cmdata (Data editor) and the picture is ledge.cmsprites (Sprites editor). The
 * 32 x 21 cell screens scroll with the hero. */
#include <string.h>
#include "retro_gb.h"
#include "gb_art.h"
#include "ledge_engine.h"
#include "game_sound.h"

static uint8_t best_level;

static void draw_cell(uint8_t x, uint8_t y)
{
    uint8_t c = ledge_cells[y * LEDGE_W + x];
    gb_tile(x, y, c == LEDGE_WALL_CELL ? ART_WALL : c == LEDGE_LEDGE_CELL ? ART_LEDGE : c == LEDGE_SPIKE_CELL ? ART_SPIKE :
        c == LEDGE_GEM_CELL ? ART_GEM : c == LEDGE_DOOR_CELL ? (ledge_gems ? ART_DOOR_SHUT : ART_DOOR_OPEN) : ART_AIR);
}

static void draw_world(void)
{
    uint8_t x, y;
    /* Overwrites the previous world in place: clearing first would flash the unscrolled map after a death. */
    for (y = 0; y < LEDGE_H; ++y)
        for (x = 0; x < LEDGE_W; ++x) draw_cell(x, y);
    gb_status("LV   GEMS    LIVES");
}

static void draw_status(void)
{
    gb_status_number(3, (uint32_t)ledge_level + 1, 1);
    gb_status_number(10, ledge_gems, 2);
    gb_status_number(19, ledge_lives, 1);
}

static void draw_actors(void)
{
    int16_t x = ledge_x + 4 - 80, y = ledge_y + 4 - 68;
    uint8_t i, tile;
    if (x < 0) x = 0;
    if (x > LEDGE_W * 8 - 160) x = LEDGE_W * 8 - 160;
    if (y < 0) y = 0;
    if (y > LEDGE_H * 8 - GB_WINDOW_Y) y = LEDGE_H * 8 - GB_WINDOW_Y;
    gb_scroll((uint8_t)x, (uint8_t)y);
    tile = !ledge_ground ? ART_OBJ_HERO_JUMP : ledge_walk ? ART_OBJ_HERO_STEP : ART_OBJ_HERO;
    gb_sprite(0, ledge_x - x, ledge_y - y, tile);
    for (i = 0; i < LEDGE_FOES; ++i) {
        if (ledge_foe[i].alive)
            gb_sprite((uint8_t)(1 + i), ledge_foe[i].x - x, ledge_foe[i].y - y, (ledge_frame & 16) ? ART_OBJ_CINDER_B : ART_OBJ_CINDER_A);
        else gb_hide((uint8_t)(1 + i));
    }
}

static void title(void)
{
    gb_cls();
    gb_center(2, "EMBER LEDGES");
    gb_tile(6, 5, ART_GEM);
    gb_tile(9, 5, ART_DOOR_OPEN);
    gb_tile(12, 5, ART_SPIKE);
    gb_center(8, "TAKE EVERY GEM");
    gb_center(9, "REACH THE DOOR");
    gb_center(12, "A: JUMP, START");
    gb_text(3, 15, "BEST LEVEL");
    gb_number(15, 15, best_level, 2);
}

void main(void)
{
    uint8_t held, previous, level, lives_before, gems_before;
    gb_open();
    if (!gb_load(&best_level, 1)) best_level = 0;
    retro_music(1);
    for (;;) {
        title();
        while (retro_gfx_poll_key() != ' ') retro_gfx_present();
        ledge_reset();
        gb_cls();
        draw_world();
        draw_status();
        previous = gb_held();
        while (!ledge_outcome) {
            (void)retro_gfx_poll_key(); /* Select mutes */
            held = gb_held();
            ledge_move = (held & J_LEFT) ? -1 : (held & J_RIGHT) ? 1 : 0;
            if (held & (uint8_t)~previous & (J_A | J_UP)) {
                ledge_jump = 1;
                if (ledge_ground && !ledge_pause) retro_sfx(SFX_JUMP);
            }
            previous = held;
            level = ledge_level;
            lives_before = ledge_lives;
            gems_before = ledge_gems;
            {
                unsigned long score_before = ledge_score;
                ledge_tick();
                if (ledge_score == score_before + 50) retro_sfx(SFX_STOMP);
            }
            if (ledge_level != level) {
                retro_sfx(SFX_JINGLE_DOOR);
                draw_world();
                draw_status();
            } else if (ledge_lives != lives_before) {
                retro_sfx(SFX_HURT);
                if (ledge_lives) draw_world();
                draw_status();
            } else if (ledge_gems != gems_before) {
                uint8_t cx = (uint8_t)((ledge_x + 4) >> 3), cy = (uint8_t)((ledge_y + 4) >> 3), x, y;
                retro_sfx(SFX_GEM);
                draw_cell(cx, cy);
                if (!ledge_gems)
                    for (y = 0; y < LEDGE_H; ++y)
                        for (x = 0; x < LEDGE_W; ++x)
                            if (ledge_cells[y * LEDGE_W + x] == LEDGE_DOOR_CELL) draw_cell(x, y);
                draw_status();
            }
            draw_actors();
            retro_gfx_present();
        }
        retro_sfx(ledge_outcome > 0 ? SFX_JINGLE_DOOR : SFX_JINGLE_GAME_OVER);
        if (ledge_level + 1 > best_level) {
            best_level = (uint8_t)(ledge_level + 1);
            gb_save(&best_level, 1);
        }
        gb_status(ledge_outcome > 0 ? "YOU ESCAPED!  A" : "GAME OVER     A");
        while (retro_gfx_poll_key() != ' ') retro_gfx_present();
    }
}
