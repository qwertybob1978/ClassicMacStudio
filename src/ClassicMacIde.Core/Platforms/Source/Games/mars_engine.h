
#ifndef CMS_MARS_ENGINE_H
#define CMS_MARS_ENGINE_H

#include <stdlib.h>
#include <string.h>
#include "mars_edition.h"
#include "mars_data.h"
#if defined(MARS_EDITION_IIE) && defined(RETRO_A2_LCX)
#pragma rodata-name(push, "LCX")
#endif
#include "mars_maps.h"
#if defined(MARS_EDITION_IIE) && defined(RETRO_A2_LCX)
#pragma rodata-name(pop)
#endif
#include "mars_flow.h"

#define MARS_NONE 255
#define MARS_GROUP_BYTES ((MARS_CAP + 7) / 8)

enum { MARS_IDLE, MARS_MOVE, MARS_ATTACK, MARS_WORK };
enum { MARS_EVENT_NONE, MARS_EVENT_HARVEST, MARS_EVENT_COMPLETE, MARS_EVENT_READY, MARS_EVENT_PLACED,
       MARS_EVENT_SHOT, MARS_EVENT_EXPLOSION, MARS_EVENT_ALARM };

typedef struct MarsActor {
    unsigned short x, y, hp, dest;
    unsigned char type, team, order, target, step, phase, reload, load, wait;
} MarsActor;
typedef struct MarsProduction {
    unsigned short left;
    unsigned char type, x, y;
} MarsProduction;
typedef struct MarsSide {
    unsigned short credits, mined;
    unsigned char owned[TECH_COUNT];
    short power;
    unsigned char upgrade;
    MarsProduction queue;
} MarsSide;

static MarsActor mars_actors[MARS_CAP];
static MarsSide mars_sides[2];
static unsigned short mars_ore[16];
static unsigned char mars_fog[2][(MARS_CELLS + 7) / 8];
static unsigned char mars_selection[MARS_GROUP_BYTES], mars_groups[4][MARS_GROUP_BYTES];
static const MarsMap *mars_map;
static const MarsEconomy *mars_econ;
static const MarsAi *mars_enemy;
static unsigned short mars_ticks, mars_due, mars_enemy_goal;
static unsigned char mars_mission, mars_decision, mars_wave, mars_plan, mars_call, mars_heads[2], mars_event;
static signed char mars_end;
static unsigned short mars_rng;

static unsigned char mars_x(const MarsActor *a) { return (unsigned char)(a->x >> 3); }
static unsigned char mars_y(const MarsActor *a) { return (unsigned char)(a->y >> 3); }
static unsigned int mars_actor_cell(const MarsActor *a) { return mars_cell(mars_x(a), mars_y(a)); }

static unsigned char mars_distance(unsigned int a, unsigned int b)
{
    return (unsigned char)(abs((int)mars_cell_x(a) - mars_cell_x(b)) + abs((int)mars_cell_y(a) - mars_cell_y(b)));
}

static void mars_reveal(const MarsActor *a)
{
    int x, y, left = mars_x(a), top = mars_y(a);
    int radius = a->type == MARS_CURSOR || a->type == MARS_SPECULA ? 6 : 4;
    for (y = top - radius; y <= top + radius; ++y)
        if (y >= 0 && y < mars_size)
            for (x = left - radius; x <= left + radius; ++x)
                if (x >= 0 && x < mars_size && abs(left - x) + abs(top - y) <= radius)
                    mars_set_bit(mars_fog[a->team], mars_cell((unsigned char)x, (unsigned char)y));
}

static int mars_fit(unsigned char type, unsigned char x, unsigned char y, unsigned char build)
{
    unsigned char dx, dy;
    unsigned int cell;
    const MarsStat *st = &mars_stats[type];
    if (x + st->w > mars_size || y + st->h > mars_size) return 0;
    for (dy = 0; dy < st->h; ++dy)
        for (dx = 0; dx < st->w; ++dx) {
            cell = mars_cell(x + dx, y + dy);
            if (mars_occ[cell] || !mars_ground(cell) || (build && (mars_tile(cell) < 3 || mars_tile(cell) == 4 || mars_tile(cell) == 7))) return 0;
        }
    return 1;
}

