
#ifndef CMS_VECTOR_ARENA_ENGINE_H
#define CMS_VECTOR_ARENA_ENGINE_H

#include "retro_mesh.h"
#include "mesh_ship.h"
#include "mesh_asteroid.h"
#include "arena_data.h"
#include <stdlib.h>

#define ROCKS 12

/* live: 0 gone, 1 a whole rock, 2 a fragment of a split one */
typedef struct Rock { short x, y, dx, dy; unsigned char live, spin; } Rock;

static Rock rocks[ROCKS];
static short ship_x, ship_y, shot_x, shot_y, shot_dx, shot_dy;
static unsigned char heading, shot_ticks, wave, lives, grace;
static unsigned int score;
static int ending, paused;

static short wrap(short value, short range)
{
    if (value < 0) return (short)(value + range);
    if (value >= range) return (short)(value - range);
    return value;
}

static int gap(short a, short b, short range)
{
    int distance = abs(a - b);
    return distance > range / 2 ? range - distance : distance;
}

/* Waves come from the waves table of arena.cmdata: how many rocks, how fast they fall and drift, and whether a rock
 * that is hit splits into two fragments. */
static void launch_wave(void)
{
    const waves_row *row = &waves[wave - 1];
    unsigned char i, side;
    for (i = 0; i < ROCKS; ++i) {
        rocks[i].live = 0;
        if (i >= row->rocks) continue;
        side = (unsigned char)((i + 1) / 2);
        rocks[i].x = (short)(128 + (i & 1 ? -9 * side : 9 * side));
        rocks[i].y = (short)(32 + (i % 4) * 18);
        rocks[i].dx = (short)(i & 1 ? -row->drift : row->drift);
        rocks[i].dy = (short)row->fall;
        rocks[i].live = 1;
        rocks[i].spin = (unsigned char)(i * 43);
    }
}

static void split_rock(unsigned char i)
{
    unsigned char j;
    if (rocks[i].live != 1 || !waves[wave - 1].split) { rocks[i].live = 0; return; }
    rocks[i].live = 2;
    rocks[i].dx = (short)(rocks[i].dx ? -rocks[i].dx : 1);
    for (j = 0; j < ROCKS; ++j)
        if (!rocks[j].live) {
            rocks[j] = rocks[i];
            rocks[j].dx = (short)-rocks[i].dx;
            rocks[j].dy = (short)(rocks[i].dy + 1);
            break;
        }
}

static void arena_step(int key)
{
    unsigned char i, left = 0;
    int thrust;
    if (key == RETRO_QUIT || key == 27 || key == 'q' || key == 'Q') { ending = 2; return; }
    if (key == 'p' || key == 'P') paused = !paused;
    if (paused) return;
    if (key == 'a' || key == 'A') heading = (unsigned char)(heading - 8);
    if (key == 'd' || key == 'D') heading = (unsigned char)(heading + 8);
    thrust = key == 'w' || key == 'W' ? 3 : key == 's' || key == 'S' ? -2 : 0;
    ship_x = wrap((short)(ship_x + thrust * retro_mesh_sine[heading] / 256), 256);
    ship_y = wrap((short)(ship_y - thrust * retro_mesh_sine[(unsigned char)(heading + 64)] / 256), 192);
    if (key == ' ' && shot_ticks == 0) {
        shot_x = ship_x; shot_y = ship_y; shot_ticks = 48;
        shot_dx = (short)(6 * retro_mesh_sine[heading] / 256);
        shot_dy = (short)(-6 * retro_mesh_sine[(unsigned char)(heading + 64)] / 256);
    }
    if (shot_ticks) {
        --shot_ticks;
        shot_x = wrap((short)(shot_x + shot_dx), 256);
        shot_y = wrap((short)(shot_y + shot_dy), 192);
    }
    if (grace) --grace;
    for (i = 0; i < ROCKS; ++i) {
        if (!rocks[i].live) continue;
        rocks[i].x = wrap((short)(rocks[i].x + rocks[i].dx), 256);
        rocks[i].y = wrap((short)(rocks[i].y + rocks[i].dy), 192);
        rocks[i].spin += 3;
        if (shot_ticks && gap(shot_x, rocks[i].x, 256) < 11 && gap(shot_y, rocks[i].y, 192) < 10) {
            split_rock(i); shot_ticks = 0; score += 100;
            continue;
        }
        ++left;
        if (!grace && gap(ship_x, rocks[i].x, 256) < 13 && gap(ship_y, rocks[i].y, 192) < 12) {
            if (--lives == 0) { ending = 1; return; }
            grace = 28;
        }
    }
    if (!left) {
        if (wave == WAVES_COUNT) ending = 0;
        else { ++wave; launch_wave(); }
    }
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>

/* Whether a shot fired now on this heading meets a rock. */
static int shot_meets(unsigned char h)
{
    short x = ship_x, y = ship_y, dx = (short)(6 * retro_mesh_sine[h] / 256), dy = (short)(-6 * retro_mesh_sine[(unsigned char)(h + 64)] / 256);
    short rx, ry;
    int t, i;
    for (t = 1; t <= 47; ++t) {
        x = wrap((short)(x + dx), 256);
        y = wrap((short)(y + dy), 192);
        for (i = 0; i < ROCKS; ++i) {
            if (!rocks[i].live) continue;
            rx = (short)((((long)rocks[i].x + (long)rocks[i].dx * t) % 256 + 256) % 256);
            ry = (short)((((long)rocks[i].y + (long)rocks[i].dy * t) % 192 + 192) % 192);
            if (gap(x, rx, 256) < 9 && gap(y, ry, 192) < 8) return 1;
        }
    }
    return 0;
}

/* Steps until a rock reaches the ship if it goes on moving at this thrust along its heading (60: none). */
static int safe_for(int thrust)
{
    int t, i;
    short x = ship_x, y = ship_y;
    for (t = 1; t < 60; ++t) {
        if (t <= 6) {
            x = wrap((short)(x + thrust * retro_mesh_sine[heading] / 256), 256);
            y = wrap((short)(y - thrust * retro_mesh_sine[(unsigned char)(heading + 64)] / 256), 192);
        }
        for (i = 0; i < ROCKS; ++i)
            if (rocks[i].live && gap(x, (short)((((long)rocks[i].x + (long)rocks[i].dx * t) % 256 + 256) % 256), 256) < 14 &&
                gap(y, (short)((((long)rocks[i].y + (long)rocks[i].dy * t) % 192 + 192) % 192), 192) < 13) return t;
    }
    return 60;
}

/* The test pilot (script key 'z'): fires when the shot will land and otherwise turns towards the nearest heading
 * that would, through the same keys as a player. */
static int arena_pilot(void)
{
    int step, stay = safe_for(0);
    if (!shot_ticks && shot_meets(heading)) return ' ';
    if (stay < 14) {
        if (safe_for(3) > stay) return 'w';
        if (safe_for(-2) > stay) return 's';
        return 'd';
    }
    for (step = 1; step <= 16; ++step) {
        if (shot_meets((unsigned char)(heading + step * 8))) return 'd';
        if (shot_meets((unsigned char)(heading - step * 8))) return 'a';
    }
    return 'd';
}
static const char *test_endings[] = { "win", "lose", "quit" };
static int test_ending(void) { return ending; }
static void test_dump(void)
{
    printf("score=%u\nwave=%u\nlives=%u\n", score, (unsigned int)wave, (unsigned int)lives);
}
#endif
#endif
