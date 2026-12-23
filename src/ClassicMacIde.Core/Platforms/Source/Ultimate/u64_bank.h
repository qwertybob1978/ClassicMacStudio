/*
 * u64_bank - bank switching of a cartridge (EasyFlash and Magic Desk).
 * Part of the Commodore 64 Ultimate runtime (c64u). cc65, C89.
 */
#ifndef U64_BANK_H
#define U64_BANK_H

#define EF_BANK_REG   0xDE00u   /* EasyFlash: bank number, bits 0-5 (64 banks of 16 KB: ROML $8000, ROMH $A000) */
#define EF_MODE_REG   0xDE02u   /* EasyFlash: bit 7 LED, bit 2 mode, bits 1-0 EXROM and GAME (mode values: verify on hardware) */
#define MD_BANK_REG   0xDE00u   /* Magic Desk: bank number, bits 0-5; bit 7 = 1 switches the cartridge off */

#define EF_BANK_MAX   64
#define MD_BANK_MAX   64

/* Selects an EasyFlash bank (0..63). */
void bank_select(unsigned char bank);

/* Selects a Magic Desk bank (0..63). */
void bank_select_md(unsigned char bank);

/* Sets the EasyFlash mode register (see the EasyFlash documentation for the EXROM/GAME values). */
void bank_mode(unsigned char value);

/* Bank number last selected with bank_select / bank_select_md (kept in RAM; the registers are write only). */
unsigned char bank_current(void);

/* Pure helper: the byte written to the bank register for bank n (the six bank bits). */
unsigned char bank_register_value(unsigned char n);

#endif
