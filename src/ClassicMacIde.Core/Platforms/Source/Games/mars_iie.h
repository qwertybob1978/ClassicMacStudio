
static void mars_native_open(void)
{
    mars_map_left = 0; mars_map_top = 1; mars_columns = 23; mars_rows = 20;
#if defined(__CC65__)
    mars_aux_online = retro_aux_open() >= 5;
#endif
}
static void mars_native_stage(void)
{
#if defined(__CC65__)
    if (mars_aux_online) {
        mars_aux_page = 1 + mars_mission * 2;
        memset(mars_aux_tags, 255, sizeof(mars_aux_tags));
        retro_aux_write((unsigned long)mars_aux_page * 256, mars_terrain_data, 512);
    }
#endif
}
static void mars_native_close(void) {}
static void mars_native_panel(unsigned char update)
{
    if (update) {
        retro_gfx_text(0, 0, 1, "MARS CONQUEST / HI-RES TELETYPE");
        retro_gfx_line(185, 8, 185, 168, 1);
        mars_text_num(24, 7, "CR", mars_sides[0].credits, 1, 8);
        mars_text_num(24, 8, mars_sides[0].power < 0 ? "-P" : "PW", (unsigned short)abs(mars_sides[0].power), 1, 8);
        if (mars_menu || mars_ctx) mars_menu_draw(24, 10, 8);
        else {
            retro_gfx_text(24, 10, 1, "> BUILD ");
            retro_gfx_text(24, 11, 1, "B LIST  ");
            retro_gfx_text(24, 12, 1, "F GUARD ");
            retro_gfx_text(24, 13, 1, "A ORDER ");
            retro_gfx_text(24, 14, 1, "        ");
            retro_gfx_text(24, 15, 1, "        ");
            retro_gfx_text(24, 16, 1, "        ");
            retro_gfx_text(24, 17, 1, "        ");
        }
        mars_status(22, 1);
    }
    if ((mars_phase & 3) == 0) mars_radar(204, 17, 24);
}
#define MARS_RADAR_X 204
#define MARS_RADAR_Y 17
#define MARS_RADAR_SPAN 24
#define MARS_MENU_ROW 10
#define MARS_FRAME_DIVISOR 5
#define MARS_CAPTION "IIE HI-RES TELETYPE"
