#ifndef CMS_TABLE_RNG_H
#define CMS_TABLE_RNG_H

/* The seeded generator of the table games (shuffle of Twenty-One Table, reels of Lucky Reels): a 32-bit linear
 * congruential generator. The 32-bit arithmetic is masked so that every platform, also one with a 64-bit long,
 * draws the same numbers from the same seed, which is what the recorded test scripts rely on. */
static unsigned long table_state = 1;

static void table_srand(unsigned long seed)
{
    table_state = (seed * 2654435761UL + 12345UL) & 0xFFFFFFFFUL;
}

/* A number from 0 to limit - 1 (limit at most 32767). */
static unsigned table_rand(unsigned limit)
{
    table_state = (table_state * 1103515245UL + 12345UL) & 0xFFFFFFFFUL;
    return limit ? (unsigned)(((table_state >> 16) & 0x7FFFUL) % limit) : 0;
}

#endif
