#ifndef CMS_LEDGE_ENGINE_H
#define CMS_LEDGE_ENGINE_H

/* Ember Ledges: a single-screen platformer (the "PLATFORM" archetype). Collect every gem on the screen, then step
 * through the door; spikes and walking cinders cost a life, and you can stomp a cinder from above. Three levels.
 *
 * Like the other real-time engines this is a pure frame stepper: ledge_tick() advances the world by one frame and the
 * view reads the state afterwards. The hero has a pixel position and a vertical speed in 1/8 pixel per frame, so the
 * jump arc is smooth; gravity, jump strength and walking speed come from ledge.cmdata (ledge_data.h). Moving and falling
 * are resolved one pixel at a time against the level cells, so fast falls never tunnel through a ledge. */
#include <string.h>
#include "ledge_data.h"

#define LEDGE_W 32
#define LEDGE_H 21
#define LEDGE_LEVELS 3
#define LEDGE_FOES 3
#define LEDGE_AIR_CELL 0
#define LEDGE_WALL_CELL 1
#define LEDGE_LEDGE_CELL 2
#define LEDGE_SPIKE_CELL 3
#define LEDGE_GEM_CELL 4
#define LEDGE_DOOR_CELL 5

/* # wall, = ledge (solid, with grass), ^ spikes, $ gem, D door, P hero start, E cinder start. */
static const char *const ledge_levels[LEDGE_LEVELS][LEDGE_H] = {
    /* LEVEL 1 */ {
        "################################",
        "#                              #",
        "#                              #",
        "#                              #",
        "#     D                        #",
        "#   ========                   #",
        "#                              #",
        "#                $             #",
        "#             ========         #",
        "#                              #",
        "#                         $ $  #",
        "#                       =======#",
        "#                              #",
        "#               $ E$           #",
        "#             ========         #",
        "#                              #",
        "#     $  $                     #",
        "#   ========                   #",
        "#                              #",
        "# P         ^^      E          #",
        "################################"
    }
,
    /* LEVEL 2 */ {
        "################################",
        "#         D                    #",
        "#        ======                #",
        "#                              #",
        "#                  $           #",
        "#                ======        #",
        "#                              #",
        "#                          $ $ #",
        "#                        ======#",
        "#                              #",
        "#                  $E$         #",
        "#                ======        #",
        "#                              #",
        "#          $ $                 #",
        "#        ======                #",
        "#                              #",
        "#  $E$                         #",
        "#======                        #",
        "#                              #",
        "# P        ^^^^       E        #",
        "################################"
    }
,
    /* LEVEL 3 */ {
        "################################",
        "#                 D            #",
        "#               ======         #",
        "#                              #",
        "#                         $ $  #",
        "#                       ====== #",
        "#                              #",
        "#                $ E$          #",
        "#               ======         #",
        "#                              #",
        "#         $ $                  #",
        "#       ======                 #",
        "#                              #",
        "#                $E^$          #",
        "#               ======         #",
        "#                              #",
        "#                         $E$  #",
        "#                       =======#",
        "#                              #",
        "#  P    E     ^^^^             #",
        "################################"
    }
};


typedef struct {
    short x, y;
    signed char dir;
    unsigned char alive;
} LedgeFoe;

static unsigned char ledge_cells[LEDGE_W * LEDGE_H];
static LedgeFoe ledge_foe[LEDGE_FOES];
static short ledge_x, ledge_y, ledge_start_x, ledge_start_y, ledge_vy, ledge_vsub;
static signed char ledge_move, ledge_face;
static unsigned char ledge_jump, ledge_ground, ledge_gems, ledge_level, ledge_lives, ledge_walk;
static unsigned short ledge_frame, ledge_pause;
static unsigned long ledge_score;
static signed char ledge_outcome;

static void ledge_load(void)
{
    unsigned char x, y, c, foes = 0;
    ledge_gems = 0;
    for (y = 0; y < LEDGE_H; ++y) {
        for (x = 0; x < LEDGE_W; ++x) {
            c = (unsigned char)ledge_levels[ledge_level][y][x];
            ledge_cells[y * LEDGE_W + x] = c == '#' ? LEDGE_WALL_CELL : c == '=' ? LEDGE_LEDGE_CELL :
                c == '^' ? LEDGE_SPIKE_CELL : c == '$' ? LEDGE_GEM_CELL : c == 'D' ? LEDGE_DOOR_CELL : LEDGE_AIR_CELL;
            if (c == '$') ++ledge_gems;
            if (c == 'P') { ledge_start_x = (short)(x * 8); ledge_start_y = (short)(y * 8); }
            if (c == 'E' && foes < LEDGE_FOES) {
                ledge_foe[foes].x = (short)(x * 8);
                ledge_foe[foes].y = (short)(y * 8);
                ledge_foe[foes].dir = (signed char)(foes & 1 ? 1 : -1);
                ledge_foe[foes].alive = 1;
                ++foes;
            }
        }
    }
    while (foes < LEDGE_FOES) ledge_foe[foes++].alive = 0;
    ledge_x = ledge_start_x;
    ledge_y = ledge_start_y;
    ledge_vy = 0;
    ledge_vsub = 0;
    ledge_move = 0;
    ledge_jump = 0;
    ledge_face = 1;
    ledge_ground = 1;
    ledge_pause = 40;
}

