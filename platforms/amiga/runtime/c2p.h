#ifndef C2P_H
#define C2P_H
/* Chunky-to-planar conversion, plain C so it also runs (and is unit-tested) on the host. */
#include <stdint.h>

/* LVGL on a big-endian CPU (68k) lays lv_color8_t out as BBGGGRRR; little-endian hosts use RRRGGGBB. */
#ifndef C2P_RGB332_BLUE_HIGH
#define C2P_RGB332_BLUE_HIGH 1
#endif

/*
 * Converts one row of 8-bit chunky pixels into 'depth' (1..8) bitplane rows. 'pixels' is the number of pixels
 * (a multiple of 8). plane[p] points at the first byte of that plane's row. Pixel 0 lands in bit 7 of byte 0.
 * Only the low 'depth' bits of every chunky value are used. If 'lut' is not NULL every pixel is mapped through it
 * first (used to reduce the 8-bit RGB332 values to a smaller OCS/ECS palette).
 */
void c2p_row(const uint8_t *chunky, uint8_t *const *plane, int pixels, int depth, const uint8_t *lut);

/* The inverse, used by the tests: rebuilds one chunky row from bitplane rows. */
void p2c_row(uint8_t *const *plane, uint8_t *chunky, int pixels, int depth);

/*
 * Builds the colour lookup that maps RGB332 values (LVGL's LV_COLOR_DEPTH 8) to the nearest entry of a palette
 * with 'entries' colours. palette is 'entries' * 3 bytes of 0..255 RGB.
 */
void c2p_build_lut(const uint8_t *palette, int entries, uint8_t lut[256]);

/* The 32-colour OCS/ECS palette (greys plus the hues of the LVGL default theme) as 8-bit RGB triplets. */
void c2p_ocs_palette(uint8_t palette[32 * 3]);

/* Expands an RGB332 value to 8-bit R, G, B. */
void c2p_rgb332(uint8_t value, uint8_t *r, uint8_t *g, uint8_t *b);
#endif
