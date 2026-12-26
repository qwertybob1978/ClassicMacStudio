/*
 * The mouse pointer: a 16 x 16 black and white shape on LVGL's system layer. The pointer device itself is in the
 * runtime's gui.c, which makes a plain block for it; this file gives that object its shapes.
 */
#include "lvgl.h"
#include "dwm_cursor.h"
#include "dwm_mono.h"

typedef struct Shape {
    unsigned char hot_x, hot_y;
    const char *rows[16];              /* '#' black, '.' white, anything else: not drawn */
} Shape;

static const Shape shapes[DWM_CURSOR_COUNT] = {
    { 0, 0, {                          /* arrow */
        "#", "##", "#.#", "#..#", "#...#", "#....#", "#.....#", "#......#",
        "#.......#", "#.....####", "#..#..#", "#.# #..#", "##  #..#", "#    #..#", "     #..#", "      ##" } },
    { 7, 7, {                          /* move */
        "       #", "      #.#", "     #...#", "    ####.####", "   #  #.#  #", "  ##  #.#  ##", " #.####.####.#",
        "#.............#", " #.####.####.#", "  ##  #.#  ##", "   #  #.#  #", "    ####.####", "     #...#",
        "      #.#", "       #", "" } },
    { 7, 4, {                          /* size left/right */
        "   #       #", "  ##       ##", " #.#       #.#", "#..#########..#", "#.............#", "#..#########..#",
        " #.#       #.#", "  ##       ##", "   #       #", "", "", "", "", "", "", "" } },
    { 4, 7, {                          /* size up/down */
        "    #", "   #.#", "  #...#", " #.....#", "####.####", "   #.#", "   #.#", "   #.#",
        "   #.#", "   #.#", "####.####", " #.....#", "  #...#", "   #.#", "    #", "" } },
    { 6, 6, {                          /* size north-west / south-east */
        "########", "#.....#", "#....#", "#...#", "#..#.#", "#.# #.#", "##   #.#", "#     #.#   #",
        "       #.# ##", "        #.#.#", "         #..#", "        #...#", "       #....#", "      ########",
        "", "" } },
    { 6, 6, {                          /* size north-east / south-west */
        "      ########", "       #.....#", "        #....#", "         #...#", "        #.#..#", "       #.# #.#",
        "      #.#   ##", " #   #.#     #", " ## #.#", " #.#.#", " #..#", " #...#", " #....#", " ########",
        "", "" } }
};

static lv_obj_t *pointer;
static int shape;

static void on_draw(lv_event_t *e)
{
    lv_draw_ctx_t *ctx = lv_event_get_draw_ctx(e);
    lv_area_t area;
    lv_coord_t width = lv_area_get_width(ctx->buf_area);
    int x, y;

    lv_obj_get_coords(lv_event_get_target(e), &area);
    for (y = 0; y < 16; ++y) {
        const char *row = shapes[shape].rows[y];
        lv_coord_t at_y = (lv_coord_t)(area.y1 + y);
        if (at_y < ctx->clip_area->y1 || at_y > ctx->clip_area->y2) continue;
        for (x = 0; x < 16 && row[x] != 0; ++x) {
            lv_coord_t at_x = (lv_coord_t)(area.x1 + x);
            lv_color_t *out;
            if (at_x < ctx->clip_area->x1 || at_x > ctx->clip_area->x2 || (row[x] != '#' && row[x] != '.')) continue;
            if (dwm_mono) {
                lv_color_t colour;
                colour.full = (unsigned char)(row[x] == '#' ? 0 : 255);
                dwm_mono_span(ctx, at_y, at_x, at_x, colour);
                continue;
            }
            out = (lv_color_t *)ctx->buf + (unsigned)(at_y - ctx->buf_area->y1) * (unsigned)width +
                  (unsigned)(at_x - ctx->buf_area->x1);
            out->full = (unsigned char)(row[x] == '#' ? 0 : 255);
        }
    }
}

static void apply(void)
{
    lv_obj_set_style_translate_x(pointer, (lv_coord_t)-shapes[shape].hot_x, 0);
    lv_obj_set_style_translate_y(pointer, (lv_coord_t)-shapes[shape].hot_y, 0);
    lv_obj_invalidate(pointer);
}

void dwm_cursor_initialize(void)
{
    pointer = lv_obj_get_child(lv_layer_sys(), 0);       /* none without a mouse driver */
    if (pointer == NULL) return;
    lv_obj_remove_style_all(pointer);
    lv_obj_set_size(pointer, 16, 16);
    lv_obj_add_event_cb(pointer, on_draw, LV_EVENT_DRAW_MAIN, NULL);
    apply();
}

void dwm_cursor_set(int wanted)
{
    if (pointer == NULL || wanted == shape) return;
    lv_obj_invalidate(pointer);                          /* where the old shape was */
    shape = wanted;
    apply();
}

int dwm_cursor_shape(void) { return shape; }

int dwm_cursor_area(lv_area_t *area)
{
    if (pointer == NULL) return 0;
    lv_obj_get_coords(pointer, area);
    return 1;
}

void dwm_cursor_redraw(void)
{
    if (pointer != NULL) lv_obj_invalidate(pointer);
}
