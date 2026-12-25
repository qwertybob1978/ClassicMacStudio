
#ifndef CMS_PONG_DUEL_ENGINE_H
#define CMS_PONG_DUEL_ENGINE_H

#include "cfg_options.h"
#include <stdlib.h>

#define COURT_W 76
#define COURT_H 42

static short ball_x, ball_y, vx, vy, bats[2];
static unsigned char points[2], two_players, speed;
static unsigned int tick, volleys;
static int ending, paused;

static void serve(int direction)
{
    ball_x = COURT_W / 2; ball_y = COURT_H / 2;
    vx = (short)(direction * speed);
    vy = (short)((points[0] + points[1]) % 2 == 0 ? 1 : -1);
}

static void move_bat(int player, int move)
{
    int y = bats[player] + move;
    if (y < 5) y = 5;
    if (y > COURT_H - 5) y = COURT_H - 5;
    bats[player] = (short)y;
}

/* The height the computer makes for: where the ball will cross its side, bounces included, or the middle of the court
 * while the ball flies away. From a long way off it only guesses the straight line, so angled shots can beat it. */
static int cpu_target(void)
{
    int y, period = 2 * COURT_H;
    if (vx <= 0) return COURT_H / 2;
    y = ball_y;
    if (ball_x > COURT_W / 3) y += vy * ((COURT_W - 2 - ball_x) / vx);
    y %= period;
    if (y < 0) y += period;
    return y > COURT_H ? period - y : y;
}

static void pong_step(void)
{
    unsigned int p1 = retro_input_actions(1), p2 = retro_input_actions(2);
    int hit, scored;
    if (retro_input_quit() || retro_input_key() == 81) { ending = 2; return; }
    if (retro_input_pause()) paused = !paused;
    if (paused) return;
    ++tick;
    if (p1 & (1U << cfg_options_action_up)) move_bat(0, -2);
    if (p1 & (1U << cfg_options_action_down)) move_bat(0, 2);
    if (two_players) {
        if (p2 & (1U << cfg_options_action_up)) move_bat(1, -2);
        if (p2 & (1U << cfg_options_action_down)) move_bat(1, 2);
    } else if (tick % 4 != 0) {
        hit = cpu_target();
        if (bats[1] < hit - 1) move_bat(1, 1);
        else if (bats[1] > hit + 1) move_bat(1, -1);
    }
    if ((p1 & (1U << cfg_options_action_fire)) && ball_x == COURT_W / 2 && abs(vy) == 1) vy = (short)(vy * 2);
    ball_x += vx; ball_y += vy;
    if (ball_y <= 0) { ball_y = (short)-ball_y; vy = (short)-vy; }
    if (ball_y >= COURT_H) { ball_y = (short)(2 * COURT_H - ball_y); vy = (short)-vy; }
    if (ball_x > 2 && ball_x < COURT_W - 2) return;
    hit = ball_x <= 2 ? 0 : 1;
    if (abs(ball_y - bats[hit]) <= 5) {
        ++volleys;
        ball_x = (short)(hit ? COURT_W - 3 : 3);
        vx = (short)-vx;
        vy = (short)(ball_y > bats[hit] + 1 ? 2 : ball_y < bats[hit] - 1 ? -2 : vy);
    } else {
        scored = 1 - hit;
        if (++points[scored] >= cfg_options_values[cfg_options_setting_points]) ending = scored;
        else serve(hit ? -1 : 1);
    }
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "player1", "player2", "quit" };
static int test_ending(void) { return ending; }
static void test_dump(void)
{
    printf("player1=%u\nplayer2=%u\nvolleys=%u\n", (unsigned int)points[0], (unsigned int)points[1], volleys);
}
#endif
#endif
