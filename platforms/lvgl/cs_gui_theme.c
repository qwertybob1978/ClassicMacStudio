/*
 * The look of 1-bit displays: LVGL's mono theme (black on white, 1-pixel borders, inverted when pressed, no grey,
 * no shadows) with the unscii pixel font, whose glyphs need no anti-aliasing. The LVGL symbols (check marks, arrows)
 * come from the Montserrat fallback.
 */
#include "cs_gui.h"

#if LV_USE_THEME_MONO && LV_FONT_UNSCII_8

void cs_gui_mono_theme(lv_disp_t *disp)
{
    static lv_font_t font;
    disp->driver->antialiasing = 0;
    /* 8 x 8 pixel cells: about the width the designer's control sizes assume, also on the 640 wide screens */
    font = lv_font_unscii_8;
#if LV_FONT_MONTSERRAT_12
    font.fallback = &lv_font_montserrat_12;
#endif
    lv_disp_set_theme(disp, lv_theme_mono_init(disp, false, &font));
    /* the screen object exists already: give it the theme */
    lv_theme_apply(lv_disp_get_scr_act(disp));
}

#else

void cs_gui_mono_theme(lv_disp_t *disp) { (void)disp; }

#endif
