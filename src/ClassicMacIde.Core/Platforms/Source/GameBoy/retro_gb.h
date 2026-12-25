/* Game Boy and Game Boy Color runtime of the ClassicStudio games (GBDK-2020).
 *
 * The screen is 20 x 18 tiles of 8 x 8 pixels on a 32 x 32 tile background map that can scroll; one window line can
 * serve as a status line and 40 hardware sprites (10 on one scan line) draw what moves. Art comes from the project's
 * .cmsprites document through the generated gb_art.h / gb_art.c, which live in a switched ROM bank (MBC5). */
#ifndef CMS_RETRO_GB_H
#define CMS_RETRO_GB_H

#include <gb/gb.h>
#include <stdint.h>

/* Two sound voices: the tune on pulse channel 1, effects on pulse channel 2 (noise effects on channel 4). */
#define RETRO_GFX_VOICES 2
#include "retro_gfx.h"

#define GB_COLS 20
#define GB_ROWS 18
#define GB_MAP 32
#define GB_WINDOW_Y 136 /* the status line: the last 8 pixel rows */

/* Events of retro_gfx_poll_key(): 'w','a','s','d' (D-pad), ' ' (A), 'e' (B), 'm' (Select), 'p' (Start). */
void gb_open(void);
/* Blanks the background and hides the sprites; the scroll position goes back to the top left. */
void gb_cls(void);
/* Text in the built-in 8 x 8 font on the background map. */
void gb_text(uint8_t x, uint8_t y, const char *text);
void gb_center(uint8_t y, const char *text);
/* Right-aligned number in a field of the given width (space padded). */
void gb_number(uint8_t x, uint8_t y, uint32_t value, uint8_t width);
/* The status line in the window layer, shown at the bottom of the screen. */
void gb_status(const char *text);
void gb_status_number(uint8_t x, uint32_t value, uint8_t width);
void gb_status_off(void);
/* One background tile (an ART_ id of gb_art.h, or a font tile) with its Game Boy Color palette. */
void gb_tile(uint8_t x, uint8_t y, uint8_t tile);
/* A 16 x 16 piece: four tiles from the given one (top left, top right, bottom left, bottom right). */
void gb_tile16(uint8_t x, uint8_t y, uint8_t tile);
/* Sprite slot (0..39) at a screen position in pixels, showing an ART_OBJ_ tile; gb_hide() removes it. */
void gb_sprite(uint8_t slot, int16_t x, int16_t y, uint8_t tile);
void gb_hide(uint8_t slot);
void gb_hide_sprites(void);
/* Camera over the 256 x 256 background map. */
void gb_scroll(uint8_t x, uint8_t y);
/* Buttons held now (J_ bits of GBDK). */
#define gb_held() joypad()
/* Waits for a button press (the menus); returns the event. */
int gb_wait_key(void);
/* Battery-backed save RAM (MBC5): a block of up to 120 bytes with a checksum. gb_load returns 0 when none is stored. */
void gb_save(const void *data, uint8_t size);
uint8_t gb_load(void *data, uint8_t size);

#endif
