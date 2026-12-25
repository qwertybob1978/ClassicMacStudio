#ifndef CMS_CANYON_ENGINE_H
#define CMS_CANYON_ENGINE_H

/* Canyon Strike: a horizontal scrolling shooter (the "SCROLLER" archetype). The ship flies through a canyon whose
 * ceiling and floor come from the terrain table in canyon.cmdata; the tile map scrolls one cell at a time. Drones fly
 * sine waves, gunners shoot back, hunters steer at the ship, rock is deadly, and every canyon ends with a boss. The
 * terrain table holds 24 rows for each canyon; each further canyon scrolls faster and has a tougher boss. Spawns are
 * placed by canyon (the stage column) and world column
 * (the spawns table), so the wave design lives in the Data editor and the Entity editor starter file.
 *
 * A pure frame stepper like maze_engine.h: canyon_tick() advances one frame. Positions are pixels inside the 256 x 160
 * playfield (screen rows 2..21); the world is addressed in columns, can_scroll is the world column at the left edge. */
#include <string.h>
#include "canyon_data.h"

#define CAN_ROWS 20
#define CAN_TOP 2
#define CAN_ENEMIES 3
#define CAN_SHOTS 2
#define CAN_ESHOTS 2
#define CAN_POINTS 24 /* terrain rows of one canyon */
#define CAN_STAGES (TERRAIN_COUNT / CAN_POINTS)
#define CAN_BOSS_SCROLL (CAN_POINTS * 8 - 32)
#if TERRAIN_COUNT < CAN_POINTS || TERRAIN_COUNT % CAN_POINTS != 0
#error The terrain table needs 24 rows for each canyon
#endif
#define CAN_KIND_DRONE 0
#define CAN_KIND_GUNNER 1
#define CAN_KIND_HUNTER 2

typedef struct {
    short x, y, base;
    unsigned char kind, hp, on;
} CanEnemy;

static const signed char can_wave[16] = {0, 5, 9, 12, 14, 12, 9, 5, 0, -5, -9, -12, -14, -12, -9, -5};

static CanEnemy can_enemy[CAN_ENEMIES];
static short can_ship_x, can_ship_y, can_shot_x[CAN_SHOTS], can_shot_y[CAN_SHOTS];
static short can_eshot_x[CAN_ESHOTS], can_eshot_y[CAN_ESHOTS], can_boss_x, can_boss_y;
static unsigned char can_shot_on[CAN_SHOTS], can_eshot_on[CAN_ESHOTS], can_boss_on, can_boss_hp, can_boss_dir;
static signed char can_vx, can_vy;
static unsigned char can_fire, can_lives, can_dirty, can_phase;
static unsigned short can_scroll, can_frame, can_invuln, can_ready;
static unsigned long can_score;
static signed char can_outcome;
static unsigned char can_stage;

static int can_ceiling(int col)
{
    int k, j;
    if (col < 0) col = 0;
    k = col >> 3;
    j = col & 7;
    if (k >= CAN_POINTS - 1) return terrain[can_stage * CAN_POINTS + CAN_POINTS - 1].ceiling;
    k += can_stage * CAN_POINTS;
    return (int)terrain[k].ceiling + ((int)terrain[k + 1].ceiling - (int)terrain[k].ceiling) * j / 8;
}

static int can_ground(int col)
{
    int k, j;
    if (col < 0) col = 0;
    k = col >> 3;
    j = col & 7;
    if (k >= CAN_POINTS - 1) return terrain[can_stage * CAN_POINTS + CAN_POINTS - 1].ground;
    k += can_stage * CAN_POINTS;
    return (int)terrain[k].ground + ((int)terrain[k + 1].ground - (int)terrain[k].ground) * j / 8;
}

/* True when the playfield pixel lies in rock. */
static int can_rock(short px, short py)
{
    int col = (int)can_scroll + (px >> 3), row = py >> 3;
    return row < can_ceiling(col) || row >= can_ground(col);
}

static void can_place(void)
{
    unsigned char i;
    can_ship_x = 24;
    can_ship_y = 72;
    can_vx = 0;
    can_vy = 0;
    for (i = 0; i < CAN_ENEMIES; ++i) can_enemy[i].on = 0;
    for (i = 0; i < CAN_SHOTS; ++i) can_shot_on[i] = 0;
    for (i = 0; i < CAN_ESHOTS; ++i) can_eshot_on[i] = 0;
    can_invuln = 90;
}

static void can_reset(void)
{
    can_stage = 0;
    can_scroll = 0;
    can_frame = 0;
    can_score = 0;
    can_lives = tuning[0].lives;
    can_outcome = 0;
    can_boss_on = 0;
    can_fire = 0;
    can_boss_hp = 0;
    can_phase = 0;
    can_ready = 60;
    can_dirty = 1;
    can_place();
}

