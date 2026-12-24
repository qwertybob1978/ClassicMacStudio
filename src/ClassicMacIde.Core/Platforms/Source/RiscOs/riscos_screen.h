/* A full-screen 256-colour canvas for the games: the program draws logical colour indices into its own array and this
 * module shows it, centred and scaled by a whole number, in the best 256-colour screen mode of the machine. */
#ifndef CMS_RISCOS_SCREEN_H
#define CMS_RISCOS_SCREEN_H

/* rgb: 16 colours of three bytes. Returns 0 when no suitable mode exists. */
int riscos_screen_open(int width, int height, const unsigned char (*rgb)[3]);
/* Writes the lines of the canvas that differ from the last call. */
void riscos_screen_show(const unsigned char *canvas);
void riscos_screen_close(void);
int riscos_screen_scale_x(void);
int riscos_screen_scale_y(void);
/* A tone on sound channel 1 or 2 (voice 0 or 1): MIDI note, 0 = silent; duration in 1/20 s (255 = until stopped). */
void riscos_sound_open(void);
void riscos_sound(int voice, int note, int duration);

#endif
