/*
 * The desktop's font: LVGL's unscii 8 with a short way to its glyphs. Every label asks for the glyph of each of its
 * characters several times (width, line breaks, drawing), and the general font code searches character maps and
 * kerning tables each time. unscii is one run of characters from space to DEL without kerning, so the character is the
 * index.
 */
#include "lvgl.h"

#define FIRST 32
#define LAST 127

static const lv_font_fmt_txt_dsc_t *unscii(void) { return (const lv_font_fmt_txt_dsc_t *)lv_font_unscii_8.dsc; }

static bool glyph(const lv_font_t *font, lv_font_glyph_dsc_t *out, uint32_t letter, uint32_t next)
{
    const lv_font_fmt_txt_glyph_dsc_t *g;
    unsigned code = (unsigned)letter;
    if (letter < FIRST || letter > LAST) return lv_font_get_glyph_dsc_fmt_txt(&lv_font_unscii_8, out, letter, next);
    (void)font;
    g = &unscii()->glyph_dsc[code - FIRST + 1];
    out->adv_w = 8;
    out->box_w = g->box_w;
    out->box_h = g->box_h;
    out->ofs_x = g->ofs_x;
    out->ofs_y = g->ofs_y;
    out->bpp = 1;
    out->is_placeholder = 0;
    return true;
}

static const uint8_t *bitmap(const lv_font_t *font, uint32_t letter)
{
    const lv_font_fmt_txt_dsc_t *d = unscii();
    (void)font;
    if (letter < FIRST || letter > LAST) return lv_font_get_bitmap_fmt_txt(&lv_font_unscii_8, letter);
    return d->glyph_bitmap + d->glyph_dsc[(unsigned)letter - FIRST + 1].bitmap_index;
}

const lv_font_t dwm_font_8 = {
    glyph,
    bitmap,
    9,          /* line height, as unscii 8 */
    0,          /* base line */
};
