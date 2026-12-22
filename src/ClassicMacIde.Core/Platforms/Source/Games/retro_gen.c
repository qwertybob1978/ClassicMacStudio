
#include "retro_gen.h"
#include <stdlib.h>
#include <string.h>

#if defined(__APPLE2__) || defined(__APPLE2ENH__) || defined(__CPM)
#define RETRO_GEN_REDUCED
#endif

#define MARK 128
#define TILE_MASK 31
#define START 255
#define REGION_QUEUE 128

typedef struct Gen {
    const RetroGenDoc *doc;
    unsigned char *cells;
    RetroGenObject *objects;
    int w, h, size, count, capacity;
    unsigned short seed;
} Gen;

static unsigned short initial_seed;
static unsigned short last_seed;
static unsigned char last_count;
static unsigned short region_queue[REGION_QUEUE];

unsigned char retro_gen_object_count(void) { return last_count; }
unsigned short retro_gen_last_seed(void) { return last_seed; }

static unsigned short next_seed(unsigned short seed)
{
    return (unsigned short)(seed * 25173UL + 13849UL);
}

void retro_gen_seed(unsigned int seed)
{
    initial_seed = (unsigned short)seed;
}

static int choose(Gen *g, int limit)
{
    g->seed = next_seed(g->seed);
    return (int)(g->seed % (unsigned int)limit);
}

static int neighbor(const Gen *g, int i, int d, int distance)
{
    if (d == 0) return i >= g->w * distance ? i - g->w * distance : -1;
    if (d == 1) return i % g->w + distance < g->w ? i + distance : -1;
    if (d == 2) return i + g->w * distance < g->size ? i + g->w * distance : -1;
    return i % g->w >= distance ? i - distance : -1;
}

static int walkable(const RetroGenDoc *doc, unsigned char cell)
{
    cell &= TILE_MASK;
    return cell == doc->floor || cell == doc->door || cell == doc->stairs;
}

static int open_cell(const Gen *g, int i)
{
    return i >= 0 && walkable(g->doc, g->cells[i]);
}

int retro_gen_start(const RetroGenDoc *doc, const unsigned char *tiles)
{
    int i, size = doc->width * doc->height;
    for (i = 0; i < size; ++i) if (walkable(doc, tiles[i])) return i;
    return -1;
}

static int find(const Gen *g, int tile)
{
    int i;
    if (tile == START) return retro_gen_start(g->doc, g->cells);
    for (i = 0; i < g->size; ++i) if ((g->cells[i] & TILE_MASK) == tile) return i;
    return -1;
}

static void rectangle(Gen *g, int x, int y, int w, int h)
{
    int row;
    for (row = y; row < y + h; ++row) memset(g->cells + row * g->w + x, g->doc->floor, w);
}

static void rooms(Gen *g, const RetroGenStep *s)
{
    int placed = 0, i, w, h, x, y, row, col, clear;
    for (i = 0; i < s->d && placed < s->a; ++i) {
        w = s->b + choose(g, s->c - s->b + 1);
        h = s->b + choose(g, s->c - s->b + 1);
        if (w > g->w - 2 || h > g->h - 2) continue;
        x = 1 + choose(g, g->w - w - 1);
        y = 1 + choose(g, g->h - h - 1);
        clear = 1;
        for (row = y - 1; row <= y + h && clear; ++row)
            for (col = x - 1; col <= x + w; ++col)
                if (open_cell(g, row * g->w + col)) { clear = 0; break; }
        if (!clear) continue;
        rectangle(g, x, y, w, h);
        ++placed;
    }
}

#ifndef RETRO_GEN_REDUCED
static void split(Gen *g, int x, int y, int w, int h, int depth, int leaf)
{
    int horizontal = w >= h;
    int size = horizontal ? w : h;
    int cut;
    if (depth == 0 || size < leaf * 2) {
        rectangle(g, x + 1, y + 1, w - 2, h - 2);
        return;
    }
    cut = leaf + choose(g, size - 2 * leaf + 1);
    if (horizontal) {
        split(g, x, y, cut, h, depth - 1, leaf);
        split(g, x + cut, y, w - cut, h, depth - 1, leaf);
    } else {
        split(g, x, y, w, cut, depth - 1, leaf);
        split(g, x, y + cut, w, h - cut, depth - 1, leaf);
    }
}
#endif

