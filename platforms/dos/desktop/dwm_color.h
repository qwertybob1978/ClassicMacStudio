#ifndef DWM_COLOR_H
#define DWM_COLOR_H

/*
 * Colours of Panels. An LVGL colour value (8 bits) is an index into one palette of 256 entries:
 *
 *   0..15     the 16 Windows colours (black, maroon, green, olive, navy, purple, teal, silver, grey, red, lime,
 *             yellow, blue, fuchsia, aqua, white)
 *   16..231   a 6 x 6 x 6 colour cube
 *   232..254  greys
 *   255       white (LVGL's lv_color_white)
 *
 * A palette file PANELS.PAL (768 bytes, 6-bit VGA values) replaces it. Cards with 256 colours show the palette,
 * 16-colour cards the nearest of entries 0..15, 1-bit cards a dithered grey of its brightness.
 */

/* The colours of the windows: DWM_C_* index dwm_theme[]. */
enum {
    DWM_C_DESKTOP, DWM_C_FACE, DWM_C_TEXT, DWM_C_LIGHT, DWM_C_SHADOW, DWM_C_TITLE, DWM_C_TITLETEXT,
    DWM_C_TITLEOFF, DWM_C_TITLEOFFTEXT, DWM_C_SELECT, DWM_C_SELECTTEXT, DWM_COLOURS
};

#define DWM_SCHEMES 3

extern unsigned char dwm_theme[DWM_COLOURS];
extern unsigned char dwm_palette[768];            /* 6 bits per gun */
extern const char *const dwm_scheme_names[DWM_SCHEMES];
extern const char *const dwm_colour_keys[DWM_COLOURS];   /* the names in DWM.CFG */

/* The default palette, then PANELS.PAL when there is one. */
void dwm_palette_load(const char *path);
/* The theme of a scheme; depth 1 gets black on white. */
void dwm_theme_set(int scheme, int depth);
/* The palette entry nearest to a colour. */
unsigned char dwm_rgb(unsigned char r, unsigned char g, unsigned char b);
/* Brightness 0..255 of an entry. */
unsigned char dwm_luminance(unsigned char index);

#endif
