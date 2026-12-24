
#if !defined(RETRO_TEST_HOOKS)
extern unsigned char retro_mars_pointer(short *x, short *y);
#endif
static void mars_native_open(void)
{
    mars_map_left = 0; mars_map_top = 1; mars_columns = 24; mars_rows = 20;
}
static void mars_native_stage(void) {}
static void mars_native_close(void) {}
static unsigned char mars_native_pointer(short *x, short *y)
{
#if !defined(RETRO_TEST_HOOKS)
    return retro_mars_pointer(x, y);
#else
    (void)x; (void)y; return 0;
#endif
}
static void mars_native_panel(unsigned char update)
{
    short progress;
    if (update) {
        retro_gfx_text(0, 0, 7, "AURELIAN TACTICAL  /  RED SECTOR");
        retro_gfx_fill(193, 14, 63, 2, 6);
        retro_gfx_frame(199, 19, 42, 42, 3);
        mars_text_num(24, 8, "CR", mars_sides[0].credits, 7, 8);
        mars_text_num(24, 9, mars_sides[0].power < 0 ? "LOW" : "POW", (unsigned short)abs(mars_sides[0].power), 3, 8);
        if (mars_menu || mars_ctx) mars_menu_draw(24, 11, 9);
        else {
            retro_gfx_text(24, 11, 3, "B YARD  ");
            retro_gfx_text(24, 12, 3, "F GROUP ");
            retro_gfx_text(24, 13, 3, "A ORDER ");
            retro_gfx_text(24, 14, 3, "H MINE  ");
            retro_gfx_text(24, 15, 3, "R TECH  ");
            retro_gfx_text(24, 16, 3, "        ");
            retro_gfx_text(24, 17, 3, "        ");
            retro_gfx_text(24, 18, 3, "        ");
            retro_gfx_text(24, 19, 3, "        ");
        }
        retro_gfx_frame(196, 163, 56, 5, 12);
        progress = mars_sides[0].queue.type == MARS_NONE ? 0 :
            (short)(54UL * (mars_stats[mars_sides[0].queue.type].time - mars_sides[0].queue.left) /
                mars_stats[mars_sides[0].queue.type].time);
        retro_gfx_fill(197, 164, 54, 3, 0);
        if (progress) retro_gfx_fill(197, 164, progress, 3, 3);
        mars_status(22, 3);
    }
    mars_radar(200, 20, 40);
}
#define MARS_RADAR_X 200
#define MARS_RADAR_Y 20
#define MARS_RADAR_SPAN 40
#define MARS_MENU_ROW 11
#define MARS_FRAME_DIVISOR 5
#define MARS_CAPTION "SHIFTER TACTICAL CONSOLE"
