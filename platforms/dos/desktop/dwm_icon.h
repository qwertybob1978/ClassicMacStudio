/*
 * Icons: 1-bit masks, run-length encoded, drawn in any colour (dwm_icon.c). The shapes are in dwm_icon_data.c, made
 * from Material Icons by scripts/generate-panels-icons.py; dwm_icon_names.h numbers them.
 */
#ifndef DWM_ICON_H
#define DWM_ICON_H

#include "lvgl.h"
#include "dwm_icon_names.h"

#define DWM_ICON_SMALL 12      /* menus, title bars, lists */
#define DWM_ICON_LARGE 16      /* tool buttons */

extern const unsigned char *const dwm_icons_12[DWM_ICON_COUNT];
extern const unsigned char *const dwm_icons_16[DWM_ICON_COUNT];
extern const char *const dwm_icon_names[DWM_ICON_COUNT];

/* The set pixels of a size x size run-length mask at x, y, in one colour, into the buffer LVGL is drawing. */
void dwm_icon_draw(lv_draw_ctx_t *ctx, lv_coord_t x, lv_coord_t y, const unsigned char *mask, int size,
                   lv_color_t colour);
/* An icon object. It takes the text colour of its style, which it inherits from its parent. */
lv_obj_t *dwm_icon_create(lv_obj_t *parent, int x, int y, int icon, int size);
void dwm_icon_change(lv_obj_t *obj, int icon);

#endif
