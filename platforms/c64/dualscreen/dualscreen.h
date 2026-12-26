/*
 * dualscreen - the second screen of a Commodore 128D / 128DCR with two monitors, and the data a 16 MB REU holds for
 * it. cc65 (-t c128), C89. Uses the REU routines of u64_reu.h.
 *
 * The C128 drives two displays at once: the VIC-IIe 40 column output and the VDC 80 column output. A program draws its
 * application on one of them and this library shows the manual on the other. The manual is pre-built pages of screen
 * codes (lower/upper case character set) that the cartridge's loader puts into the REU before the program starts:
 *
 *   REU $010000   "MAN1", columns (40 or 80), rows (25), page count
 *   REU $010100   the pages, columns * rows bytes each
 *   REU $040000   C128DCR: "MANB", page count; from $040100 the bitmap pages (16000 bytes of 640 x 200 pixels and
 *                 2000 colour bytes each). With DS_BITMAP (dualscreen_config.h), a manual on the VDC and 64 KB of VDC
 *                 memory, the pages are shown from these; three stay in VDC memory, so turning pages back is instant.
 *   REU $100000   document slots, one 64 KB bank each (slot 1 at bank $10)
 *
 * Keys handled by ds_key: F5 previous manual page, F7 next page, F1 save the document to the current slot, F3 load it,
 * F2 (Shift+F1) next slot.
 */
#ifndef DUALSCREEN_H
#define DUALSCREEN_H

#define DS_MANUAL_VIC 0     /* manual on the 40 column screen (the application uses the 80 column screen) */
#define DS_MANUAL_VDC 1     /* manual on the 80 column screen (the application uses the 40 column screen) */

#define DS_NO_REU    0      /* results of ds_start */
#define DS_OK        1
#define DS_NO_MANUAL 2      /* REU found, but no manual in it: the program was not started from its cartridge */

#define DS_IGNORED  0       /* results of ds_key */
#define DS_HANDLED  1
#define DS_LOADED   2       /* a document was loaded into the blocks: redraw */

#define DS_MAX_BLOCKS 6
#define DS_MAX_SLOTS 99

/* One piece of the application's document in memory. */
typedef struct ds_block {
    void *data;
    unsigned int size;
} ds_block;

/* Finds the REU and the manual and shows its first page on the manual screen (DS_MANUAL_VIC or DS_MANUAL_VDC). Without an
 * REU it writes a message on both screens, waits for a key and returns DS_NO_REU: the program should then end. */
unsigned char ds_start(unsigned char manual_screen);

/* Gives the 80 column screen back to the character mode (after bitmap pages; otherwise it does nothing). */
void ds_close(void);

/* Shows manual page 0..ds_pages()-1; other numbers are ignored. */
void ds_show(unsigned char page);

unsigned char ds_pages(void);
unsigned char ds_page(void);

/* The documents. A game (manual on the VDC) has none: dualscreen_config.h then defines DS_NO_DOCUMENTS and the
 * functions below, and the keys F1 to F3, are left out to save memory. */

/* Names the memory that makes up the application's document; 1..DS_MAX_BLOCKS blocks, which must stay valid. */
void ds_document(const ds_block *blocks, unsigned char count);

/* Number of document slots the REU holds (0 to DS_MAX_SLOTS; 99 with a 16 MB REU). */
unsigned char ds_slots(void);

/* Saves or loads the document blocks; slot is 1..ds_slots(). Return 1 on success; load returns 0 for an empty slot or
 * one saved by a program with other block sizes. */
unsigned char ds_save(unsigned char slot);
unsigned char ds_load(unsigned char slot);

/* Gives a key to the library (PETSCII as cgetc returns it); DS_IGNORED, DS_HANDLED or DS_LOADED. */
unsigned char ds_key(unsigned char key);

#endif