static void mars_occupy(unsigned char index, unsigned char marker)
{
    MarsActor *actor = &mars_actors[index];
    const MarsStat *st = &mars_stats[actor->type];
    unsigned char dx, dy, x = mars_x(actor), y = mars_y(actor);
    if (!st->structure) {
        if (marker) mars_occ[mars_cell(x, y)] = marker;
        else if ((mars_occ[mars_cell(x, y)] & 127) == index + 1) mars_occ[mars_cell(x, y)] = 0;
        return;
    }
    for (dy = 0; dy < st->h; ++dy)
        for (dx = 0; dx < st->w; ++dx)
            mars_occ[mars_cell(x + dx, y + dy)] = marker;
}

static unsigned char mars_spawn(unsigned char type, unsigned char side, unsigned char x, unsigned char y)
{
    unsigned char i;
    MarsActor *actor;
    const MarsStat *st = &mars_stats[type];
    if (!mars_fit(type, x, y, 0)) return MARS_NONE;
    for (i = 0; i < MARS_CAP; ++i) if (!mars_actors[i].hp) break;
    if (i == MARS_CAP) return MARS_NONE;
    actor = &mars_actors[i];
    memset(actor, 0, sizeof(*actor));
    actor->type = type; actor->team = side; actor->x = (unsigned short)(x << 3); actor->y = (unsigned short)(y << 3);
    actor->hp = st->hp; actor->target = MARS_NONE; actor->step = MARS_NONE; actor->dest = MARS_NO_CELL;
    actor->order = type == MARS_FOSSOR || type == MARS_DRILL_RIG ? MARS_WORK : MARS_IDLE;
    ++mars_sides[side].owned[type];
    mars_sides[side].power += st->power;
    if (type == MARS_CASTRUM) mars_heads[side] = i;
    mars_occupy(i, (unsigned char)(i + 1 + (st->structure ? 128 : 0)));
    mars_reveal(actor);
    return i;
}

static void mars_destroy(unsigned char i)
{
    MarsActor *actor = &mars_actors[i];
    unsigned char g;
    mars_occupy(i, 0);
    actor->hp = 0;
    --mars_sides[actor->team].owned[actor->type];
    mars_sides[actor->team].power -= mars_stats[actor->type].power;
    mars_selection[i >> 3] &= (unsigned char)~(1U << (i & 7));
    for (g = 0; g < 4; ++g) mars_groups[g][i >> 3] &= (unsigned char)~(1U << (i & 7));
    mars_event = MARS_EVENT_EXPLOSION;
}

static unsigned char mars_have(const MarsSide *side, unsigned char id)
{
    return id == MARS_NONE || side->owned[id] != 0;
}

static unsigned char mars_available(unsigned char team, unsigned char type)
{
    const MarsSide *s = &mars_sides[team];
    if (type >= TECH_COUNT || type == MARS_CASTRUM || !(tech_avail[type] & (1U << mars_mission))) return 0;
    if (!team && (type == MARS_DRILL_RIG || type == MARS_RAIDER)) return 0;
    return mars_have(s, tech_requires[type][0]) && mars_have(s, tech_requires[type][1]) &&
        (tech_any[type][0] == MARS_NONE || s->owned[tech_any[type][0]] ||
            (tech_any[type][1] != MARS_NONE && s->owned[tech_any[type][1]])) &&
        mars_have(s, tech_producer[type]);
}

