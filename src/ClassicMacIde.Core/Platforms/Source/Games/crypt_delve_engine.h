
#ifndef CMS_CRYPT_DELVE_ENGINE_H
#define CMS_CRYPT_DELVE_ENGINE_H

#include "gen_crypt.h"
#include <stdlib.h>

#define DELVE_FLOORS 8
static unsigned char cells[gen_crypt_WIDTH * gen_crypt_HEIGHT];
static RetroGenObject objects[32];
static int object_count, hero, floor_number, hp, ending;
static unsigned char next_floor;
static unsigned int turns;

static int load_floor(void)
{
    retro_gen_seed(gen_crypt_SEED + (unsigned int)(floor_number - 1));
    object_count = retro_gen_run(&gen_crypt, cells, objects, 32);
    hero = retro_gen_start(&gen_crypt, cells);
    return object_count >= 0 && hero >= 0;
}

static int enemy_near(void)
{
    int i, distance;
    for (i = 0; i < object_count; ++i) if (objects[i].type == gen_crypt_object_enemy) {
        distance = abs(hero % gen_crypt_WIDTH - objects[i].x) + abs(hero / gen_crypt_WIDTH - objects[i].y);
        if (distance == 1) return i;
    }
    return -1;
}

static void delve_step(int key)
{
    int x = hero % gen_crypt_WIDTH, y = hero / gen_crypt_WIDTH, target, i;
    if (key == RETRO_QUIT || key == 27 || key == 'q' || key == 'Q') { ending = 2; return; }
    if (key == 'w' || key == 'W') --y;
    else if (key == 's' || key == 'S') ++y;
    else if (key == 'a' || key == 'A') --x;
    else if (key == 'd' || key == 'D') ++x;
    else if (key == ' ') {
        i = enemy_near();
        if (i >= 0) objects[i].type = 255;
        ++turns;
        return;
    } else return;
    if (x < 0 || x >= gen_crypt_WIDTH || y < 0 || y >= gen_crypt_HEIGHT) return;
    target = y * gen_crypt_WIDTH + x;
    if (cells[target] != gen_crypt.floor && cells[target] != gen_crypt.door && cells[target] != gen_crypt.stairs) return;
    ++turns;
    for (i = 0; i < object_count; ++i)
        if (objects[i].x == x && objects[i].y == y) {
            if (objects[i].type == gen_crypt_object_enemy) {
                if (--hp == 0) ending = 1;
                return;
            }
            if (objects[i].type == gen_crypt_object_item) {
                if (hp < 3) ++hp;
                objects[i].type = 255;
            }
        }
    hero = target;
    if (cells[hero] == gen_crypt.stairs) {
        if (floor_number == DELVE_FLOORS) ending = 0;
        else { ++floor_number; next_floor = 1; }
    }
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win", "death", "quit" };
static int test_ending(void) { return ending; }
static void test_dump(void)
{
    printf("floor=%d\nhp=%d\nturns=%u\n", floor_number, hp, turns);
}
#endif
#endif
