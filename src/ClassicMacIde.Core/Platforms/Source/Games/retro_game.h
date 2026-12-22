#ifndef CMS_RETRO_GAME_H
#define CMS_RETRO_GAME_H

#define RETRO_REDRAW 256
#define RETRO_QUIT   257

int retro_open(const char *title);
void retro_close(void);
void retro_clear(void);

/* Coordinates are zero-based on a 40x16 grid. Native cells are 8x8 pixels. */
void retro_text(unsigned char x, unsigned char y, const char *text);

/* One MSB-first byte per row. Tiles replace all pixels. Sprites leave zero bits
 * transparent. Character-cell backends display the fallback glyph instead. */
void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback);
void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback);

/* Wait for the next refresh or scheduler tick. CP/M has no standard frame timer. */
void retro_wait_frame(void);
void retro_beep(void);

/* Returns a character, RETRO_REDRAW, RETRO_QUIT, or 0 if no event is available. */
int retro_poll_key(void);

#if defined(__DOS__)
/* DOS mouse (INT 33h, optional): 1 when the left button was clicked since the last call, with the clicked cell of the
 * 40x16 grid (255, 255 when outside it). Without a driver it always returns 0, and retro_poll_key() keeps working. */
int retro_mouse_click(unsigned char *x, unsigned char *y);
#endif

#endif
