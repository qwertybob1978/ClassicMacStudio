/*
 * LVGL forms as programs of the desktop (see dwm_lvgl_app.h). A program builds its widgets on a "form" object that
 * takes the place of the screen; the window is then opened around the widgets. Callbacks and LVGL timers run in the
 * shell task, which owns LVGL's time; the program's own task waits for keys and for the window to close.
 *
 * Keys of the focused form go to its widgets through a keypad input device: Tab moves to the next widget, the arrows
 * and Enter work it.
 */
#include <string.h>

#include "gui.h"
#include "dwm_internal.h"

#define KEY_QUEUE 16

static unsigned long keys[KEY_QUEUE];
static unsigned char key_head, key_tail, key_down;
static lv_indev_t *keypad;
static lv_indev_drv_t keypad_driver;

static void read_keypad(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    static uint32_t last;
    (void)driver;
    data->state = LV_INDEV_STATE_RELEASED;
    if (key_down) {                                  /* the release of the key reported last time */
        key_down = 0;
    } else if (key_head != key_tail) {
        last = keys[key_tail];
        key_tail = (unsigned char)((key_tail + 1) % KEY_QUEUE);
        data->state = LV_INDEV_STATE_PRESSED;
        key_down = 1;
    }
    data->key = last;
}

void dwm_lvgl_initialize(void)
{
    lv_disp_t *display = lv_disp_get_default();
    lv_disp_set_theme(display, lv_theme_mono_init(display, false, &lv_font_unscii_8));
    lv_indev_drv_init(&keypad_driver);
    keypad_driver.type = LV_INDEV_TYPE_KEYPAD;
    keypad_driver.read_cb = read_keypad;
    keypad = lv_indev_drv_register(&keypad_driver);
}

lv_obj_t *dwm_form_screen(void)
{
    DwmSlot *slot = dwm_self();
    if (slot != NULL && slot->form != NULL) return slot->form;
    /* A callback or a timer, in the shell task: the form that has the keys is the one being used. */
    {
        DwmWindow *top = dwm_top_window();
        if (top != NULL && top->slot->form != NULL) return top->slot->form;
    }
    return lv_scr_act();
}

/* A DOS form is designed white on black: in a window black is the face of the window and white its text. Every other
 * colour is the palette entry nearest to it. */
lv_color_t dwm_form_hex(unsigned long rgb)
{
    lv_color_t colour;
    if (rgb == 0) colour.full = dwm_theme[DWM_C_FACE];
    else if (rgb == 0xFFFFFFUL) colour.full = dwm_theme[DWM_C_TEXT];
    else colour.full = dwm_rgb((unsigned char)(rgb >> 16), (unsigned char)(rgb >> 8), (unsigned char)rgb);
    return colour;
}

static int timer_known(lv_timer_t *const *list, int count, const lv_timer_t *timer)
{
    int i;
    for (i = 0; i < count; ++i)
        if (list[i] == timer) return 1;
    return 0;
}

static lv_timer_t *timers_before[DWM_TIMERS_SEEN];
static int timers_before_count;

void dwm_form_open(void)
{
    DwmSlot *slot = dwm_self();
    lv_timer_t *timer;

    dwm_lock();                                      /* held until dwm_form_ready() */
    timers_before_count = 0;
    for (timer = lv_timer_get_next(NULL); timer != NULL && timers_before_count < DWM_TIMERS_SEEN;
         timer = lv_timer_get_next(timer))
        timers_before[timers_before_count++] = timer;
    slot->form = lv_obj_create(lv_scr_act());
    lv_obj_remove_style_all(slot->form);
    lv_obj_add_flag(slot->form, LV_OBJ_FLAG_HIDDEN);
    lv_obj_clear_flag(slot->form, LV_OBJ_FLAG_SCROLLABLE);
    lv_obj_set_size(slot->form, lv_pct(100), lv_pct(100));
    lv_obj_set_style_text_color(slot->form, dwm_form_hex(0xFFFFFFUL), 0);
}

static void on_form_press(lv_event_t *e) { dwm_focus((DwmWindow *)lv_event_get_user_data(e)); }

