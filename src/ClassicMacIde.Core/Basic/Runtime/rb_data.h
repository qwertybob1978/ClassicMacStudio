/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_DATA_H
#define CMS_RB_DATA_H

/* DATA, READ and RESTORE. The items are the texts as written. */

#include "rb_core.h"

void rb_data_start(const char *const *items, unsigned int count);
void rb_restore(unsigned int index);
rb_i16 rb_read_number(int line, unsigned char file);
rb_u8 rb_read_byte(int line, unsigned char file);
void rb_read_text(char *to, rb_u8 capacity, int line, unsigned char file);

#endif
