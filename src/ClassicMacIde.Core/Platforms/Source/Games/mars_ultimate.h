
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
#include "u64_reu.h"
#include "u64_detect.h"
#include "u64_turbo.h"
static unsigned char mars_reu_online;
#endif
#define MARS_VIC_POINTER 1
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
extern unsigned char retro_mars_pointer(short *x, short *y);
#define mars_native_pointer retro_mars_pointer
#else
static unsigned char mars_native_pointer(short *x, short *y) { (void)x; (void)y; return 0; }
#endif
static void mars_native_open(void)
{
    mars_map_left = 0; mars_map_top = 1;
    mars_columns = 22 / MARS_TILE_CHARS; mars_rows = 20 / MARS_TILE_CHARS;
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
    mars_reu_online = reu_present();
#ifdef MARS_LARGE
    if (u64_present()) u64_turbo_set(u64_turbo_for_mhz(U64_DEFAULT_BOARD, 48));
#else
    if (u64_present()) u64_turbo_set(u64_turbo_for_mhz(U64_DEFAULT_BOARD, 16));
#endif
#endif
}
static void mars_native_stage(void)
{
#ifdef MARS_ROW_CACHE
    unsigned long offset;
    unsigned char y;
    if (!mars_reu_online) return;
    offset = 0x3000UL + 2048UL * mars_mission;
    for (y = 0; y < mars_size; ++y) {
        mars_unpack_row(mars_row_data[y], mars_row_cache[0]);
        reu_stash(mars_row_cache[0], offset + (unsigned long)y * MARS_ROW_BYTES, MARS_ROW_BYTES);
    }
    memset(mars_row_tags, 255, sizeof(mars_row_tags));
    mars_reu_offset = offset;
#endif
}
static void mars_native_close(void)
{
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
    u64_turbo_restore();
#endif
}
static void mars_native_panel(unsigned char update)
{
    if (update) {
        retro_gfx_text(0, 0, 7, "MARS CONQUEST   /   ULTIMATE OPS");
        mars_text_num(24, 8, "CR", mars_sides[0].credits, 7, 8);
        mars_text_num(24, 9, "ARMY", MARS_CAP, 3, 8);
        if (mars_menu || mars_ctx) mars_menu_draw(24, 11, 10);
        else {
            retro_gfx_text(24, 11, 3, "TACTICAL");
            retro_gfx_text(24, 12, 7, "B  YARD ");
            retro_gfx_text(24, 13, 7, "F  ARMY ");
            retro_gfx_text(24, 14, 7, "V  SCAN ");
            retro_gfx_text(24, 15, 7, "R  TECH ");
            retro_gfx_text(24, 16, 3, "        ");
            retro_gfx_text(24, 17, 3, "        ");
            retro_gfx_text(24, 18, 3, "        ");
            retro_gfx_text(24, 19, 3, "        ");
            retro_gfx_text(24, 20, 3, "        ");
        }
        mars_status(22, 7);
    }
    mars_radar(186, 12, 48);
}
#define MARS_RADAR_X 186
#define MARS_RADAR_Y 12
#define MARS_RADAR_SPAN 48
#define MARS_MENU_ROW 11
#define MARS_FRAME_DIVISOR 5
#define MARS_CAPTION "REU TACTICAL COMMAND"
