#ifndef CMS_MAZE_ENGINE_H
#define CMS_MAZE_ENGINE_H

/* Cellar Chase: a fixed-screen, real-time maze chase. The engine is a pure frame stepper: maze_tick() advances
 * the world by one frame (60 per second on a PAL/NTSC screen, whatever the backend delivers), and the view
 * reads the state afterwards. Positions are pixels inside the maze, so actors glide between 8 x 8 cells. */
#include <string.h>

#define MAZE_W 27
#define MAZE_H 17
#define MAZE_CELL 8
#define MAZE_GHOSTS 2
#define MAZE_READY_FRAMES 60
#define MAZE_FRIGHT_FRAMES 300
#define MAZE_WALL_CELL 1
#define MAZE_DOT_CELL 2
#define MAZE_PELLET_CELL 3

/* # wall, . dot, o power lantern, P keeper start, A and B ghost starts. */
static const char *const maze_rows[MAZE_H] = {
    "###########################",
    "#o...........#...........o#",
    "#.####.#####.#.#####.####.#",
    "#.####.#####.#.#####.####.#",
    "#............B............#",
    "#.####.#.#########.#.####.#",
    "#......#.....A.....#......#",
    "######.####.###.####.######",
    "######.#...........#.######",
    "######.#.####.####.#.######",
    "#.......#.........#.......#",
    "######.#.####.####.#.######",
    "######.#...........#.######",
    "######.####.###.####.######",
    "#.####.#.####.####.#.####.#",
    "#o...........P...........o#",
    "###########################"
};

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
static unsigned char lives;
static signed char maze_outcome;
static unsigned long maze_seed = 12345ul;
static const signed char step_x[4] = {0, 1, 0, -1};
static const signed char step_y[4] = {-1, 0, 1, 0};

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
        ghost_pause[i] = (unsigned char)(i * 30);
    }
    want = -1;
    fright = 0;
    ready = MAZE_READY_FRAMES;
}

static void maze_reset(void)
{
    unsigned char x, y, c;
    dots_left = 0;
    for (y = 0; y < MAZE_H; ++y) {
        for (x = 0; x < MAZE_W; ++x) {
            c = (unsigned char)maze_rows[y][x];
            maze_cells[y * MAZE_W + x] = c == '#' ? MAZE_WALL_CELL : c == '.' ? MAZE_DOT_CELL : c == 'o' ? MAZE_PELLET_CELL : 0;
            if (c == '.' || c == 'o') ++dots_left;
            if (c == 'P') { start_x[0] = (short)(x * MAZE_CELL); start_y[0] = (short)(y * MAZE_CELL); }
            if (c == 'A') { start_x[1] = (short)(x * MAZE_CELL); start_y[1] = (short)(y * MAZE_CELL); }
            if (c == 'B') { start_x[2] = (short)(x * MAZE_CELL); start_y[2] = (short)(y * MAZE_CELL); }
        }
    }
    score = 0;
    lives = 3;
    frame_count = 0;
    maze_outcome = 0;
    maze_seed = 12345ul;
    maze_place();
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
            if (*cell == MAZE_PELLET_CELL) { score += 50; fright = MAZE_FRIGHT_FRAMES; }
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

static void ghost_step(unsigned char index)
{
    MazeActor *ghost = &ghost_actor[index];
    int cx, cy, tx, ty, d, nx, ny, best = -1, options = 0, pick;
    unsigned int distance, best_distance = 65535u;
    unsigned char choices[4];
    if (ghost_pause[index]) { --ghost_pause[index]; return; }
    if (fright && (frame_count & 1)) return;
    if (aligned(ghost)) {
        cx = ghost->x / MAZE_CELL;
        cy = ghost->y / MAZE_CELL;
        tx = keeper_actor.x / MAZE_CELL;
        ty = keeper_actor.y / MAZE_CELL;
        if (index == 1 && keeper_actor.dir >= 0) { tx += 4 * step_x[keeper_actor.dir]; ty += 4 * step_y[keeper_actor.dir]; }
        for (d = 0; d < 4; ++d) {
            if (ghost->dir >= 0 && d == ((ghost->dir + 2) & 3)) continue;
            nx = cx + step_x[d];
            ny = cy + step_y[d];
            if (!maze_free(nx, ny)) continue;
            choices[options++] = (unsigned char)d;
            distance = (unsigned int)((nx - tx) * (nx - tx) + (ny - ty) * (ny - ty));
            if (distance < best_distance) { best_distance = distance; best = d; }
        }
        if (options == 0) best = ghost->dir >= 0 ? (ghost->dir + 2) & 3 : 0;
        else if (fright) { pick = maze_random() % options; best = choices[pick]; }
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
    for (i = 0; i < MAZE_GHOSTS; ++i) ghost_step(i);
    maze_collide();
    if (fright) --fright;
    if (dots_left == 0) maze_outcome = 1;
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
    printf("score=%lu\nlives=%u\ndots=%u\noutcome=%d\n", score, (unsigned)lives, (unsigned)dots_left, (int)maze_outcome);
}
#endif
#endif
