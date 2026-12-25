#ifndef CMS_ARCADE_ENGINE_H
#define CMS_ARCADE_ENGINE_H

/* Starfall Guard: a fixed-screen shooter (the single-screen "FIXED_ARCADE" archetype). A formation of 32 invaders
 * marches across the screen one cell per step, drops a row at each edge and speeds up as it thins out. You move a
 * cannon along the bottom, fire one shot at a time and shelter behind four crumbling shields. A saucer crosses the top
 * now and then. Clear every wave to win.
 *
 * The engine is a pure frame stepper like maze_engine.h: arcade_tick() advances the world by one frame and the view
 * reads the state afterwards. Invaders and shields are cells (tiles); the cannon, shot, bombs and saucer have pixel
 * positions. Tuning values (lives, speeds) and the waves come from arcade.cmdata through the generated arcade_data.h.
 *
 * A row of the "waves" table is one wave: r0 to r3 are its four rows of eight places ('#' an invader, '2' an armoured one
 * that takes two hits, '.' nobody), drop is how many rows lower it starts (0 to 4), haste speeds up its march and pace
 * is the shortest wait between two bombs in frames. */
#include <string.h>
#include "arcade_data.h"

#define ARC_COLS 8
#define ARC_ROWS 4
#define ARC_BOMBS 3
#define ARC_SHIELDS 4
#define ARC_FIRST_ROW 3
#define ARC_SHIELD_ROW 17
#define ARC_LAST_ROW 19
#define ARC_GROUND_ROW 21
#define ARC_CANNON_Y 160
#define ARC_SAUCER_ROW 2
#define ARC_WAVES WAVES_COUNT
#define ARC_READY_FRAMES 60

static unsigned char arc_alive[ARC_ROWS][ARC_COLS];
static unsigned char arc_shield[ARC_SHIELDS * 3];
static unsigned char arc_fx, arc_fy, arc_alive_count, arc_anim, arc_step_timer;
static signed char arc_dir, arc_move;
static short arc_cannon_x, arc_shot_x, arc_shot_y, arc_ufo_x, arc_boom_x, arc_boom_y;
static short arc_bomb_x[ARC_BOMBS], arc_bomb_y[ARC_BOMBS];
static unsigned char arc_shot_on, arc_bomb_on[ARC_BOMBS], arc_ufo_on, arc_boom_time, arc_bomb_timer, arc_fire;
static unsigned short arc_ready, arc_frame, arc_ufo_timer;
static unsigned long arc_score, arc_seed = 4242ul;
static unsigned char arc_lives, arc_wave, arc_dirty;
static signed char arc_outcome;

static unsigned char arc_random(void)
{
    arc_seed = arc_seed * 1103515245ul + 12345ul;
    return (unsigned char)(arc_seed >> 16);
}

static int arc_delay(void)
{
    int d = (int)tuning[0].step_base + arc_alive_count / 2 - (int)waves[arc_wave - 1].haste;
    return d < 2 ? 2 : d;
}

static void arc_new_wave(void)
{
    unsigned char i, r;
    const char *row;
    arc_alive_count = 0;
    for (r = 0; r < ARC_ROWS; ++r) {
        row = r == 0 ? waves[arc_wave - 1].r0 : r == 1 ? waves[arc_wave - 1].r1 : r == 2 ? waves[arc_wave - 1].r2 : waves[arc_wave - 1].r3;
        for (i = 0; i < ARC_COLS; ++i) {
            /* arc_alive holds the hits an invader still takes. */
            arc_alive[r][i] = row[i] == '#' ? 1 : row[i] == '2' ? 2 : 0;
            if (arc_alive[r][i]) ++arc_alive_count;
        }
    }
    for (i = 0; i < ARC_SHIELDS * 3; ++i) arc_shield[i] = 3;
    arc_fx = 1;
    arc_fy = (unsigned char)(ARC_FIRST_ROW + (waves[arc_wave - 1].drop > 4 ? 4 : waves[arc_wave - 1].drop));
    arc_dir = 1;
    arc_step_timer = (unsigned char)arc_delay();
    arc_shot_on = 0;
    for (i = 0; i < ARC_BOMBS; ++i) arc_bomb_on[i] = 0;
    arc_ufo_on = 0;
    arc_ufo_timer = 400;
    arc_bomb_timer = 40;
    arc_cannon_x = 124;
    arc_move = 0;
    arc_ready = ARC_READY_FRAMES;
    arc_dirty = 1;
}

