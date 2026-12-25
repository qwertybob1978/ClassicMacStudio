#ifndef CMS_RETRO_MD_H
#define CMS_RETRO_MD_H

/* The Mega Drive / Genesis hardware as ClassicStudio's runtime uses it: the VDP, the first controller and the PSG.
 * The start-up code is md_crt0.s; interrupts are off, the vertical blank is polled. */

#define MD_VDP_DATA    (*(volatile unsigned short *)0xC00000)
#define MD_VDP_CTRL    (*(volatile unsigned short *)0xC00004)
#define MD_VDP_CTRL32  (*(volatile unsigned long *)0xC00004)
#define MD_PSG         (*(volatile unsigned char *)0xC00011)
#define MD_PAD1_DATA   (*(volatile unsigned char *)0xA10003)
#define MD_PAD1_CTRL   (*(volatile unsigned char *)0xA10009)
#define MD_VBLANK      0x0008

/* Buttons of md_pad(). */
#define MD_UP    0x01
#define MD_DOWN  0x02
#define MD_LEFT  0x04
#define MD_RIGHT 0x08
#define MD_B     0x10
#define MD_C     0x20
#define MD_A     0x40
#define MD_START 0x80

/* The buttons of the first three-button controller that are held now. */
static inline unsigned char md_pad(void)
{
    unsigned char high, low;
    MD_PAD1_CTRL = 0x40;
    MD_PAD1_DATA = 0x40;
    __asm__ volatile("nop\n\tnop");
    high = MD_PAD1_DATA;
    MD_PAD1_DATA = 0x00;
    __asm__ volatile("nop\n\tnop");
    low = MD_PAD1_DATA;
    MD_PAD1_DATA = 0x40;
    /* TH high: C B right left down up; TH low: Start A 0 0 down up. A pressed button reads 0. */
    return (unsigned char)~((high & 0x3F) | ((low & 0x30) << 2));
}

/* Waits for the start of the next vertical blank. */
static inline void md_wait(void)
{
    while (MD_VDP_CTRL & MD_VBLANK) {}
    while (!(MD_VDP_CTRL & MD_VBLANK)) {}
}

#endif
