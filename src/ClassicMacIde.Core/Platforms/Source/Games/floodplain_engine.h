#ifndef CMS_FLOODPLAIN_ENGINE_H
#define CMS_FLOODPLAIN_ENGINE_H
#define EXP_BIG_WIDTH 8
#include "expedition_grid.h"
#include "expedition_data.h"

#define GAME_TITLE "Floodplain Signals"
#define UNIT_LIMIT 8
#define GRID_WIDTH 16
#define GRID_CELLS 192
typedef struct { unsigned char x, y, kind, hp, side, spent; } Unit;
static Unit units[UNIT_LIMIT];
static unsigned char distance_map[GRID_CELLS], queue[GRID_CELLS];
static int scenario, count, cx, cy, selected, turn;
static const char *notice;

static int occupied(int x, int y)
{
    int i;
    for (i = 0; i < count; ++i)
        if (units[i].hp && units[i].x == x && units[i].y == y) return i;
    return -1;
}

static int distance(int x, int y, const Unit *unit)
{
    return abs(x - unit->x) + abs(y - unit->y);
}

static void reachable(const Unit *unit)
{
    int i, tail, head, at, x, y, nx, ny, d;
    for (i = 0; i < GRID_CELLS; ++i) distance_map[i] = 255;
    at = unit->y * GRID_WIDTH + unit->x;
    distance_map[at] = 0;
    queue[0] = (unsigned char)at;
    tail = 1;
    for (head = 0; head < tail; ++head) {
        at = queue[head];
        if (distance_map[at] == classes[unit->kind].move) continue;
        x = at % GRID_WIDTH;
        y = at / GRID_WIDTH;
        for (d = 0; d < 4; ++d) {
            nx = x + grid_dx[d];
            ny = y + grid_dy[d];
            if (terrain(scenario, nx, ny) == 1 || occupied(nx, ny) >= 0) continue;
            i = ny * GRID_WIDTH + nx;
            if (distance_map[i] != 255) continue;
            distance_map[i] = (unsigned char)(distance_map[at] + 1);
            queue[tail++] = (unsigned char)i;
        }
    }
}

static int cover(int x, int y)
{
    return terrain_rules[terrain(scenario, x, y)].cover;
}

static int damage(const Unit *attacker, const Unit *target)
{
    return greater(1, classes[attacker->kind].power - cover(target->x, target->y));
}

static void strike(Unit *attacker, Unit *target)
{
    target->hp = (unsigned char)greater(0, target->hp - damage(attacker, target));
    attacker->spent = 2;
    retro_sfx(SFX_HIT);
}

/* Steps from every tile to the nearest ally, around the walls: what an enemy that cannot strike yet walks down. Straight
 * line distance would leave it pressed against a wall forever. */
static unsigned char route[GRID_CELLS];

static void routes(void)
{
    int i, head, tail = 0, at, nx, ny, d;
    for (i = 0; i < GRID_CELLS; ++i) route[i] = 255;
    for (i = 0; i < count; ++i) {
        if (units[i].side || !units[i].hp) continue;
        at = units[i].y * GRID_WIDTH + units[i].x;
        route[at] = 0;
        queue[tail++] = (unsigned char)at;
    }
    for (head = 0; head < tail; ++head) {
        at = queue[head];
        for (d = 0; d < 4; ++d) {
            nx = at % GRID_WIDTH + grid_dx[d];
            ny = at / GRID_WIDTH + grid_dy[d];
            if (terrain(scenario, nx, ny) == 1) continue;
            i = ny * GRID_WIDTH + nx;
            if (route[i] != 255) continue;
            route[i] = (unsigned char)(route[at] + 1);
            queue[tail++] = (unsigned char)i;
        }
    }
}

static void enemy_order(Unit *unit)
{
    int i, x, y, d, value, best, bx, by, target, bt, walk;
    routes();
    reachable(unit);
    best = -30000;
    bx = unit->x;
    by = unit->y;
    bt = -1;
    for (y = 0; y < expedition_maps[scenario].height; ++y)
        for (x = 0; x < expedition_maps[scenario].width; ++x) {
            if (distance_map[y * GRID_WIDTH + x] == 255) continue;
            walk = route[y * GRID_WIDTH + x];
            for (i = 0; i < count; ++i) {
                if (units[i].side || !units[i].hp) continue;
                d = distance(x, y, &units[i]);
                target = d <= classes[unit->kind].range ? i : -1;
                value = cover(x, y) - walk * 3;
                if (target >= 0) {
                    value += 30 + damage(unit, &units[i]) * 2;
                    if (damage(unit, &units[i]) >= units[i].hp) value += 20;
                }
                if (value > best) {
                    best = value;
                    bx = x;
                    by = y;
                    bt = target;
                }
            }
        }
    unit->x = (unsigned char)bx;
    unit->y = (unsigned char)by;
    if (bt >= 0) strike(unit, &units[bt]);
}

