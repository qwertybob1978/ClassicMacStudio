
static void mars_native_open(void)
{
    mars_map_left = 0; mars_map_top = 0; mars_columns = 24; mars_rows = 21;
}
static void mars_native_stage(void) {}
static void mars_native_close(void) {}
static unsigned char mars_native_pointer(short *x, short *y)
{
#if defined(__DOS__) && !defined(RETRO_TEST_HOOKS)
    RetroGfxMouse mouse;
    if (retro_gfx_mouse(&mouse) && mouse.inside) { *x = mouse.x; *y = mouse.y; return mouse.buttons & 3; }
#else
    (void)x; (void)y;
#endif
    return 0;
}
static void mars_native_panel(unsigned char update)
{
    if (update) {
        retro_gfx_frame(192, 0, 64, 168, 12);
        retro_gfx_tile(24, 0, MARS_ART_HEADING_EAGLE);
        retro_gfx_text(25, 0, 7, "LEGION");
        retro_gfx_frame(206, 12, 34, 34, 15);
        mars_text_num(24, 6, "CR", mars_sides[0].credits, 7, 8);
        mars_text_num(24, 7, mars_sides[0].power < 0 ? "-P" : "PW", (unsigned short)abs(mars_sides[0].power), 3, 8);
        if (mars_menu || mars_ctx) mars_menu_draw(24, 9, 10);
        else {
            retro_gfx_text(24, 9, 3, "  BUILD ");
            retro_gfx_text(24, 10, 15, "B  MENU ");
            retro_gfx_text(24, 11, 15, "F  ARMY ");
            retro_gfx_text(24, 12, 15, "A  MOVE ");
            retro_gfx_text(24, 13, 15, "V  MAP  ");
            retro_gfx_text(24, 14, 12, "        ");
            retro_gfx_text(24, 15, 12, "        ");
            if (mars_sides[0].queue.type != MARS_NONE)
                mars_text_num(24, 16, "ETA", mars_sides[0].queue.left / 10, 7, 8);
            else retro_gfx_text(24, 16, 12, "  READY ");
            retro_gfx_text(24, 17, 12, "        ");
            retro_gfx_text(24, 18, 12, "        ");
        }
        mars_status(22, 7);
    }
    mars_radar(207, 13, 32);
}
#define MARS_RADAR_X 207
#define MARS_RADAR_Y 13
#define MARS_RADAR_SPAN 32
#define MARS_MENU_ROW 9
#define MARS_FRAME_DIVISOR 5
#if defined(GFX_HERC)
#define MARS_CAPTION "HERCULES COMMAND POST"
#elif defined(GFX_CGA2) || defined(GFX_CGA4)
#define MARS_CAPTION "CGA COMMAND POST"
#else
#define MARS_CAPTION "VGA COMMAND POST"
#endif
