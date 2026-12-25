/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#ifndef CMS_RETRO_RANDOM_H
#define CMS_RETRO_RANDOM_H

/* Pseudo random numbers that are the same on every compiler for the same seed (a 16 bit xorshift generator). */

void rrnd_seed(unsigned int seed);
/* 1 to 65535. */
unsigned int rrnd_next(void);
/* 0 to limit - 1; 0 when limit is below 2. */
int rrnd_below(int limit);

#endif
