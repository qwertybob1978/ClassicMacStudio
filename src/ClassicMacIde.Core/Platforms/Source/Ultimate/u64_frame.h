/*
 * u64_frame - frame pacing from the VIC raster, and a work budget for the CPU speed in effect.
 * Game time is never counted in CPU cycles: wait_frame() returns once per video frame at every clock.
 * Part of the Commodore 64 Ultimate runtime (c64u). cc65, C89.
 */
#ifndef U64_FRAME_H
#define U64_FRAME_H

/* CPU cycles of one PAL frame at 1 MHz (the 0.985 MHz clock): 312 lines of 63 cycles. */
#define FRAME_CYCLES_1MHZ 19656UL

/* Raster line the frame wait synchronises to. */
#define FRAME_SYNC_LINE 0xF8u

/* Waits for the start of the next frame (raster line FRAME_SYNC_LINE); if the line is being shown it first waits for it to end.
 * wait_frame_count() counts the calls. */
void wait_frame(void);

/* Frames waited for since start. */
unsigned int wait_frame_count(void);

/* CPU cycles available in one frame at the given clock (MHz as measured with u64_measure_mhz()). */
unsigned long work_budget(unsigned char mhz);

/* How many units of work of cycles_per_unit fit into a frame after reserving reserve cycles for everything else;
 * at most max_units. The games use it to scale what they update per tick (units, pathfinding steps, renderer detail). */
unsigned int work_units(unsigned char mhz, unsigned int cycles_per_unit, unsigned long reserve, unsigned int max_units);

#endif
