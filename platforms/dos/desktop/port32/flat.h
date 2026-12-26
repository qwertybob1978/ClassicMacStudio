#ifndef DWM_FLAT_H
#define DWM_FLAT_H

/* What a 32-bit program under DOS/32A needs from the DPMI services to reach the real mode side (flat.c). */

/* int 10h 4F01h: mode information into 256 bytes. Returns the AX the video BIOS returned. */
unsigned short flat_vbe_mode_info(unsigned short mode, unsigned char *info);
/* The VGA DAC from dwm_palette style entries (6 bit red, green, blue), and attribute registers 0..15 -> DAC 0..15. */
void flat_palette(const unsigned char *colours, int count, int planar);
/* The linear address of a physical one (a frame buffer above 1 MB), or 0. */
void *flat_map_physical(unsigned long physical, unsigned long bytes);
/* The largest block the extender could still hand out. */
unsigned long flat_free_memory(void);

#endif
