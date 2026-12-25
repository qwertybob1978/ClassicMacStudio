#ifndef CMS_RETRO_GFX_HOST_H
#define CMS_RETRO_GFX_HOST_H

/* Extras of the host backend (retro_gfx_host.c) for tests and screenshots. Not part of the platform API. */

/* Key script: '.' = idle frame, '#' = numbered screenshot, anything else = a key. Ends with RETRO_QUIT. */
void retro_gfx_host_script(const char *keys);
/* Writes the visible frame (sprites included) as a 4-bit indexed PNG; scale 0 = RETRO_HOST_SCALE or 1. */
int retro_gfx_host_save_png(const char *path, int scale);
/* One byte per pixel, RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT, logical colours. */
const unsigned char *retro_gfx_host_pixels(void);
unsigned long retro_gfx_host_checksum(void);
int retro_gfx_host_colors(void);
unsigned long retro_gfx_host_frames(void);
/* Native 1-bit screen (RETRO_HOST_MONO): cells drawn with a tile id that has no picture. */
unsigned long retro_gfx_host_mono_missing(void);
/* The text drawn on a grid row (retro_gfx_text), trailing spaces removed; tiles do not erase it. */
const char *retro_gfx_host_text(unsigned char row);
/* Tones started through retro_gfx_tone() (silent on the host) and the note last set on a voice (0 = silent). */
unsigned long retro_gfx_host_tones(void);
unsigned char retro_gfx_host_tone(unsigned char voice);

#endif
