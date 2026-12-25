/* The 16 colours of the colour drivers that have no more (ST low resolution, RISC OS canvas), and the table that
 * turns an LVGL RGB332 value into the nearest of them. Include it in one source file. */
#ifndef CS_GUI_PALETTE_H
#define CS_GUI_PALETTE_H

#include "lvgl.h"

static const unsigned char cs_rgb16[16][3] = {
    { 255, 255, 255 }, { 0, 0, 0 }, { 224, 224, 224 }, { 96, 96, 96 }, { 34, 150, 243 }, { 144, 202, 249 },
    { 244, 67, 54 }, { 76, 175, 80 }, { 255, 235, 59 }, { 0, 188, 212 }, { 156, 39, 176 }, { 232, 244, 253 },
    { 255, 152, 0 }, { 245, 245, 245 }, { 21, 67, 128 }, { 33, 100, 40 },
};

static unsigned char cs_nearest[256];

static void cs_build_nearest(void)
{
    int code, i;
    for (code = 0; code < 256; ++code) {
        lv_color_t value;
        int r, g, b;
        /* the bit order of RGB332 follows the CPU: LVGL's own fields say which bits are which */
        value.full = (uint8_t)code;
        r = value.ch.red * 255 / 7;
        g = value.ch.green * 255 / 7;
        b = value.ch.blue * 255 / 3;
        long best = 0x7fffffffL;
        for (i = 0; i < 16; ++i) {
            long dr = r - cs_rgb16[i][0], dg = g - cs_rgb16[i][1], db = b - cs_rgb16[i][2];
            long distance = dr * dr * 3 + dg * dg * 4 + db * db * 2;
            if (distance < best) { best = distance; cs_nearest[code] = (unsigned char)i; }
        }
    }
}

#endif
