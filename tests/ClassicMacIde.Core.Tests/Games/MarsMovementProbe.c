/* Test driver for Mars Conquest: drives the engine directly on the campaign maps and reports units that do not get
 * where they were sent. Built by MarsMovementTests in place of the script player. */
#include <stdio.h>
#define main game_main
#include "main.c"
#undef main

#ifndef MARS_MISSIONS
#define MARS_MISSIONS 2
#endif
#define LIMIT (MARS_SIZE * 90U)

static unsigned char seen[MARS_CELLS];
static unsigned int fifo[MARS_CELLS];

static unsigned int failures;

/* Flood over ground and around buildings; returns the reached cell nearest to the wanted one. */
static unsigned int nearest_reachable(unsigned int from, unsigned int wanted)
{
    unsigned int first = 0, last = 1, cell, next, best = from;
    unsigned char d;
    memset(seen, 0, sizeof(seen));
    fifo[0] = from; seen[from] = 1;
    while (first < last) {
        cell = fifo[first++];
        if (mars_distance(cell, wanted) < mars_distance(best, wanted)) best = cell;
        for (d = 0; d < 4; ++d) {
            next = mars_neighbor(cell, d);
            if (next == MARS_NO_CELL || seen[next] || !mars_ground(next) || (mars_occ[next] & 128)) continue;
            seen[next] = 1; fifo[last++] = next;
        }
    }
    return best;
}

/* No waves, no enemy soldiers: only the terrain, the buildings and the units' own crowding are left. */
static void quiet(void)
{
    unsigned char i;
    mars_due = 65535U;
    for (i = 0; i < MARS_CAP; ++i)
        if (mars_actors[i].hp && mars_actors[i].team && (mars_stats[mars_actors[i].type].speed || mars_stats[mars_actors[i].type].damage))
            mars_destroy(i);
    mars_sides[1].credits = 0;
}

static unsigned char spawn_near(unsigned char type, unsigned int centre, unsigned char count, unsigned char *ids)
{
    unsigned char made = 0, r, id;
    int dx, dy, x, y;
    for (r = 1; r < 10 && made < count; ++r)
        for (dy = -r; dy <= r && made < count; ++dy)
            for (dx = -r; dx <= r && made < count; ++dx) {
                x = mars_cell_x(centre) + dx; y = mars_cell_y(centre) + dy;
                if (x < 1 || y < 1 || x >= mars_size - 1 || y >= mars_size - 1) continue;
                id = mars_spawn(type, 0, (unsigned char)x, (unsigned char)y);
                if (id != MARS_NONE) ids[made++] = id;
            }
    return made;
}

static void choose(const unsigned char *ids, unsigned char count)
{
    unsigned char i;
    memset(mars_selection, 0, sizeof(mars_selection));
    for (i = 0; i < count; ++i) mars_set_bit(mars_selection, ids[i]);
}

static unsigned char arrived(const unsigned char *ids, unsigned char count, unsigned int cell)
{
    unsigned char i, n = 0;
    for (i = 0; i < count; ++i)
        if (mars_actors[ids[i]].hp && mars_distance(mars_actor_cell(&mars_actors[ids[i]]), cell) <= 12) ++n;
    return n;
}

static void report(const char *what, unsigned char mission, unsigned int step, unsigned char got, unsigned char of, unsigned int ticks)
{
    if (got != of) ++failures;
    printf("%s mission=%u step=%u arrived=%u/%u ticks=%u\n", what, mission + 1, step, got, of, ticks);
}

/* A squad tours the whole map: the enemy camp, the beacon, the four corners and home again. */
static void march(unsigned char mission)
{
    unsigned char ids[8], n, step;
    unsigned int ticks, targets[7], cell;
    mars_reset(mission, 0);
    quiet();
    n = spawn_near(MARS_LEGIONARY, mars_actor_cell(&mars_actors[mars_heads[0]]), 8, ids);
    targets[0] = mars_actor_cell(&mars_actors[mars_heads[1]]);
    targets[1] = mars_cell((unsigned char)(mars_size - 4), 3);
    targets[2] = mars_cell(3, 3);
    targets[3] = mars_cell((unsigned char)(mars_size - 4), (unsigned char)(mars_size - 4));
    targets[4] = mars_cell((unsigned char)(mars_size / 2), (unsigned char)(mars_size / 2));
    targets[5] = mars_cell(3, (unsigned char)(mars_size - 4));
    targets[6] = mars_actor_cell(&mars_actors[mars_heads[0]]);
    for (step = 0; step < 7; ++step) {
        cell = nearest_reachable(mars_actor_cell(&mars_actors[ids[0]]), targets[step]);
        choose(ids, n);
        mars_order(MARS_MOVE, cell);
        for (ticks = 0; ticks < LIMIT && arrived(ids, n, cell) < n; ++ticks) mars_tick();
        report("march", mission, step, arrived(ids, n, cell), n, ticks);
    }
}

