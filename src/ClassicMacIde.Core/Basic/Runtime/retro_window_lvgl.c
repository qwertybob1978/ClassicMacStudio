/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* retro_window with real LVGL 8.3 widgets. The runtime of the platform owns main() and calls form_create(); this file
 * answers with the program's rwin_main() and drives the display through lvgl_host.h while rwin_wait() waits.
 * Character cells become cells of at most 8 x 16 pixels. A window is one screen: title and menus on the first row. */
#include <stdlib.h>
#include <string.h>
#include "lvgl.h"
#include "lvgl_host.h"
#include "retro_window_priv.h"

int rwin_main(void);

static lv_obj_t *root;
static lv_obj_t *widgets[RWIN_MAX_CONTROLS];
static lv_obj_t *heading;
static int cell_width = 8, cell_height = 16;
static unsigned char updating, answered;
static int answer;

static lv_color_t colour(unsigned char index)
{
    static const uint32_t rgb[16] = { 0x000000, 0x0000AA, 0x00AA00, 0x00AAAA, 0xAA0000, 0xAA00AA, 0xAA5500, 0xAAAAAA,
                                      0x555555, 0x5555FF, 0x55FF55, 0x55FFFF, 0xFF5555, 0xFF55FF, 0xFFFF55, 0xFFFFFF };
    return lv_color_hex(rgb[index & 15]);
}

static int id_of(lv_event_t *e)
{
    return (int)(intptr_t)lv_event_get_user_data(e);
}

static void set_value(int id, int value)
{
    int before = rwin_controls[id].value;
    rwin_set(id, RWIN_P_VALUE, value);
    if (rwin_controls[id].value != before) rwin_push(RWIN_CHANGE, id, 0);
}

static void on_key(lv_event_t *e)
{
    int key = (int)lv_event_get_key(e);
    if (key == LV_KEY_UP) key = RCON_KEY_UP;
    else if (key == LV_KEY_DOWN) key = RCON_KEY_DOWN;
    else if (key == LV_KEY_LEFT) key = RCON_KEY_LEFT;
    else if (key == LV_KEY_RIGHT) key = RCON_KEY_RIGHT;
    else if (key == LV_KEY_NEXT) return;
    rwin_push(RWIN_KEY, -1, key);
}

static void on_clicked(lv_event_t *e)
{
    rwin_push(RWIN_CLICK, id_of(e), 0);
}

static void on_checked(lv_event_t *e)
{
    int id = id_of(e);
    if (updating) return;
    rwin_push(RWIN_CLICK, id, 0);
    if (rwin_controls[id].kind == RWIN_RADIO) {
        set_value(id, 1);
        updating = 1;
        lv_obj_add_state(widgets[id], LV_STATE_CHECKED); /* a chosen radio stays chosen */
        updating = 0;
    } else {
        set_value(id, lv_obj_has_state(widgets[id], LV_STATE_CHECKED) ? 1 : 0);
    }
}

static void on_typed(lv_event_t *e)
{
    int id = id_of(e);
    const char *text;
    size_t length;
    if (updating) return;
    text = lv_textarea_get_text(widgets[id]);
    length = strlen(text);
    if (length >= RWIN_TEXT_SIZE) length = RWIN_TEXT_SIZE - 1;
    memcpy(rwin_controls[id].text, text, length);
    rwin_controls[id].text[length] = 0;
    rwin_push(RWIN_CHANGE, id, 0);
}

static void on_enter(lv_event_t *e)
{
    rwin_push(RWIN_SELECT, id_of(e), 0);
}

static void on_slid(lv_event_t *e)
{
    int id = id_of(e);
    if (!updating) set_value(id, (int)lv_slider_get_value(widgets[id]));
}

static void on_row(lv_event_t *e)
{
    int id = id_of(e);
    int row = (int)lv_obj_get_index(lv_event_get_target(e)) + 1;
    if (rwin_controls[id].value == row) {
        rwin_push(RWIN_SELECT, id, 0);
        return;
    }
    rwin_push(RWIN_CLICK, id, 0);
    set_value(id, row);
}

