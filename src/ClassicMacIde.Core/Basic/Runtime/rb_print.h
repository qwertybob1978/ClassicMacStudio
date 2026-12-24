/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_PRINT_H
#define CMS_RB_PRINT_H

/* PRINT formatting. */

#include "rb_core.h"

void rb_print_number(rb_i16 value);
void rb_print_zone(void);
void rb_print_tab(rb_i16 column);
void rb_print_spc(rb_i16 count);

#endif
