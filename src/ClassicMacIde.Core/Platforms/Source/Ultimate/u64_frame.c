#include "u64_frame.h"

#define RASTER_LINE (*(volatile unsigned char *)0xD012)

static unsigned int frame_counter;

void wait_frame(void)
{
    while (RASTER_LINE == FRAME_SYNC_LINE) {
    }
    while (RASTER_LINE != FRAME_SYNC_LINE) {
    }
    ++frame_counter;
}

unsigned int wait_frame_count(void)
{
    return frame_counter;
}

unsigned long work_budget(unsigned char mhz)
{
    return FRAME_CYCLES_1MHZ * (unsigned long)(mhz == 0 ? 1 : mhz);
}

unsigned int work_units(unsigned char mhz, unsigned int cycles_per_unit, unsigned long reserve, unsigned int max_units)
{
    unsigned long budget = work_budget(mhz);
    unsigned long units;

    if (cycles_per_unit == 0 || budget <= reserve) {
        return 0;
    }
    units = (budget - reserve) / cycles_per_unit;
    if (units > max_units) {
        units = max_units;
    }
    return (unsigned int)units;
}
