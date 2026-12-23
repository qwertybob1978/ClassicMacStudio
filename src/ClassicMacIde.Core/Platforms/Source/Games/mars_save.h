/* Save and load a battle. The file holds the mission, the clock and every mutable table; the terrain is constant and the
 * occupancy map and the path field are rebuilt on load. Press P to save and O to load. The Apple IIe and stock Commodore 64 editions have no room
 * for a file layer and does not offer it. */
#ifndef CMS_MARS_SAVE_H
#define CMS_MARS_SAVE_H

#if !defined(MARS_EDITION_IIE) && !defined(MARS_EDITION_VIC)
#define MARS_SAVE_ENABLED 1
#define MARS_SAVE_MAGIC 0x4D53U
#define MARS_SAVE_VERSION 1

#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
#include <cbm.h>
static int mars_io_open(unsigned char write)
{
    cbm_close(2);
    return cbm_open(2, 8, 2, write ? "@0:mars.sav,s,w" : "mars.sav,s,r") == 0;
}
static int mars_io_rw(void *data, unsigned int size, unsigned char write)
{
    return write ? cbm_write(2, data, size) == (int)size : cbm_read(2, data, size) == (int)size;
}
static void mars_io_close(void) { cbm_close(2); }
#else
#include <stdio.h>
static FILE *mars_io_file;
static int mars_io_open(unsigned char write)
{
    mars_io_file = fopen("mars.sav", write ? "wb" : "rb");
    return mars_io_file != 0;
}
static int mars_io_rw(void *data, unsigned int size, unsigned char write)
{
    return (write ? fwrite(data, 1, size, mars_io_file) : fread(data, 1, size, mars_io_file)) == size;
}
static void mars_io_close(void) { if (mars_io_file) fclose(mars_io_file); mars_io_file = 0; }
#endif

#define MARS_IO(object) (mars_io_rw(&(object), sizeof(object), write))

static unsigned char mars_save_tables(unsigned char write)
{
    unsigned char ok = 1;
    ok = ok && MARS_IO(mars_actors) && MARS_IO(mars_sides) && MARS_IO(mars_ore) && MARS_IO(mars_fog);
    ok = ok && MARS_IO(mars_selection) && MARS_IO(mars_groups);
    ok = ok && MARS_IO(mars_ticks) && MARS_IO(mars_due) && MARS_IO(mars_enemy_goal) && MARS_IO(mars_rng);
    ok = ok && MARS_IO(mars_decision) && MARS_IO(mars_wave) && MARS_IO(mars_plan) && MARS_IO(mars_call);
    ok = ok && MARS_IO(mars_heads) && MARS_IO(mars_cursor_x) && MARS_IO(mars_cursor_y);
    return ok;
}

/* Returns 1 when the battle was written (mission 0 or 1 is stored first so a load can pick the map). */
static unsigned char mars_save_game(void)
{
    unsigned short head[3];
    unsigned char ok;
    const unsigned char write = 1;
    head[0] = MARS_SAVE_MAGIC; head[1] = (MARS_SAVE_VERSION << 8) | mars_mission; head[2] = (unsigned short)(MARS_CAP * 256U + MARS_SIZE);
    if (!mars_io_open(1)) return 0;
    ok = mars_io_rw(head, sizeof(head), 1) && mars_save_tables(write);
    mars_io_close();
    return ok;
}

static unsigned char mars_load_game(void)
{
    unsigned short head[3];
    unsigned char ok, i;
    const unsigned char write = 0;
    if (!mars_io_open(0)) return 0;
    ok = mars_io_rw(head, sizeof(head), 0) && head[0] == MARS_SAVE_MAGIC && (head[1] >> 8) == MARS_SAVE_VERSION &&
         head[2] == (unsigned short)(MARS_CAP * 256U + MARS_SIZE);
    if (ok) {
        mars_reset((unsigned char)(head[1] & 255), 0);
        ok = mars_save_tables(write);
        if (!ok) mars_reset((unsigned char)(head[1] & 255), 0);
    }
    mars_io_close();
    if (!ok) return 0;
    memset(mars_occ, 0, sizeof(mars_occ));
    for (i = 0; i < MARS_CAP; ++i)
        if (mars_actors[i].hp) mars_occupy(i, (unsigned char)(i + 1 + (mars_stats[mars_actors[i].type].structure ? 128 : 0)));
    memset(mars_flow_seen, 0, sizeof(mars_flow_seen));
    mars_head = mars_count = 0; mars_flow_goal = MARS_NO_CELL; mars_overflow = 0;
    mars_event = MARS_EVENT_NONE; mars_end = -1;
    mars_placing = MARS_NONE; mars_armed = 0; mars_menu = 0;
    mars_center(mars_cursor_x, mars_cursor_y);
    return 1;
}
#endif
#endif