static void load_scenario(void)
{
    int i;
    const deployments_row *row;
    count = 0;
    selected = -1;
    turn = 1;
    for (i = 0; i < DEPLOYMENTS_COUNT && count < UNIT_LIMIT; ++i) {
        row = &deployments[i];
        if (row->scenario != scenario || row->kind >= CLASSES_COUNT ||
            terrain(scenario, row->x, row->y) == 1 || occupied(row->x, row->y) >= 0) continue;
        units[count].x = row->x;
        units[count].y = row->y;
        units[count].kind = row->kind;
        units[count].side = row->side;
        units[count].hp = classes[row->kind].hp;
        units[count].spent = 0;
        ++count;
    }
    cx = units[0].x;
    cy = units[0].y;
    notice = "E select/move/attack  N end";
}

static void game_init(void) { load_scenario(); }

static void check_objective(void)
{
    int i, allies = 0, enemies_left = 0, flag = 0;
    for (i = 0; i < count; ++i) {
        if (!units[i].hp) continue;
        if (units[i].side) ++enemies_left;
        else {
            ++allies;
            if (terrain(scenario, units[i].x, units[i].y) == 4) flag = 1;
        }
    }
    if (!allies || turn > scenarios[scenario].limit) ending = GAME_LOSE;
    else if (scenarios[scenario].flag ? flag : !enemies_left) {
        if (scenario + 1 == SCENARIOS_COUNT) ending = GAME_WIN;
        else {
            ++scenario;
            load_scenario();
            retro_sfx(SFX_PICKUP);
        }
    }
}

static int game_step(unsigned int input)
{
    int i, d, at, next_x, next_y;
    Unit *unit;
    if (!input) return 0;
    d = direction(input);
    if (d >= 0) {
        next_x = cx + grid_dx[d];
        next_y = cy + grid_dy[d];
        if (next_x >= 0 && next_x < expedition_maps[scenario].width &&
            next_y >= 0 && next_y < expedition_maps[scenario].height) {
            cx = next_x;
            cy = next_y;
        }
    }
    if (HAS(end)) {
        for (i = 0; i < count; ++i) if (units[i].hp && units[i].side) enemy_order(&units[i]);
        for (i = 0; i < count; ++i) units[i].spent = 0;
        selected = -1;
        ++turn;
        notice = "New turn. Select an ally.";
        if (turn == scenarios[scenario].limit) retro_sfx(SFX_ALARM);
    } else if (HAS(act)) {
        at = occupied(cx, cy);
        if (at >= 0 && !units[at].side && units[at].spent < 2) {
            selected = at;
            notice = "Choose a tile or a target.";
            retro_sfx(SFX_UI);
        } else if (selected >= 0) {
            unit = &units[selected];
            if (at >= 0 && units[at].side && distance(cx, cy, unit) <= classes[unit->kind].range) {
                strike(unit, &units[at]);
                selected = -1;
                notice = "Order complete.";
            } else if (at < 0 && !unit->spent) {
                reachable(unit);
                if (distance_map[cy * GRID_WIDTH + cx] != 255) {
                    unit->x = (unsigned char)cx;
                    unit->y = (unsigned char)cy;
                    notice = "Moved. Attack or end turn.";
                    unit->spent = 1;
                } else notice = "Tile out of move range.";
            }
        }
    }
    check_objective();
    return 1;
}

static void game_draw(void)
{
    int i, at;
    BEGIN_VIEW(1);
    TEXT(1, 0, 7, GAME_TITLE);
    TEXT(1, 1, 3, scenarios[scenario].name);
    draw_grid(scenario, ".#^=F");
    for (i = 0; i < count; ++i)
        if (units[i].hp) grid_cell(units[i].x, units[i].y,
            8 + units[i].side * 4 + units[i].kind, (char)((units[i].side ? 'a' : 'A') + units[i].kind));
#if defined(EXPEDITION_CELL_DIFF)
    outline_size = grid_zoom;
    outline_col = (unsigned char)grid_col(cx);
    outline_row = (unsigned char)grid_row(cy);
#elif RETRO_GRAPHICS
    retro_gfx_frame((short)(grid_col(cx) * 8), (short)(grid_row(cy) * 8), (short)(grid_zoom * 8), (short)(grid_zoom * 8), 7);
#else
    grid_cell(cx, cy, 0, '*');
#endif
    TEXT(18, 3, 1, "Turn");
    number(23, 3, turn);
    TEXT(18, 4, 7, scenarios[scenario].flag ? "Reach flag" : "Rout rival");
    at = selected >= 0 ? selected : occupied(cx, cy);
    if (at >= 0) {
        TEXT(18, 6, 3, classes[units[at].kind].name);
        TEXT(18, 7, 1, "HP");
        number(21, 7, units[at].hp);
        TEXT(18, 8, 1, "Move / Reach");
        number(18, 9, classes[units[at].kind].move);
        number(25, 9, classes[units[at].kind].range);
    }
    TEXT(1, EXP_ROW(14, 19), 1, notice);
    if (ending == GAME_WIN) TEXT(1, EXP_ROW(15, 21), 7, "All signals restored.");
    if (ending == GAME_LOSE) TEXT(1, EXP_ROW(15, 21), 2, "The floodplain goes dark.");
    if (ending == GAME_QUIT) TEXT(1, EXP_ROW(15, 21), 1, "Command withdrawn.");
    END_VIEW();
}

#ifdef RETRO_TEST_HOOKS
static void test_dump(void) { printf("scenario=%d\nturn=%d\n", scenario + 1, turn); }
#endif
#endif
