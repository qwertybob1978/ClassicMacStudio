#ifndef CMS_MAZE_ENGINE_H
#define CMS_MAZE_ENGINE_H

/* Cellar Chase: a fixed-screen, real-time maze chase. The engine is a pure frame stepper: maze_tick() advances
 * the world by one frame (60 per second on a PAL/NTSC screen, whatever the backend delivers), and the view
 * reads the state afterwards. Positions are pixels inside the maze, so actors glide between 8 x 8 cells. */
#include <string.h>

#include "maze_level.h"
#include "maze2_level.h"
#include "maze3_level.h"

#define MAZE_W MAZE_LEVEL_WIDTH
#define MAZE_H MAZE_LEVEL_HEIGHT
#define MAZE_CELL 8
#define MAZE_GHOSTS 2
#define MAZE_LEVELS 3 /* maze, maze2 and maze3 (.cmlevel files of the Level editor) */
#define MAZE_READY_FRAMES 60
#define MAZE_FRIGHT_FRAMES 300
#define MAZE_WALL_CELL 1
#define MAZE_DOT_CELL 2
#define MAZE_PELLET_CELL 3


typedef struct {
    short x, y;
    signed char dir;
} MazeActor;

static unsigned char maze_cells[MAZE_W * MAZE_H];
static MazeActor keeper_actor, ghost_actor[MAZE_GHOSTS];
static short start_x[MAZE_GHOSTS + 1], start_y[MAZE_GHOSTS + 1];
static unsigned char ghost_pause[MAZE_GHOSTS];
static signed char want = -1;
static unsigned short dots_left, frame_count, fright, ready;
static unsigned long score;
static unsigned char lives, maze_level;
static signed char maze_outcome;
static unsigned long maze_seed = 12345ul;
static const signed char step_x[4] = {0, 1, 0, -1};
static const signed char step_y[4] = {-1, 0, 1, 0};

/* The ghosts' way to the keeper: every floor cell's number of steps from the keeper's cell. It is spread a few cells
 * per frame, so a slow processor never stops to think; the ghosts follow the last finished one. */
#define MAZE_FAR 255
#define MAZE_SPREAD 24 /* cells per frame: the whole maze within a fifth of a second */
#define MAZE_QUEUE 64  /* cells waiting at the edge of the spread; a corridor maze never needs as many */
static unsigned char maze_steps[2][MAZE_W * MAZE_H];
static unsigned short maze_queue[MAZE_QUEUE];
static unsigned char queue_head, queue_tail, steps_ready, steps_shown, spreading;

static unsigned char maze_random(void)
{
    maze_seed = maze_seed * 1103515245ul + 12345ul;
    return (unsigned char)(maze_seed >> 16);
}

static int maze_free(int cx, int cy)
{
    return cx >= 0 && cy >= 0 && cx < MAZE_W && cy < MAZE_H && maze_cells[cy * MAZE_W + cx] != MAZE_WALL_CELL;
}

static void maze_place(void)
{
    unsigned char i;
    keeper_actor.x = start_x[0]; keeper_actor.y = start_y[0]; keeper_actor.dir = -1;
    for (i = 0; i < MAZE_GHOSTS; ++i) {
        ghost_actor[i].x = start_x[i + 1]; ghost_actor[i].y = start_y[i + 1]; ghost_actor[i].dir = -1;
        ghost_pause[i] = (unsigned char)(i * (30 - maze_level * 10));
    }
    want = -1;
    fright = 0;
    ready = MAZE_READY_FRAMES;
    steps_ready = 0; /* the keeper moved: the old way leads nowhere */
    spreading = 0;
}

static const char *maze_row(unsigned char y)
{
    return maze_level == 0 ? maze_rows[y] : maze_level == 1 ? maze2_rows[y] : maze3_rows[y];
}

