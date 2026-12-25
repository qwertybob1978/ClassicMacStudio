/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "retro_random.h"

static unsigned short state = 0x2A6D;

void rrnd_seed(unsigned int seed)
{
    state = (unsigned short)(seed ^ 0x2A6D);
    if (!state) state = 1;
}

unsigned int rrnd_next(void)
{
    state = (unsigned short)(state ^ (unsigned short)(state << 7));
    state = (unsigned short)(state ^ (state >> 9));
    state = (unsigned short)(state ^ (unsigned short)(state << 8));
    return state;
}

int rrnd_below(int limit)
{
    if (limit < 2) return 0;
    return (int)(rrnd_next() % (unsigned int)limit);
}
