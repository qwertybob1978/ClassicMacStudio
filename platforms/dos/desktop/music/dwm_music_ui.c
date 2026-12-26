#include <stdlib.h>
#include "dwm_music_ui.h"
#include "../dwm_icon.h"
#include "../dwm_video.h"

static void on_paint(lv_event_t *e)
{
    lv_obj_t *obj = lv_event_get_target(e);
    UiPaint paint = (UiPaint)lv_event_get_user_data(e);
    UiCanvas canvas;
    lv_area_t area;
    lv_obj_get_coords(obj, &area);
    canvas.ctx = lv_event_get_draw_ctx(e);
    canvas.x = area.x1;
    canvas.y = area.y1;
    canvas.width = lv_area_get_width(&area);
    canvas.height = lv_area_get_height(&area);
    paint(&canvas);
}

lv_obj_t *ui_area(DwmWindow *window, int x, int y, int width, int height, UiPaint paint)
{
    lv_obj_t *obj = lv_obj_create((lv_obj_t *)dwm_client(window));
    lv_obj_remove_style_all(obj);
    lv_obj_clear_flag(obj, LV_OBJ_FLAG_CLICKABLE);
    lv_obj_clear_flag(obj, LV_OBJ_FLAG_SCROLLABLE);
    lv_obj_set_pos(obj, (lv_coord_t)x, (lv_coord_t)y);
    lv_obj_set_size(obj, (lv_coord_t)width, (lv_coord_t)height);
    lv_obj_add_event_cb(obj, on_paint, LV_EVENT_DRAW_MAIN, (void *)paint);
    return obj;
}

static void area_of(const UiCanvas *canvas, int x, int y, int width, int height, lv_area_t *area)
{
    area->x1 = (lv_coord_t)(canvas->x + x);
    area->y1 = (lv_coord_t)(canvas->y + y);
    area->x2 = (lv_coord_t)(area->x1 + width - 1);
    area->y2 = (lv_coord_t)(area->y1 + height - 1);
}

void ui_fill(const UiCanvas *canvas, int x, int y, int width, int height, unsigned char colour)
{
    lv_draw_rect_dsc_t box;
    lv_area_t area;
    if (width <= 0 || height <= 0) return;
    area_of(canvas, x, y, width, height, &area);
    lv_draw_rect_dsc_init(&box);
    box.bg_color.full = colour;
    lv_draw_rect(canvas->ctx, &box, &area);
}

void ui_text(const UiCanvas *canvas, int x, int y, const char *text, unsigned char colour)
{
    lv_draw_label_dsc_t label;
    lv_area_t area;
    if (x >= canvas->width || y >= canvas->height) return;
    area_of(canvas, x, y, canvas->width - x + 400, 9, &area);     /* wide: never wrapped; the parent clips */
    lv_draw_label_dsc_init(&label);
    label.font = LV_FONT_DEFAULT;
    label.color.full = colour;
    lv_draw_label(canvas->ctx, &label, &area, text, NULL);
}

void ui_circle(const UiCanvas *canvas, int centre_x, int centre_y, int radius, unsigned char colour)
{
    lv_draw_rect_dsc_t ring;
    lv_area_t area;
    area_of(canvas, centre_x - radius, centre_y - radius, radius * 2 + 1, radius * 2 + 1, &area);
    lv_draw_rect_dsc_init(&ring);
    ring.bg_opa = LV_OPA_TRANSP;
    ring.radius = LV_RADIUS_CIRCLE;
    ring.border_width = 1;
    ring.border_color.full = colour;
    lv_draw_rect(canvas->ctx, &ring, &area);
}

void ui_line(const UiCanvas *canvas, int x1, int y1, int x2, int y2, unsigned char colour)
{
    lv_draw_line_dsc_t line;
    lv_point_t from, to;
    from.x = (lv_coord_t)(canvas->x + x1);
    from.y = (lv_coord_t)(canvas->y + y1);
    to.x = (lv_coord_t)(canvas->x + x2);
    to.y = (lv_coord_t)(canvas->y + y2);
    lv_draw_line_dsc_init(&line);
    line.color.full = colour;
    line.width = 1;
    lv_draw_line(canvas->ctx, &line, &from, &to);
}

void ui_button_icon(void *button, int icon)
{
    lv_obj_t *obj = (lv_obj_t *)button;
    dwm_icon_change(lv_obj_get_child(obj, -1), icon);        /* the icon is the button's last child */
}

int ui_mono(void) { return dwm_video_depth() == 1; }