/* Two squads change places, meeting head on in the passes. */
static void cross(unsigned char mission)
{
    unsigned char a[4], b[4], na, nb;
    unsigned int ticks, home, away;
    mars_reset(mission, 0);
    quiet();
    home = mars_actor_cell(&mars_actors[mars_heads[0]]);
    away = mars_actor_cell(&mars_actors[mars_heads[1]]);
    na = spawn_near(MARS_LEGIONARY, home, 4, a);
    nb = spawn_near(MARS_LEGIONARY, away, 4, b);
    home = mars_actor_cell(&mars_actors[a[0]]);
    away = mars_actor_cell(&mars_actors[b[0]]);
    choose(a, na); mars_order(MARS_MOVE, away);
    choose(b, nb); mars_order(MARS_MOVE, home);
    for (ticks = 0; ticks < LIMIT && (arrived(a, na, away) < na || arrived(b, nb, home) < nb); ++ticks) mars_tick();
    report("cross", mission, 0, (unsigned char)(arrived(a, na, away) + arrived(b, nb, home)), (unsigned char)(na + nb), ticks);
}

/* Three harvesters work a field beside their refinery: the ferrite has to keep coming in. */
static void harvest(unsigned char mission)
{
    unsigned char ids[3], n, i, x, y, placed = 0, type;
    unsigned int ticks, home;
    mars_reset(mission, 0);
    quiet();
    home = mars_actor_cell(&mars_actors[mars_heads[0]]);
    for (i = 0; i < 2; ++i) {
        type = i ? MARS_FORNAX : MARS_SOLAR;
        for (y = 1; y < mars_size - 2 && placed == i; ++y)
            for (x = 1; x < mars_size - 2 && placed == i; ++x)
                if (mars_distance(mars_cell(x, y), home) < 8 && mars_adjacent(0, type, x, y) && mars_fit(type, x, y, 1) &&
                    mars_spawn(type, 0, x, y) != MARS_NONE) ++placed;
    }
    n = spawn_near(MARS_FOSSOR, home, 3, ids);
    memset(mars_fog[0], 255, sizeof(mars_fog[0]));
    for (ticks = 0; ticks < 4000; ++ticks) mars_tick();
    if (placed != 2 || mars_sides[0].mined < 1500) ++failures;
    printf("harvest mission=%u units=%u buildings=%u mined=%u\n", mission + 1, n, placed, mars_sides[0].mined);
}

/* The Syndicate plays against a player who does nothing: its army has to find the way to the Castrum. */
static void assault(unsigned char mission)
{
    unsigned int ticks, full;
    unsigned char hq;
    mars_reset(mission, 0);
    hq = mars_heads[0];
    full = mars_actors[hq].hp;
    for (ticks = 0; ticks < 12000 && mars_actors[hq].hp == full; ++ticks) mars_tick();
    if (mars_actors[hq].hp == full) ++failures;
    printf("assault mission=%u waves=%u reached=%u ticks=%u\n", mission + 1, mars_wave, mars_actors[hq].hp != full, ticks);
}

/* Both camps have their headquarters: the map left room for them. */
static void camps(unsigned char mission)
{
    unsigned char side;
    mars_reset(mission, 0);
    for (side = 0; side < 2; ++side)
        if (mars_actors[mars_heads[side]].type != MARS_CASTRUM || mars_actors[mars_heads[side]].team != side) {
            ++failures;
            printf("camps mission=%u side=%u has no Castrum\n", mission + 1, side);
        }
}

int main(void)
{
    unsigned char mission;
    for (mission = 0; mission < MARS_MISSIONS; ++mission) {
        camps(mission);
        march(mission);
        cross(mission);
        harvest(mission);
        assault(mission);
    }
    printf("failures=%u\n", failures);
    return 0;
}
