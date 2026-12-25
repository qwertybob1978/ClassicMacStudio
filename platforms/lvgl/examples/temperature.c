/*
 * Temperature converter: a slider in Celsius, shown in Fahrenheit and Kelvin, with three preset buttons.
 * Controls in form order: title, slider, the C, F and K lines, Freezing, Body, Boiling.
 */
#include "lvgl.h"

static lv_obj_t *slider, *line[3];

static void update(void)
{
    int celsius = (int)lv_slider_get_value(slider);
    int tenths = celsius * 18 + 320;              /* Fahrenheit x 10 */
    int size = tenths < 0 ? -tenths : tenths;
    lv_label_set_text_fmt(line[0], "Celsius     %d", celsius);
    lv_label_set_text_fmt(line[1], "Fahrenheit  %s%d.%d", tenths < 0 ? "-" : "", size / 10, size % 10);
    lv_label_set_text_fmt(line[2], "Kelvin      %d.15", celsius + 273);
}

static void on_slide(lv_event_t *event)
{
    (void)event;
    update();
}

static void set(int celsius)
{
    lv_slider_set_value(slider, celsius, LV_ANIM_OFF);
    update();
}

void OnFreezingClick(void) { set(0); }
void OnBodyClick(void) { set(37); }
void OnBoilingClick(void) { set(100); }

void form_ready(void)
{
    lv_obj_t *screen = lv_scr_act();
    int i;
    slider = lv_obj_get_child(screen, 1);
    for (i = 0; i < 3; i++) line[i] = lv_obj_get_child(screen, 2 + i);
    lv_slider_set_range(slider, -40, 120);
    lv_obj_add_event_cb(slider, on_slide, LV_EVENT_VALUE_CHANGED, NULL);
    set(20);
}
