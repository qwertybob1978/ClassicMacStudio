
#include "retro_game.h"
#include "pong_duel_engine.h"
#if RETRO_GRAPHICS
#include "retro_gfx.h"
#include "game_sound.h"
#ifdef RETRO_GFX_MONO_ART
/* Hercules and compact Macintosh: the whole native screen, drawn at its own pixels */
#define OPEN(title) (retro_gfx_open(title) == 0 && (retro_gfx_mono_begin(), 1))
#else
#define OPEN(title) (retro_gfx_open(title) == 0)
#endif
#define TEXT(x,y,s) retro_gfx_text(x,y,1,s)
#define CLEAR() retro_gfx_clear(0)
#define FRAME() retro_gfx_present()
#define CLOSE() retro_gfx_close()
#else
#define retro_sfx(id) ((void)0)
#define retro_music(on) ((void)0)
#define retro_sound_key(key) (key)
#define OPEN(title) retro_open(title)
#define TEXT(x,y,s) retro_text(x,y,s)
#define CLEAR() retro_clear()
#define FRAME() retro_wait_frame()
#define CLOSE() retro_close()
#endif

static void pong_draw(void)
{
    char score[] = "Pong Duel     0 : 0";
#if RETRO_GRAPHICS
    unsigned char i;
#else
    char line[40];
    unsigned char row, col;
#endif
    CLEAR();
    score[14] = (char)('0' + points[0]);
    score[18] = (char)('0' + points[1]);
    TEXT(0, 0, score);
#if RETRO_GRAPHICS
    retro_gfx_frame(10, 13, 236, 136, 12);
    for (i = 20; i < 143; i += 10) retro_gfx_fill(127, i, 1, 4, 12);
    retro_gfx_fill(13, (short)(15 + (bats[0] - 5) * 3), 3, 31, 3);
    retro_gfx_fill(240, (short)(15 + (bats[1] - 5) * 3), 3, 31, 7);
    retro_gfx_fill((short)(14 + ball_x * 3), (short)(16 + ball_y * 3), 3, 3, 1);
#else
    for (row = 0; row <= COURT_H / 4; ++row) {
        for (col = 0; col < 39; ++col) line[col] = col == 19 ? ':' : ' ';
        if (abs(row * 4 - bats[0]) <= 5) line[0] = '|';
        if (abs(row * 4 - bats[1]) <= 5) line[38] = '|';
        if (row == ball_y / 4) line[ball_x / 2] = 'o';
        line[39] = '\0';
        TEXT(0, row + 2, line);
    }
#endif
#if RETRO_GRAPHICS
#define PONG_MESSAGE_ROW 20 /* below the court (y 13..148) */
#else
#define PONG_MESSAGE_ROW 14
#endif
    if (ending == 0) TEXT(0, PONG_MESSAGE_ROW, "Player 1 wins");
    else if (ending == 1) TEXT(0, PONG_MESSAGE_ROW, "Player 2 wins");
    else if (ending == 2) TEXT(0, PONG_MESSAGE_ROW, "Match ended");
    else if (paused) TEXT(0, PONG_MESSAGE_ROW, "Paused");
    else TEXT(0, PONG_MESSAGE_ROW, "W/S   Arrows   O options");
    FRAME();
}

/* The bat or a wall returns the ball, a point is scored, the match ends. */
static void pong_sound(unsigned int volleys_before, unsigned char points_before, short vy_before)
{
    if (ending == 0 || ending == 1) retro_sfx(SFX_JINGLE_MATCH_WON);
    else if (points[0] + points[1] != points_before) retro_sfx(SFX_SCORE);
    else if (volleys != volleys_before) retro_sfx(SFX_BAT);
    else if (vy != vy_before) retro_sfx(SFX_WALL);
}

int main(void)
{
    unsigned int volleys_before;
    unsigned char points_before;
    short vy_before;
    if (!OPEN("Pong Duel")) return 1;
    retro_input_init(&cfg_options);
#ifdef RETRO_TEST_HOOKS
    retro_options_defaults(&cfg_options);
#else
    retro_options_load(&cfg_options, "PONG.CFG");
#endif
    two_players = (unsigned char)cfg_options_values[cfg_options_setting_two_players];
    speed = (unsigned char)(cfg_options_values[cfg_options_setting_speed] + 1);
    points[0] = points[1] = 0; bats[0] = bats[1] = COURT_H / 2;
    tick = volleys = 0; ending = -1; paused = 0;
    serve(1);
    retro_music(1);
    while (ending < 0) {
        pong_draw();
        retro_input_poll();
#ifdef RETRO_TEST_HOOKS
        if (retro_input_key() == RETRO_QUIT) break;
#endif
        (void)retro_sound_key(retro_input_key());
        if (retro_input_key() == 79) {
            if (retro_options_run(&cfg_options)) {
#ifndef RETRO_TEST_HOOKS
                retro_options_save(&cfg_options, "PONG.CFG");
#endif
                two_players = (unsigned char)cfg_options_values[cfg_options_setting_two_players];
                speed = (unsigned char)(cfg_options_values[cfg_options_setting_speed] + 1);
                serve(1);
            }
        } else {
            volleys_before = volleys; points_before = (unsigned char)(points[0] + points[1]); vy_before = vy;
            pong_step();
            pong_sound(volleys_before, points_before, vy_before);
        }
    }
    pong_draw();
#ifndef RETRO_TEST_HOOKS
    if (ending < 2) {
        do { FRAME(); retro_input_poll(); } while (!retro_input_key() || retro_input_key() == RETRO_REDRAW);
    }
#endif
    CLOSE();
    return 0;
}
