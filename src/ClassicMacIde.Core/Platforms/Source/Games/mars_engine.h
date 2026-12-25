
#ifndef CMS_MARS_ENGINE_H
#define CMS_MARS_ENGINE_H

#include <stdlib.h>
#include <string.h>
#include "mars_edition.h"
#include "mars_data.h"
#include "mars_maps.h"
#include "mars_flow.h"

#define MARS_NONE 255
#define MARS_GROUP_BYTES ((MARS_CAP + 7) / 8)
#define MARS_STEP 80
#define MARS_QUIT (2 * MARS_MISSIONS)
#if MARS_COMPACT || defined(MARS_EDITION_ULTIMATE)
#define MARS_PATH_BYTES 4
#else
#define MARS_PATH_BYTES 12
#endif
#define MARS_PATH_STEPS (MARS_PATH_BYTES * 4)
#define MARS_ROUTE 1 /* A straight line was blocked: follow searched routes until the destination changes. */
#define MARS_SEEK 2  /* Waiting for the path search. */

enum { MARS_IDLE, MARS_MOVE, MARS_ATTACK, MARS_WORK };
enum { MARS_EVENT_NONE, MARS_EVENT_HARVEST, MARS_EVENT_COMPLETE, MARS_EVENT_READY, MARS_EVENT_PLACED,
       MARS_EVENT_SHOT, MARS_EVENT_EXPLOSION, MARS_EVENT_ALARM };

/* A unit stands on exactly one cell and hops to the next when its movement phase is full, so two units can never be
 * caught half way into each other's cells. dest is where it walks now, goal where its attack order leads. */
