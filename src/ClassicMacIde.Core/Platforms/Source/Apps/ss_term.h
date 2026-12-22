/*
 * ss_term.h - the small terminal layer under the text-mode spreadsheet (ss_text.c).
 *
 * Commodore 64, Commodore 128, Apple II and CP/M all share the same user interface; each supplies this layer:
 * ss_term_cc65.c (conio: C64, C128, Apple II) and ss_term_cpm.c (ANSI or ADM-31 terminal).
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
void term_done(void);
int  term_width(void);
int  term_height(void);
void term_clear(void);
void term_at(int x, int y, const char *text, int inverse);   /* text must fit on the line */
int  term_key(void);                                         /* waits for a key */
const char *term_name(void);                                 /* "COMMODORE 64", ... */

#endif
