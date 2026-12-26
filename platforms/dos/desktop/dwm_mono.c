/*
 * 1-bit drawing for the DOS desktop, see dwm_mono.h.
 *
 * LVGL's software renderer writes one byte a pixel, which on an 8088 means a loop over every pixel, a second one to
 * dither it and a third to pack eight of them into a byte. Here the draw buffer itself is packed: a fill is a
 * "rep stos", a character of a 1-bit font is eight rows of a shift and two bytes, and the flush is a copy. Only the
 * two LVGL entry points that touch pixels are replaced (the blend of the software renderer and draw_letter); widgets,
 * layout and clipping are LVGL's own. Layers (opacity or transform styles on a whole object) are not supported; no
 * widget of the desktop uses them.
 */
#include <string.h>

#include "lvgl.h"
#include "src/draw/sw/lv_draw_sw.h"
#include "gui.h"
#include "dwm_color.h"
#include "dwm_video.h"
#include "dwm_mono.h"

LV_FONT_DECLARE(dwm_font_8)

unsigned char dwm_mono;

static unsigned char pattern[256][4];   /* palette index -> the byte of screen line y & 3 */

/* The same ordered dither as the 1-bit flush of dwm_video.c: near black and near white stay solid. */
static void make_patterns(void)
{
    static const unsigned char bayer[4][4] = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
    int i, y, x;
    for (i = 0; i < 256; ++i) {
        unsigned level = dwm_luminance((unsigned char)i);
        for (y = 0; y < 4; ++y) {
            unsigned char bits = 0;
            if (level >= 176) bits = 0xFF;
            else if (level > 56)
                for (x = 0; x < 8; ++x)
                    if (level - 56 > (unsigned)bayer[y][x & 3] * 8U) bits |= (unsigned char)(0x80 >> x);
            pattern[i][y] = bits;
        }
    }
}

static unsigned stride_of(const lv_draw_ctx_t *ctx) { return (unsigned)lv_area_get_width(ctx->buf_area) >> 3; }

static unsigned char __far *line_of(const lv_draw_ctx_t *ctx, int y, unsigned stride)
{
    return (unsigned char __far *)ctx->buf + (unsigned)(y - ctx->buf_area->y1) * stride;
}

#define PUT(byte, mask, value) ((byte) = (unsigned char)(((byte) & ~(mask)) | ((value) & (mask))))

/* left and right are columns of the buffer (which starts on a multiple of 8). */
static void fill_line(unsigned char __far *line, unsigned left, unsigned right, unsigned char value)
{
    unsigned first = left >> 3, last = right >> 3;
    unsigned char head = (unsigned char)(0xFF >> (left & 7));
    unsigned char tail = (unsigned char)(0xFF << (7 - (right & 7)));
    line += first;
    if (first == last) {
        head &= tail;
        PUT(*line, head, value);
        return;
    }
    PUT(*line, head, value);
    ++line;
    if (last - first > 1) _fmemset(line, value, last - first - 1);
    line += last - first - 1;
    PUT(*line, tail, value);
}

void dwm_mono_span(lv_draw_ctx_t *ctx, int y, int x1, int x2, lv_color_t colour)
{
    fill_line(line_of(ctx, y, stride_of(ctx)), (unsigned)(x1 - ctx->buf_area->x1), (unsigned)(x2 - ctx->buf_area->x1),
              pattern[colour.full][y & 3]);
}

void dwm_mono_dots(lv_draw_ctx_t *ctx, int y, int x1, int x2, lv_color_t colour, unsigned char mask)
{
    unsigned left = (unsigned)(x1 - ctx->buf_area->x1), right = (unsigned)(x2 - ctx->buf_area->x1);
    unsigned at = left >> 3, last = right >> 3;
    unsigned char __far *line = line_of(ctx, y, stride_of(ctx));
    unsigned char value = pattern[colour.full][y & 3];
    for (; at <= last; ++at) {
        unsigned char m = mask;
        if (at == left >> 3) m &= (unsigned char)(0xFF >> (left & 7));
        if (at == last) m &= (unsigned char)(0xFF << (7 - (right & 7)));
        PUT(line[at], m, value);
    }
}

