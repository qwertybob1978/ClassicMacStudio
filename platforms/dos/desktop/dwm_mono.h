#ifndef DWM_MONO_H
#define DWM_MONO_H

/*
 * The rasteriser of the 1-bit displays (dwm_mono.c). LVGL draws straight into a packed buffer, one bit per pixel,
 * instead of one byte per pixel that would be dithered and packed afterwards. A colour becomes a 4 line dither
 * pattern. Code that writes into an LVGL draw buffer itself asks dwm_mono first and uses these calls when it is set.
 */
#include "lvgl.h"

#ifdef __amigaos__
/* The Amiga shell draws through its own chunky to planar path: the packed rasteriser is never active there. */
#define dwm_mono 0
#define dwm_mono_install() ((void)0)
#define dwm_mono_span(ctx, y, x1, x2, colour) ((void)0)
#define dwm_mono_dots(ctx, y, x1, x2, colour, mask) ((void)0)
#define dwm_mono_bits(ctx, y, x1, x2, row, origin) ((void)0)
#else
extern unsigned char dwm_mono;          /* 1: the draw buffer is packed, bit 7 leftmost, 1 = lit */

/* Takes over LVGL's drawing and flushing when the display has one bit per pixel. Call after gui_initialize(). */
void dwm_mono_install(void);

/* Pixels x1 .. x2 of line y in a colour; the caller has clipped them to ctx->clip_area. */
void dwm_mono_span(lv_draw_ctx_t *ctx, int y, int x1, int x2, lv_color_t colour);
/* The same, only the pixels whose bit is set in mask (the leftmost pixel of a byte is bit 7, at a multiple of 8). */
void dwm_mono_dots(lv_draw_ctx_t *ctx, int y, int x1, int x2, lv_color_t colour, unsigned char mask);
/* Pixels x1 .. x2 of line y from a 1-bit row whose bit 0x80 of byte 0 is at screen column origin. */
void dwm_mono_bits(lv_draw_ctx_t *ctx, int y, int x1, int x2, const unsigned char __far *row, int origin);
#endif

#endif
