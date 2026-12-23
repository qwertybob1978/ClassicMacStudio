
#if !defined(RETRO_TEST_HOOKS)
extern unsigned char retro_mars_pointer(short *x, short *y);
#endif
static void mars_native_open(void)
{
    mars_map_left = 0; mars_map_top = 2; mars_columns = 24; mars_rows = 20;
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
    if (update) {
        retro_gfx_text(0, 0, 1, "MARS CONQUEST   |   COMMAND DESK");
        retro_gfx_line(0, 12, 255, 12, 1);
        retro_gfx_line(191, 16, 191, 175, 1);
        retro_gfx_frame(202, 19, 34, 34, 1);
        mars_text_num(24, 7, "$", mars_sides[0].credits, 1, 8);
        mars_text_num(24, 8, mars_sides[0].power < 0 ? "-P" : "+P", (unsigned short)abs(mars_sides[0].power), 1, 8);
        if (mars_menu || mars_ctx) mars_menu_draw(24, 10, 9);
        else {
            retro_gfx_text(24, 10, 1, "ORDERS  ");
            retro_gfx_text(24, 11, 1, "B Build ");
            retro_gfx_text(24, 12, 1, "F Select");
            retro_gfx_text(24, 13, 1, "A Attack");
            retro_gfx_text(24, 14, 1, "S Stop  ");
            retro_gfx_text(24, 15, 1, "        ");
            retro_gfx_text(24, 16, 1, "        ");
            if (mars_sides[0].queue.type != MARS_NONE)
                mars_text_num(24, 17, "ETA", mars_sides[0].queue.left / 10, 1, 8);
            else retro_gfx_text(24, 17, 1, "        ");
            retro_gfx_text(24, 18, 1, "        ");
        }
        mars_status(23, 1);
    }
    mars_radar(203, 20, 32);
}
#define MARS_RADAR_X 203
#define MARS_RADAR_Y 20
#define MARS_RADAR_SPAN 32
#define MARS_MENU_ROW 10
#define MARS_FRAME_DIVISOR 6
#define MARS_CAPTION "AURELIAN COMMAND DESK"