void dwm_mono_bits(lv_draw_ctx_t *ctx, int y, int x1, int x2, const unsigned char __far *row, int origin)
{
    unsigned left = (unsigned)(x1 - ctx->buf_area->x1), right = (unsigned)(x2 - ctx->buf_area->x1);
    unsigned at = left >> 3, last = right >> 3;
    unsigned char __far *line = line_of(ctx, y, stride_of(ctx));
    int from = (int)(at << 3) + ctx->buf_area->x1 - origin;      /* the source column of the first byte's bit 7 */
    unsigned char head = (unsigned char)(0xFF >> (left & 7));
    unsigned char tail = (unsigned char)(0xFF << (7 - (right & 7)));

    if ((from & 7) == 0) {
        /* Windows keep their surfaces on byte boundaries: whole bytes are copied. */
        row += from >> 3;
        if (at == last) {
            head &= tail;
            PUT(line[at], head, *row);
            return;
        }
        PUT(line[at], head, *row);
        if (last - at > 1) _fmemcpy(line + at + 1, row + 1, last - at - 1);
        PUT(line[last], tail, row[last - at]);
        return;
    }
    for (; left <= right; ++left, ++x1) {
        int column = x1 - origin;
        unsigned char m = (unsigned char)(0x80 >> (left & 7));
        if (row[column >> 3] & (0x80 >> (column & 7))) line[left >> 3] |= m;
        else line[left >> 3] &= (unsigned char)~m;
    }
}

/* The software renderer's fills and image copies. */
static void blend(lv_draw_ctx_t *ctx, const lv_draw_sw_blend_dsc_t *dsc)
{
    lv_area_t area;
    const lv_opa_t *mask = dsc->mask_buf;
    unsigned stride, left, width;
    unsigned char __far *line;
    int y, x, mask_stride = 0;

    if (dsc->opa < LV_OPA_50) return;
    if (mask != NULL && dsc->mask_res == LV_DRAW_MASK_RES_TRANSP) return;
    if (dsc->mask_res == LV_DRAW_MASK_RES_FULL_COVER) mask = NULL;
    if (!_lv_area_intersect(&area, dsc->blend_area, ctx->clip_area)) return;

    stride = stride_of(ctx);
    line = line_of(ctx, area.y1, stride);
    left = (unsigned)(area.x1 - ctx->buf_area->x1);
    width = (unsigned)(area.x2 - area.x1 + 1);
    if (mask != NULL) {
        mask_stride = lv_area_get_width(dsc->mask_area);
        mask += (unsigned)(area.y1 - dsc->mask_area->y1) * (unsigned)mask_stride + (unsigned)(area.x1 - dsc->mask_area->x1);
    }

    if (dsc->src_buf == NULL && mask == NULL) {
        for (y = area.y1; y <= area.y2; ++y, line += stride)
            fill_line(line, left, left + width - 1, pattern[dsc->color.full][y & 3]);
        return;
    }
    if (dsc->src_buf == NULL) {
        /* Masked fill (rounded corners, lines, fonts of more than one bit): collect a byte, then write it once. */
        for (y = area.y1; y <= area.y2; ++y, line += stride, mask += mask_stride) {
            unsigned char value = pattern[dsc->color.full][y & 3];
            unsigned char __far *out = line + (left >> 3);
            unsigned char m = 0, bit = (unsigned char)(0x80 >> (left & 7));
            const lv_opa_t *at = mask;
            for (x = width; x > 0; --x) {
                if (*at++ > LV_OPA_50) m |= bit;
                bit >>= 1;
                if (bit == 0) {
                    if (m) PUT(*out, m, value);
                    ++out;
                    m = 0;
                    bit = 0x80;
                }
            }
            if (m) PUT(*out, m, value);
        }
        return;
    }
    {
        int source_stride = lv_area_get_width(dsc->blend_area);
        const lv_color_t *source = dsc->src_buf + (unsigned)(area.y1 - dsc->blend_area->y1) * (unsigned)source_stride +
                                   (unsigned)(area.x1 - dsc->blend_area->x1);
        for (y = area.y1; y <= area.y2; ++y, line += stride, source += source_stride) {
            for (x = 0; x < (int)width; ++x) {
                unsigned column = left + x;
                unsigned char m = (unsigned char)(0x80 >> (column & 7));
                if (mask != NULL && mask[x] <= LV_OPA_50) continue;
                PUT(line[column >> 3], m, pattern[source[x].full][y & 3]);
            }
            if (mask != NULL) mask += mask_stride;
        }
    }
}