static void maze_load(void)
{
    unsigned char x, y, c;
    const char *row;
    dots_left = 0;
    for (y = 0; y < MAZE_H; ++y) {
        row = maze_row(y);
        for (x = 0; x < MAZE_W; ++x) {
            c = (unsigned char)row[x];
            maze_cells[y * MAZE_W + x] = c == '#' ? MAZE_WALL_CELL : c == '.' ? MAZE_DOT_CELL : c == 'o' ? MAZE_PELLET_CELL : 0;
            if (c == '.' || c == 'o') ++dots_left;
            if (c == 'P') { start_x[0] = (short)(x * MAZE_CELL); start_y[0] = (short)(y * MAZE_CELL); }
            if (c == 'A') { start_x[1] = (short)(x * MAZE_CELL); start_y[1] = (short)(y * MAZE_CELL); }
            if (c == 'B') { start_x[2] = (short)(x * MAZE_CELL); start_y[2] = (short)(y * MAZE_CELL); }
        }
    }
    maze_place();
}

static void maze_reset(void)
{
    maze_level = 0;
    score = 0;
    lives = 3;
    frame_count = 0;
    maze_outcome = 0;
    maze_seed = 12345ul;
    maze_load();
}

static int aligned(const MazeActor *actor)
{
    return actor->x % MAZE_CELL == 0 && actor->y % MAZE_CELL == 0;
}

static void keeper_step(void)
{
    int cx, cy;
    unsigned char *cell;
    if (want >= 0 && keeper_actor.dir >= 0 && want == ((keeper_actor.dir + 2) & 3)) keeper_actor.dir = want;
    if (aligned(&keeper_actor)) {
        cx = keeper_actor.x / MAZE_CELL;
        cy = keeper_actor.y / MAZE_CELL;
        cell = &maze_cells[cy * MAZE_W + cx];
        if (*cell == MAZE_DOT_CELL || *cell == MAZE_PELLET_CELL) {
            if (*cell == MAZE_PELLET_CELL) { score += 50; fright = (unsigned short)(MAZE_FRIGHT_FRAMES - maze_level * 90); }
            else score += 10;
            *cell = 0;
            --dots_left;
        }
        if (want >= 0 && maze_free(cx + step_x[want], cy + step_y[want])) keeper_actor.dir = want;
        else if (keeper_actor.dir >= 0 && !maze_free(cx + step_x[keeper_actor.dir], cy + step_y[keeper_actor.dir])) keeper_actor.dir = -1;
    }
    if (keeper_actor.dir >= 0) {
        keeper_actor.x += step_x[keeper_actor.dir];
        keeper_actor.y += step_y[keeper_actor.dir];
    }
}

static void spread_visit(unsigned char *steps, int cx, int cy, unsigned char distance)
{
    unsigned short cell;
    if (!maze_free(cx, cy)) return;
    cell = (unsigned short)(cy * MAZE_W + cx);
    if (steps[cell] != MAZE_FAR) return;
    steps[cell] = distance;
    maze_queue[queue_tail] = cell;
    queue_tail = (unsigned char)((queue_tail + 1) % MAZE_QUEUE);
}

/* A breadth-first walk outwards from the keeper, continued from where the last frame left it. */
static void spread_step(void)
{
    unsigned char *steps = maze_steps[steps_shown ^ 1];
    unsigned char count, d, distance;
    int cx, cy;
    if (!spreading) {
        memset(steps, MAZE_FAR, MAZE_W * MAZE_H);
        queue_head = queue_tail = 0;
        spread_visit(steps, (keeper_actor.x + MAZE_CELL / 2) / MAZE_CELL, (keeper_actor.y + MAZE_CELL / 2) / MAZE_CELL, 0);
        spreading = 1;
    }
    for (count = 0; count < MAZE_SPREAD && queue_head != queue_tail; ++count) {
        cx = maze_queue[queue_head] % MAZE_W;
        cy = maze_queue[queue_head] / MAZE_W;
        queue_head = (unsigned char)((queue_head + 1) % MAZE_QUEUE);
        distance = steps[cy * MAZE_W + cx];
        if (distance >= MAZE_FAR - 1) continue;
        for (d = 0; d < 4; ++d) spread_visit(steps, cx + step_x[d], cy + step_y[d], (unsigned char)(distance + 1));
    }
    if (queue_head == queue_tail) {
        steps_shown ^= 1;
        steps_ready = 1;
        spreading = 0;
    }
}