static int mark_neighbor(Gen *g, int i)
{
    int d, n;
    if (!open_cell(g, i) || (g->cells[i] & MARK)) return 0;
    for (d = 0; d < 4; ++d) {
        n = neighbor(g, i, d, 1);
        if (n >= 0 && (g->cells[n] & MARK)) { g->cells[i] |= MARK; return 1; }
    }
    return 0;
}

static void mark_region(Gen *g, int start)
{
    int i, d, next, changed, overflow = 0;
    unsigned char head = 0, tail = 1, count = 1;
    if (start < 0) return;
    g->cells[start] |= MARK;
    region_queue[0] = (unsigned short)start;
    while (count != 0) {
        i = region_queue[head];
        head = (unsigned char)((head + 1) & (REGION_QUEUE - 1));
        --count;
        for (d = 0; d < 4; ++d) {
            next = neighbor(g, i, d, 1);
            if (next < 0 || (g->cells[next] & MARK) || !walkable(g->doc, g->cells[next])) continue;
            g->cells[next] |= MARK;
            if (count < REGION_QUEUE) {
                region_queue[tail] = (unsigned short)next;
                tail = (unsigned char)((tail + 1) & (REGION_QUEUE - 1));
                ++count;
            } else overflow = 1;
        }
    }
    if (!overflow) return;
    /* A wide frontier can overflow the queue. Complete the same region using tile marks. */
    do {
        changed = 0;
        for (i = 0; i < g->size; ++i) changed |= mark_neighbor(g, i);
        for (i = g->size - 1; i >= 0; --i) changed |= mark_neighbor(g, i);
    } while (changed);
}

static void clear_marks(Gen *g)
{
    int i;
    for (i = 0; i < g->size; ++i) g->cells[i] &= TILE_MASK;
}

static void carve(Gen *g, int from, int to, int straight, int doors)
{
    int x = from % g->w, y = from / g->w, tx = to % g->w, ty = to / g->w;
    int dx = abs(tx - x), dy = abs(ty - y);
    int error = dx - dy, next, i;
    while (x != tx || y != ty) {
        next = error * 2;
        if (x != tx && (!straight || y == ty || next > -dy)) {
            x += tx > x ? 1 : -1;
            error -= dy;
        } else {
            y += ty > y ? 1 : -1;
            error += dx;
        }
        i = y * g->w + x;
        if (!open_cell(g, i)) {
            g->cells[i] = doors ? g->doc->door : g->doc->floor;
            doors = 0;
        }
    }
}

static int connect(Gen *g, int straight, int doors)
{
    int start = find(g, START);
    int i;
    if (start < 0) return 0;
    for (;;) {
        mark_region(g, start);
        for (i = 0; i < g->size; ++i)
            if (open_cell(g, i) && !(g->cells[i] & MARK)) break;
        clear_marks(g);
        if (i == g->size) return 1;
        carve(g, start, i, straight, doors);
    }
}

static int reachable(Gen *g, int from, int to)
{
    int i, found = 0;
    mark_region(g, find(g, from));
    if (to == START) {
        i = find(g, START);
        found = i >= 0 && (g->cells[i] & MARK);
    } else {
        for (i = 0; i < g->size; ++i)
            if ((g->cells[i] & MARK) && (g->cells[i] & TILE_MASK) == to) { found = 1; break; }
    }
    clear_marks(g);
    return found;
}

static int border(const Gen *g, int i)
{
    return i < g->w || i >= g->size - g->w || i % g->w == 0 || i % g->w == g->w - 1;
}

#ifndef RETRO_GEN_REDUCED
static void automaton(Gen *g, int fill, int iterations, int birth, int survive,
                      unsigned char alive, unsigned char dead, int edges_alive)
{
    int i, x, y, dx, dy, generation, neighbors, outside, mask;
    for (i = 0; i < g->size; ++i)
        g->cells[i] = choose(g, 100) < fill || (edges_alive && border(g, i)) ? alive : dead;
    for (generation = 0; generation < iterations; ++generation) {
        for (i = 0; i < g->size; ++i) {
            neighbors = 0; x = i % g->w; y = i / g->w;
            for (dy = -1; dy <= 1; ++dy)
                for (dx = -1; dx <= 1; ++dx) {
                    if (!dx && !dy) continue;
                    outside = x + dx < 0 || x + dx >= g->w || y + dy < 0 || y + dy >= g->h;
                    if (outside ? edges_alive : (g->cells[(y + dy) * g->w + x + dx] & TILE_MASK) == alive)
                        ++neighbors;
                }
            mask = (g->cells[i] & TILE_MASK) == alive ? survive : birth;
            if ((mask & (1 << neighbors)) || (edges_alive && border(g, i))) g->cells[i] |= MARK;
        }
        for (i = 0; i < g->size; ++i) g->cells[i] = g->cells[i] & MARK ? alive : dead;
    }
}
#endif

