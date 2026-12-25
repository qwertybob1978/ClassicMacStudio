/* The mouse pointer of the full-screen drivers that have none from the system: an arrow drawn by LVGL itself. */
#ifndef CS_GUI_CURSOR_H
#define CS_GUI_CURSOR_H

static void cs_add_cursor(lv_indev_t *mouse)
{
    static const lv_point_t outline[8] = { { 0, 0 }, { 0, 11 }, { 3, 8 }, { 5, 12 }, { 7, 11 }, { 5, 7 }, { 8, 7 }, { 0, 0 } };
    lv_obj_t *arrow = lv_line_create(lv_layer_sys());
    lv_obj_remove_style_all(arrow);
    lv_line_set_points(arrow, outline, 8);
    lv_obj_set_style_line_width(arrow, 2, 0);
    lv_obj_set_style_line_color(arrow, lv_color_black(), 0);
    lv_obj_set_style_line_opa(arrow, LV_OPA_COVER, 0);
    lv_indev_set_cursor(mouse, arrow);
}

#endif