static void ghost_step(unsigned char index)
{
    MazeActor *ghost = &ghost_actor[index];
    int cx, cy, d, nx, ny, best = -1, options = 0;
    unsigned char distance, best_distance = MAZE_FAR;
    unsigned char choices[4];
    if (ghost_pause[index]) { --ghost_pause[index]; return; }
    if (fright && (frame_count & 1)) return;
    if (aligned(ghost)) {
        cx = ghost->x / MAZE_CELL;
        cy = ghost->y / MAZE_CELL;
        for (d = 0; d < 4; ++d) {
            nx = cx + step_x[d];
            ny = cy + step_y[d];
            if (!maze_free(nx, ny)) continue;
            distance = steps_ready ? maze_steps[steps_shown][ny * MAZE_W + nx] : MAZE_FAR;
            if (distance < best_distance) { best_distance = distance; best = d; }
            if (ghost->dir >= 0 && d == ((ghost->dir + 2) & 3)) continue;
            choices[options++] = (unsigned char)d;
        }
        /* The first ghost always takes the shortest way. The second wanders at one crossing in four, so that the two
         * do not walk on top of each other, and both wander when they flee or before the way is known. */
        if (options == 0) best = ghost->dir >= 0 ? (ghost->dir + 2) & 3 : best;
        else if (fright || best < 0 || (index == 1 && options > 1 && (maze_random() & 3) == 0))
            best = choices[maze_random() % options];
        ghost->dir = (signed char)best;
    }
    if (ghost->dir >= 0) {
        ghost->x += step_x[ghost->dir];
        ghost->y += step_y[ghost->dir];
    }
}

static void maze_collide(void)
{
    unsigned char i;
    int dx, dy;
    for (i = 0; i < MAZE_GHOSTS; ++i) {
        dx = ghost_actor[i].x - keeper_actor.x;
        dy = ghost_actor[i].y - keeper_actor.y;
        if (dx < 0) dx = -dx;
        if (dy < 0) dy = -dy;
        if (dx >= 6 || dy >= 6) continue;
        if (fright) {
            score += 200;
            ghost_actor[i].x = start_x[i + 1]; ghost_actor[i].y = start_y[i + 1]; ghost_actor[i].dir = -1;
            ghost_pause[i] = 90;
        } else {
            if (lives) --lives;
            if (lives == 0) maze_outcome = -1;
            else maze_place();
            return;
        }
    }
}

/* Advance one frame. `want` (0 up, 1 right, 2 down, 3 left, -1 none) is set by the input handler. */
static void maze_tick(void)
{
    unsigned char i;
    ++frame_count;
    if (maze_outcome) return;
    if (ready) { --ready; return; }
    keeper_step();
    keeper_step();
    spread_step();
    for (i = 0; i < MAZE_GHOSTS; ++i) ghost_step(i);
    maze_collide();
    if (fright) --fright;
    if (dots_left == 0 && !maze_outcome) {
        if (maze_level + 1 >= MAZE_LEVELS) maze_outcome = 1;
        else { ++maze_level; fright = 0; maze_load(); }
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
    return maze_outcome > 0 ? 0 : maze_outcome < 0 ? 1 : -1;
}
static void test_dump(void)
{
    printf("score=%lu\nlives=%u\ndots=%u\noutcome=%d\nlevel=%u\n", score, (unsigned)lives, (unsigned)dots_left, (int)maze_outcome, (unsigned)maze_level);
}
#endif
#endif
