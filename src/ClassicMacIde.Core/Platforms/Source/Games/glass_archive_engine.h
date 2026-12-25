#ifndef CMS_GLASS_ARCHIVE_ENGINE_H
#define CMS_GLASS_ARCHIVE_ENGINE_H
#define EXP_BIG_COL 4
#include "expedition_grid.h"
#include "expedition_data.h"
#include "expedition_patrols.h"

#define GAME_TITLE "Glass Archive"
#define GUARD_LIMIT 4
typedef struct { int x, y, facing, point, reverse; } Guard;
static Guard guards[GUARD_LIMIT];
static int level, x, y, card, alarm, turns;
static const char *notice;

static int sight_line(int ax, int ay, int bx, int by)
{
    int dx, dy, sx, sy, err, twice;
    dx = abs(bx - ax);
    dy = -abs(by - ay);
    sx = ax < bx ? 1 : -1;
    sy = ay < by ? 1 : -1;
    err = dx + dy;
    while (ax != bx || ay != by) {
        twice = err * 2;
        if (twice >= dy) { err += dy; ax += sx; }
        if (twice <= dx) { err += dx; ay += sy; }
        if (terrain(level, ax, ay) == 1) return 0;
    }
    return 1;
}

static int sees(const Guard *guard, const PatrolSpec *spec, int px, int py)
{
    int dx, dy, forward, sideways;
    dx = px - guard->x;
    dy = py - guard->y;
    forward = dx * grid_dx[guard->facing] + dy * grid_dy[guard->facing];
    sideways = abs(dx * grid_dy[guard->facing] - dy * grid_dx[guard->facing]);
    return forward > 0 && forward <= spec->range && sideways * 16 <= forward * spec->slope &&
        sight_line(guard->x, guard->y, px, py);
}

#define CELL_LIMIT 96
static unsigned char steps[CELL_LIMIT], frontier[CELL_LIMIT];

/* The first direction of a shortest way round the walls from (gx, gy) to (tx, ty), or -1 when there is none. Walking
 * straight at the target left guards pressed against a wall. */
static int way(int gx, int gy, int tx, int ty)
{
    int w, h, head, tail, at, d, nx, ny, i;
    w = expedition_maps[level].width;
    h = expedition_maps[level].height;
    if (w * h > CELL_LIMIT || terrain(level, tx, ty) == 1 || (gx == tx && gy == ty)) return -1;
    for (i = 0; i < w * h; ++i) steps[i] = 255;
    steps[ty * w + tx] = 0;
    frontier[0] = (unsigned char)(ty * w + tx);
    tail = 1;
    for (head = 0; head < tail; ++head) {
        at = frontier[head];
        for (d = 0; d < 4; ++d) {
            nx = at % w + grid_dx[d];
            ny = at / w + grid_dy[d];
            if (terrain(level, nx, ny) == 1 || steps[ny * w + nx] != 255) continue;
            steps[ny * w + nx] = (unsigned char)(steps[at] + 1);
            frontier[tail++] = (unsigned char)(ny * w + nx);
        }
    }
    for (d = 0; d < 4; ++d) {
        nx = gx + grid_dx[d];
        ny = gy + grid_dy[d];
        if (terrain(level, nx, ny) != 1 && steps[ny * w + nx] < steps[gy * w + gx]) return d;
    }
    return -1;
}

static void follow(Guard *guard, const PatrolSpec *spec, int noise)
{
    int tx, ty, d;
    tx = spec->points[guard->point * 2];
    ty = spec->points[guard->point * 2 + 1];
    if (guard->x == tx && guard->y == ty) {
        if (spec->loop) guard->point = (guard->point + 1) % spec->count;
        else {
            if (guard->point == spec->count - 1) guard->reverse = 1;
            if (guard->point == 0) guard->reverse = 0;
            guard->point += guard->reverse ? -1 : 1;
        }
        tx = spec->points[guard->point * 2];
        ty = spec->points[guard->point * 2 + 1];
    }
    if ((alarm && sees(guard, spec, x, y) && terrain(level, x, y) != 4) ||
        (noise && abs(guard->x - x) + abs(guard->y - y) <= floors[level].hearing)) {
        tx = x;
        ty = y;
    }
    d = way(guard->x, guard->y, tx, ty);
    if (d >= 0) {
        guard->x += grid_dx[d];
        guard->y += grid_dy[d];
        guard->facing = d;
    }
}