static void arc_reset(void)
{
    arc_score = 0;
    arc_lives = tuning[0].lives;
    arc_wave = 1;
    arc_frame = 0;
    arc_anim = 0;
    arc_boom_time = 0;
    arc_outcome = 0;
    arc_fire = 0;
    arc_seed = 4242ul;
    arc_new_wave();
}

/* Index of the invader standing in the cell, or -1. */
static int arc_invader_at(unsigned char col, unsigned char row)
{
    int dc = (int)col - (int)arc_fx, dr = (int)row - (int)arc_fy;
    if (dc < 0 || dr < 0 || (dc & 1) || (dr & 1)) return -1;
    dc >>= 1;
    dr >>= 1;
    if (dc >= ARC_COLS || dr >= ARC_ROWS || !arc_alive[dr][dc]) return -1;
    return dr * ARC_COLS + dc;
}

/* Index of the shield cell at the cell, or -1; shield i covers columns 3 + 8 i .. 5 + 8 i of the shield row. */
static int arc_shield_at(unsigned char col, unsigned char row)
{
    int c = (int)col - 3;
    if (row != ARC_SHIELD_ROW || c < 0 || (c & 7) > 2 || (c >> 3) >= ARC_SHIELDS) return -1;
    return (c >> 3) * 3 + (c & 7);
}

static void arc_burst(short x, short y)
{
    arc_boom_x = x;
    arc_boom_y = y;
    arc_boom_time = 8;
}

static void arc_step(void)
{
    unsigned char r, c, lowest = 0;
    int min_col = 99, max_col = -1, s;
    arc_anim ^= 1;
    for (r = 0; r < ARC_ROWS; ++r) {
        for (c = 0; c < ARC_COLS; ++c) {
            if (!arc_alive[r][c]) continue;
            if ((int)c < min_col) min_col = c;
            if ((int)c > max_col) max_col = c;
            lowest = r;
        }
    }
    if (max_col < 0) return;
    if (arc_dir > 0 && (int)arc_fx + 2 * max_col >= 30) { ++arc_fy; arc_dir = -1; }
    else if (arc_dir < 0 && (int)arc_fx + 2 * min_col <= 1) { ++arc_fy; arc_dir = 1; }
    else arc_fx = (unsigned char)((int)arc_fx + arc_dir);
    /* Invaders trample the shields they pass; reaching the cannon row ends the game. */
    for (r = 0; r < ARC_ROWS; ++r) {
        if ((int)arc_fy + 2 * r != ARC_SHIELD_ROW) continue;
        for (c = 0; c < ARC_COLS; ++c) {
            if (!arc_alive[r][c]) continue;
            s = arc_shield_at((unsigned char)(arc_fx + 2 * c), ARC_SHIELD_ROW);
            if (s >= 0) arc_shield[s] = 0;
        }
    }
    if ((int)arc_fy + 2 * lowest >= ARC_LAST_ROW) arc_outcome = -1;
    arc_dirty = 1;
}

static void arc_hit_cannon(void)
{
    unsigned char i;
    if (arc_lives) --arc_lives;
    arc_burst(arc_cannon_x, ARC_CANNON_Y);
    if (arc_lives == 0) { arc_outcome = -1; return; }
    arc_shot_on = 0;
    for (i = 0; i < ARC_BOMBS; ++i) arc_bomb_on[i] = 0;
    arc_ready = ARC_READY_FRAMES;
}

static void arc_move_shot(void)
{
    unsigned char col, row;
    int idx;
    arc_shot_y -= tuning[0].shot_speed;
    if (arc_shot_y < 8) { arc_shot_on = 0; return; }
    col = (unsigned char)((arc_shot_x + 4) >> 3);
    row = (unsigned char)((arc_shot_y + 1) >> 3);
    idx = arc_invader_at(col, row);
    if (idx >= 0) {
        if (--arc_alive[idx / ARC_COLS][idx % ARC_COLS]) {
            /* The armour is gone: the invader marches on. */
            arc_burst((short)(col * 8), (short)(row * 8));
            arc_shot_on = 0;
            return;
        }
        --arc_alive_count;
        arc_score += (idx / ARC_COLS) == 0 ? 30 : (idx / ARC_COLS) < 3 ? 20 : 10;
        arc_burst((short)(col * 8), (short)(row * 8));
        arc_shot_on = 0;
        arc_dirty = 1;
        return;
    }
    idx = arc_shield_at(col, row);
    if (idx >= 0 && arc_shield[idx]) {
        --arc_shield[idx];
        arc_shot_on = 0;
        arc_dirty = 1;
        return;
    }
    if (arc_ufo_on && row == ARC_SAUCER_ROW && arc_shot_x + 4 >= arc_ufo_x && arc_shot_x + 4 < arc_ufo_x + 16) {
        arc_score += 50 + 50 * (arc_random() & 3);
        arc_burst(arc_ufo_x, ARC_SAUCER_ROW * 8);
        arc_ufo_on = 0;
        arc_shot_on = 0;
    }
}