/* A character of a 1-bit font up to 8 pixels wide goes from the font straight into the buffer. */
static void letter(lv_draw_ctx_t *ctx, const lv_draw_label_dsc_t *dsc, const lv_point_t *position, uint32_t code)
{
    lv_font_glyph_dsc_t glyph;
    const unsigned char *map;
    const lv_area_t *clip = ctx->clip_area;
    unsigned char __far *line;
    unsigned char columns = 0xFF, width_mask, shift;
    unsigned stride, bit;
    int x, y, row, last_row, offset, plain;

    plain = dsc->font == &dwm_font_8 && code >= 32 && code <= 127;
    if (dsc->opa < LV_OPA_50) return;
    if (plain) {
        /* The desktop's own font: the character is the index (dwm_font.c). */
        const lv_font_fmt_txt_dsc_t *font = (const lv_font_fmt_txt_dsc_t *)lv_font_unscii_8.dsc;
        const lv_font_fmt_txt_glyph_dsc_t *g = &font->glyph_dsc[(unsigned)code - 31];
        glyph.box_w = g->box_w;
        glyph.box_h = g->box_h;
        glyph.ofs_x = g->ofs_x;
        glyph.ofs_y = g->ofs_y;
        glyph.bpp = 1;
        glyph.resolved_font = dsc->font;
        map = font->glyph_bitmap + g->bitmap_index;
    } else if (!lv_font_get_glyph_dsc(dsc->font, &glyph, code, '\0')) return;
    if (glyph.box_w == 0 || glyph.box_h == 0) return;
    x = position->x + glyph.ofs_x;
    y = position->y + (dsc->font->line_height - dsc->font->base_line) - glyph.box_h - glyph.ofs_y;
    if (x + glyph.box_w <= clip->x1 || x > clip->x2 || y + glyph.box_h <= clip->y1 || y > clip->y2) return;
    {
        lv_area_t box;
        box.x1 = (lv_coord_t)x;
        box.y1 = (lv_coord_t)y;
        box.x2 = (lv_coord_t)(x + glyph.box_w - 1);
        box.y2 = (lv_coord_t)(y + glyph.box_h - 1);
        if (glyph.bpp != 1 || glyph.box_w > 8 || (!plain && glyph.resolved_font->subpx) || lv_draw_mask_is_any(&box)) {
            lv_draw_sw_letter(ctx, dsc, position, code);
            return;
        }
    }
    if (!plain) map = lv_font_get_glyph_bitmap(glyph.resolved_font, code);
    if (map == NULL) return;

    if (x < clip->x1) columns = (unsigned char)(0xFF >> (clip->x1 - x));
    if (x + glyph.box_w - 1 > clip->x2) columns &= (unsigned char)(0xFF << (8 - (clip->x2 - x + 1)));
    width_mask = (unsigned char)(0xFF << (8 - glyph.box_w));
    columns &= width_mask;

    row = y < clip->y1 ? clip->y1 - y : 0;
    last_row = y + glyph.box_h - 1 > clip->y2 ? clip->y2 - y : glyph.box_h - 1;
    stride = stride_of(ctx);
    line = line_of(ctx, y + row, stride);
    offset = x - ctx->buf_area->x1;
    shift = (unsigned char)(offset & 7);
    offset >>= 3;                        /* -1 when the character starts left of the buffer: those bits are clipped */
    bit = (unsigned)row * glyph.box_w;
    for (; row <= last_row; ++row, line += stride, bit += glyph.box_w) {
        const unsigned char *at = map + (bit >> 3);
        unsigned char bits = (unsigned char)(((((unsigned)at[0] << 8) | at[1]) << (bit & 7)) >> 8);
        unsigned word;
        unsigned char m, value;
        bits &= columns;
        if (bits == 0) continue;
        word = ((unsigned)bits << 8) >> shift;
        value = pattern[dsc->color.full][(y + row) & 3];
        m = (unsigned char)(word >> 8);
        if (m) PUT(line[offset], m, value);
        m = (unsigned char)word;
        if (m) PUT(line[offset + 1], m, value);
    }
}

