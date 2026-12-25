
#ifndef CMS_MARS_FLOW_H
#define CMS_MARS_FLOW_H

/* Terrain access and path finding. A breadth-first search spreads from a destination over the map and leaves a direction
 * (2 bits) in every cell it reaches. The search is time sliced; as soon as it reaches a unit that waits for this
 * destination, the next steps of its route are copied into the unit's own path, so the single field can serve the
 * next request. */
#define MARS_CELLS (MARS_SIZE * MARS_SIZE)
#define MARS_NO_CELL 65535U
#if defined(MARS_EDITION_ULTIMATE)
#define MARS_FLOW_QUEUE 128
#define MARS_FLOW_BUDGET 160
#elif MARS_COMPACT
#define MARS_FLOW_QUEUE 64
#define MARS_FLOW_BUDGET 48
#else
#define MARS_FLOW_QUEUE 256
#define MARS_FLOW_BUDGET 160
#endif
#define MARS_ROW_BYTES ((MARS_SIZE + 1) / 2)

#if defined(MARS_EDITION_IIE) && defined(__CC65__)
#pragma bss-name(push, "LOWBSS")
#endif
#if defined(MARS_EDITION_C128) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
/* The unused RS-232 buffers. */
#define mars_flow ((unsigned char *)0x0C00u)
#define mars_flow_seen ((unsigned char *)0x0D00u)
#define MARS_SEEN_BYTES ((MARS_CELLS + 7) / 8)
#define mars_queue ((unsigned short *)0x0D80u)
#else
static unsigned char mars_flow[(MARS_CELLS + 3) / 4], mars_flow_seen[(MARS_CELLS + 7) / 8];
#define MARS_SEEN_BYTES sizeof(mars_flow_seen)
static unsigned short mars_queue[MARS_FLOW_QUEUE];
#endif
static unsigned short mars_head, mars_count, mars_tail, mars_flow_goal, mars_sweep;
/* The terrain is stored run length encoded. Every edition unpacks it into RAM once per mission, except the Commodore 64
 * Ultimate: its 64 x 64 maps are unpacked a row at a time into a small cache (and kept in the REU when it has one). */
#if defined(MARS_EDITION_ULTIMATE) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
#define MARS_ROW_CACHE 1
#endif
#if defined(MARS_EDITION_VIC) && defined(__C64__) && !defined(RETRO_TEST_HOOKS)
/* RAM below the screen's banks that the program never loads into (BASIC is switched out). */
#define mars_occ ((unsigned char *)0xB000u)
#define mars_terrain_ram ((unsigned char *)0xB400u)
#elif defined(MARS_EDITION_C128) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
/* $1300-$1BFF is free for programs on the C128. */
#define mars_occ ((unsigned char *)0x1300u)
#define mars_terrain_ram ((unsigned char *)0x1700u)
#else
static unsigned char mars_occ[MARS_CELLS];
#ifndef MARS_ROW_CACHE
static unsigned char mars_terrain_ram[MARS_ROW_BYTES * MARS_SIZE];
#endif
#endif
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
#pragma bss-name(pop)
#endif
static unsigned char mars_overflow, mars_changed;
static unsigned char mars_size, mars_shift;
#ifdef MARS_ROW_CACHE
#include "u64_reu.h"
static const unsigned char *mars_row_data[MARS_SIZE];
static unsigned char mars_row_cache[4][MARS_ROW_BYTES], mars_row_tags[4];
static unsigned long mars_reu_offset;
#endif

static const unsigned char *mars_unpack_row(const unsigned char *data, unsigned char *out)
{
    unsigned char x = 0, run, tile;
    while (x < mars_size) {
        tile = *data & 15;
        run = (unsigned char)((*data++ >> 4) + 1);
        do {
            if (x & 1) out[x >> 1] |= (unsigned char)(tile << 4);
            else out[x >> 1] = tile;
            ++x;
        } while (--run);
    }
    return data;
}

static void mars_load_terrain(const unsigned char *data)
{
    unsigned char y;
#ifdef MARS_ROW_CACHE
    for (y = 0; y < mars_size; ++y) {
        mars_row_data[y] = data;
        data = mars_unpack_row(data, mars_row_cache[0]);
    }
    memset(mars_row_tags, 255, sizeof(mars_row_tags));
    mars_reu_offset = 0;
#else
    for (y = 0; y < mars_size; ++y)
        data = mars_unpack_row(data, mars_terrain_ram + (unsigned int)y * (mars_size >> 1));
#endif
}

static unsigned int mars_cell(unsigned char x, unsigned char y)
{
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
    return (unsigned int)y * MARS_SIZE + x;
#else
    return mars_shift ? ((unsigned int)y << mars_shift) + x : (unsigned int)y * mars_size + x;
#endif
}
static unsigned char mars_cell_x(unsigned int id)
{
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
#if MARS_SIZE & (MARS_SIZE - 1)
    return (unsigned char)(id % MARS_SIZE);
#else
    return (unsigned char)(id & (MARS_SIZE - 1));
#endif
#else
    return (unsigned char)(mars_shift ? id & (mars_size - 1) : id % mars_size);
#endif
}
static unsigned char mars_cell_y(unsigned int id)
{
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
    return (unsigned char)(id / MARS_SIZE);
#else
    return (unsigned char)(mars_shift ? id >> mars_shift : id / mars_size);
#endif
}
static unsigned char mars_bit(const unsigned char *bits, unsigned int id)
{
    return bits[id >> 3] & (1U << (id & 7));
}
static void mars_set_bit(unsigned char *bits, unsigned int id) { bits[id >> 3] |= (unsigned char)(1U << (id & 7)); }

