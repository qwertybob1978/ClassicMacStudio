/*
 * Task list: check boxes, a progress bar and a "Clear" button.
 * Controls in form order: four check boxes, the bar, the count line, Clear.
 */
#include "lvgl.h"

#define TASKS 4

static lv_obj_t *box[TASKS], *bar, *count;

static void update(void)
{
    int i, done = 0;
    for (i = 0; i < TASKS; i++) if (lv_obj_has_state(box[i], LV_STATE_CHECKED)) done++;
    lv_bar_set_value(bar, done, LV_ANIM_OFF);
    lv_label_set_text_fmt(count, "%d of %d done", done, TASKS);
}

static void on_check(lv_event_t *event)
{
    (void)event;
    update();
}

void OnClearClick(void)
{
    int i;
    for (i = 0; i < TASKS; i++) lv_obj_clear_state(box[i], LV_STATE_CHECKED);
    update();
}

void form_ready(void)
{
    lv_obj_t *screen = lv_scr_act();
    int i;
    for (i = 0; i < TASKS; i++) {
        box[i] = lv_obj_get_child(screen, i);
        lv_obj_add_event_cb(box[i], on_check, LV_EVENT_VALUE_CHANGED, NULL);
    }
    bar = lv_obj_get_child(screen, TASKS);
    count = lv_obj_get_child(screen, TASKS + 1);
    lv_bar_set_range(bar, 0, TASKS);
    update();
}
