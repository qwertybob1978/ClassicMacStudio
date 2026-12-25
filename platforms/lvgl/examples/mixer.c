/*
 * Colour mixer: three sliders set the colour of a swatch. On a 1-bit screen the numbers still follow the sliders.
 * Controls in form order: Red/Green/Blue labels, their three sliders, the swatch and the value line.
 */
#include "lvgl.h"

static lv_obj_t *slider[3], *swatch, *value;

static void update(void)
{
    int red = (int)lv_slider_get_value(slider[0]);
    int green = (int)lv_slider_get_value(slider[1]);
    int blue = (int)lv_slider_get_value(slider[2]);
    lv_obj_set_style_bg_color(swatch, lv_color_make((uint8_t)red, (uint8_t)green, (uint8_t)blue), LV_PART_MAIN);
    lv_label_set_text_fmt(value, "R %d  G %d  B %d  #%02X%02X%02X", red, green, blue, red, green, blue);
}

static void on_slide(lv_event_t *event)
{
    (void)event;
    update();
}

void form_ready(void)
{
    static const int start[3] = { 32, 160, 224 };
    lv_obj_t *screen = lv_scr_act();
    int i;
    swatch = lv_obj_get_child(screen, 6);
    value = lv_obj_get_child(screen, 7);
    lv_obj_set_style_bg_opa(swatch, LV_OPA_COVER, LV_PART_MAIN);   /* the designer's buttons are outlines */
    for (i = 0; i < 3; i++) {
        slider[i] = lv_obj_get_child(screen, 3 + i);
        lv_slider_set_range(slider[i], 0, 255);
        lv_slider_set_value(slider[i], start[i], LV_ANIM_OFF);
        lv_obj_add_event_cb(slider[i], on_slide, LV_EVENT_VALUE_CHANGED, NULL);
    }
    update();
}
