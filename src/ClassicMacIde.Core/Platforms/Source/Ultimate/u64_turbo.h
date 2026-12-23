/*
 * u64_turbo - CPU speed of the Ultimate 64 family through "U64 Turbo Control" ($D031).
 * The index means a different speed on each board, so the two tables are kept and the board is named explicitly.
 * Part of the Commodore 64 Ultimate runtime (c64u). cc65, C89.
 */
#ifndef U64_TURBO_H
#define U64_TURBO_H

#define U64_BOARD_ID_U64     0   /* Ultimate 64, Ultimate 64 Elite, Commodore 64 Ultimate: 1..48 MHz */
#define U64_BOARD_ID_ELITE2  1   /* Ultimate 64 Elite-II: 1..64 MHz */

/* The project's build defines -DU64_BOARD_ELITE2=1 for the Elite-II profile. */
#ifdef U64_BOARD_ELITE2
#define U64_DEFAULT_BOARD U64_BOARD_ID_ELITE2
#else
#define U64_DEFAULT_BOARD U64_BOARD_ID_U64
#endif

#define U64_NO_BADLINES 0x80     /* bit 7 of $D031: 1 = the CPU keeps running through badlines */

/* MHz of each speed index (verified against the vendor documentation; verify the real clocks with u64_measure_mhz()). */
extern const unsigned char U64_MHZ[16];
extern const unsigned char ELITE2_MHZ[16];

/* MHz of an index on a board (index is masked to 4 bits). */
unsigned char u64_turbo_mhz(unsigned char board, unsigned char index);

/* Index of the fastest speed that is at most mhz on the board; an unavailable speed picks the next lower one,
 * anything below 1 MHz gives 0. */
unsigned char u64_turbo_for_mhz(unsigned char board, unsigned char mhz);

/* Sets the speed index (bits 0-3), badline timing stays emulated. The first call remembers the old register value. */
void u64_turbo_set(unsigned char index);

/* Sets the index and, when no_badlines is not 0, lets the CPU run through badlines. */
void u64_turbo_set_ex(unsigned char index, unsigned char no_badlines);

/* Speed index now in effect (bits 0-3 of $D031). */
unsigned char u64_turbo_get(void);

/* Puts back the value that was in the register before the first u64_turbo_set(); call it before returning to BASIC
 * or another program. Does nothing when the speed was never set. */
void u64_turbo_restore(void);

/* Measures the effective CPU clock in MHz (rounded) by counting a fixed-length loop over one PAL raster frame.
 * The raster always runs at the 1 MHz rate, so the result tells the real speed on any board. Interrupts are
 * disabled while it runs (about 20 ms). Whether the raster keeps its rate under turbo is to be verified on hardware. */
unsigned char u64_measure_mhz(void);

#endif