static int maze_neighbor(Gen *g, int i, int d)
{
    int next = neighbor(g, i, d, 2);
    return next >= 0 && !border(g, next) && g->cells[next] == g->doc->wall ? next : -1;
}

static int choices(Gen *g, int i, unsigned char result[4])
{
    int n = 0, d;
    for (d = 0; d < 4; ++d) if (maze_neighbor(g, i, d) >= 0) result[n++] = (unsigned char)d;
    return n;
}

static void maze(Gen *g, int prim, int braid)
{
    unsigned char directions[4];
    int current = g->w + 1, count, begin, j, d, next, x, y, i, openings, adjacent;
    memset(g->cells, g->doc->wall, g->size);
    g->cells[current] = (unsigned char)(g->doc->floor | MARK);
    for (;;) {
        count = choices(g, current, directions);
        if (!count) {
            if (prim) {
                begin = choose(g, g->size);
                for (j = 0; j < g->size; ++j) {
                    current = (int)(((unsigned int)begin + j) % (unsigned int)g->size);
                    if (!(g->cells[current] & MARK)) continue;
                    count = choices(g, current, directions);
                    if (count) break;
                }
                if (!count) break;
            } else {
                if (current == g->w + 1) break;
                current = neighbor(g, current, (g->cells[current] >> 5) & 3, 2);
                continue;
            }
        }
        d = directions[choose(g, count)];
        next = maze_neighbor(g, current, d);
        g->cells[neighbor(g, current, d, 1)] = g->doc->floor;
        g->cells[next] = (unsigned char)(g->doc->floor | MARK | (((d + 2) & 3) << 5));
        current = next;
    }
    clear_marks(g);
    for (y = 1; y < g->h - 1; y += 2)
        for (x = 1; x < g->w - 1; x += 2) {
            i = y * g->w + x;
            openings = 0;
            for (d = 0; d < 4; ++d) if (open_cell(g, neighbor(g, i, d, 1))) ++openings;
            if (openings != 1 || choose(g, 100) >= braid) continue;
            for (d = 0; d < 4; ++d) {
                next = neighbor(g, i, d, 2); adjacent = neighbor(g, i, d, 1);
                if (open_cell(g, next) && !open_cell(g, adjacent)) { g->cells[adjacent] = g->doc->floor; break; }
            }
        }
}

#ifndef RETRO_GEN_REDUCED
static int noise(int x, int y, unsigned short salt)
{
    return next_seed(next_seed((unsigned short)(salt + x * 257UL + y * 911UL))) >> 8;
}

static int blend(int a, int b, int n, int d)
{
    return (a * (d - n) + b * n) / d;
}

static void terrain(Gen *g, const RetroGenStep *s)
{
    unsigned short salts[4];
    int i, k, value, weights, scale, x, y, gx, gy, top, bottom, weight;
    for (k = 0; k < s->a; ++k) { g->seed = next_seed(g->seed); salts[k] = g->seed; }
    for (i = 0; i < g->size; ++i) {
        value = 0; weights = 0;
        x = i % g->w; y = i / g->w;
        for (k = 0; k < s->a; ++k) {
            scale = s->b >> k;
            if (scale == 0) scale = 1;
            gx = x / scale; gy = y / scale;
            top = blend(noise(gx, gy, salts[k]), noise(gx + 1, gy, salts[k]), x % scale, scale);
            bottom = blend(noise(gx, gy + 1, salts[k]), noise(gx + 1, gy + 1, salts[k]), x % scale, scale);
            weight = 8 >> k;
            value += blend(top, bottom, y % scale, scale) * weight;
            weights += weight;
        }
        value /= weights;
        g->cells[i] = value < s->c ? g->doc->water : value < s->d ? g->doc->floor : g->doc->hill;
    }
}
#endif

