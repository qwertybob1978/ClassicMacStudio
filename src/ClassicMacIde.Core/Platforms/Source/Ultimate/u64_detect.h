/*
 * u64_detect - find out whether the program runs on an Ultimate 64 with the turbo registers enabled.
 * Part of the Commodore 64 Ultimate runtime (c64u). cc65, C89.
 */
#ifndef U64_DETECT_H
#define U64_DETECT_H

/* "U64 Turbo Control": bits 0-3 speed index, bit 7 = 1 disables badline timing. */
#define U64_TURBO_CTRL_ADDR 0xD031u

/* Returns 1 when $D031 is writable (the firmware's turbo mode is "U64 Turbo Registers" or "TurboEnable Bit"), else 0.
 * Writes $80, reads back masked with $8F and restores the old value; a read of $FF means "not available" (a plain C64,
 * or the turbo mode is "Off"). $D030 bit 0 alone is never trusted because it reads $FF outside the "TurboEnable Bit" mode. */
unsigned char u64_present(void);

#endif