static unsigned char mars_adjacent(unsigned char team, unsigned char type, unsigned char x, unsigned char y)
{
    unsigned char i;
    const MarsStat *st = &mars_stats[type];
    for (i = 0; i < MARS_CAP; ++i) {
        const MarsActor *actor = &mars_actors[i];
        const MarsStat *existing = &mars_stats[actor->type];
        if (!actor->hp || actor->team != team || !existing->structure) continue;
        if ((int)mars_x(actor) + existing->w >= x && (int)x + st->w >= mars_x(actor) &&
            (int)mars_y(actor) + existing->h >= y && (int)y + st->h >= mars_y(actor)) return 1;
    }
    return 0;
}

static unsigned char mars_produce(unsigned char team, unsigned char type, unsigned char x, unsigned char y)
{
    MarsSide *side = &mars_sides[team];
    const MarsStat *s;
    if (side->queue.type != MARS_NONE || !mars_available(team, type)) return 0;
    s = &mars_stats[type];
    if (side->credits < s->cost) return 0;
    if (s->structure && (!mars_fit(type, x, y, 1) || !mars_adjacent(team, type, x, y))) return 0;
    side->credits -= s->cost;
    side->queue.type = type; side->queue.left = s->time; side->queue.x = x; side->queue.y = y;
    if (!team) mars_event = MARS_EVENT_PLACED;
    return 1;
}

static unsigned char mars_near_spawn(unsigned char team, unsigned char type, unsigned char producer)
{
    unsigned char i, x, y, id;
    int dx, dy, ax, ay;
    for (i = 0; i < MARS_CAP; ++i) {
        const MarsActor *a = &mars_actors[i];
        if (!a->hp || a->team != team || a->type != producer) continue;
        for (dy = -1; dy <= 3; ++dy)
            for (dx = -1; dx <= 3; ++dx) {
                ax = mars_x(a) + dx; ay = mars_y(a) + dy;
                if (ax < 0 || ay < 0 || ax >= mars_size || ay >= mars_size) continue;
                x = (unsigned char)ax; y = (unsigned char)ay;
                id = mars_spawn(type, team, x, y);
                if (id != MARS_NONE) return id;
            }
    }
    return MARS_NONE;
}

static void mars_build_tick(unsigned char team)
{
    MarsSide *side = &mars_sides[team];
    MarsProduction *q = &side->queue;
    unsigned char id, is_structure;
    if (q->type == MARS_NONE) return;
    if (q->left && (side->power >= 0 || !(mars_ticks & 1))) --q->left;
    if (q->left) return;
    is_structure = mars_stats[q->type].structure;
    id = is_structure ? mars_spawn(q->type, team, q->x, q->y) : mars_near_spawn(team, q->type, tech_producer[q->type]);
    if (id == MARS_NONE && is_structure) {
        side->credits += mars_stats[q->type].cost;
        q->type = MARS_NONE;
    } else if (id != MARS_NONE) {
        if (mars_flow_goal != MARS_NO_CELL && is_structure) mars_flow_start(mars_flow_goal);
        q->type = MARS_NONE;
        /* A finished Fornax sends out its first Fossor for free, so the harvest can start at once. */
        if (is_structure && q->type == MARS_FORNAX) mars_near_spawn(team, MARS_FOSSOR, MARS_FORNAX);
        if (!team) mars_event = is_structure ? MARS_EVENT_COMPLETE : MARS_EVENT_READY;
    }
}

static unsigned char mars_closest(const MarsActor *a, unsigned char type, unsigned char team)
{
    unsigned char i, best = MARS_NONE, distance = 255, d;
    for (i = 0; i < MARS_CAP; ++i) {
        const MarsActor *other = &mars_actors[i];
        if (!other->hp || other->team != team || (type != MARS_NONE && other->type != type)) continue;
        d = mars_distance(mars_actor_cell(a), mars_actor_cell(other));
        if (d < distance) { best = i; distance = d; }
    }
    return best;
}

