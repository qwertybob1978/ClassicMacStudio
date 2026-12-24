/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "rb_math.h"
#include "retro_math.h"

rb_i16 rb_sqr(rb_i16 value, int line, unsigned char file)
{
    if (value < 0) rb_error(RB_E_ILLEGAL, line, file);
    return (rb_i16)retro_isqrt(value);
}
