
#ifndef CMS_VECTOR_ARENA_ENGINE_H
#define CMS_VECTOR_ARENA_ENGINE_H

#include "retro_mesh.h"
#include "mesh_ship.h"
#include "mesh_asteroid.h"
#include <stdlib.h>

#define ROCKS 3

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

static void launch_wave(void)
{
    unsigned char i;
    for (i = 0; i < ROCKS; ++i) {
        rocks[i].x = (short)(128 + (i == 1 ? -9 : i == 2 ? 9 : 0));
        rocks[i].y = (short)(32 + i * 18);
        rocks[i].dx = 0;
        rocks[i].dy = (short)(1 + wave / 2);
        rocks[i].live = 1;
        rocks[i].spin = (unsigned char)(i * 43);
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
            rocks[i].live = 0; shot_ticks = 0; score += 100;
            continue;
        }
        ++left;
        if (!grace && gap(ship_x, rocks[i].x, 256) < 13 && gap(ship_y, rocks[i].y, 192) < 12) {
            if (--lives == 0) { ending = 1; return; }
            grace = 28;
        }
    }
    if (!left) {
        if (wave == 3) ending = 0;
        else { ++wave; launch_wave(); }
    }
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win", "lose", "quit" };
static int test_ending(void) { return ending; }
static void test_dump(void)
{
    printf("score=%u\nwave=%u\nlives=%u\n", score, (unsigned int)wave, (unsigned int)lives);
}
#endif
#endif