static unsigned char mars_find_ore(const MarsActor *a)
{
    unsigned char i, best = MARS_NONE, distance = 255, d;
    for (i = 0; i < mars_map->ores; ++i) {
        unsigned int cell = mars_cell(mars_map->ore[i].x, mars_map->ore[i].y);
        if (!mars_ore[i] || !mars_bit(mars_fog[a->team], cell)) continue;
        d = mars_distance(mars_actor_cell(a), cell);
        if (d < distance) { best = i; distance = d; }
    }
    return best;
}

static void mars_harvest(MarsActor *a)
{
    unsigned char i, deposit;
    unsigned short amount;
    if (a->load) {
        i = mars_closest(a, MARS_FORNAX, a->team);
        if (i == MARS_NONE) return;
        a->dest = mars_actor_cell(&mars_actors[i]);
        if (mars_distance(a->dest, mars_actor_cell(a)) > 2) { a->wait = 0; return; }
        a->dest = MARS_NO_CELL;
        if (++a->wait < mars_econ->unload) return;
        amount = mars_sides[a->team].credits + a->load;
        mars_sides[a->team].credits = amount > 30000U ? 30000U : amount;
        amount = mars_sides[a->team].mined + a->load;
        mars_sides[a->team].mined = amount > 30000U ? 30000U : amount;
        a->load = a->wait = 0;
        if (!a->team) mars_event = MARS_EVENT_HARVEST;
        return;
    }

    deposit = a->target;
    if (deposit >= mars_map->ores || !mars_ore[deposit]) deposit = mars_find_ore(a);
    if (deposit == MARS_NONE) return;
    a->target = deposit;
    a->dest = mars_cell(mars_map->ore[deposit].x, mars_map->ore[deposit].y);
    if (mars_distance(a->dest, mars_actor_cell(a)) > 1) { a->wait = 0; return; }
    a->dest = MARS_NO_CELL;
    if (++a->wait < mars_econ->harvest) return;
    amount = mars_ore[deposit] < mars_econ->load ? mars_ore[deposit] : mars_econ->load;
    mars_ore[deposit] -= amount;
    a->load = (unsigned char)amount; a->wait = 0;
}

static void mars_fire(MarsActor *a)
{
    MarsActor *target;
    const MarsStat *stat = &mars_stats[a->type];
    unsigned short damage;
    if (a->target == MARS_NONE || a->reload || !stat->damage || !mars_actors[a->target].hp) return;
    target = &mars_actors[a->target];
    if (mars_distance(mars_actor_cell(a), mars_actor_cell(target)) > stat->range) return;
    if (target->team == a->team) return;
    damage = stat->damage;
    if (mars_sides[a->team].upgrade) damage += damage / 4;
    if (target->hp <= damage) mars_destroy(a->target);
    else {
        target->hp -= damage;
        if (!target->team && target->type == MARS_CASTRUM && !(mars_ticks & 7)) mars_event = MARS_EVENT_ALARM;
        else if (mars_event == MARS_EVENT_NONE) mars_event = MARS_EVENT_SHOT;
    }
    a->reload = mars_sides[a->team].power < 0 ? 20 : 10;
}

static unsigned int mars_step_towards(const MarsActor *a, unsigned int goal, unsigned char flow)
{
    unsigned int here = mars_actor_cell(a), next, cell;
    unsigned char d, best = 255, cost;
    if (here == goal) return MARS_NO_CELL;
    if (flow && goal == mars_flow_goal) {
        next = mars_flow_next(here);
        if (next != MARS_NO_CELL && !mars_occ[next]) return next;
    }
    next = MARS_NO_CELL;
    for (d = 0; d < 4; ++d) {
        cell = mars_neighbor(here, (unsigned char)((d + (mars_rng & 3)) & 3));
        if (cell == MARS_NO_CELL || !mars_ground(cell) || mars_occ[cell]) continue;
        cost = mars_distance(cell, goal);
        if (cost < best) { best = cost; next = cell; }
    }
    return best < mars_distance(here, goal) || a->order != MARS_IDLE ? next : MARS_NO_CELL;
}