/* The item chosen in a menu: the n-th visible item that follows the menu. */
static void on_menu(lv_event_t *e)
{
    int menu = id_of(e);
    int chosen = (int)lv_dropdown_get_selected(widgets[menu]);
    int i;
    for (i = menu + 1; i < rwin_count_controls; ++i) {
        rwin_control *c = &rwin_controls[i];
        if (!(c->flags & RWIN_F_USED) || c->window != rwin_current) continue;
        if (c->kind == RWIN_MENU) break;
        if (c->kind != RWIN_MENUITEM || !(c->flags & RWIN_F_VISIBLE)) continue;
        if (chosen-- == 0) {
            if (c->flags & RWIN_F_ENABLED) rwin_push(RWIN_CLICK, i, 0);
            break;
        }
    }
}

static void fill_menu(int menu)
{
    static char options[14 * RWIN_TEXT_SIZE];
    int i;
    options[0] = 0;
    for (i = menu + 1; i < rwin_count_controls; ++i) {
        rwin_control *c = &rwin_controls[i];
        if (!(c->flags & RWIN_F_USED) || c->window != rwin_current) continue;
        if (c->kind == RWIN_MENU) break;
        if (c->kind != RWIN_MENUITEM || !(c->flags & RWIN_F_VISIBLE)) continue;
        if (strlen(options) + strlen(c->text) + 3 >= sizeof options) break;
        if (options[0]) strcat(options, "\n");
        if (c->value) strcat(options, "* ");
        strcat(options, c->text);
    }
    lv_dropdown_set_options(widgets[menu], options);
}

static void fill_list(int id)
{
    int row;
    const char *text;
    lv_obj_clean(widgets[id]);
    for (row = 1; (text = rwin_row_text(id, row)) != 0; ++row) {
        lv_obj_t *button = lv_list_add_btn(widgets[id], 0, text);
        lv_obj_set_style_pad_ver(button, 1, 0);
        lv_obj_add_event_cb(button, on_row, LV_EVENT_CLICKED, (void *)(intptr_t)id);
        if (row == rwin_controls[id].value) lv_obj_set_style_bg_color(button, lv_palette_lighten(LV_PALETTE_BLUE, 3), 0);
    }
}

/* Makes a widget agree with its control. */
static void refresh(int id)
{
    rwin_control *c = &rwin_controls[id];
    lv_obj_t *w = widgets[id];
    if (!w) return;
    updating = 1;
    switch (c->kind) {
    case RWIN_LABEL:
        lv_label_set_text(w, c->text);
        break;
    case RWIN_BUTTON:
        lv_label_set_text(lv_obj_get_child(w, 0), c->text);
        break;
    case RWIN_CHECKBOX:
    case RWIN_RADIO:
        lv_checkbox_set_text(w, c->text);
        if (c->value) lv_obj_add_state(w, LV_STATE_CHECKED);
        else lv_obj_clear_state(w, LV_STATE_CHECKED);
        break;
    case RWIN_TEXTBOX:
        if (strcmp(lv_textarea_get_text(w), c->text) != 0) lv_textarea_set_text(w, c->text);
        break;
    case RWIN_LISTBOX:
        fill_list(id);
        break;
    case RWIN_SLIDER:
        lv_slider_set_range(w, c->minimum, c->maximum);
        lv_slider_set_value(w, c->value, LV_ANIM_OFF);
        break;
    case RWIN_PROGRESS:
        lv_bar_set_range(w, c->minimum, c->maximum);
        lv_bar_set_value(w, c->value, LV_ANIM_OFF);
        break;
    case RWIN_PANEL:
        lv_label_set_text(lv_obj_get_child(w, 0), c->text);
        break;
    default:
        break;
    }
    if (c->flags & RWIN_F_ENABLED) lv_obj_clear_state(w, LV_STATE_DISABLED);
    else lv_obj_add_state(w, LV_STATE_DISABLED);
    if (c->color != RCON_KEEP) lv_obj_set_style_text_color(w, colour(c->color), 0);
    if (c->backcolor != RCON_KEEP) {
        lv_obj_set_style_bg_color(w, colour(c->backcolor), 0);
        lv_obj_set_style_bg_opa(w, LV_OPA_COVER, 0);
    }
    c->flags &= (unsigned char)~RWIN_F_DIRTY;
    updating = 0;
}

