/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/*
 * trs80m4.h - the TRS-80 Model 4 and 4P in native Model 4 mode, for Z88DK: the 80 x 24 (or 40 x 24 wide character)
 * screen, block graphics, the keyboard, the built-in speaker, the 60 Hz clock and the sectors of the boot disk.
 *
 * The program owns the machine: no DOS or ROM routine is called, and the only interrupt is the 60 Hz clock, which
 * reads the keyboard into a buffer of 63 keys so that typing is not lost while the program is busy. putchar and printf write to
 * this screen.
 */
#ifndef CMS_TRS80M4_H
#define CMS_TRS80M4_H

#define M4_KEY_UP      0x80
#define M4_KEY_DOWN    0x81
#define M4_KEY_LEFT    0x82
#define M4_KEY_RIGHT   0x83
#define M4_KEY_BACK    0x84      /* shift + left arrow */
#define M4_KEY_CLEAR   0x85
#define M4_KEY_BREAK   0x86
#define M4_KEY_ENTER   13

/* columns is 80 or 40 (double-width characters). Clears the screen. */
void m4_init(unsigned char columns);
unsigned char m4_columns(void);          /* 80 or 40; always 24 rows */
void m4_clear(void);
/* Text from column x, row y (both from 0); clipped at the end of the line. inverse needs m4_inverse_mode(1). */
void m4_text(unsigned char x, unsigned char y, const char *text, unsigned char inverse);
void m4_put(unsigned char x, unsigned char y, unsigned char code);
void m4_putc(char c);                    /* at the cursor, with scrolling; '\n' ends the line, 12 clears */

/* On: codes 128 to 255 are the inverse of 0 to 127. Off (the default): codes 128 to 191 are 2 x 3 block graphics. */
void m4_inverse_mode(unsigned char on);
/* One block-graphics pixel: x 0 to 2 * columns - 1 (159), y 0 to 71. Needs inverse mode off. */
void m4_plot(unsigned char x, unsigned char y, unsigned char on);

int m4_key(void);                        /* the next key typed, or 0; does not wait */
int m4_wait_key(void);

void m4_wait_tick(void);                 /* waits for the next 1/60 s clock tick */
/* A square wave on the built-in speaker: half_period is a delay count (20 = high, 200 = low), cycles its length. */
void m4_sound(unsigned char half_period, unsigned int cycles);

/* The boot disk: 40 tracks of 18 sectors (0 to 17) of 256 bytes on drive 0. 0 is success. */
int m4_disk_read(unsigned char track, unsigned char sector, void *buffer);
int m4_disk_write(unsigned char track, unsigned char sector, const void *buffer);

#endif
