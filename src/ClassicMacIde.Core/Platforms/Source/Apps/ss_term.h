/*
 * ss_term.h - the small terminal layer under the text-mode spreadsheet (ss_text.c).
 *
 * The text user interfaces (the spreadsheet and the small-screen word processor) reach the machine through this
 * layer: ss_term_cc65.c (conio: C64, C128, Apple II, Atari 8-bit, VIC-20), ss_term_cpm.c (ANSI or ADM-31 terminal)
 * and ss_term_zx.c (ZX Spectrum).
 */
#ifndef SS_TERM_H
#define SS_TERM_H

/* Keys returned by term_key (printable characters are returned as they are). */
#define K_UP     0x80
#define K_DOWN   0x81
#define K_LEFT   0x82
#define K_RIGHT  0x83
#define K_BS     0x84
#define K_HOME   0x85
#define K_ESC    0x86
#define K_ENTER  0x0D

void term_init(void);
void term_mixed_case(void);                                  /* show lower case letters where the machine can */
void term_done(void);
int  term_width(void);
int  term_height(void);
void term_clear(void);
void term_at(int x, int y, const char *text, int inverse);   /* text must fit on the line */
int  term_key(void);                                         /* waits for a key */
#ifdef __SPECTRUM__
int  term_poll(void);                                        /* a key when one is pressed, else 0 (no waiting) */
#endif
const char *term_name(void);                                 /* "COMMODORE 64", ... */

#endif
