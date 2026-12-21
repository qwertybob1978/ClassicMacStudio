#include "c2p.h"

void c2p_row(const uint8_t *chunky, uint8_t *const *plane, int pixels, int depth, const uint8_t *lut)
{
    int x, p, i;
    for (x = 0; x < pixels; x += 8) {
        uint8_t v[8];
        for (i = 0; i < 8; i++) {
            uint8_t c = chunky[x + i];
            v[i] = lut ? lut[c] : c;
        }
        for (p = 0; p < depth; p++) {
            plane[p][x >> 3] = (uint8_t)(
                (((v[0] >> p) & 1) << 7) | (((v[1] >> p) & 1) << 6) | (((v[2] >> p) & 1) << 5) |
                (((v[3] >> p) & 1) << 4) | (((v[4] >> p) & 1) << 3) | (((v[5] >> p) & 1) << 2) |
                (((v[6] >> p) & 1) << 1) | ((v[7] >> p) & 1));
        }
    }
}

void p2c_row(uint8_t *const *plane, uint8_t *chunky, int pixels, int depth)
{
    int x, p;
    for (x = 0; x < pixels; x++) {
        uint8_t v = 0;
        for (p = 0; p < depth; p++) {
            v |= (uint8_t)(((plane[p][x >> 3] >> (7 - (x & 7))) & 1) << p);
        }
        chunky[x] = v;
    }
}

void c2p_rgb332(uint8_t value, uint8_t *r, uint8_t *g, uint8_t *b)
{
#if C2P_RGB332_BLUE_HIGH
    /* big-endian bitfield layout of LVGL's lv_color8_t: blue in the top two bits, red in the low three */
    int bb = (value >> 6) & 3, gg = (value >> 3) & 7, rr = value & 7;
#else
    int rr = (value >> 5) & 7, gg = (value >> 2) & 7, bb = value & 3;
#endif
    *r = (uint8_t)((rr * 255) / 7);
    *g = (uint8_t)((gg * 255) / 7);
    *b = (uint8_t)((bb * 255) / 3);
}

void c2p_ocs_palette(uint8_t palette[32 * 3])
{
    /* 9 greys, the blue / blue-grey tones of LVGL's default theme and the other palette hues it uses */
    static const uint8_t table[32][3] = {
        {0, 0, 0}, {34, 34, 34}, {68, 68, 68}, {102, 102, 102}, {136, 136, 136}, {170, 170, 170}, {204, 204, 204},
        {238, 238, 238}, {255, 255, 255},
        {33, 150, 243}, {25, 118, 210}, {13, 71, 161}, {144, 202, 249}, {227, 242, 253},
        {96, 125, 139}, {176, 190, 197}, {236, 239, 241},
        {244, 67, 54}, {183, 28, 28}, {76, 175, 80}, {27, 94, 32}, {255, 152, 0}, {255, 235, 59}, {0, 188, 212},
        {156, 39, 176}, {233, 30, 99}, {121, 85, 72}, {205, 220, 57}, {0, 150, 136},
        {255, 205, 210}, {200, 230, 201}, {255, 224, 178}
    };
    int i;
    for (i = 0; i < 32; i++) {
        palette[i * 3] = table[i][0];
        palette[i * 3 + 1] = table[i][1];
        palette[i * 3 + 2] = table[i][2];
    }
}

void c2p_build_lut(const uint8_t *palette, int entries, uint8_t lut[256])
{
    int c, e;
    for (c = 0; c < 256; c++) {
        uint8_t r, g, b;
        int best = 0, bestd = 0x7fffffff;
        c2p_rgb332((uint8_t)c, &r, &g, &b);
        for (e = 0; e < entries; e++) {
            int dr = (int)r - palette[e * 3], dg = (int)g - palette[e * 3 + 1], db = (int)b - palette[e * 3 + 2];
            int d = dr * dr * 3 + dg * dg * 4 + db * db * 2;
            if (d < bestd) { bestd = d; best = e; }
        }
        lut[c] = (uint8_t)best;
    }
}