static lv_obj_t *create(int id)
{
    rwin_control *c = &rwin_controls[id];
    void *user = (void *)(intptr_t)id;
    lv_obj_t *w = 0;
    switch (c->kind) {
    case RWIN_LABEL:
        w = lv_label_create(root);
        lv_label_set_long_mode(w, LV_LABEL_LONG_CLIP);
        break;
    case RWIN_BUTTON:
        w = lv_btn_create(root);
        lv_obj_center(lv_label_create(w));
        lv_obj_add_event_cb(w, on_clicked, LV_EVENT_CLICKED, user);
        break;
    case RWIN_CHECKBOX:
    case RWIN_RADIO:
        w = lv_checkbox_create(root);
        if (c->kind == RWIN_RADIO) lv_obj_set_style_radius(w, LV_RADIUS_CIRCLE, LV_PART_INDICATOR);
        lv_obj_add_event_cb(w, on_checked, LV_EVENT_VALUE_CHANGED, user);
        break;
    case RWIN_TEXTBOX:
        w = lv_textarea_create(root);
        lv_textarea_set_one_line(w, true);
        lv_textarea_set_max_length(w, RWIN_TEXT_SIZE - 1);
        lv_obj_set_style_pad_ver(w, 0, 0);
        lv_obj_add_event_cb(w, on_typed, LV_EVENT_VALUE_CHANGED, user);
        lv_obj_add_event_cb(w, on_enter, LV_EVENT_READY, user);
        break;
    case RWIN_LISTBOX:
        w = lv_list_create(root);
        break;
    case RWIN_SLIDER:
        w = lv_slider_create(root);
        lv_obj_add_event_cb(w, on_slid, LV_EVENT_VALUE_CHANGED, user);
        break;
    case RWIN_PROGRESS:
        w = lv_bar_create(root);
        break;
    case RWIN_PANEL:
        w = lv_obj_create(root);
        lv_obj_set_style_pad_all(w, 0, 0);
        lv_obj_clear_flag(w, LV_OBJ_FLAG_SCROLLABLE);
        lv_label_create(w);
        lv_obj_move_background(w);
        break;
    default:
        return 0;
    }
    if (c->kind != RWIN_TEXTBOX && lv_obj_get_group(w)) lv_obj_add_event_cb(w, on_key, LV_EVENT_KEY, 0);
    return w;
}

static void place(int id)
{
    rwin_control *c = &rwin_controls[id];
    lv_obj_t *w = widgets[id];
    lv_obj_set_pos(w, c->x * cell_width, (c->y + 1) * cell_height);
    switch (c->kind) {
    case RWIN_LABEL:
    case RWIN_TEXTBOX:
    case RWIN_LISTBOX:
    case RWIN_PANEL:
        lv_obj_set_size(w, c->width * cell_width, c->height * cell_height);
        break;
    case RWIN_BUTTON:
        lv_obj_set_size(w, c->width * cell_width, c->height > 1 ? c->height * cell_height : cell_height - 1);
        break;
    case RWIN_SLIDER:
    case RWIN_PROGRESS:
        lv_obj_set_pos(w, c->x * cell_width + 4, (c->y + 1) * cell_height + cell_height / 4);
        lv_obj_set_size(w, c->width * cell_width - 8, cell_height / 2);
        break;
    default:
        break; /* a checkbox takes its natural size */
    }
}

