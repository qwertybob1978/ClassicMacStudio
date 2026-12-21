/* Sample LVGL form for the Amiga runtime: a few of every kind of widget. */
#include "lvgl.h"

static void slider_cb(lv_event_t *e)
{
    lv_obj_t *slider = lv_event_get_target(e);
    lv_obj_t *label = lv_event_get_user_data(e);
    lv_label_set_text_fmt(label, "%d%%", (int)lv_slider_get_value(slider));
}

void form_create(lv_obj_t *screen)
{
    lv_obj_t *title, *btn, *label, *slider, *value, *sw, *cb, *bar, *dd, *arc;

    title = lv_label_create(screen);
    lv_label_set_text(title, "LVGL on the Amiga");
    lv_obj_align(title, LV_ALIGN_TOP_LEFT, 8, 6);

    btn = lv_btn_create(screen);
    lv_obj_set_size(btn, 100, 32);
    lv_obj_align(btn, LV_ALIGN_TOP_LEFT, 8, 30);
    label = lv_label_create(btn);
    lv_label_set_text(label, "Button");
    lv_obj_center(label);

    sw = lv_switch_create(screen);
    lv_obj_align(sw, LV_ALIGN_TOP_LEFT, 120, 34);

    cb = lv_checkbox_create(screen);
    lv_checkbox_set_text(cb, "Check me");
    lv_obj_align(cb, LV_ALIGN_TOP_LEFT, 180, 36);

    slider = lv_slider_create(screen);
    lv_obj_set_width(slider, 180);
    lv_obj_align(slider, LV_ALIGN_TOP_LEFT, 12, 84);
    lv_slider_set_value(slider, 40, LV_ANIM_OFF);
    value = lv_label_create(screen);
    lv_label_set_text(value, "40%");
    lv_obj_align(value, LV_ALIGN_TOP_LEFT, 210, 80);
    lv_obj_add_event_cb(slider, slider_cb, LV_EVENT_VALUE_CHANGED, value);

    bar = lv_bar_create(screen);
    lv_obj_set_size(bar, 180, 14);
    lv_obj_align(bar, LV_ALIGN_TOP_LEFT, 12, 112);
    lv_bar_set_value(bar, 70, LV_ANIM_OFF);

    dd = lv_dropdown_create(screen);
    lv_dropdown_set_options(dd, "OCS\nECS\nAGA\nRTG");
    lv_obj_set_width(dd, 110);
    lv_obj_align(dd, LV_ALIGN_TOP_LEFT, 12, 142);

    arc = lv_arc_create(screen);
    lv_obj_set_size(arc, 80, 80);
    lv_arc_set_value(arc, 60);
    lv_obj_align(arc, LV_ALIGN_TOP_LEFT, 220, 110);
}