/* LVGL asks for the opacity of an object and all its parents before it draws anything, a walk up the tree with a style
 * search at every step: one of the largest costs on an 8088. On one bit per pixel there is no opacity to show. The
 * build compiles lv_obj_style.c with its function under the name lv_obj_opacity_in_full (build-desktop.ps1). */
lv_opa_t lv_obj_opacity_in_full(const struct _lv_obj_t *obj, lv_part_t part);

lv_opa_t lv_obj_get_style_opa_recursive(const struct _lv_obj_t *obj, lv_part_t part)
{
    return dwm_mono ? LV_OPA_COVER : lv_obj_opacity_in_full(obj, part);
}

/* Redrawn areas start and end on bytes, so the flush and the blends never need another byte's pixels. */
static void rounder(lv_disp_drv_t *driver, lv_area_t *area)
{
    area->x1 &= ~7;
    area->x2 |= 7;
    if (area->x2 >= driver->hor_res) area->x2 = (lv_coord_t)(driver->hor_res - 1);
}

static void flush(lv_disp_drv_t *driver, const lv_area_t *area, lv_color_t *pixels)
{
    unsigned stride = (unsigned)lv_area_get_width(area) >> 3;
    const unsigned char __far *row = (const unsigned char __far *)pixels;
    int y;
    for (y = area->y1; y <= area->y2 && y < driver->ver_res; ++y, row += stride)
        if (y >= 0) dwm_video_copy_row((unsigned short)y, (unsigned short)(area->x1 >> 3), row, stride);
    lv_disp_flush_ready(driver);
}

#if defined(__386__)
/* gui.c hands the Hercules-style flush routine a segment and a 16-bit offset, which a flat buffer does not have. */
static void flat_flush(lv_disp_drv_t *driver, const lv_area_t *area, lv_color_t *pixels)
{
    unsigned width = (unsigned)lv_area_get_width(area);
    const unsigned char *row = (const unsigned char *)pixels;
    int y;
    for (y = area->y1; y <= area->y2 && y < driver->ver_res; ++y, row += width)
        if (y >= 0 && area->x1 >= 0)
            dwm_video_put_pixels(row, (unsigned short)area->x1, (unsigned short)y, (unsigned short)width, 0);
    lv_disp_flush_ready(driver);
}
#endif

void dwm_mono_install(void)
{
    lv_disp_t *display = lv_disp_get_default();
    lv_disp_drv_t *driver;
    lv_draw_sw_ctx_t *ctx;
    if (display == NULL) return;
    driver = display->driver;
#if defined(__386__)
    driver->flush_cb = flat_flush;
#endif
    if (dwm_video_depth() != 1 || (dwm_video_width & 7) != 0) return;
    ctx = (lv_draw_sw_ctx_t *)driver->draw_ctx;
    make_patterns();
    ctx->blend = blend;
    ctx->base_draw.draw_letter = letter;
    driver->rounder_cb = rounder;
    driver->flush_cb = flush;
    /* gui.c's buffer holds 8 lines of the widest display at a byte a pixel: 64 such lines when packed. */
    driver->draw_buf->size = (uint32_t)DWM_VIDEO_MAX_WIDTH * 8UL * 8UL;
    dwm_mono = 1;
}
