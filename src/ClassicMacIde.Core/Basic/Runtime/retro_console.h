/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_CONSOLE_H
#define CMS_RETRO_CONSOLE_H

/* A portable text console for C programs (and the base of RetroBASIC's PRINT and INPUT).
 *
 * Add retro_console.c, retro_console_input.c, retro_console_time.c and the one backend of the machine
 * (retro_console_<machine>.c) to the program. Text is ASCII on every machine. With cc65 this header selects the
 * ASCII character map, so include it before any string or character literal.
 *
 * Columns and rows count from 0. Colours are the sixteen CGA colours (0 black, 1 blue, 2 green, 3 cyan, 4 red,
 * 5 magenta, 6 brown, 7 light grey, 8 to 15 the bright ones); a machine with fewer shows the nearest, and a
 * one-colour screen ignores them. */

#if defined(__CC65__)
#include <ascii_charmap.h>
#endif

#define RCON_KEY_BACKSPACE 8
#define RCON_KEY_ENTER     13
#define RCON_KEY_ESCAPE    27
#define RCON_KEY_UP        128
#define RCON_KEY_DOWN      129
#define RCON_KEY_LEFT      130
#define RCON_KEY_RIGHT     131

/* Leaves a colour unchanged in rcon_color(). */
#define RCON_KEEP 255

void rcon_open(void);
void rcon_close(void);
void rcon_clear(void);

/* '\n' starts a new line; text that passes the right edge wraps and the screen scrolls at the bottom. */
void rcon_put(char c);
void rcon_write(const char *text);

void rcon_locate(unsigned char column, unsigned char row);
unsigned char rcon_column(void);
unsigned char rcon_row(void);
unsigned char rcon_columns(void);
unsigned char rcon_rows(void);
void rcon_color(unsigned char foreground, unsigned char background);

/* The key waiting to be read (ASCII or RCON_KEY_*), or 0 when there is none. */
int rcon_key(void);
/* Waits for a key and returns it. */
int rcon_wait_key(void);
/* Reads a line with echo and Backspace until Enter. At most size - 1 characters; returns their number. */
int rcon_read_line(char *buffer, int size);

/* Seconds since rcon_open(); always 0 on a machine without a clock (Apple II, CP/M, BBC Micro). */
unsigned int rcon_seconds(void);
/* Waits about this many seconds, or until a key is pressed. Does nothing on a machine without a clock. */
void rcon_sleep(unsigned int seconds);
/* A value that differs from run to run (timer, raster position, key press timing), to seed a random generator. */
unsigned int rcon_entropy(void);
void rcon_beep(void);

#endif
