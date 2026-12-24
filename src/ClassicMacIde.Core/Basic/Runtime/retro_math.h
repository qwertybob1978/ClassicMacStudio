/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_MATH_H
#define CMS_RETRO_MATH_H

/* Integer mathematics for machines without floating point. */

/* The whole part of the square root; 0 for negative values. */
int retro_isqrt(int value);

#endif
