/*
 * splitscreen - raster split screen for the Commodore 64 and the Commodore 128 (VIC-II 40 column screen), cc65, C89.
 *
 * The screen is cut at a text row: the rows above it show one mode (hi-res bitmap, multicolour bitmap or text) and the
 * rows below it another, for example a bitmap playfield on top and a text panel below. A raster interrupt changes
 * $D011, $D016, $D018 and the background colour at the split and puts the top values back below the picture. It also
 * scans the keyboard once per frame, so cgetc()/kbhit() keep working.
 *
 * Both parts must lie in the same 16 KB VIC bank. Text parts may use the character ROM image (in banks 0 and 2 it
 * appears at $1000/$9000, lower case at $1800/$9800) or a character set in RAM.
 *
 * On the Commodore 128 the screen editor's own raster work is switched off while the split runs, and the program must
 * end below $C000 as usual for cc65. Link splitscreen_irq.s with the program.
 */
#ifndef SPLITSCREEN_H
#define SPLITSCREEN_H

#define SPLIT_TEXT  0   /* 40 x 25 characters */
#define SPLIT_HIRES 1   /* 320 x 200 bitmap, two colours per 8 x 8 cell (screen matrix: high nybble ink, low paper) */
#define SPLIT_MULTI 2   /* 160 x 200 bitmap, three colours per cell plus the background */

#define SPLIT_ROWS 25

typedef struct split_part {
    unsigned char mode;         /* SPLIT_TEXT, SPLIT_HIRES or SPLIT_MULTI */
    unsigned int screen;        /* address of the 1000 byte screen matrix */
    unsigned int data;          /* address of the 8000 byte bitmap, or of the 2048 byte character set */
    unsigned char border;       /* $D020 while this part is drawn */
    unsigned char background;   /* $D021 while this part is drawn */
} split_part;

/* Shows the top part in rows 0..row-1 and the bottom part from row "row" on. row is 1..24. Returns 1, or 0 when the
 * row is out of range or the two parts are not in one VIC bank (nothing is changed then). */
unsigned char split_start(unsigned char row, const split_part *top, const split_part *bottom);

/* Moves the split while it runs (row 1..24; other values are ignored). */
void split_set_row(unsigned char row);

/* The row of the split, 0 when no split is running. */
unsigned char split_row(void);

/* Stops the interrupt and puts back the video registers, the VIC bank and the KERNAL interrupt. */
void split_stop(void);

#endif