static void mars_move(unsigned char i)
{
    MarsActor *a = &mars_actors[i];
    const MarsStat *st = &mars_stats[a->type];
    unsigned int here = mars_actor_cell(a), next;
    unsigned short target_x, target_y;
    unsigned char amount;
    if (!st->speed || a->dest == MARS_NO_CELL) return;
    if (a->order == MARS_ATTACK && a->target != MARS_NONE && mars_actors[a->target].hp &&
        mars_distance(here, mars_actor_cell(&mars_actors[a->target])) <= st->range) return;
    if ((a->x & 7) == 0 && (a->y & 7) == 0) {
        next = mars_step_towards(a, a->dest, 1);
        if (next == MARS_NO_CELL || mars_occ[next]) return;
        a->step = (unsigned char)(next < here ? (here - next == 1 ? 3 : 0) : (next - here == 1 ? 1 : 2));
    } else if (a->step == MARS_NONE) return;
    a->phase += st->speed;
    amount = a->phase / 10; a->phase %= 10;
    if (!amount) return;
    target_x = a->x; target_y = a->y;
    if (a->step == 0) { if ((a->y & 7) && amount > (a->y & 7)) amount = (unsigned char)(a->y & 7); target_y -= amount; }
    if (a->step == 1) { if ((a->x & 7) && amount > 8 - (a->x & 7)) amount = (unsigned char)(8 - (a->x & 7)); target_x += amount; }
    if (a->step == 2) { if ((a->y & 7) && amount > 8 - (a->y & 7)) amount = (unsigned char)(8 - (a->y & 7)); target_y += amount; }
    if (a->step == 3) { if ((a->x & 7) && amount > (a->x & 7)) amount = (unsigned char)(a->x & 7); target_x -= amount; }
    next = mars_cell((unsigned char)(target_x >> 3), (unsigned char)(target_y >> 3));
    if (next != here && mars_occ[next]) return;
    mars_occupy(i, 0);
    a->x = target_x; a->y = target_y;
    mars_occupy(i, i + 1);
    if (next != here) mars_reveal(a);
}

static void mars_select(unsigned char x0, unsigned char y0, unsigned char x1, unsigned char y1, unsigned char fleet)
{
    unsigned char i;
    memset(mars_selection, 0, sizeof(mars_selection));
    for (i = 0; i < MARS_CAP; ++i) {
        const MarsActor *a = &mars_actors[i];
        if (!a->hp || a->team != 0) continue;
        if (fleet ? mars_stats[a->type].speed && mars_stats[a->type].damage :
            mars_x(a) + mars_stats[a->type].w > x0 && mars_x(a) <= x1 &&
            mars_y(a) + mars_stats[a->type].h > y0 && mars_y(a) <= y1)
            mars_set_bit(mars_selection, i);
    }
}

static void mars_order(unsigned char action, unsigned int cell)
{
    unsigned char i, target = mars_occ[cell] & 127;
    if (target) --target; else target = MARS_NONE;
    if (action == MARS_ATTACK || action == MARS_MOVE) mars_flow_start(cell);
    for (i = 0; i < MARS_CAP; ++i) {
        MarsActor *a = &mars_actors[i];
        if (!a->hp || a->team || !mars_bit(mars_selection, i)) continue;
        if (action == MARS_WORK && a->type != MARS_FOSSOR && a->type != MARS_DRILL_RIG) continue;
        a->order = action;
        a->dest = action == MARS_MOVE || action == MARS_ATTACK ? cell : MARS_NO_CELL;
        a->target = action == MARS_ATTACK && target != MARS_NONE && mars_actors[target].team ? target : MARS_NONE;
    }
}

#include "mars_ai.h"

