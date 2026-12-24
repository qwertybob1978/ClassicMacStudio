#ifndef CMS_RETRO_NES_H
#define CMS_RETRO_NES_H

/* The NES hardware as ClassicStudio's runtime uses it. The vertical blank handler and the buffers it copies to the
 * PPU are in nes_crt0.s; the cartridge is mapper 1 (MMC1) with CHR-RAM and 8 KB of PRG-RAM. */

#define NES_PPUMASK   (*(volatile unsigned char *)0x2001)
#define NES_PPUSTATUS (*(volatile unsigned char *)0x2002)
#define NES_PPUADDR   (*(volatile unsigned char *)0x2006)
#define NES_PPUDATA   (*(volatile unsigned char *)0x2007)
#define NES_APU       ((volatile unsigned char *)0x4000)
#define NES_PAD1      (*(volatile unsigned char *)0x4016)

extern volatile unsigned char nes_frames, nes_ready, nes_mask, nes_queued, nes_palette_dirty;
#pragma zpsym("nes_frames")
#pragma zpsym("nes_ready")
#pragma zpsym("nes_mask")
#pragma zpsym("nes_queued")
#pragma zpsym("nes_palette_dirty")

#define NES_QUEUE 40
extern unsigned char nes_queue_high[48], nes_queue_low[48], nes_queue_value[48];
extern unsigned char nes_palette[32];
extern unsigned char nes_oam[256];

/* Buttons of nes_pad(). */
#define NES_A      0x01
#define NES_B      0x02
#define NES_SELECT 0x04
#define NES_START  0x08
#define NES_UP     0x10
#define NES_DOWN   0x20
#define NES_LEFT   0x40
#define NES_RIGHT  0x80

/* The buttons of the first controller that are held now. */
static unsigned char nes_pad(void)
{
    unsigned char i, pad = 0;
    NES_PAD1 = 1;
    NES_PAD1 = 0;
    for (i = 0; i < 8; ++i) if (NES_PAD1 & 3) pad |= (unsigned char)(1 << i);
    return pad;
}

/* Waits for the next vertical blank. */
static void nes_wait(void)
{
    unsigned char now = nes_frames;
    while (nes_frames == now) {}
}

#endif