static void can_hurt(void)
{
    if (can_invuln) return;
    if (can_lives) --can_lives;
    if (can_lives == 0) { can_outcome = -1; return; }
    can_place();
}

static void can_spawn(unsigned char world_col_low)
{
    unsigned char i, slot;
    (void)world_col_low;
    for (i = 0; i < SPAWNS_COUNT; ++i) {
        if (spawns[i].stage != can_stage || (unsigned short)spawns[i].world_col != (unsigned short)(can_scroll + 32)) continue;
        for (slot = 0; slot < CAN_ENEMIES && can_enemy[slot].on; ++slot) {
        }
        if (slot >= CAN_ENEMIES) continue;
        can_enemy[slot].on = 1;
        can_enemy[slot].kind = spawns[i].kind;
        can_enemy[slot].hp = spawns[i].kind == CAN_KIND_DRONE ? 1 : 2;
        can_enemy[slot].x = 256;
        can_enemy[slot].base = (short)(spawns[i].row * 8);
        can_enemy[slot].y = can_enemy[slot].base;
    }
}

static void can_enemy_shoot(short x, short y)
{
    unsigned char i;
    for (i = 0; i < CAN_ESHOTS; ++i) {
        if (can_eshot_on[i]) continue;
        can_eshot_on[i] = 1;
        can_eshot_x[i] = x;
        can_eshot_y[i] = y;
        return;
    }
}

static void can_next_stage(void)
{
    ++can_stage;
    can_scroll = 0;
    can_phase = 0;
    can_ready = 60;
    can_dirty = 1;
    can_place();
}

static void can_shots_step(void)
{
    unsigned char i, e;
    int dx, dy;
    if (can_fire) {
        for (i = 0; i < CAN_SHOTS; ++i) {
            if (can_shot_on[i]) continue;
            can_shot_on[i] = 1;
            can_shot_x[i] = (short)(can_ship_x + 14);
            can_shot_y[i] = can_ship_y;
            break;
        }
        can_fire = 0;
    }
    for (i = 0; i < CAN_SHOTS; ++i) {
        if (!can_shot_on[i]) continue;
        can_shot_x[i] += tuning[0].shot_speed;
        if (can_shot_x[i] > 255 || can_rock((short)(can_shot_x[i] + 7), (short)(can_shot_y[i] + 4))) { can_shot_on[i] = 0; continue; }
        for (e = 0; e < CAN_ENEMIES; ++e) {
            if (!can_enemy[e].on) continue;
            dx = can_shot_x[i] - can_enemy[e].x;
            dy = can_shot_y[i] - can_enemy[e].y;
            if (dx < 0) dx = -dx;
            if (dy < 0) dy = -dy;
            if (dx >= 8 || dy >= 6) continue;
            can_shot_on[i] = 0;
            if (--can_enemy[e].hp == 0) { can_enemy[e].on = 0; can_score += can_enemy[e].kind == CAN_KIND_DRONE ? 50 : can_enemy[e].kind == CAN_KIND_GUNNER ? 100 : 150; }
            break;
        }
        if (can_shot_on[i] && can_boss_on) {
            dx = can_shot_x[i] + 4 - (can_boss_x + 8);
            dy = can_shot_y[i] + 4 - (can_boss_y + 8);
            if (dx < 0) dx = -dx;
            if (dy < 0) dy = -dy;
            if (dx < 12 && dy < 12) {
                can_shot_on[i] = 0;
                if (can_boss_hp) --can_boss_hp;
                can_score += 10;
                if (can_boss_hp == 0) {
                    can_boss_on = 0;
                    can_score += 500;
                    if (can_stage + 1 >= CAN_STAGES) can_outcome = 1;
                    else can_next_stage();
                }
            }
        }
    }
}

static void can_enemies_step(void)
{
    unsigned char i;
    int dx, dy;
    for (i = 0; i < CAN_ENEMIES; ++i) {
        if (!can_enemy[i].on) continue;
        can_enemy[i].x -= 1;
        if (can_enemy[i].x < -8) { can_enemy[i].on = 0; continue; }
        if (can_enemy[i].kind == CAN_KIND_DRONE) can_enemy[i].y = (short)(can_enemy[i].base + can_wave[((can_frame >> 1) + i * 4) & 15]);
        else if (can_enemy[i].kind == CAN_KIND_HUNTER) {
            if (can_frame & 1) {
                if (can_enemy[i].y < can_ship_y) ++can_enemy[i].y;
                else if (can_enemy[i].y > can_ship_y) --can_enemy[i].y;
            }
        }
        else if (can_enemy[i].x < 216 && ((can_frame + i * 17) & 63) == 0) can_enemy_shoot((short)(can_enemy[i].x - 8), (short)(can_enemy[i].y));
        dx = can_enemy[i].x + 4 - (can_ship_x + 8);
        dy = can_enemy[i].y + 4 - (can_ship_y + 4);
        if (dx < 0) dx = -dx;
        if (dy < 0) dy = -dy;
        if (dx < 11 && dy < 7) { can_enemy[i].on = 0; can_hurt(); if (can_outcome) return; }
    }
}

