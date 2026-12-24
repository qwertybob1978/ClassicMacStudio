#ifndef CMS_RETRO_MSX_H
#define CMS_RETRO_MSX_H

/* MSX1 / MSX2 hardware access used by the runtimes: VDP (TMS9918A / V9938), PPI keyboard matrix, PSG joysticks and
 * the BIOS frame counter. Direct port access only, so the same code runs from a cartridge ROM and under MSX-DOS and
 * needs no BIOS calls. Build with -DRETRO_MSX2=1 for the V9938 (screen 5, 128 KB VRAM). Z88DK (zsdcc). */

__sfr __at (0x98) msx_vdp_data;
__sfr __at (0x99) msx_vdp_ctrl;
__sfr __at (0x9A) msx_vdp_palette;
__sfr __at (0x9B) msx_vdp_indirect;
__sfr __at (0xA0) msx_psg_select;
__sfr __at (0xA1) msx_psg_write;
__sfr __at (0xA2) msx_psg_read;
__sfr __at (0xA9) msx_ppi_keys;
__sfr __at (0xAA) msx_ppi_control;

#define msx_di() __asm__("di")
#define msx_ei() __asm__("ei")

/* Incremented by the BIOS interrupt handler once per frame (50 or 60 Hz). */
#define MSX_JIFFY (*(volatile unsigned int *)0xFC9E)

static void msx_wait_frame(void)
{
    __asm__("ei");
    __asm__("halt");
}

static void msx_vdp_reg(unsigned char reg, unsigned char value)
{
    msx_di();
    msx_vdp_ctrl = value;
    msx_vdp_ctrl = (unsigned char)(0x80 | reg);
    msx_ei();
}

/* The interrupt handler reads a status register, which resets the address latch, so the two writes are kept together. */
static void msx_vram_write_address(unsigned int address)
{
#if RETRO_MSX2
    msx_vdp_reg(14, (unsigned char)(address >> 14));
#endif
    msx_di();
    msx_vdp_ctrl = (unsigned char)address;
    msx_vdp_ctrl = (unsigned char)(((address >> 8) & 0x3F) | 0x40);
    msx_ei();
}

static void msx_vram_read_address(unsigned int address)
{
#if RETRO_MSX2
    msx_vdp_reg(14, (unsigned char)(address >> 14));
#endif
    msx_di();
    msx_vdp_ctrl = (unsigned char)address;
    msx_vdp_ctrl = (unsigned char)((address >> 8) & 0x3F);
    msx_ei();
}

static void msx_vram_fill(unsigned int address, unsigned char value, unsigned int count)
{
    msx_vram_write_address(address);
    while (count--) msx_vdp_data = value;
}

static void msx_vram_copy(unsigned int address, const unsigned char *source, unsigned int count)
{
    msx_vram_write_address(address);
    while (count--) msx_vdp_data = *source++;
}

/* Keyboard matrix row (0..8); a set bit is a pressed key. */
static unsigned char msx_key_row(unsigned char row)
{
    unsigned char value;
    msx_di();
    msx_ppi_control = (unsigned char)((msx_ppi_control & 0xF0) | row);
    value = msx_ppi_keys;
    msx_ei();
    return (unsigned char)~value;
}

/* Joystick port 0 or 1: bits 0 up, 1 down, 2 left, 3 right, 4 button A, 5 button B (set = pressed). */
static unsigned char msx_joystick(unsigned char port)
{
    unsigned char value;
    msx_di();
    msx_psg_select = 15;
    msx_psg_write = (unsigned char)(port ? 0xCF : 0x8F);
    msx_psg_select = 14;
    value = msx_psg_read;
    msx_ei();
    return (unsigned char)(~value & 0x3F);
}

static void msx_psg(unsigned char reg, unsigned char value)
{
    msx_di();
    msx_psg_select = reg;
    msx_psg_write = value;
    msx_ei();
}

#endif
