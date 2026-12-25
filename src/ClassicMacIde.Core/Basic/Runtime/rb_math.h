/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RB_MATH_H
#define CMS_RB_MATH_H

#include "rb_core.h"

/* SQR: an error for a negative number, else retro_isqrt(). */
rb_i16 rb_sqr(rb_i16 value, int line, unsigned char file);

#endif