void dwm_form_ready(void)
{
    DwmSlot *slot = dwm_self();
    DwmWindow *window;
    lv_timer_t *timer;
    lv_coord_t width = 64, height = 32;
    uint32_t i, count;
    int timers = 0;

    for (timer = lv_timer_get_next(NULL); timer != NULL && timers < DWM_FORM_TIMERS; timer = lv_timer_get_next(timer))
        if (!timer_known(timers_before, timers_before_count, timer)) slot->timers[timers++] = timer;

    lv_obj_update_layout(slot->form);
    count = lv_obj_get_child_cnt(slot->form);
    for (i = 0; i < count; ++i) {
        lv_obj_t *child = lv_obj_get_child(slot->form, (int32_t)i);
        lv_coord_t right = (lv_coord_t)(lv_obj_get_x(child) + lv_obj_get_width(child) + 8);
        lv_coord_t bottom = (lv_coord_t)(lv_obj_get_y(child) + lv_obj_get_height(child) + 8);
        if (right > width) width = right;
        if (bottom > height) height = bottom;
    }
    width = (lv_coord_t)((width + 7) & ~7);

    window = dwm_open(slot->app->title, width, height);
    if (window == NULL) {
        dwm_unlock();
        dwm_exit();
    }
    lv_obj_add_event_cb(slot->form, on_form_press, LV_EVENT_PRESSED, window);
    lv_obj_set_parent(slot->form, (lv_obj_t *)dwm_client(window));
    lv_obj_set_pos(slot->form, 0, 0);
    /* The form keeps its designed size: resizing the window clips it or leaves room around it. */
    lv_obj_set_size(slot->form, width, height);
    lv_obj_clear_flag(slot->form, LV_OBJ_FLAG_HIDDEN);
    /* Only now: LVGL does not give the focus to a hidden widget. */
    slot->group = lv_group_create();
    for (i = 0; i < count; ++i) {
        lv_obj_t *child = lv_obj_get_child(slot->form, (int32_t)i);
        if (lv_obj_is_group_def(child)) lv_group_add_obj(slot->group, child);
        if (lv_obj_check_type(child, &lv_btn_class)) {
            /* The designer draws buttons as outlines: here they are Windows 95 buttons. */
            lv_obj_set_style_border_width(child, 0, LV_PART_MAIN);
            dwm_bevel(child);
        }
        lv_obj_add_event_cb(child, on_form_press, LV_EVENT_PRESSED, window);
    }
    dwm_unlock();
}

void dwm_form_step(void)
{
    DwmSlot *slot = dwm_self();
    DwmEvent event;
    uint32_t key;

    switch (dwm_wait(slot->window, &event, 30)) {
    case DWM_EV_CLOSE:
        dwm_exit();
        break;
    case DWM_EV_KEY:
        switch (event.code) {
        case 9: key = LV_KEY_NEXT; break;
        case 13: key = LV_KEY_ENTER; break;
        case 27: key = LV_KEY_ESC; break;
        case 8: key = LV_KEY_BACKSPACE; break;
        case 0x10F: key = LV_KEY_PREV; break;        /* Shift+Tab */
        case DWM_KEY_UP: key = LV_KEY_UP; break;
        case DWM_KEY_DOWN: key = LV_KEY_DOWN; break;
        case DWM_KEY_LEFT: key = LV_KEY_LEFT; break;
        case DWM_KEY_RIGHT: key = LV_KEY_RIGHT; break;
        default: key = event.code < 0x100 ? (uint32_t)event.code : 0; break;
        }
        if (key == 0) break;
        dwm_lock();
        lv_indev_set_group(keypad, slot->group);
        keys[key_head] = key;
        key_head = (unsigned char)((key_head + 1) % KEY_QUEUE);
        dwm_unlock();
        break;
    default:
        break;
    }
}

/* The window goes away: its timers and keyboard group must go with it. Called with the lock held. */
void dwm_form_release(DwmSlot *slot)
{
    int i;
    for (i = 0; i < DWM_FORM_TIMERS; ++i) {
        lv_timer_t *timer;
        if (slot->timers[i] == NULL) continue;
        /* The program may have deleted the timer itself. */
        for (timer = lv_timer_get_next(NULL); timer != NULL; timer = lv_timer_get_next(timer))
            if (timer == slot->timers[i]) {
                lv_timer_del(timer);
                break;
            }
        slot->timers[i] = NULL;
    }
    if (slot->group != NULL) {
        if (keypad->group == slot->group) keypad->group = NULL;
        lv_group_del(slot->group);
        slot->group = NULL;
    }
    slot->form = NULL;                               /* a child of the window's frame, deleted with it */
}
