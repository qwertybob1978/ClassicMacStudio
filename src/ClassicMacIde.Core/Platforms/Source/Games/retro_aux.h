/* Auxiliary memory of the Apple IIe (enhanced), 128 KB profile.
 *
 * The 80-column card carries 64 KB of auxiliary RAM. cc65's extended-memory driver a2e.auxmem.emd gives 190 pages of 256
 * bytes (47.5 KB, aux $0200-$BFFF) as a linear store that is copied to and from main memory: it is for data that does not
 * fit the 21 KB of program memory (a spreadsheet grid, a word processor's text buffer, a map or art cache, save games).
 * Code cannot run from it; code goes into the Language Card image instead (see retro_gfx_apple2.c, segment LCX).
 *
 *   retro_aux_open()                       probes for the card and installs the driver; returns the 256-byte pages (190) or 0
 *   retro_aux_write(offset, source, n)     main memory -> aux, byte offset 0 .. 48639
 *   retro_aux_read(offset, destination, n) aux -> main memory
 *
 * The probe writes to aux $03C0 (the driver does not check for the hardware and would otherwise write main memory on a
 * machine without the card). All functions are static: those a program does not use are dropped by the compiler.
 */
#ifndef RETRO_AUX_H
#define RETRO_AUX_H

#include <apple2enh.h>
#include <em.h>

static unsigned char aux_probe_result;

/* 1 when aux RAM exists: main $03C0 = $A5, then $5A is written with RAMWRT on (soft switches $C005/$C004); without aux RAM
 * the second write lands in main memory and the value differs. Everything between the two switches is one asm sequence,
 * because with RAMWRT on every store, including the C software stack, would go to aux memory. */
static unsigned char retro_aux_present(void)
{
    __asm__("lda $03C0");
    __asm__("pha");
    __asm__("lda #$A5");
    __asm__("sta $03C0");
    __asm__("sta $C005");
    __asm__("lda #$5A");
    __asm__("sta $03C0");
    __asm__("sta $C004");
    __asm__("lda $03C0");
    __asm__("sta %v", aux_probe_result);
    __asm__("pla");
    __asm__("sta $03C0");
    return aux_probe_result == 0xA5;
}

static unsigned retro_aux_open(void)
{
    if (!retro_aux_present()) return 0;
    if (em_install(a2e_auxmem_emd) != EM_ERR_OK) return 0;
    return em_pagecount();
}

static void retro_aux_copy(unsigned long offset, void *main_memory, unsigned count, unsigned char to_aux)
{
    struct em_copy c;
    c.buf = main_memory;
    c.offs = (unsigned char)offset;
    c.page = (unsigned)(offset >> 8);
    c.count = count;
    if (to_aux) em_copyto(&c);
    else em_copyfrom(&c);
}

static void retro_aux_write(unsigned long offset, const void *source, unsigned count)
{
    retro_aux_copy(offset, (void *)source, count, 1);
}

static void retro_aux_read(unsigned long offset, void *destination, unsigned count)
{
    retro_aux_copy(offset, destination, count, 0);
}

#endif
