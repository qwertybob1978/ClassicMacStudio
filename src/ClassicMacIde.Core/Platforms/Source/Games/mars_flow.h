
#ifndef CMS_MARS_FLOW_H
#define CMS_MARS_FLOW_H

#define MARS_CELLS (MARS_SIZE * MARS_SIZE)
#define MARS_NO_CELL 65535U
#if MARS_COMPACT
#define MARS_FLOW_QUEUE 64
#else
#define MARS_FLOW_QUEUE 256
#endif

#if defined(MARS_EDITION_IIE) && defined(__CC65__)
#pragma bss-name(push, "LOWBSS")
#include "retro_aux.h"
static unsigned char mars_aux_rows[4][16];
static unsigned char mars_aux_tags[4], mars_aux_page, mars_aux_online;
#endif
static unsigned char mars_occ[MARS_CELLS];
static unsigned char mars_flow[(MARS_CELLS + 3) / 4], mars_flow_seen[(MARS_CELLS + 7) / 8];
static unsigned short mars_queue[MARS_FLOW_QUEUE], mars_head, mars_count, mars_tail, mars_flow_goal, mars_sweep;
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
#pragma bss-name(pop)
#endif
static unsigned char mars_overflow, mars_changed;
static unsigned char mars_size, mars_shift;
static const unsigned char *mars_terrain_data;
#if defined(MARS_EDITION_ULTIMATE) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
#include "u64_reu.h"
static unsigned long mars_reu_offset;
static unsigned char mars_reu_rows[4][32], mars_reu_tags[4];
static void mars_reu_map(unsigned long offset)
{
    mars_reu_offset = offset;
    memset(mars_reu_tags, 255, sizeof(mars_reu_tags));
}
#endif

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
    return (unsigned char)(id & (MARS_SIZE - 1));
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
#if defined(MARS_EDITION_IIE) && defined(__CC65__)
    unsigned char aux_row, aux_slot;
    if (mars_aux_page) {
        aux_row = (unsigned char)(id >> 5);
        aux_slot = aux_row & 3;
        if (mars_aux_tags[aux_slot] != aux_row) {
            retro_aux_read((unsigned long)mars_aux_page * 256 + (unsigned int)aux_row * 16, mars_aux_rows[aux_slot], 16);
            mars_aux_tags[aux_slot] = aux_row;
        }
        data = mars_aux_rows[aux_slot][(id >> 1) & 15];
    } else
#endif
#if defined(MARS_EDITION_ULTIMATE) && defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
    unsigned char row, slot;
    if (mars_reu_offset) {
        row = mars_cell_y(id); slot = row & 3;
        if (mars_reu_tags[slot] != row) {
            reu_fetch(mars_reu_rows[slot], mars_reu_offset + (unsigned long)row * 32, 32);
            mars_reu_tags[slot] = row;
        }
        data = mars_reu_rows[slot][mars_cell_x(id) >> 1];
    } else
#endif
    data = mars_terrain_data[id >> 1];
    return (unsigned char)((data >> ((id & 1) << 2)) & 15);
}

static unsigned char mars_ground(unsigned int id)
{
    unsigned char tile = mars_tile(id);
    return tile != 5 && tile != 6;
}

static unsigned int mars_neighbor(unsigned int id, unsigned char dir)
{
    if (dir == 0) return id < mars_size ? MARS_NO_CELL : id - mars_size;
    if (dir == 1) return mars_cell_x(id) == mars_size - 1 ? MARS_NO_CELL : id + 1;
    if (dir == 2) return id + mars_size >= (unsigned int)mars_size * mars_size ? MARS_NO_CELL : id + mars_size;
    return mars_cell_x(id) ? id - 1 : MARS_NO_CELL;
}

static void mars_flow_start(unsigned int goal)
{
    memset(mars_flow_seen, 0, sizeof(mars_flow_seen));
    mars_overflow = mars_changed = 0;
    mars_sweep = mars_head = 0;
    mars_queue[0] = mars_flow_goal = goal;
    mars_count = mars_tail = 1;
    mars_set_bit(mars_flow_seen, goal);
}

static void mars_flow_expand(unsigned int origin, unsigned char enqueue)
{
    unsigned char d, shift;
    unsigned int cell;
    for (d = 0; d < 4; ++d) {
        cell = mars_neighbor(origin, d);
        if (cell == MARS_NO_CELL || mars_bit(mars_flow_seen, cell) || !mars_ground(cell) || (mars_occ[cell] & 128)) continue;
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

static void mars_flow_tick(void)
{
    unsigned int limit = (unsigned int)mars_size * mars_size, cell;
    unsigned char budget = MARS_COMPACT ? 32 : 128;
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
        } else break;
    }
}

static unsigned int mars_flow_next(unsigned int start)
{
    if (start == mars_flow_goal || !mars_bit(mars_flow_seen, start)) return MARS_NO_CELL;
    return mars_neighbor(start, (unsigned char)((mars_flow[start >> 2] >> ((start & 3) << 1)) & 3));
}
#endif
