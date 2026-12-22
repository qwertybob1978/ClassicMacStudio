#ifndef CMS_EXPEDITION_RNG_H
#define CMS_EXPEDITION_RNG_H

static unsigned short random16(unsigned short *seed)
{
    *seed = (unsigned short)((*seed * 25173UL + 13849UL) & 65535UL);
    return *seed;
}

#endif
