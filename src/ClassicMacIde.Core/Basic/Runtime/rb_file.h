/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_FILE_H
#define CMS_RB_FILE_H

/* RetroBASIC's file statements over retro_file: every failure is a BASIC error. */

#include "rb_core.h"
#include "retro_file.h"

void rb_file_open(rb_i16 number, const char *name, unsigned char mode, int line, unsigned char file);
void rb_file_kill(const char *name, int line, unsigned char file);
void rb_file_text(rb_i16 number, const char *text, int line, unsigned char file);
void rb_file_quoted(rb_i16 number, const char *text, int line, unsigned char file);
void rb_file_number(rb_i16 number, rb_i16 value, int line, unsigned char file);
void rb_file_zone(rb_i16 number, int line, unsigned char file);
void rb_file_newline(rb_i16 number, int line, unsigned char file);
void rb_file_line(rb_i16 number, char *buffer, unsigned char capacity, int line, unsigned char file);
void rb_file_item(rb_i16 number, char *buffer, unsigned char capacity, int line, unsigned char file);
rb_i16 rb_file_read_number(rb_i16 number, int line, unsigned char file);
rb_i16 rb_file_eof(rb_i16 number, int line, unsigned char file);

#endif
