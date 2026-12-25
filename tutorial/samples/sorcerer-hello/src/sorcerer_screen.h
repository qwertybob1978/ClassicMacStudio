/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

#ifndef CMS_SORCERER_SCREEN_H
#define CMS_SORCERER_SCREEN_H

/* The Exidy Sorcerer screen for Z88DK (+srr): 64 x 30 characters of 8 x 8 dots, monochrome, at F080h.
 *
 * Codes 32-127 are the ASCII font in ROM. Codes 128-255 take their shapes from RAM at FC00h: the monitor puts its
 * standard graphics in 128-191 and leaves 192-255 for the program, so a program may redefine any of them.
 * The machine has no sound of its own. */

#include <string.h>

#define SORC_SCREEN 0xF080u
#define SORC_PCG 0xFC00u        /* the eight bytes of code 128; code c is at SORC_PCG + (c - 128) * 8 */
#define SORC_ROM_FONT 0xF800u   /* the eight bytes of code 0 */
#define SORC_COLS 64
#define SORC_ROWS 30

static void sorc_clear(void)
{
    memset((void *)SORC_SCREEN, ' ', SORC_COLS * SORC_ROWS);
}

static void sorc_put(unsigned char x, unsigned char y, unsigned char code)
{
    unsigned int at = SORC_SCREEN + (unsigned int)y * SORC_COLS + x;
    if (x < SORC_COLS && y < SORC_ROWS) *(unsigned char *)at = code;
}

static void sorc_print(unsigned char x, unsigned char y, const char *text)
{
    while (*text && x < SORC_COLS) sorc_put(x++, y, (unsigned char)*text++);
}

/* Copies count shapes (eight bytes each, leftmost dot in bit 7) to the codes from first (128-255). */
static void sorc_load(unsigned char first, unsigned char count, const unsigned char *shapes)
{
    unsigned int at = SORC_PCG + (unsigned int)(first - 128) * 8;
    memcpy((void *)at, shapes, (unsigned int)count * 8);
}

/* The key the monitor reads (RETURN is 13), or 0 when none is waiting. */
static int sorc_key(void) __naked
{
#asm
    call $E009          ; monitor keyboard: A = key, Z when there is none
    ld   hl,0
    ret  z
    ld   l,a
    ret
#endasm
}

#endif
