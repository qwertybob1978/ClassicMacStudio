#ifndef CMS_STRATEGY_ENGINE_H
#define CMS_STRATEGY_ENGINE_H

#include <string.h>
#include "watershed_map.h"

#define WIDTH WATERSHED_COLUMNS
#define HEIGHT WATERSHED_ROWS
#define CELLS (WIDTH * HEIGHT)
#define UNIT_LIMIT 16
#define TOWN_LIMIT 10
#define NO_CELL 255
#define LAND 0
#define WOOD 1
#define RIDGE 2
#define WATER 3
#define MEADOW 4
#define SCOUT 0
#define GUARD 1
#define PLAYER 0
#define RIVAL 1
#define CROPS 1
#define METAL 2
#define ALL_TECH (CROPS | METAL)

#if WIDTH > 16 || HEIGHT > 9 || WATERSHED_GRID != 2 || WATERSHED_TERRAINS != 5 || WATERSHED_UNIT_TYPES != 2 || WATERSHED_SIDES != 2 || WATERSHED_S0_OBJECTIVES != 2 || WATERSHED_S0_UNITS > UNIT_LIMIT
#error Watershed expects a square map up to 16x9 with five terrains, two factions, two unit types and two capitals
#endif

typedef struct {
    unsigned char cell, side, type, strength, moves;
} Unit;

typedef struct {
    unsigned char cell, side, population, food;
} Town;

typedef struct {
    unsigned int treasury;
    unsigned char science, tech, study;
} Faction;

static Unit units[UNIT_LIMIT];
static Town towns[TOWN_LIMIT];
static Faction factions[2];
static unsigned char capitals[2], explored[CELLS], sight[CELLS];
static unsigned int year;
static int outcome;

static unsigned char adjacent(unsigned char cell, unsigned char direction)
{
    switch (direction) {
    case 0: return cell >= WIDTH ? cell - WIDTH : NO_CELL;
    case 1: return cell % WIDTH + 1 < WIDTH ? cell + 1 : NO_CELL;
    case 2: return cell < CELLS - WIDTH ? cell + WIDTH : NO_CELL;
    default: return cell % WIDTH ? cell - 1 : NO_CELL;
    }
}

static unsigned char distance(unsigned char a, unsigned char b)
{
    int x = a % WIDTH - b % WIDTH;
    int y = a / WIDTH - b / WIDTH;
    return (unsigned char)((x < 0 ? -x : x) + (y < 0 ? -y : y));
}

static int unit_at(unsigned char cell)
{
    unsigned char i;
    for (i = 0; i < UNIT_LIMIT; ++i)
        if (units[i].cell == cell) return i;
    return -1;
}

static int town_at(unsigned char cell)
{
    unsigned char i;
    for (i = 0; i < TOWN_LIMIT; ++i)
        if (towns[i].cell == cell) return i;
    return -1;
}

static void reveal_from(unsigned char cell)
{
    int center_x = cell % WIDTH, center_y = cell / WIDTH;
    int x, y, radius;
    for (y = center_y - 2; y <= center_y + 2; ++y) {
        if (y < 0 || y >= HEIGHT) continue;
        radius = 2 - (y < center_y ? center_y - y : y - center_y);
        for (x = center_x - radius; x <= center_x + radius; ++x) {
            if (x < 0 || x >= WIDTH) continue;
            sight[y * WIDTH + x] = 1;
            explored[y * WIDTH + x] = 1;
        }
    }
}

static void refresh_sight(void)
{
    unsigned char i;
    memset(sight, 0, sizeof sight);
    if (!WATERSHED_S0_FOG) {
        memset(sight, 1, sizeof sight);
        memset(explored, 1, sizeof explored);
        return;
    }
    for (i = 0; i < UNIT_LIMIT; ++i)
        if (units[i].cell != NO_CELL && units[i].side == PLAYER) reveal_from(units[i].cell);
    for (i = 0; i < TOWN_LIMIT; ++i)
        if (towns[i].cell != NO_CELL && towns[i].side == PLAYER) reveal_from(towns[i].cell);
}

static unsigned char movement(unsigned char type)
{
    return watershed_unit_types[type * 4 + 1];
}

static void reset_realm(void)
{
    unsigned char i;
    const unsigned char *placement;
    year = 1;
    outcome = 0;
    memset(explored, 0, sizeof explored);
    for (i = 0; i < UNIT_LIMIT; ++i) units[i].cell = NO_CELL;
    for (i = 0; i < TOWN_LIMIT; ++i) towns[i].cell = NO_CELL;
    memset(factions, 0, sizeof factions);
    for (i = 0; i < 2; ++i) {
        const unsigned char *capital = &watershed_s0_objectives[i * 4];
        unsigned char side = capital[0];
        capitals[side] = capital[2] * WIDTH + capital[1];
        towns[side].cell = capitals[side];
        towns[side].side = side;
        towns[side].population = 2;
        towns[side].food = 0;
        factions[side].treasury = 6;
        factions[side].study = CROPS;
    }
    for (i = 0; i < WATERSHED_S0_UNITS; ++i) {
        placement = &watershed_s0_units[i * 7];
        if (placement[5]) continue;
        units[i].type = placement[0];
        units[i].side = placement[1];
        units[i].strength = placement[2];
        units[i].cell = placement[4] * WIDTH + placement[3];
        units[i].moves = movement(units[i].type);
    }
    refresh_sight();
}