static void ledge_reset(void)
{
    ledge_level = 0;
    ledge_lives = tuning[0].lives;
    ledge_score = 0;
    ledge_frame = 0;
    ledge_walk = 0;
    ledge_outcome = 0;
    ledge_load();
}

static unsigned char ledge_cell_at(short x, short y)
{
    if (x < 0 || y < 0 || x >= LEDGE_W * 8 || y >= LEDGE_H * 8) return LEDGE_WALL_CELL;
    return ledge_cells[(y >> 3) * LEDGE_W + (x >> 3)];
}

static int ledge_solid(short x, short y)
{
    unsigned char c = ledge_cell_at(x, y);
    return c == LEDGE_WALL_CELL || c == LEDGE_LEDGE_CELL;
}

static void ledge_die(void)
{
    if (ledge_lives) --ledge_lives;
    if (ledge_lives == 0) { ledge_outcome = -1; return; }
    ledge_load();
}

static void ledge_move_foe(unsigned char i)
{
    LedgeFoe *foe = &ledge_foe[i];
    short ahead = (short)(foe->x + (foe->dir > 0 ? 8 : -1));
    if (ledge_solid(ahead, foe->y + 4) || !ledge_solid(ahead, foe->y + 8)) foe->dir = (signed char)-foe->dir;
    else foe->x += foe->dir;
}

/* Advance one frame. ledge_move (-1, 0, 1) and ledge_jump are set by the input handler. */
static void ledge_tick(void)
{
    unsigned char i, c;
    int step, total, dx, dy;
    ++ledge_frame;
    if (ledge_outcome) return;
    if (ledge_pause) { --ledge_pause; return; }

    /* Walk one pixel at a time so a wall always stops the hero exactly at its face. */
    if (ledge_move) {
        ledge_face = ledge_move;
        for (step = 0; step < tuning[0].walk_speed; ++step) {
            short edge = (short)(ledge_x + ledge_move + (ledge_move > 0 ? 6 : 1));
            if (ledge_solid(edge, ledge_y) || ledge_solid(edge, ledge_y + 7)) break;
            ledge_x += ledge_move;
        }
        if (!(ledge_frame & 3)) ledge_walk ^= 1;
    }

    if (ledge_jump && ledge_ground) { ledge_vy = (short)-tuning[0].jump_speed; ledge_ground = 0; }
    ledge_jump = 0;
    ledge_vy += tuning[0].gravity;
    if (ledge_vy > 40) ledge_vy = 40;
    total = ledge_vy + ledge_vsub;
    dy = total / 8;
    ledge_vsub = (short)(total % 8);
    ledge_ground = 0;
    for (step = 0; step < (dy < 0 ? -dy : dy); ++step) {
        if (dy > 0) {
            if (ledge_solid(ledge_x + 1, ledge_y + 8) || ledge_solid(ledge_x + 6, ledge_y + 8)) { ledge_vy = 0; ledge_vsub = 0; ledge_ground = 1; break; }
            ++ledge_y;
        } else {
            if (ledge_solid(ledge_x + 1, ledge_y - 1) || ledge_solid(ledge_x + 6, ledge_y - 1)) { ledge_vy = 0; ledge_vsub = 0; break; }
            --ledge_y;
        }
    }
    if (!ledge_ground && dy == 0 && ledge_vy >= 0 && (ledge_solid(ledge_x + 1, ledge_y + 8) || ledge_solid(ledge_x + 6, ledge_y + 8))) {
        ledge_vy = 0;
        ledge_ground = 1;
    }

    /* Cells under the hero: gems are collected, spikes hurt, the door opens when no gem is left. */
    c = ledge_cell_at(ledge_x + 4, ledge_y + 4);
    if (c == LEDGE_GEM_CELL) {
        ledge_cells[((ledge_y + 4) >> 3) * LEDGE_W + ((ledge_x + 4) >> 3)] = LEDGE_AIR_CELL;
        --ledge_gems;
        ledge_score += 10;
    } else if (c == LEDGE_DOOR_CELL && ledge_gems == 0) {
        ledge_score += 100;
        if (ledge_level + 1 >= LEDGE_LEVELS) { ledge_outcome = 1; return; }
        ++ledge_level;
        ledge_load();
        return;
    }
    if (ledge_cell_at(ledge_x + 4, ledge_y + 7) == LEDGE_SPIKE_CELL) { ledge_die(); return; }

    for (i = 0; i < LEDGE_FOES; ++i) {
        if (!ledge_foe[i].alive) continue;
        if ((ledge_frame % tuning[0].foe_pace) == 0) ledge_move_foe(i);
        dx = ledge_foe[i].x - ledge_x;
        dy = ledge_foe[i].y - ledge_y;
        if (dx < 0) dx = -dx;
        if (dx >= 7 || dy >= 7 || dy <= -7) continue;
        if (ledge_vy > 0 && dy > 0) {
            ledge_foe[i].alive = 0;
            ledge_vy = (short)(-tuning[0].jump_speed / 2);
            ledge_score += 50;
        } else {
            ledge_die();
            return;
        }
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
    return ledge_outcome > 0 ? 0 : ledge_outcome < 0 ? 1 : -1;
}
static void test_dump(void)
{
    printf("score=%lu\nlives=%u\nlevel=%u\ngems=%u\npy=%d\nground=%d\noutcome=%d\n", ledge_score, (unsigned)ledge_lives, (unsigned)ledge_level, (unsigned)ledge_gems, (int)ledge_y, (int)ledge_ground, (int)ledge_outcome);
}
#endif
#endif
