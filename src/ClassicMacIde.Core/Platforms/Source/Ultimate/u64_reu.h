/*
 * u64_reu - RAM Expansion Unit (CBM 1750/1764 style, up to 16 MB on the Ultimate) by DMA.
 * Registers: $DF00 status, $DF01 command, $DF02/03 C64 address, $DF04/05/06 REU address (24 bit),
 * $DF07/08 length, $DF09 IRQ mask, $DF0A address control. Commands: $90 stash (C64 to REU), $91 fetch (REU to C64),
 * $92 swap, $93 verify (bit 7 = execute, bit 4 = 1: do not wait for a write to $FF00, so the transfer starts at once).
 * Part of the Commodore 64 Ultimate runtime (c64u). cc65, C89.
 */
#ifndef U64_REU_H
#define U64_REU_H

#define REU_STATUS   0xDF00u
#define REU_COMMAND  0xDF01u
#define REU_C64_LO   0xDF02u
#define REU_C64_HI   0xDF03u
#define REU_ADDR_LO  0xDF04u
#define REU_ADDR_HI  0xDF05u
#define REU_ADDR_BANK 0xDF06u
#define REU_LEN_LO   0xDF07u
#define REU_LEN_HI   0xDF08u
#define REU_IRQ_MASK 0xDF09u
#define REU_ADDR_CTL 0xDF0Au

#define REU_CMD_STASH  0x90u
#define REU_CMD_FETCH  0x91u
#define REU_CMD_SWAP   0x92u
#define REU_CMD_VERIFY 0x93u

#define REU_STATUS_VERIFY_ERROR 0x20u   /* "fault" bit of the status register */

/* 24-bit REU address of an offset in a 64 KB bank. */
unsigned long reu_addr24(unsigned char bank, unsigned int offset);

/* Largest block one DMA call moves (a length of 0 would mean 65536, so 65535 is used). */
#define REU_CHUNK 0xFFFFu

/* 1 when an REU answers on the registers (a register read-back test; the REU must be enabled in the Ultimate menu). */
unsigned char reu_present(void);

/* Number of 64 KB banks (1 to 256) found by a non-destructive probe that detects address wrap-around, 0 without REU. */
unsigned int reu_banks(void);

/* Capacity in KB (banks * 64). */
unsigned long reu_size_kb(void);

/* Copies len bytes from the C64 memory at src to the REU at reu24 (stash). Blocks over 64 KB are done in chunks. */
void reu_stash(const void *src, unsigned long reu24, unsigned long len);

/* Copies len bytes from the REU at reu24 to the C64 memory at dst (fetch). */
void reu_fetch(void *dst, unsigned long reu24, unsigned long len);

/* Exchanges the C64 block with the REU block (one chunk, at most REU_CHUNK bytes). */
void reu_swap(void *mem, unsigned long reu24, unsigned int len);

/* 1 when the C64 block equals the REU block (one chunk). */
unsigned char reu_verify(const void *mem, unsigned long reu24, unsigned int len);

#endif