static unsigned char controlled(unsigned char side)
{
    unsigned char i, count = 0;
    for (i = 0; i < TOWN_LIMIT; ++i)
        if (towns[i].cell != NO_CELL && towns[i].side == side) ++count;
    return count;
}

static void check_outcome(void)
{
    if (towns[PLAYER].side == RIVAL) outcome = -1;
    else if (towns[RIVAL].side == PLAYER ||
             (controlled(PLAYER) >= 3 && factions[PLAYER].tech == ALL_TECH)) outcome = 1;
    else if (year > WATERSHED_S0_TURNS) outcome = -1;
}

static unsigned char travel_cost(unsigned char destination)
{
    unsigned char cost = watershed_cost[watershed_terrain[destination]];
    if (cost != WATERSHED_IMPASSABLE && (watershed_flags[destination] & WATERSHED_OVERLAY_ROAD))
        return 1;
    return cost ? cost : 1;
}

enum MoveResult { MOVED, CANNOT_ENTER, NEED_MOVES, UNIT_BLOCKED, DEFEATED };

static enum MoveResult move_unit(unsigned char index, unsigned char direction)
{
    Unit *unit = &units[index];
    unsigned char cell = adjacent(unit->cell, direction);
    unsigned char cost;
    int defender, town;
    unsigned short attack, defence;
    if (cell == NO_CELL || (cost = travel_cost(cell)) == WATERSHED_IMPASSABLE) return CANNOT_ENTER;
    if (unit->moves < cost) return NEED_MOVES;
    defender = unit_at(cell);
    town = town_at(cell);
    if (defender >= 0 && units[defender].side == unit->side) return UNIT_BLOCKED;
    if (unit->type == SCOUT && (defender >= 0 || (town >= 0 && towns[town].side != unit->side)))
        return UNIT_BLOCKED;
    unit->moves -= cost;
    if (defender >= 0) {
        const Unit *enemy = &units[defender];
        attack = watershed_unit_types[unit->type * 4 + 2] + unit->strength / 3;
        defence = watershed_unit_types[enemy->type * 4 + 3] + enemy->strength / 3 +
                  watershed_defence[watershed_terrain[cell]] / 25;
        if (factions[unit->side].tech & METAL) attack += 2;
        if (factions[enemy->side].tech & METAL) defence += 1;
        if (attack <= defence) {
            units[defender].strength = enemy->strength > 2 ? enemy->strength - 2 : 1;
            unit->cell = NO_CELL;
            check_outcome();
            return DEFEATED;
        }
        units[defender].cell = NO_CELL;
        unit->strength = unit->strength > 2 ? unit->strength - 2 : 1;
        unit->moves = 0;
    }
    unit->cell = cell;
    if (town >= 0) towns[town].side = unit->side;
    check_outcome();
    return MOVED;
}

static int found_town(unsigned char index)
{
    unsigned char i;
    Unit *unit = &units[index];
    Faction *faction = &factions[unit->side];
    if (unit->type != SCOUT || !unit->moves || faction->treasury < 4 ||
        watershed_terrain[unit->cell] == RIDGE || watershed_terrain[unit->cell] == WATER) return 0;
    for (i = 0; i < TOWN_LIMIT; ++i)
        if (towns[i].cell != NO_CELL && distance(towns[i].cell, unit->cell) < 2) return 0;
    for (i = 0; i < TOWN_LIMIT && towns[i].cell != NO_CELL; ++i) {}
    if (i == TOWN_LIMIT) return 0;
    towns[i].cell = unit->cell;
    towns[i].side = unit->side;
    towns[i].population = 1;
    towns[i].food = 0;
    faction->treasury -= 4;
    unit->cell = NO_CELL;
    check_outcome();
    return 1;
}

static int recruit(unsigned char side, unsigned char type)
{
    unsigned char i, cell = capitals[side];
    unsigned char price = type == GUARD ? 7 : 4;
    if (towns[side].side != side || unit_at(cell) >= 0 || factions[side].treasury < price) return -1;
    for (i = 0; i < UNIT_LIMIT && units[i].cell != NO_CELL; ++i) {}
    if (i == UNIT_LIMIT) return -1;
    factions[side].treasury -= price;
    units[i].cell = cell;
    units[i].side = side;
    units[i].type = type;
    units[i].strength = type == GUARD ? 10 : 8;
    units[i].moves = 0;
    return i;
}