void rwx_show(void)
{
    const rwin_frame *frame = &rwin_frames[rwin_current];
    int i, menu_x = 0, wide, high;
    if (!root) return;
    wide = lv_disp_get_hor_res(0);
    high = lv_disp_get_ver_res(0);
    cell_width = frame->width > 0 && wide / frame->width < 8 ? wide / frame->width : 8;
    cell_height = high / (frame->height + 1) < 16 ? high / (frame->height + 1) : 16;
    lv_obj_clean(root);
    lv_obj_set_style_text_font(root, cell_height >= 15 ? &lv_font_montserrat_12 : LV_FONT_DEFAULT, 0);
    memset(widgets, 0, sizeof widgets);
    heading = lv_label_create(root);
    lv_label_set_text(heading, frame->title);
    for (i = 0; i < rwin_count_controls; ++i) {
        rwin_control *c = &rwin_controls[i];
        if (!(c->flags & RWIN_F_USED) || c->window != rwin_current || !(c->flags & RWIN_F_VISIBLE)) continue;
        if (c->kind == RWIN_MENU) {
            int width = (int)strlen(c->text) * 7 + 16;
            widgets[i] = lv_dropdown_create(root);
            lv_dropdown_set_text(widgets[i], c->text);
            lv_dropdown_set_symbol(widgets[i], 0);
            lv_obj_set_pos(widgets[i], menu_x, 0);
            lv_obj_set_size(widgets[i], width, cell_height);
            lv_obj_set_style_pad_ver(widgets[i], 0, 0);
            lv_obj_add_event_cb(widgets[i], on_menu, LV_EVENT_VALUE_CHANGED, (void *)(intptr_t)i);
            fill_menu(i);
            menu_x += width + 2;
            continue;
        }
        widgets[i] = create(i);
        if (!widgets[i]) continue;
        place(i);
        if (c->kind == RWIN_SLIDER || c->kind == RWIN_PROGRESS) {
            /* The theme's track is too pale for the 256 colour screen. */
            lv_obj_set_style_bg_color(widgets[i], colour(7), LV_PART_MAIN);
            lv_obj_set_style_bg_opa(widgets[i], LV_OPA_COVER, LV_PART_MAIN);
        } else if (c->kind == RWIN_TEXTBOX || c->kind == RWIN_LISTBOX) {
            lv_obj_set_style_border_color(widgets[i], colour(8), 0);
        }
        refresh(i);
    }
    lv_obj_align(heading, LV_ALIGN_TOP_RIGHT, -4, 0);
    /* The keyboard starts on the first control, not on a menu. */
    for (i = 0; rwin_focus_id < 0 && i < rwin_count_controls; ++i)
        if (widgets[i] && rwin_controls[i].kind != RWIN_MENU && lv_obj_get_group(widgets[i])) {
            lv_group_focus_obj(widgets[i]);
            return;
        }
    if (rwin_focus_id >= 0 && widgets[rwin_focus_id]) lv_group_focus_obj(widgets[rwin_focus_id]);
}

void rwx_hide(void)
{
    if (!root) return;
    lv_obj_clean(root);
    memset(widgets, 0, sizeof widgets);
}

void rwx_close(void)
{
    rwx_hide();
}

void rwx_changed(int id)
{
    rwin_control *c = &rwin_controls[id];
    int i;
    if (c->kind == RWIN_MENUITEM) {
        for (i = id - 1; i >= 0; --i)
            if (rwin_controls[i].kind == RWIN_MENU && widgets[i]) {
                fill_menu(i);
                break;
            }
        return;
    }
    if (rwin_focus_id == id && widgets[id]) lv_group_focus_obj(widgets[id]);
    refresh(id);
}

void rwx_title(void)
{
    if (heading && rwin_current >= 0) lv_label_set_text(heading, rwin_frames[rwin_current].title);
}