static void arc_drop_bomb(void)
{
    unsigned char slot = 0, c, r, tries;
    int low = -1;
    while (slot < ARC_BOMBS && slot < tuning[0].bomb_limit && arc_bomb_on[slot]) ++slot;
    if (slot >= ARC_BOMBS || slot >= tuning[0].bomb_limit) return;
    for (tries = 0; tries < 8 && low < 0; ++tries) {
        c = (unsigned char)(arc_random() % ARC_COLS);
        for (r = ARC_ROWS; r > 0; --r) {
            if (arc_alive[r - 1][c]) { low = r - 1; break; }
        }
        if (low >= 0) {
            arc_bomb_x[slot] = (short)((arc_fx + 2 * c) * 8);
            arc_bomb_y[slot] = (short)((arc_fy + 2 * low + 1) * 8);
            arc_bomb_on[slot] = 1;
        }
    }
}

static void arc_move_bomb(unsigned char i)
{
    int idx, dx;
    arc_bomb_y[i] += tuning[0].bomb_speed;
    idx = arc_shield_at((unsigned char)((arc_bomb_x[i] + 3) >> 3), (unsigned char)((arc_bomb_y[i] + 7) >> 3));
    if (idx >= 0 && arc_shield[idx]) {
        --arc_shield[idx];
        arc_bomb_on[i] = 0;
        arc_dirty = 1;
        return;
    }
    if (arc_bomb_y[i] + 7 >= ARC_CANNON_Y && arc_bomb_y[i] < ARC_CANNON_Y + 8) {
        dx = arc_bomb_x[i] - arc_cannon_x;
        if (dx < 0) dx = -dx;
        if (dx < 7) { arc_bomb_on[i] = 0; arc_hit_cannon(); return; }
    }
    if (arc_bomb_y[i] >= ARC_CANNON_Y + 8) arc_bomb_on[i] = 0;
}

/* Advance one frame. arc_move (-1, 0, 1) and arc_fire are set by the input handler. */
static void arc_tick(void)
{
    unsigned char i;
    ++arc_frame;
    if (arc_boom_time) --arc_boom_time;
    if (arc_outcome) return;
    arc_cannon_x += arc_move * tuning[0].cannon_speed;
    if (arc_cannon_x < 8) arc_cannon_x = 8;
    if (arc_cannon_x > 240) arc_cannon_x = 240;
    if (arc_ready) { --arc_ready; arc_fire = 0; return; }
    if (arc_fire && !arc_shot_on) {
        arc_shot_on = 1;
        arc_shot_x = arc_cannon_x;
        arc_shot_y = ARC_CANNON_Y - 4;
    }
    arc_fire = 0;
    if (arc_shot_on) arc_move_shot();
    if (--arc_step_timer == 0) {
        arc_step();
        arc_step_timer = (unsigned char)arc_delay();
    }
    if (arc_outcome) return;
    if (arc_bomb_timer) --arc_bomb_timer;
    else {
        arc_drop_bomb();
        arc_bomb_timer = (unsigned char)(arc_random() % 24 + waves[arc_wave - 1].pace);
    }
    for (i = 0; i < ARC_BOMBS; ++i) {
        if (arc_bomb_on[i]) arc_move_bomb(i);
    }
    if (arc_ufo_on) {
        arc_ufo_x += 1;
        if (arc_ufo_x > 256) arc_ufo_on = 0;
    } else if (arc_ufo_timer) --arc_ufo_timer;
    else if (arc_alive_count > 6) { arc_ufo_on = 1; arc_ufo_x = -16; arc_ufo_timer = 500; }
    if (arc_alive_count == 0) {
        arc_score += 100;
        if (arc_wave >= ARC_WAVES) { arc_outcome = 1; arc_dirty = 1; return; }
        ++arc_wave;
        arc_new_wave();
    }
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "lose"};
static int test_ending(void)
{
    return arc_outcome > 0 ? 0 : arc_outcome < 0 ? 1 : -1;
}
static void test_dump(void)
{
    printf("score=%lu\nlives=%u\nwave=%u\nalive=%u\noutcome=%d\n", arc_score, (unsigned)arc_lives, (unsigned)arc_wave, (unsigned)arc_alive_count, (int)arc_outcome);
}
#endif
#endif