static void can_eshots_step(void)
{
    unsigned char i;
    int dx, dy;
    for (i = 0; i < CAN_ESHOTS; ++i) {
        if (!can_eshot_on[i]) continue;
        can_eshot_x[i] -= 3;
        if (can_eshot_x[i] < -8) { can_eshot_on[i] = 0; continue; }
        dx = can_eshot_x[i] + 4 - (can_ship_x + 8);
        dy = can_eshot_y[i] + 4 - (can_ship_y + 4);
        if (dx < 0) dx = -dx;
        if (dy < 0) dy = -dy;
        if (dx < 10 && dy < 6) { can_eshot_on[i] = 0; can_hurt(); if (can_outcome) return; }
    }
}

static void can_boss_step(void)
{
    int dx, dy;
    if (can_boss_x > 208) { can_boss_x -= 1; return; }
    if (can_boss_dir) { can_boss_y += 1; if (can_boss_y > 120) can_boss_dir = 0; }
    else { can_boss_y -= 1; if (can_boss_y < 16) can_boss_dir = 1; }
    if ((can_frame & 31) == 0) can_enemy_shoot((short)(can_boss_x - 8), (short)(can_boss_y + 4));
    if ((can_frame & 31) == 16) can_enemy_shoot((short)(can_boss_x - 8), (short)(can_boss_y + 12));
    dx = can_boss_x + 8 - (can_ship_x + 8);
    dy = can_boss_y + 8 - (can_ship_y + 4);
    if (dx < 0) dx = -dx;
    if (dy < 0) dy = -dy;
    if (dx < 16 && dy < 12) can_hurt();
}

/* Advance one frame. can_vx, can_vy (-1, 0, 1) and can_fire are set by the input handler. */
static void can_tick(void)
{
    ++can_frame;
    if (can_outcome) return;
    if (can_ready) { --can_ready; return; }
    if (can_invuln) --can_invuln;
    can_ship_x += can_vx * tuning[0].ship_speed;
    can_ship_y += can_vy * tuning[0].ship_speed;
    if (can_ship_x < 0) can_ship_x = 0;
    if (can_ship_x > 232) can_ship_x = 232;
    if (can_ship_y < 0) can_ship_y = 0;
    if (can_ship_y > 152) can_ship_y = 152;
    if (!can_boss_on && can_scroll < CAN_BOSS_SCROLL && ++can_phase + can_stage >= tuning[0].scroll_frames) {
        can_phase = 0;
        ++can_scroll;
        can_dirty = 1;
        can_spawn(0);
    }
    if (!can_boss_on && can_scroll >= CAN_BOSS_SCROLL && can_outcome == 0 && can_boss_hp == 0) {
        can_boss_on = 1;
        can_boss_hp = (unsigned char)(tuning[0].boss_hp + can_stage * 6);
        can_boss_x = 256;
        can_boss_y = 64;
        can_boss_dir = 1;
    }
    if (can_rock((short)(can_ship_x + 2), (short)(can_ship_y + 1)) || can_rock((short)(can_ship_x + 13), (short)(can_ship_y + 1)) ||
        can_rock((short)(can_ship_x + 2), (short)(can_ship_y + 6)) || can_rock((short)(can_ship_x + 13), (short)(can_ship_y + 6))) {
        can_hurt();
        if (can_outcome) return;
    }
    can_shots_step();
    can_enemies_step();
    if (can_outcome) return;
    can_eshots_step();
    if (can_outcome) return;
    if (can_boss_on) can_boss_step();
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"win", "lose"};
static int test_ending(void)
{
    return can_outcome > 0 ? 0 : can_outcome < 0 ? 1 : -1;
}
static void test_dump(void)
{
    printf("score=%lu\nlives=%u\nscroll=%u\nboss=%u\noutcome=%d\nstage=%u\n", can_score, (unsigned)can_lives, (unsigned)can_scroll, (unsigned)can_boss_on, (int)can_outcome, (unsigned)can_stage);
}
#endif
#endif