static unsigned char mars_tile(unsigned int id)
{
    unsigned char data;
#ifdef MARS_ROW_CACHE
    unsigned char row = mars_cell_y(id), slot = row & 3;
    if (mars_row_tags[slot] != row) {
        if (mars_reu_offset) reu_fetch(mars_row_cache[slot], mars_reu_offset + (unsigned long)row * MARS_ROW_BYTES, MARS_ROW_BYTES);
        else mars_unpack_row(mars_row_data[row], mars_row_cache[slot]);
        mars_row_tags[slot] = row;
    }
    data = mars_row_cache[slot][mars_cell_x(id) >> 1];
#else
    data = mars_terrain_ram[id >> 1];
#endif
    return (unsigned char)((data >> ((id & 1) << 2)) & 15);
}

static unsigned char mars_ground(unsigned int id)
{
    unsigned char tile = mars_tile(id);
    return tile != 5 && tile != 6;
}

/* Ground that no building stands on. Units are not walls: they move out of each other's way. */
static unsigned char mars_open(unsigned int id) { return !(mars_occ[id] & 128) && mars_ground(id); }

static unsigned int mars_neighbor(unsigned int id, unsigned char dir)
{
    if (dir == 0) return id < mars_size ? MARS_NO_CELL : id - mars_size;
    if (dir == 1) return mars_cell_x(id) == mars_size - 1 ? MARS_NO_CELL : id + 1;
    if (dir == 2) return id + mars_size >= (unsigned int)mars_size * mars_size ? MARS_NO_CELL : id + mars_size;
    return mars_cell_x(id) ? id - 1 : MARS_NO_CELL;
}

static void mars_flow_source(unsigned int cell)
{
    mars_set_bit(mars_flow_seen, cell);
    mars_queue[mars_tail] = cell;
    mars_tail = (mars_tail + 1) & (MARS_FLOW_QUEUE - 1);
    ++mars_count;
}

/* A destination that is a building stands for all of its cells. */
static unsigned char mars_is_goal(unsigned int cell)
{
    return cell == mars_flow_goal ||
        ((mars_occ[mars_flow_goal] & 128) && mars_occ[cell] == mars_occ[mars_flow_goal]);
}

static void mars_flow_start(unsigned int goal)
{
    unsigned int cell, limit = (unsigned int)mars_size * mars_size;
    memset(mars_flow_seen, 0, MARS_SEEN_BYTES);
    mars_overflow = mars_changed = 0;
    mars_sweep = mars_head = mars_tail = mars_count = 0;
    mars_flow_goal = goal;
    if (mars_occ[goal] & 128) {
        for (cell = goal; cell < limit && cell < goal + 4U * mars_size; ++cell)
            if (mars_occ[cell] == mars_occ[goal]) mars_flow_source(cell);
    } else mars_flow_source(goal);
}

static void mars_flow_expand(unsigned int origin, unsigned char enqueue)
{
    unsigned char d, shift;
    unsigned int cell;
    for (d = 0; d < 4; ++d) {
        cell = mars_neighbor(origin, d);
        if (cell == MARS_NO_CELL || mars_bit(mars_flow_seen, cell) || !mars_open(cell)) continue;
        shift = (unsigned char)((cell & 3) << 1);
        mars_flow[cell >> 2] = (unsigned char)((mars_flow[cell >> 2] & ~(3U << shift)) | (((d + 2U) & 3U) << shift));
        mars_set_bit(mars_flow_seen, cell);
        mars_changed = 1;
        if (!enqueue) continue;
        if (mars_count == MARS_FLOW_QUEUE) mars_overflow = 1;
        else {
            mars_queue[mars_tail] = cell;
            mars_tail = (mars_tail + 1) & (MARS_FLOW_QUEUE - 1);
            ++mars_count;
        }
    }
}

/* Spreads the search by a slice. Returns 0 once every reachable cell has its direction. */
static unsigned char mars_flow_spread(void)
{
    unsigned int limit = (unsigned int)mars_size * mars_size, cell;
    unsigned char budget = MARS_FLOW_BUDGET;
    while (budget-- != 0) {
        if (mars_count) {
            cell = mars_queue[mars_head];
            mars_head = (mars_head + 1) & (MARS_FLOW_QUEUE - 1);
            --mars_count;
            mars_flow_expand(cell, 1);
        } else if (mars_overflow) {
            if (mars_bit(mars_flow_seen, mars_sweep)) mars_flow_expand(mars_sweep, 0);
            if (++mars_sweep >= limit) {
                mars_sweep = 0;
                mars_overflow = mars_changed;
                mars_changed = 0;
            }
        } else return 0;
    }
    return 1;
}

static unsigned char mars_flow_direction(unsigned int cell)
{
    return (unsigned char)((mars_flow[cell >> 2] >> ((cell & 3) << 1)) & 3);
}

static unsigned int mars_flow_next(unsigned int start)
{
    if (mars_is_goal(start) || !mars_bit(mars_flow_seen, start)) return MARS_NO_CELL;
    return mars_neighbor(start, mars_flow_direction(start));
}
#endif