static void income(unsigned char side)
{
    unsigned char i;
    Faction *faction = &factions[side];
    for (i = 0; i < TOWN_LIMIT; ++i) {
        Town *town = &towns[i];
        if (town->cell == NO_CELL || town->side != side) continue;
        town->food += 1 + (watershed_terrain[town->cell] == MEADOW) + ((faction->tech & CROPS) != 0);
        if (town->food >= 6) {
            town->food -= 6;
            if (town->population < 5) ++town->population;
        }
        faction->treasury += town->population;
        if (faction->tech != ALL_TECH) faction->science += town->population;
    }
    if (faction->tech != ALL_TECH && faction->science >= 9) {
        faction->science -= 9;
        faction->tech |= faction->study;
        faction->study = (faction->tech & CROPS) ? METAL : CROPS;
    }
}

static void refresh_units(unsigned char side)
{
    unsigned char i;
    for (i = 0; i < UNIT_LIMIT; ++i)
        if (units[i].cell != NO_CELL && units[i].side == side) units[i].moves = movement(units[i].type);
}

/* One flood fill per rival turn gives every guard a route to the capital.
 * Occupancy is checked when taking a step so a friendly guard can move away. */
static void plan_approach(unsigned char steps[CELLS])
{
    unsigned char queue[CELLS];
    unsigned char cell, next, head = 0, tail = 0, direction;
    memset(steps, NO_CELL, CELLS);
    cell = capitals[PLAYER];
    steps[cell] = 0;
    queue[tail++] = cell;
    while (head < tail) {
        cell = queue[head++];
        for (direction = 0; direction < 4; ++direction) {
            next = adjacent(cell, direction);
            if (next == NO_CELL || steps[next] != NO_CELL || travel_cost(next) == WATERSHED_IMPASSABLE)
                continue;
            steps[next] = steps[cell] + 1;
            queue[tail++] = next;
        }
    }
}

static unsigned char next_step(unsigned char index, const unsigned char steps[CELLS])
{
    unsigned char cell = units[index].cell;
    unsigned char next, direction, result = NO_CELL;
    unsigned char best = steps[cell];
    int occupant;
    for (direction = 0; direction < 4; ++direction) {
        next = adjacent(cell, direction);
        if (next == NO_CELL || steps[next] >= best || travel_cost(next) > units[index].moves)
            continue;
        occupant = unit_at(next);
        if (occupant >= 0 && units[occupant].side == RIVAL) continue;
        best = steps[next];
        result = direction;
    }
    return result;
}

static void rival_turn(void)
{
    unsigned char i, direction;
    unsigned char steps[CELLS];
    plan_approach(steps);
    refresh_units(RIVAL);
    for (i = 0; i < UNIT_LIMIT && !outcome; ++i) {
        Unit *unit = &units[i];
        if (unit->side != RIVAL || unit->cell == NO_CELL) continue;
        if (unit->type == SCOUT) {
            if (controlled(RIVAL) < 3 && !found_town(i)) {
                direction = (unsigned char)(year % 4);
                move_unit(i, direction);
                if (unit->cell != NO_CELL) found_town(i);
            }
        } else {
            while (unit->moves && unit->cell != NO_CELL && !outcome) {
                direction = next_step(i, steps);
                if (direction == NO_CELL || move_unit(i, direction) != MOVED) break;
            }
        }
    }
    if (!outcome && year % 3 == 0) recruit(RIVAL, GUARD);
}

static void end_turn(void)
{
    income(PLAYER);
    income(RIVAL);
    check_outcome();
    if (!outcome) rival_turn();
    if (!outcome) {
        ++year;
        refresh_units(PLAYER);
        check_outcome();
    }
    refresh_sight();
}

#ifdef RETRO_TEST_HOOKS
/* Test hooks of the Tests pane (never compiled into a real build). Each engine exposes the same three things:
 * test_endings, the table of its endings (id strings); test_ending(), the index of the ending reached or -1 while
 * the game goes on; and test_dump(), its observable state as key=value lines that script assertions read. */
#include <stdio.h>
static const char *const test_endings[] = {"conquest", "prosperity", "capital-lost", "year-limit"};
static int test_ending(void)
{
    if (!outcome) return -1;
    if (towns[PLAYER].side == RIVAL) return 2;
    if (towns[RIVAL].side == PLAYER) return 0;
    if (controlled(PLAYER) >= 3 && factions[PLAYER].tech == ALL_TECH) return 1;
    return 3;
}
static void test_dump(void)
{
    printf("year=%u\ngold=%u\ntowns=%u\ntech=%u\noutcome=%d\n", year, factions[PLAYER].treasury, (unsigned)controlled(PLAYER), (unsigned)factions[PLAYER].tech, outcome);
    {
        unsigned char i;
        printf("units=");
        for (i = 0; i < UNIT_LIMIT; ++i)
            if (units[i].cell != NO_CELL) printf("%u:%u:%u:%u;", (unsigned)i, (unsigned)units[i].side, (unsigned)units[i].cell, (unsigned)units[i].strength);
        printf("\n");
    }
}
#endif
#endif