static void mars_tick(void)
{
    unsigned char i, n, target;
    MarsActor *a;
    ++mars_ticks;
    mars_event = MARS_EVENT_NONE;
    mars_rng = (unsigned short)(mars_rng * 25173UL + 13849UL);
    mars_flow_tick();
    mars_build_tick(0); mars_build_tick(1);
    mars_ai_tick();

    for (n = 0; n < MARS_SLICE; ++n) {
        if (mars_decision == MARS_CAP) mars_decision = 0;
        a = &mars_actors[mars_decision++];
        if (!a->hp || a->order == MARS_WORK || !mars_stats[a->type].damage) continue;
        if (a->target == MARS_NONE || !mars_actors[a->target].hp || mars_actors[a->target].team == a->team ||
            mars_distance(mars_actor_cell(a), mars_actor_cell(&mars_actors[a->target])) > mars_stats[a->type].range) {
            target = mars_closest(a, MARS_NONE, (unsigned char)(1 - a->team));
            if (target != MARS_NONE && mars_distance(mars_actor_cell(a), mars_actor_cell(&mars_actors[target])) <= mars_stats[a->type].range)
                a->target = target;
            else if (!a->team && a->order == MARS_ATTACK && target != MARS_NONE &&
                     mars_bit(mars_fog[0], mars_actor_cell(&mars_actors[target])) &&
                     mars_distance(mars_actor_cell(a), a->dest) <= 2) {
                a->target = target;
                a->dest = mars_actor_cell(&mars_actors[target]);
            }
        }
    }
    for (i = 0; i < MARS_CAP; ++i) {
        a = &mars_actors[i];
        if (!a->hp) continue;
        if (a->reload) --a->reload;
        if (a->order == MARS_WORK) mars_harvest(a);
        else mars_fire(a);
        if (a->hp) mars_move(i);
    }

#if !MARS_COMPACT
    if (mars_econ->repair && (mars_ticks % 10 == 0)) {
        for (i = 0; i < 2; ++i)
            if (mars_sides[i].owned[MARS_COLLEGIUM] && mars_sides[i].power >= 0) {
                a = &mars_actors[mars_heads[i]];
                if (a->hp && a->hp < mars_stats[a->type].hp) {
                    a->hp += mars_econ->repair;
                    if (a->hp > mars_stats[a->type].hp) a->hp = mars_stats[a->type].hp;
                }
            }
    }
#endif
    if (!mars_actors[mars_heads[0]].hp) mars_end = (signed char)(1 + 2 * mars_mission);
    else if (!mars_mission && mars_sides[0].mined >= mars_econ->goal && !mars_sides[1].owned[MARS_CASTRUM]) mars_end = 0;
    else if (mars_mission) {
        for (i = 0; i < TECH_COUNT; ++i) if (mars_stats[i].structure && mars_sides[1].owned[i]) return;
        mars_end = 2;
    }
}

