/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_STR_H
#define CMS_RB_STR_H

/* BASIC strings: fixed buffers of capacity + 1 bytes, NUL terminated. Nothing is cut silently. */

#include "rb_core.h"

void rb_str_set(char *to, rb_u8 capacity, const char *from, int line, unsigned char file);
void rb_str_append(char *to, rb_u8 capacity, const char *from, int line, unsigned char file);
void rb_mid_set(char *to, rb_i16 start, rb_i16 count, const char *from, int line, unsigned char file);

void rb_chr(char *to, rb_i16 code, int line, unsigned char file);
void rb_str_number(char *to, rb_i16 value);
void rb_hex(char *to, rb_i16 value);
void rb_left(char *to, rb_u8 capacity, const char *from, rb_i16 count, int line, unsigned char file);
void rb_right(char *to, rb_u8 capacity, const char *from, rb_i16 count, int line, unsigned char file);
void rb_mid(char *to, rb_u8 capacity, const char *from, rb_i16 start, rb_i16 count, int line, unsigned char file);
void rb_ucase(char *to, const char *from);
void rb_lcase(char *to, const char *from);
void rb_ltrim(char *to, const char *from);
void rb_rtrim(char *to, const char *from);
void rb_repeat(char *to, rb_u8 capacity, rb_i16 count, rb_i16 code, int line, unsigned char file);

rb_i16 rb_asc(const char *text, int line, unsigned char file);
rb_i16 rb_instr(rb_i16 start, const char *text, const char *find, int line, unsigned char file);
rb_i16 rb_val(const char *text);
/* Reads a whole number (spaces, sign, digits or &H) at text. Returns the characters used, 0 when there is none or
 * it does not fit 16 bits. */
int rb_parse(const char *text, rb_i16 *value);

#endif
