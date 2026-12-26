/* The palette and the window colour schemes, see dwm_color.h. */
#include <stdio.h>

#include "dwm_color.h"

unsigned char dwm_theme[DWM_COLOURS];
unsigned char dwm_palette[768];

const char *const dwm_scheme_names[DWM_SCHEMES] = { "Windows 95", "Midnight", "Contrast" };
const char *const dwm_colour_keys[DWM_COLOURS] = {
    "desktop", "face", "text", "light", "shadow", "title", "titletext", "titleoff", "titleofftext", "select",
    "selecttext" };

/* Entries 0..15 are the Windows colours, so these numbers are their names above. */
static const unsigned char schemes[DWM_SCHEMES][DWM_COLOURS] = {
    /* desk face text light shad title ttext off offtext sel seltext */
    { 4, 7, 0, 15, 8, 4, 15, 8, 7, 4, 15 },          /* Windows 95 on dark blue */
    { 0, 8, 15, 7, 0, 4, 15, 0, 7, 6, 15 },          /* Midnight */
    { 0, 15, 0, 15, 0, 0, 11, 15, 0, 0, 11 },        /* Contrast */
};
static const unsigned char mono_scheme[DWM_COLOURS] = { 4, 255, 0, 255, 0, 0, 255, 255, 0, 0, 255 };

static void set_entry(int index, unsigned r, unsigned g, unsigned b)
{
    dwm_palette[index * 3] = (unsigned char)(r >> 2);
    dwm_palette[index * 3 + 1] = (unsigned char)(g >> 2);
    dwm_palette[index * 3 + 2] = (unsigned char)(b >> 2);
}

void dwm_palette_load(const char *path)
{
    static const unsigned char windows[16][3] = {
        { 0, 0, 0 }, { 128, 0, 0 }, { 0, 128, 0 }, { 128, 128, 0 }, { 0, 0, 128 }, { 128, 0, 128 }, { 0, 128, 128 },
        { 192, 192, 192 }, { 128, 128, 128 }, { 255, 0, 0 }, { 0, 255, 0 }, { 255, 255, 0 }, { 0, 0, 255 },
        { 255, 0, 255 }, { 0, 255, 255 }, { 255, 255, 255 } };
    static const unsigned char level[6] = { 0, 95, 135, 175, 215, 255 };
    static unsigned char loaded[768];
    FILE *file;
    int i;

    for (i = 0; i < 16; ++i) set_entry(i, windows[i][0], windows[i][1], windows[i][2]);
    for (i = 0; i < 216; ++i) set_entry(16 + i, level[i / 36], level[(i / 6) % 6], level[i % 6]);
    for (i = 0; i < 23; ++i) set_entry(232 + i, 8 + i * 10, 8 + i * 10, 8 + i * 10);
    set_entry(255, 255, 255, 255);

    file = fopen(path, "rb");
    if (file == NULL) return;
    if (fread(loaded, 1, sizeof loaded, file) == sizeof loaded)
        for (i = 0; i < 768; ++i) dwm_palette[i] = (unsigned char)(loaded[i] & 63);
    fclose(file);
}

void dwm_theme_set(int scheme, int depth)
{
    int i;
    if (scheme < 0 || scheme >= DWM_SCHEMES) scheme = 0;
    for (i = 0; i < DWM_COLOURS; ++i)
        dwm_theme[i] = depth == 1 ? mono_scheme[i] : schemes[scheme][i];
}

unsigned char dwm_rgb(unsigned char r, unsigned char g, unsigned char b)
{
    unsigned long best = 0xFFFFFFFFUL, distance;
    int i, found = 0;
    int red = r >> 2, green = g >> 2, blue = b >> 2;
    for (i = 0; i < 256; ++i) {
        int dr = red - dwm_palette[i * 3], dg = green - dwm_palette[i * 3 + 1], db = blue - dwm_palette[i * 3 + 2];
        distance = (unsigned long)(2 * dr * dr) + (unsigned long)(4 * dg * dg) + (unsigned long)(3 * db * db);
        if (distance < best) {
            best = distance;
            found = i;
            if (distance == 0) break;
        }
    }
    return (unsigned char)found;
}

unsigned char dwm_luminance(unsigned char index)
{
    const unsigned char *entry = dwm_palette + index * 3;
    unsigned value = (unsigned)entry[0] * 77U + (unsigned)entry[1] * 150U + (unsigned)entry[2] * 29U;  /* max 63 * 256 */
    return (unsigned char)(value / 64U);                      /* 0..252 */
}