void rwx_poll(unsigned char block)
{
    (void)block;
    lvgl_host_step();
    if (lvgl_host_take_quit() && rwin_current >= 0) rwin_push(RWIN_CLOSE, rwin_current, 0);
}

unsigned int rwx_seconds(void)
{
    return (unsigned int)(lv_tick_get() / 1000);
}

static void on_answer(lv_event_t *e)
{
    answer = id_of(e);
    answered = 1;
}

static lv_obj_t *answer_button(lv_obj_t *box, const char *text, int value, int x)
{
    lv_obj_t *button = lv_btn_create(box);
    lv_obj_t *label = lv_label_create(button);
    lv_label_set_text(label, text);
    lv_obj_center(label);
    lv_obj_set_size(button, 64, 20);
    lv_obj_align(button, LV_ALIGN_BOTTOM_LEFT, x, 0);
    lv_obj_add_event_cb(button, on_answer, LV_EVENT_CLICKED, (void *)(intptr_t)value);
    return button;
}

/* A modal box over everything: OK, Yes and No, or a line of text with OK and Cancel. */
static int dialog(const char *title, const char *text, int kind, char *buffer, int size)
{
    lv_obj_t *cover, *box, *label, *input = 0, *first;
    if (!root) return 0;
    cover = lv_obj_create(lv_layer_top());
    lv_obj_set_size(cover, lv_pct(100), lv_pct(100));
    lv_obj_add_flag(cover, LV_OBJ_FLAG_CLICKABLE);
    lv_obj_set_style_bg_opa(cover, LV_OPA_30, 0);
    box = lv_obj_create(cover);
    lv_obj_set_size(box, 280, LV_SIZE_CONTENT);
    lv_obj_set_style_pad_all(box, 6, 0);
    lv_obj_center(box);
    label = lv_label_create(box);
    lv_label_set_text_fmt(label, "%s\n%s", title, text);
    lv_label_set_long_mode(label, LV_LABEL_LONG_WRAP);
    lv_obj_set_width(label, lv_pct(100));
    if (kind == 2) {
        input = lv_textarea_create(box);
        lv_textarea_set_one_line(input, true);
        lv_textarea_set_max_length(input, (uint32_t)(size - 1));
        lv_textarea_set_text(input, buffer);
        lv_obj_set_width(input, lv_pct(100));
        lv_obj_align_to(input, label, LV_ALIGN_OUT_BOTTOM_LEFT, 0, 4);
        lv_obj_update_layout(input);
    }
    lv_obj_set_height(box, lv_obj_get_height(label) + (input ? 100 : 64));
    first = answer_button(box, kind == 1 ? "Yes" : "OK", 1, 0);
    if (kind) answer_button(box, kind == 1 ? "No" : "Cancel", 0, 72);
    if (input) {
        lv_obj_add_event_cb(input, on_answer, LV_EVENT_READY, (void *)(intptr_t)1);
        lv_group_focus_obj(input);
    } else {
        lv_group_focus_obj(first);
    }
    answered = 0;
    while (!answered) {
        lvgl_host_step();
        if (lvgl_host_take_quit()) {
            answer = 0;
            answered = 1;
        }
    }
    if (input && answer) {
        strncpy(buffer, lv_textarea_get_text(input), (size_t)size - 1);
        buffer[size - 1] = 0;
    }
    lv_obj_del(cover);
    return answer;
}

void rwx_message(const char *title, const char *text)
{
    dialog(title, text, 0, 0, 0);
}

int rwx_confirm(const char *title, const char *text)
{
    return dialog(title, text, 1, 0, 0);
}

int rwx_input(const char *title, const char *prompt, char *buffer, int size)
{
    return dialog(title, prompt, 2, buffer, size);
}

/* The runtime's main() calls this once the display is up. */
void form_create(lv_obj_t *screen)
{
    root = screen;
    lv_obj_clear_flag(screen, LV_OBJ_FLAG_SCROLLABLE);
    atexit(lvgl_host_shutdown);
    rwin_main();
    lvgl_host_quit();
}