static int distance(const Gen *g, int a, int b)
{
    return abs(a % g->w - b % g->w) + abs(a / g->w - b / g->w);
}

static int object_allowed(const Gen *g, int i, int from_start, int spacing)
{
    int j, previous;
    if (from_start < spacing) return 0;
    for (j = 0; j < g->count; ++j) {
        previous = g->objects[j].y * g->w + g->objects[j].x;
        if (previous == i || distance(g, i, previous) < spacing) return 0;
    }
    return 1;
}

static int place(Gen *g, const RetroGenStep *s, int objects)
{
    int start = find(g, START);
    int count, offset, best, best_distance, i, j, from_start;
    for (count = 0; count < s->b; ++count) {
        offset = !objects && s->d ? 0 : choose(g, g->size);
        best = -1; best_distance = -1;
        for (j = 0; j < g->size; ++j) {
            i = (int)(((unsigned int)j + offset) % (unsigned int)g->size);
            if (g->cells[i] != s->c || i == start) continue;
            from_start = start < 0 ? 0 : distance(g, i, start);
            if (objects && !object_allowed(g, i, from_start, s->d)) continue;
            if (from_start <= best_distance) continue;
            best = i; best_distance = from_start;
            if (objects || !s->d) break;
        }
        if (best < 0) break;
        if (objects) {
            if (g->count == g->capacity) return 0;
            g->objects[g->count].type = s->a;
            g->objects[g->count].x = (unsigned char)(best % g->w);
            g->objects[g->count++].y = (unsigned char)(best / g->w);
        } else g->cells[best] = (unsigned char)(s->a | MARK);
    }
    clear_marks(g);
    return 1;
}

static int floor_percent(const Gen *g, int minimum)
{
    int count = 0, i;
    for (i = 0; i < g->size; ++i) if (g->cells[i] == g->doc->floor) ++count;
    return count * 100L >= (long)g->size * minimum;
}

int retro_gen_run(const RetroGenDoc *doc, unsigned char *tiles, RetroGenObject *objects, unsigned char max_objects)
{
    Gen g;
    const RetroGenStep *s;
    const RetroGenCheck *c;
    int attempt, attempts = 1, i, passed;
    g.doc = doc; g.cells = tiles; g.objects = objects; g.capacity = max_objects;
    g.w = doc->width; g.h = doc->height; g.size = g.w * g.h;
    for (i = 0; i < doc->check_count; ++i)
        if (doc->checks[i].op == 4) attempts = doc->checks[i].a;
    for (attempt = 0; attempt < attempts; ++attempt) {
        g.seed = (unsigned short)(initial_seed + attempt);
        last_seed = g.seed;
        last_count = 0;
        g.count = 0;
        memset(tiles, doc->wall, g.size);
        for (i = 0; i < doc->step_count; ++i) {
            s = &doc->steps[i];
            switch (s->op) {
            case 1: rooms(&g, s); break;
            case 2: connect(&g, s->a, s->b); break;
#ifndef RETRO_GEN_REDUCED
            case 3: split(&g, 1, 1, g.w - 2, g.h - 2, s->a, s->b); break;
            case 4: automaton(&g, s->a, s->b, 512 - (1 << s->c), 512 - (1 << s->d), doc->wall, doc->floor, 1); break;
            case 6: terrain(&g, s); break;
            case 9: automaton(&g, s->a, s->b, s->c | (s->d << 8), s->e | (s->f << 8), doc->floor, doc->wall, 0); break;
#endif
            case 5: maze(&g, s->a, s->b); break;
            case 7: if (!place(&g, s, 0)) return -2; break;
            case 8: if (!place(&g, s, 1)) return -2; break;
            default: return -3;
            }
        }
        passed = 1;
        for (i = 0; i < doc->check_count; ++i) {
            c = &doc->checks[i];
            if (c->op == 1) passed &= connect(&g, 0, 0);
        }
        for (i = 0; i < doc->check_count; ++i) {
            c = &doc->checks[i];
            if (c->op == 2) passed &= reachable(&g, c->a, c->b);
            if (c->op == 3) passed &= floor_percent(&g, c->a);
        }
        last_count = (unsigned char)g.count;
        if (passed) return g.count;
    }
    return -1;
}
