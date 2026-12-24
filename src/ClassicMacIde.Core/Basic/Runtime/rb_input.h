/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_INPUT_H
#define CMS_RB_INPUT_H

/* INPUT, LINE INPUT, INKEY$ and INPUT$. */

#include "rb_core.h"

void rb_input_line(const char *prompt, unsigned char question);
void rb_input_number(rb_i16 *value);
void rb_input_byte(rb_u8 *value);
void rb_input_text(char *to, rb_u8 capacity);
/* 1 when every value was read; else asks for the line again. */
unsigned char rb_input_done(void);
void rb_line_input(const char *prompt, char *to, rb_u8 capacity);
void rb_inkey(char *to);
void rb_keys(char *to, rb_u8 capacity, rb_i16 count, int line, unsigned char file);

#endif