/* Use shifts where the map width is a power of two. The 48-tile desktop editions retain packed rows. */
static void mars_reset(unsigned char mission, unsigned char test)
{
    const MarsSpawn *spawn;
    unsigned char i;
    unsigned int cells;
    mars_mission = mission;
    mars_map = &mars_maps[mission];
    mars_econ = &mars_economy[mission];
    mars_enemy = &mars_ai[mission];
#ifdef RETRO_TEST_HOOKS
    if (test) { mars_map = &mars_maps[2]; mars_econ = &mars_economy[2]; mars_enemy = &mars_ai[2]; }
#else
    (void)test;
#endif
    mars_size = mars_map->size;
    mars_shift = mars_size == 16 ? 4 : mars_size == 32 ? 5 : mars_size == 64 ? 6 : 0;
    mars_terrain_data = mars_map->terrain;
#if defined(MARS_EDITION_ULTIMATE) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
    mars_reu_map(0);
#endif
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
    mars_aux_page = 0;
#endif
    memset(mars_actors, 0, sizeof(mars_actors));
    memset(mars_sides, 0, sizeof(mars_sides));
    memset(mars_occ, 0, sizeof(mars_occ));
    memset(mars_fog, 0, sizeof(mars_fog));
    memset(mars_groups, 0, sizeof(mars_groups));
    memset(mars_selection, 0, sizeof(mars_selection));
    memset(mars_flow_seen, 0, sizeof(mars_flow_seen));
    for (i = 0; i < mars_map->ores; ++i) mars_ore[i] = mars_map->ore[i].amount;
    mars_sides[0].credits = mars_econ->start; mars_sides[1].credits = mars_enemy->start;
    mars_sides[0].queue.type = mars_sides[1].queue.type = MARS_NONE;
    mars_heads[0] = mars_heads[1] = 0;
    for (i = 0; i < mars_map->spawns; ++i) {
        spawn = &mars_map->spawn[i];
        mars_spawn(spawn->type, spawn->team, spawn->x, spawn->y);
    }
    cells = (unsigned int)mars_size * mars_size;
    mars_enemy_goal = cells / 2 + mars_size / 2;
    mars_ticks = mars_head = mars_count = 0;
    mars_flow_goal = MARS_NO_CELL; mars_overflow = 0;
    mars_due = mars_enemy->first; mars_rng = 12345;
    mars_wave = mars_plan = mars_call = mars_decision = 0;
    mars_event = MARS_EVENT_NONE; mars_end = -1;
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win1", "lose1", "win2", "lose2", "quit" };
static unsigned char test_probe;
static int test_ending(void) { return mars_end; }
static int test_path_distances(void)
{
    unsigned char distance[256], direction;
    unsigned int pending[256], cell, adjacent, first = 0, last = 1, i;
    unsigned int goal = mars_cell(8, 8);
    memset(distance, 255, sizeof(distance));
    distance[goal] = 0;
    pending[0] = goal;
    while (first < last) {
        cell = pending[first++];
        for (direction = 0; direction < 4; ++direction) {
            adjacent = mars_neighbor(cell, direction);
            if (adjacent == MARS_NO_CELL || distance[adjacent] != 255 ||
                !mars_ground(adjacent) || (mars_occ[adjacent] & 128)) continue;
            distance[adjacent] = distance[cell] + 1;
            pending[last++] = adjacent;
        }
    }
    mars_flow_start(goal);
    for (i = 0; i < 32; ++i) mars_flow_tick();
    for (i = 0; i < 256; ++i) {
        if (i == goal) continue;
        adjacent = mars_flow_next(i);
        if (distance[i] == 255 ? adjacent != MARS_NO_CELL :
            adjacent == MARS_NO_CELL || distance[adjacent] != distance[i] - 1) return 0;
    }
    return 1;
}
static void test_dump(void)
{
    unsigned int cell, elapsed, initial;
    unsigned char was_hidden;
    printf("mission=%u\nticks=%u\nferrite=%u\ncredits=%u\nwaves=%u\nhq=%u\n",
        (unsigned int)mars_mission + 1, (unsigned int)mars_ticks, (unsigned int)mars_sides[0].mined,
        (unsigned int)mars_sides[0].credits, (unsigned int)mars_wave, (unsigned int)mars_actors[mars_heads[0]].hp);
    if (!test_probe) return;
    mars_reset(0, 1);
    printf("path_distances=%d\n", test_path_distances());
    cell = mars_cell(14, 14);
    was_hidden = mars_bit(mars_fog[0], cell) == 0;
    mars_spawn(MARS_LEGIONARY, 0, 14, 14);
    printf("fog_reveal=%d\n", was_hidden && mars_bit(mars_fog[0], cell) != 0);
    mars_reset(0, 1);
    while (!mars_wave && mars_ticks < 120) mars_tick();
    printf("first_wave_tick=%u\n", mars_ticks);
    mars_reset(0, 1);
    initial = mars_sides[0].credits;
    for (elapsed = 0; !mars_sides[0].mined && elapsed < 180; ++elapsed) mars_tick();
    printf("first_cargo=%u\nharvest_credits=%u\n", mars_sides[0].mined, mars_sides[0].credits - initial);
}
#endif
#endif
