/*
 * Draws the run-length masks of dwm_icon.h. Every run of set pixels is one fill along a row, so an icon costs a few
 * dozen short fills and no test per pixel, in any colour. The object keeps its icon and size in its user data.
 */
#include <string.h>
#include "dwm_icon.h"
#include "dwm_mono.h"

void dwm_icon_draw(lv_draw_ctx_t *ctx, lv_coord_t x, lv_coord_t y, const unsigned char *mask, int size,
                   lv_color_t colour)
{
    lv_coord_t width = lv_area_get_width(ctx->buf_area);
    int position = 0, total = size * size, set = 0;

    while (position < total) {
        int run = *mask++;
        if (!set) {
            position += run;
            set = 1;
            continue;
        }
        set = 0;
        while (run > 0) {
            int column = position % size;
            int length = size - column < run ? size - column : run;      /* a run goes on into the next row */
            lv_coord_t row = (lv_coord_t)(y + position / size);
            lv_coord_t from = (lv_coord_t)(x + column), to = (lv_coord_t)(x + column + length - 1);
            position += length;
            run -= length;
            if (row < ctx->clip_area->y1 || row > ctx->clip_area->y2) continue;
            if (from < ctx->clip_area->x1) from = ctx->clip_area->x1;
            if (to > ctx->clip_area->x2) to = ctx->clip_area->x2;
            if (from > to) continue;
            if (dwm_mono) {
                dwm_mono_span(ctx, row, from, to, colour);
                continue;
            }
            memset((lv_color_t *)ctx->buf + (unsigned)(row - ctx->buf_area->y1) * (unsigned)width +
                   (unsigned)(from - ctx->buf_area->x1), colour.full, (unsigned)(to - from + 1));
        }
    }
}

static void on_draw(lv_event_t *e)
{
    lv_obj_t *obj = lv_event_get_target(e);
    unsigned value = (unsigned)lv_obj_get_user_data(obj);
    int icon = value & 0xFF, size = value >> 8;
    lv_area_t area;

    lv_obj_get_coords(obj, &area);
    dwm_icon_draw(lv_event_get_draw_ctx(e), area.x1, area.y1,
                  size == DWM_ICON_LARGE ? dwm_icons_16[icon] : dwm_icons_12[icon], size,
                  lv_obj_get_style_text_color(obj, LV_PART_MAIN));
}

lv_obj_t *dwm_icon_create(lv_obj_t *parent, int x, int y, int icon, int size)
{
    lv_obj_t *obj = lv_obj_create(parent);
    lv_obj_remove_style_all(obj);
    lv_obj_clear_flag(obj, LV_OBJ_FLAG_CLICKABLE);      /* the click goes to what is below */
    lv_obj_clear_flag(obj, LV_OBJ_FLAG_SCROLLABLE);
    lv_obj_set_pos(obj, (lv_coord_t)x, (lv_coord_t)y);
    lv_obj_set_size(obj, (lv_coord_t)size, (lv_coord_t)size);
    lv_obj_set_user_data(obj, (void *)(unsigned)((size << 8) | icon));
    lv_obj_add_event_cb(obj, on_draw, LV_EVENT_DRAW_MAIN, NULL);
    return obj;
}

void dwm_icon_change(lv_obj_t *obj, int icon)
{
    unsigned value = (unsigned)lv_obj_get_user_data(obj);
    if ((value & 0xFF) == (unsigned)icon) return;
    lv_obj_set_user_data(obj, (void *)(unsigned)((value & 0xFF00U) | (unsigned)icon));
    lv_obj_invalidate(obj);
}
