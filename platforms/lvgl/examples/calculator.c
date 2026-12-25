/*
 * Calculator: an LVGL button matrix and a label. Integers only, so it also runs without floating point.
 * The widgets come from the form designer (form.c); they are found here by their order in the form.
 */
#include "lvgl.h"

static const char *keys[] = {
    "7", "8", "9", "/", "\n",
    "4", "5", "6", "*", "\n",
    "1", "2", "3", "-", "\n",
    "C", "0", "=", "+", ""
};

static lv_obj_t *display;
static long total, entry;
static char pending;
static int typing, failed;

static void show(long value)
{
    if (failed) lv_label_set_text(display, "Error");
    else lv_label_set_text_fmt(display, "%ld", value);
}

static void apply(void)
{
    if (!typing) return;
    if (pending == '+') total += entry;
    else if (pending == '-') total -= entry;
    else if (pending == '*') total *= entry;
    else if (pending == '/') { if (entry) total /= entry; else failed = 1; }
    else total = entry;
    typing = 0;
}

static void on_key(lv_event_t *event)
{
    lv_obj_t *matrix = lv_event_get_target(event);
    uint16_t button = lv_btnmatrix_get_selected_btn(matrix);
    const char *text;
    if (button == LV_BTNMATRIX_BTN_NONE) return;
    text = lv_btnmatrix_get_btn_text(matrix, button);
    if (text[0] == 'C') {
        total = entry = 0;
        pending = 0;
        typing = failed = 0;
        show(0);
    } else if (text[0] >= '0' && text[0] <= '9') {
        if (!typing) { entry = 0; typing = 1; failed = 0; }
        if (entry < 100000000L) entry = entry * 10 + (text[0] - '0');
        show(entry);
    } else {
        apply();
        pending = text[0] == '=' ? 0 : text[0];
        show(total);
    }
}

void form_ready(void)
{
    lv_obj_t *screen = lv_scr_act();
    lv_obj_t *matrix = lv_obj_get_child(screen, 1);
    display = lv_obj_get_child(screen, 0);
    lv_btnmatrix_set_map(matrix, keys);
    lv_obj_add_event_cb(matrix, on_key, LV_EVENT_VALUE_CHANGED, NULL);
    show(0);
}