typedef struct MarsActor {
    unsigned short hp, dest, goal;
    unsigned char x, y, type, team, order, target, phase, reload, load, wait, blocked, flags, length, at;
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

#if defined(MARS_EDITION_IIE) && defined(__CC65__)
/* The space below the Hi-Res page holds the tables that every new battle clears itself. */
#pragma bss-name(push, "LOWBSS")
#endif
static MarsActor mars_actors[MARS_CAP];
static unsigned char mars_paths[MARS_CAP][MARS_PATH_BYTES];
static MarsSide mars_sides[2];
static unsigned short mars_ore[16];
#if defined(MARS_EDITION_C128) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
#define mars_fog ((unsigned char (*)[(MARS_CELLS + 7) / 8])0x1B00u)
#define MARS_FOG_BYTES (2 * ((MARS_CELLS + 7) / 8))
#else
static unsigned char mars_fog[2][(MARS_CELLS + 7) / 8];
#define MARS_FOG_BYTES sizeof(mars_fog)
#endif
static unsigned char mars_selection[MARS_GROUP_BYTES], mars_groups[4][MARS_GROUP_BYTES];
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
#pragma bss-name(pop)
#endif
static const MarsMap *mars_map;
static const MarsEconomy *mars_econ;
static const MarsAi *mars_enemy;
static unsigned short mars_ticks, mars_due, mars_enemy_goal, mars_threat, mars_goal_value;
static unsigned char mars_mission, mars_objective, mars_decision, mars_wave, mars_call, mars_heads[2], mars_event;
static unsigned char mars_seeker, mars_searching;
static signed char mars_end;
static unsigned short mars_rng;

static unsigned char mars_x(const MarsActor *a) { return a->x; }
static unsigned char mars_y(const MarsActor *a) { return a->y; }
static unsigned int mars_actor_cell(const MarsActor *a) { return mars_cell(a->x, a->y); }

static unsigned char mars_distance(unsigned int a, unsigned int b)
{
    return (unsigned char)(abs((int)mars_cell_x(a) - mars_cell_x(b)) + abs((int)mars_cell_y(a) - mars_cell_y(b)));
}

/* Steps from a cell to the nearest cell of a unit or building. */
static unsigned char mars_gap(unsigned int cell, unsigned char index)
{
    const MarsActor *o = &mars_actors[index];
    const MarsStat *st = &mars_stats[o->type];
    unsigned char x = mars_cell_x(cell), y = mars_cell_y(cell), dx = 0, dy = 0;
    if (x < o->x) dx = (unsigned char)(o->x - x);
    else if (x >= o->x + st->w) dx = (unsigned char)(x - o->x - st->w + 1);
    if (y < o->y) dy = (unsigned char)(o->y - y);
    else if (y >= o->y + st->h) dy = (unsigned char)(y - o->y - st->h + 1);
    return (unsigned char)(dx + dy);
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
    for (dy = 0; dy < st->h; ++dy)
        for (dx = 0; dx < st->w; ++dx)
            mars_occ[mars_cell(x + dx, y + dy)] = marker;
}

/* Sets where a unit walks. A small change (a target that moved a step) keeps the route it already has. */
static void mars_go(MarsActor *a, unsigned int cell)
{
    if (a->dest == cell) return;
    if (a->dest == MARS_NO_CELL || cell == MARS_NO_CELL || mars_distance(a->dest, cell) > 2) {
        a->flags = 0;
        a->length = 0;
    }
    a->dest = cell;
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
    actor->type = type; actor->team = side; actor->x = x; actor->y = y;
    actor->hp = st->hp; actor->target = MARS_NONE; actor->dest = actor->goal = MARS_NO_CELL;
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
    unsigned char id, type, is_structure;
    type = q->type;
    if (type == MARS_NONE) return;
    if (q->left && (side->power >= 0 || !(mars_ticks & 1))) --q->left;
    if (q->left) return;
    is_structure = mars_stats[type].structure;
    id = is_structure ? mars_spawn(type, team, q->x, q->y) : mars_near_spawn(team, type, tech_producer[type]);
    if (id == MARS_NONE && is_structure) {
        side->credits += mars_stats[type].cost;
        q->type = MARS_NONE;
    } else if (id != MARS_NONE) {
        q->type = MARS_NONE;
        /* A finished Fornax sends out its first Fossor for free, so the harvest can start at once. */
        if (type == MARS_FORNAX) mars_near_spawn(team, MARS_FOSSOR, MARS_FORNAX);
        if (!team) mars_event = is_structure ? MARS_EVENT_COMPLETE : MARS_EVENT_READY;
    }
}

static unsigned char mars_closest(const MarsActor *a, unsigned char type, unsigned char team)
{
    unsigned char i, best = MARS_NONE, distance = 255, d;
    unsigned int here = mars_actor_cell(a);
    for (i = 0; i < MARS_CAP; ++i) {
        const MarsActor *other = &mars_actors[i];
        if (!other->hp || other->team != team || (type != MARS_NONE && other->type != type)) continue;
        d = mars_gap(here, i);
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
    unsigned int cell;
    if (a->load) {
        i = mars_closest(a, MARS_FORNAX, a->team);
        if (i == MARS_NONE) return;
        if (mars_gap(mars_actor_cell(a), i) > 2) {
            mars_go(a, mars_actor_cell(&mars_actors[i]));
            a->wait = 0;
            return;
        }
        a->dest = MARS_NO_CELL; a->flags = a->length = 0;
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
    if (deposit == MARS_NONE) { a->dest = MARS_NO_CELL; return; }
    a->target = deposit;
    cell = mars_cell(mars_map->ore[deposit].x, mars_map->ore[deposit].y);
    if (mars_distance(cell, mars_actor_cell(a)) > 2) {
        mars_go(a, cell);
        a->wait = 0;
        return;
    }
    a->dest = MARS_NO_CELL; a->flags = a->length = 0;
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
    if (mars_gap(mars_actor_cell(a), a->target) > stat->range) return;
    if (target->team == a->team) return;
    if (target->team) mars_threat = mars_actor_cell(a);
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

/* The neighbour one step closer in a straight line, ignoring other units; none when rock or a building is in the way. */
static unsigned int mars_straight(unsigned int here, unsigned int goal)
{
    unsigned int next, cell;
    unsigned char d, best = mars_distance(here, goal), cost;
    next = MARS_NO_CELL;
    for (d = 0; d < 4; ++d) {
        cell = mars_neighbor(here, d);
        if (cell == MARS_NO_CELL) continue;
        cost = mars_distance(cell, goal);
        if (cost > best || (cost == best && next != MARS_NO_CELL)) continue;
        if (cost == mars_distance(here, goal) || !mars_open(cell)) continue;
        /* Of two equally short steps take a free one. */
        if (cost == best && next != MARS_NO_CELL && mars_occ[cell]) continue;
        best = cost; next = cell;
    }
    return next;
}

static unsigned int mars_next_step(unsigned char i)
{
    const MarsActor *a = &mars_actors[i];
    if (a->dest == MARS_NO_CELL) return MARS_NO_CELL;
    if (a->at < a->length)
        return mars_neighbor(mars_actor_cell(a), (unsigned char)((mars_paths[i][a->at >> 2] >> ((a->at & 3) << 1)) & 3));
    return (a->flags & MARS_ROUTE) ? MARS_NO_CELL : mars_straight(mars_actor_cell(a), a->dest);
}

static void mars_arrive(MarsActor *a)
{
    a->dest = MARS_NO_CELL;
    a->flags = a->length = a->blocked = 0;
    if (a->order == MARS_MOVE) a->order = MARS_IDLE;
}

static void mars_place_unit(unsigned char i, unsigned int cell)
{
    MarsActor *a = &mars_actors[i];
    a->x = mars_cell_x(cell); a->y = mars_cell_y(cell);
    mars_occ[cell] = (unsigned char)(i + 1);
    mars_reveal(a);
}

static void mars_move(unsigned char i)
{
    MarsActor *a = &mars_actors[i], *other;
    const MarsStat *st = &mars_stats[a->type];
    unsigned int here, next;
    unsigned char j, gap;
    if (!st->speed || a->dest == MARS_NO_CELL) return;
    if (a->order == MARS_ATTACK && a->target != MARS_NONE && mars_actors[a->target].hp &&
        mars_gap(mars_actor_cell(a), a->target) <= st->range) return;
    here = mars_actor_cell(a);
    gap = (mars_occ[a->dest] & 128) ? mars_gap(here, (unsigned char)((mars_occ[a->dest] & 127) - 1)) :
        mars_distance(here, a->dest);
    /* Arrived: on the spot, or beside it when something else stands there. */
    if (a->order != MARS_WORK && (!gap || (gap == 1 && mars_occ[a->dest]))) { mars_arrive(a); return; }
    if (a->phase < MARS_STEP) {
        a->phase += st->speed;
        if (a->phase < MARS_STEP) return;
    }
    if (a->flags & MARS_SEEK) return;
    next = mars_next_step(i);
    if (next == MARS_NO_CELL || !mars_open(next)) {
        a->flags |= MARS_ROUTE | MARS_SEEK;
        a->length = 0;
        return;
    }
    if (mars_occ[next]) {
        j = (unsigned char)(mars_occ[next] - 1);
        other = &mars_actors[j];
        if (other->team == a->team && other->dest == MARS_NO_CELL && other->order != MARS_WORK &&
            a->order != MARS_WORK && gap <= 4) { mars_arrive(a); return; }
        if (a->blocked < 255) ++a->blocked;
        /* Swap places with a friend that is idle or wants to come this way. One that walks the same way is followed,
         * and only something that stays put for a long time is squeezed past. */
        /* A harvester that is loading or unloading is left alone, or it would start again. */
        if (other->order == MARS_WORK && other->dest == MARS_NO_CELL && other->wait && a->blocked < 200) return;
        if (other->team == a->team && other->dest == MARS_NO_CELL) other->length = 0;
        else if (other->team == a->team && mars_next_step(j) == here) { if (other->at < other->length) ++other->at; }
        else if (a->blocked >= 40) other->length = 0;
        else return;
        mars_place_unit(j, here);
        other->blocked = other->phase = 0;
    } else mars_occ[here] = 0;
    mars_place_unit(i, next);
    if (a->at < a->length) ++a->at;
    a->phase -= MARS_STEP;
    a->blocked = 0;
}

/* A unit that no route leads for gives its order up instead of asking for ever. */
static void mars_give_up(MarsActor *a)
{
    if (a->order == MARS_WORK) { a->target = MARS_NONE; a->dest = MARS_NO_CELL; a->flags = a->length = 0; }
    else { a->goal = MARS_NO_CELL; a->order = MARS_IDLE; mars_arrive(a); }
}

/* One search at a time; waiting units take turns to choose its destination. */
static void mars_search_tick(void)
{
    unsigned char i, n, step, direction, running;
    unsigned int cell;
    MarsActor *a;
    if (!mars_searching) {
        for (n = 0; n < MARS_CAP; ++n) {
            if (++mars_seeker >= MARS_CAP) mars_seeker = 0;
            a = &mars_actors[mars_seeker];
            if (a->hp && (a->flags & MARS_SEEK) && a->dest != MARS_NO_CELL) break;
        }
        if (n == MARS_CAP) return;
        mars_flow_start(mars_actors[mars_seeker].dest);
        mars_searching = 1;
    }
    running = mars_flow_spread();
    n = 0;
    for (i = 0; i < MARS_CAP; ++i) {
        a = &mars_actors[i];
        if (!a->hp || !(a->flags & MARS_SEEK) || a->dest != mars_flow_goal) continue;
        cell = mars_actor_cell(a);
        if (!mars_bit(mars_flow_seen, cell)) {
            if (running) ++n;
            else mars_give_up(a);
            continue;
        }
        for (step = 0; step < MARS_PATH_STEPS && !mars_is_goal(cell); ++step) {
            direction = mars_flow_direction(cell);
            mars_paths[i][step >> 2] = (unsigned char)((mars_paths[i][step >> 2] & ~(3U << ((step & 3) << 1))) |
                (direction << ((step & 3) << 1)));
            cell = mars_neighbor(cell, direction);
        }
        a->length = step; a->at = 0;
        a->flags &= (unsigned char)~MARS_SEEK;
    }
    if (!n) mars_searching = 0;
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

/* The cell itself, or the nearest ground around it when it was rock. */
static unsigned int mars_landing(unsigned int cell)
{
    signed char r, dx, dy;
    int x, y;
    if (mars_ground(cell)) return cell;
    for (r = 1; r < 8; ++r)
        for (dy = (signed char)-r; dy <= r; ++dy)
            for (dx = (signed char)-r; dx <= r; ++dx) {
                x = mars_cell_x(cell) + dx; y = mars_cell_y(cell) + dy;
                if (x >= 0 && y >= 0 && x < mars_size && y < mars_size &&
                    mars_ground(mars_cell((unsigned char)x, (unsigned char)y)))
                    return mars_cell((unsigned char)x, (unsigned char)y);
            }
    return cell;
}

static void mars_order(unsigned char action, unsigned int cell)
{
    unsigned char i, target = mars_occ[cell] & 127;
    if (target) --target; else target = MARS_NONE;
    if (target != MARS_NONE && !mars_actors[target].team) target = MARS_NONE;
    if (target != MARS_NONE && action == MARS_ATTACK) cell = mars_actor_cell(&mars_actors[target]);
    else cell = mars_landing(cell);
    for (i = 0; i < MARS_CAP; ++i) {
        MarsActor *a = &mars_actors[i];
        if (!a->hp || a->team || !mars_bit(mars_selection, i)) continue;
        if (action == MARS_WORK && a->type != MARS_FOSSOR && a->type != MARS_DRILL_RIG) continue;
        a->order = action;
        a->dest = a->goal = MARS_NO_CELL;
        a->flags = a->length = a->blocked = 0;
        a->target = action == MARS_ATTACK ? target : MARS_NONE;
        if (action == MARS_MOVE || action == MARS_ATTACK) a->dest = a->goal = cell;
    }
}

/* Picks targets for one armed unit; an attack order also chases what comes near and then carries on. */
static void mars_decide(unsigned char i)
{
    MarsActor *a = &mars_actors[i];
    const MarsStat *st = &mars_stats[a->type];
    unsigned char target, gap;
    unsigned int here;
    if (!a->hp || a->order == MARS_WORK || !st->damage) return;
    here = mars_actor_cell(a);
    if (a->target != MARS_NONE && mars_actors[a->target].hp && mars_actors[a->target].team != a->team &&
        mars_gap(here, a->target) <= st->range) return;
    target = mars_closest(a, MARS_NONE, (unsigned char)(1 - a->team));
    gap = target == MARS_NONE ? 255 : mars_gap(here, target);
    if (gap <= st->range) a->target = target;
    else if (a->order == MARS_ATTACK && st->speed) {
        /* A player's order on a particular enemy follows it; otherwise chase whatever comes into sight. */
        if (a->target != MARS_NONE && mars_actors[a->target].hp && mars_actors[a->target].team != a->team &&
            !a->team && mars_distance(a->goal, mars_actor_cell(&mars_actors[a->target])) <= 8) {
            a->goal = mars_actor_cell(&mars_actors[a->target]);
            mars_go(a, a->goal);
        } else if (gap <= st->range + 3 && (a->team || mars_bit(mars_fog[0], mars_actor_cell(&mars_actors[target])))) {
            a->target = target;
            mars_go(a, mars_actor_cell(&mars_actors[target]));
        } else {
            a->target = MARS_NONE;
            if (a->goal != MARS_NO_CELL && mars_distance(here, a->goal) > 2) mars_go(a, a->goal);
        }
    }
}

#include "mars_ai.h"

static unsigned char mars_enemy_buildings(void)
{
    unsigned char i;
    for (i = 0; i < TECH_COUNT; ++i) if (mars_stats[i].structure && mars_sides[1].owned[i]) return 1;
    return 0;
}

/* Has a player unit reached the beacon? */
static unsigned char mars_on_beacon(void)
{
    unsigned char i;
    if (mars_map->beacon_x == MARS_NONE) return 0;
    for (i = 0; i < MARS_CAP; ++i)
        if (mars_actors[i].hp && !mars_actors[i].team && mars_stats[mars_actors[i].type].speed &&
            mars_distance(mars_actor_cell(&mars_actors[i]), mars_cell(mars_map->beacon_x, mars_map->beacon_y)) <= 2)
            return 1;
    return 0;
}

static unsigned char mars_won(void)
{
    switch (mars_objective) {
    case MARS_GOAL_OUTPOST: return mars_sides[0].mined >= mars_goal_value && !mars_sides[1].owned[MARS_CASTRUM];
    case MARS_GOAL_SURVIVE: return mars_ticks >= mars_goal_value * 10U;
    case MARS_GOAL_HARVEST: return mars_sides[0].mined >= mars_goal_value;
    case MARS_GOAL_REACH: return mars_on_beacon();
    case MARS_GOAL_HEADQUARTERS: return !mars_sides[1].owned[MARS_CASTRUM];
    default: return !mars_enemy_buildings();
    }
}

static void mars_tick(void)
{
    unsigned char i, n;
    MarsActor *a;
    ++mars_ticks;
    mars_event = MARS_EVENT_NONE;
    mars_rng = (unsigned short)(mars_rng * 25173UL + 13849UL);
    mars_search_tick();
    mars_build_tick(0); mars_build_tick(1);
    mars_ai_tick();

    for (n = 0; n < MARS_SLICE; ++n) {
        if (mars_decision >= MARS_CAP) mars_decision = 0;
        mars_decide(mars_decision++);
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
    else if (mars_won()) mars_end = (signed char)(2 * mars_mission);
}

/* Forgets searches and routes, for a new battle and after loading one. */
static void mars_forget_routes(void)
{
    unsigned char i;
    for (i = 0; i < MARS_CAP; ++i) mars_actors[i].flags = mars_actors[i].length = mars_actors[i].blocked = 0;
    memset(mars_flow_seen, 0, MARS_SEEN_BYTES);
    mars_head = mars_count = 0; mars_flow_goal = 0; mars_overflow = 0;
    mars_searching = 0; mars_seeker = 0;
}

/* Use shifts where the map width is a power of two. The 48-tile desktop editions retain packed rows. */
static void mars_reset(unsigned char mission, unsigned char test)
{
    const MarsSpawn *spawn;
    unsigned char i;
    mars_mission = mission;
    mars_map = &mars_maps[mission];
    mars_econ = &mars_economy[mission];
    mars_enemy = &mars_ai[mission];
    mars_objective = mars_econ->objective;
    mars_goal_value = mars_econ->goal;
#ifdef RETRO_TEST_HOOKS
    if (test == 1) {
        mars_map = &mars_maps[MARS_MISSIONS];
        mars_goal_value = mars_econ->trial;
        mars_econ = &mars_economy[MARS_MISSIONS];
        mars_enemy = &mars_ai[MARS_MISSIONS];
    }
#else
    (void)test;
#endif
    mars_size = mars_map->size;
    mars_shift = mars_size == 16 ? 4 : mars_size == 32 ? 5 : mars_size == 64 ? 6 : 0;
    mars_load_terrain(mars_map->terrain);
    memset(mars_actors, 0, sizeof(mars_actors));
    memset(mars_sides, 0, sizeof(mars_sides));
    memset(mars_occ, 0, MARS_CELLS);
    memset(mars_fog, 0, MARS_FOG_BYTES);
    memset(mars_groups, 0, sizeof(mars_groups));
    memset(mars_selection, 0, sizeof(mars_selection));
    mars_forget_routes();
    for (i = 0; i < mars_map->ores; ++i) mars_ore[i] = mars_map->ore[i].amount;
    mars_sides[0].credits = mars_econ->start; mars_sides[1].credits = mars_enemy->start;
    mars_sides[0].queue.type = mars_sides[1].queue.type = MARS_NONE;
    mars_heads[0] = mars_heads[1] = 0;
    for (i = 0; i < mars_map->spawns; ++i) {
        spawn = &mars_map->spawn[i];
        mars_spawn(spawn->type, spawn->team, spawn->x, spawn->y);
    }
    mars_enemy_goal = mars_actor_cell(&mars_actors[mars_heads[0]]);
    mars_threat = MARS_NO_CELL;
    mars_ticks = 0;
    mars_due = mars_enemy->first; mars_rng = 12345;
    mars_wave = mars_call = mars_decision = 0;
    mars_event = MARS_EVENT_NONE; mars_end = -1;
}

#ifdef RETRO_TEST_HOOKS
#include <stdio.h>
static const char *test_endings[] = { "win1", "lose1", "win2", "lose2", "win3", "lose3", "win4", "lose4",
    "win5", "lose5", "win6", "lose6", "quit" };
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
    while (mars_flow_spread()) {}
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