static void load_floor(void)
{
    int i;
    const PatrolSpec *spec;
    x = floors[level].start_x;
    y = floors[level].start_y;
    card = alarm = 0;
    notice = "Find the card. Reach the lift.";
    for (i = 0; i < PATROL_COUNT; ++i) {
        spec = &patrols[i];
        guards[i].x = spec->points[0];
        guards[i].y = spec->points[1];
        guards[i].point = 1;
        guards[i].reverse = 0;
        guards[i].facing = guards[i].x != spec->points[2]
            ? (guards[i].x < spec->points[2] ? 3 : 2) : (guards[i].y < spec->points[3] ? 1 : 0);
    }
}

static void game_init(void) { load_floor(); }

static int game_step(unsigned int input)
{
    int i, d, id, nx, ny, found, noise, seen;
    d = direction(input);
    if (d < 0 && !HAS(act)) return 0;
    noise = 0;
    if (d >= 0) {
        nx = x + grid_dx[d];
        ny = y + grid_dy[d];
        id = terrain(level, nx, ny);
        if (id == 1) return 0;
        x = nx;
        y = ny;
        noise = id == 5;
    }
    ++turns;
    id = terrain(level, x, y);
    found = id == 2 && !card;
    if (found) {
        card = 1;
        notice = "Card acquired. Find the lift.";
        retro_sfx(SFX_PICKUP);
    }
    seen = 0;
    for (i = 0; i < PATROL_COUNT; ++i) {
        if (!(floors[level].guards & (1 << i))) continue;
        if (guards[i].x == x && guards[i].y == y) {
            ending = GAME_LOSE;
            retro_sfx(SFX_HIT);
            break;
        }
        follow(&guards[i], &patrols[i], noise);
        if (guards[i].x == x && guards[i].y == y) { ending = GAME_LOSE; retro_sfx(SFX_HIT); }
        if (id != 4 && sees(&guards[i], &patrols[i], x, y)) seen = 1;
    }
    if (seen || noise) {
        if (!alarm) retro_sfx(SFX_ALARM);
        alarm = greater(alarm, floors[level].alarm);
        notice = seen ? "Spotted! Break line of sight." : "Grate rattles. Guards turn.";
    } else if (alarm) --alarm;
    if (ending < 0 && id == 3 && card) {
        if (level + 1 == FLOORS_COUNT) ending = GAME_WIN;
        else {
            ++level;
            load_floor();
            retro_sfx(SFX_UI);
        }
    }
    return 1;
}

static void game_draw(void)
{
    int i, px, py;
    BEGIN_VIEW(1);
    TEXT(1, 0, 7, GAME_TITLE);
    TEXT(1, 1, 3, floors[level].name);
    draw_grid(level, ".#KESH");
    for (py = 0; py < expedition_maps[level].height; ++py)
        for (px = 0; px < expedition_maps[level].width; ++px) {
            if (card && terrain(level, px, py) == 2) grid_cell(px, py, 0, '.');
            if (terrain(level, px, py) != 0) continue;
            for (i = 0; i < PATROL_COUNT; ++i)
                if ((floors[level].guards & (1 << i)) && sees(&guards[i], &patrols[i], px, py)) {
                    grid_cell(px, py, 6, ':');
                    break;
                }
        }
    for (i = 0; i < PATROL_COUNT; ++i)
        if (floors[level].guards & (1 << i)) grid_cell(guards[i].x, guards[i].y, 9 + guards[i].facing, 'G');
    grid_cell(x, y, 8, '@');
    TEXT(EXP_ROW(17, 1), EXP_ROW(3, 19), 1, card ? "Card: held" : "Card: missing");
    TEXT(17, EXP_ROW(5, 19), 2, alarm ? "ALARM" : "Quiet");
    if (alarm) number(23, EXP_ROW(5, 19), alarm);
    TEXT(1, EXP_ROW(12, 21), 1, "WASD move  E wait  Q quit");
    TEXT(1, EXP_ROW(13, 22), 3, notice);
    if (ending == GAME_WIN) TEXT(1, EXP_ROW(15, 23), 7, "Archive secured. You slip out.");
    if (ending == GAME_LOSE) TEXT(1, EXP_ROW(15, 23), 2, "Caught in the gallery.");
    if (ending == GAME_QUIT) TEXT(1, EXP_ROW(15, 23), 1, "The archive stays sealed.");
    END_VIEW();
}

#ifdef RETRO_TEST_HOOKS
static void test_dump(void) { printf("floor=%d\ncard=%d\nalarm=%d\nturns=%d\n", level + 1, card, alarm, turns); }
#endif
#endif
