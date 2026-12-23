
#define MARS_VIC_POINTER 1
#if defined(__CC65__) && !defined(RETRO_TEST_HOOKS)
extern unsigned char retro_mars_pointer(short *x, short *y);
#define mars_native_pointer retro_mars_pointer
#else
static unsigned char mars_native_pointer(short *x, short *y) { (void)x; (void)y; return 0; }
#endif
static void mars_native_open(void)
{
    mars_map_left = 0; mars_map_top = 1; mars_columns = 24; mars_rows = 19;
}
static void mars_native_stage(void) {}
static void mars_native_close(void) {}
static void mars_native_panel(unsigned char update)
{
    if (update) {
#ifdef MARS_EDITION_C128
        retro_gfx_text(0, 0, 7, "MARS / 128 RECON COMMAND");
#else
        retro_gfx_text(0, 0, 7, "MARS / FRONTIER COMMAND");
#endif
        mars_text_num(24, 7, "CR", mars_sides[0].credits, 7, 8);
        mars_text_num(24, 8, mars_sides[0].power < 0 ? "-P" : "PW", (unsigned short)abs(mars_sides[0].power), 3, 8);
        if (mars_menu || mars_ctx) mars_menu_draw(24, 10, 7);
        else {
            retro_gfx_text(24, 10, 3, "B BUILD ");
            retro_gfx_text(24, 11, 3, "F GUARD ");
            retro_gfx_text(24, 12, 3, "V SCAN  ");
            retro_gfx_text(24, 13, 3, "        ");
            retro_gfx_text(24, 14, 3, "        ");
            retro_gfx_text(24, 15, 3, "        ");
            retro_gfx_text(24, 16, 3, "        ");
        }
        mars_status(21, 7);
        retro_gfx_text(0, 23, 3, "STICK 2 / CURSORS  FIRE SELECT ");
    }
    if ((mars_phase & 3) == 0) mars_radar(204, 18, 24);
}
#define MARS_RADAR_X 204
#define MARS_RADAR_Y 18
#define MARS_RADAR_SPAN 24
#define MARS_MENU_ROW 10
#define MARS_FRAME_DIVISOR 4
#ifdef MARS_EDITION_C128
#define MARS_CAPTION "128 RECON TERMINAL"
#else
#define MARS_CAPTION "VIC-II FIELD TERMINAL"
#endif
