#ifndef DWM_VIDEO_H
#define DWM_VIDEO_H

/*
 * The DOS desktop's display drivers. The desktop is 1 bit per pixel; one driver is chosen when it starts (auto
 * detection, /v:NAME or "video=NAME" in DWM.CFG):
 *
 *   hercules   Hercules and InColor, 720 x 348
 *   cga        CGA and everything with a CGA mode (Compaq, ColorPlus, Sigma, PC1512, PC200, Tandy, PCjr, T1000,
 *              PGC and Image Manager in CGA mode), 640 x 200
 *   olivetti   Olivetti M24 / AT&T 6300, 640 x 400
 *   t3100      Toshiba T3100e plasma, 640 x 400
 *   ega        EGA, ATI EGA Wonder, PC1640, 640 x 350
 *   vga        VGA, PS/1 and every SVGA card, 640 x 480
 *   svga800    SVGA cards, 800 x 600 in 16 colours (VBE mode 102h, mode 6Ah or the chip's own mode)
 *   svga256    SVGA cards with 256 colours, 640 x 480 (VBE mode 101h, or a Tseng ET4000's own)
 *   svga256-800  the same, 800 x 600 (VBE 103h, ET4000 30h)
 *   genius     MDSI Genius, 728 x 1008
 *   wyse700    Wyse WY-700, 1280 x 800
 *
 * MDA has no graphics mode and cannot run the desktop.
 */

#include "hgc_asm.h"

#define DWM_VIDEO_MAX_WIDTH 1280U

extern unsigned short dwm_video_width, dwm_video_height;

/* name: a driver name, or null or "auto" to detect. Returns 0 when there is no such driver or no graphics card. */
int dwm_video_select(const char *name);
const char *dwm_video_name(void);         /* "vga" */
const char *dwm_video_title(void);        /* "VGA 640x480" */
int dwm_video_depth(void);                /* bits per pixel on the screen: 1, 4 or 8 */
/* Sends dwm_palette to the card (nothing on 1-bit displays). Call after a mode change. */
void dwm_video_palette(void);
/* The visible line as palette indices (16-colour cards: 0..15; 1-bit: 0 or 15), width bytes. */
void dwm_video_read_indices(unsigned short y, unsigned short page, unsigned char *line);

/* The first byte of screen line y (selects the bank on cards that have them). */
unsigned char __far *dwm_video_row(unsigned short y);
/* Puts whole bytes of a 1-bit line (white on black) on the screen (both pages on Hercules). */
/* count palette indices from source on line y from x (page: Hercules only). */
void dwm_video_put_pixels(const unsigned char __far *source, unsigned short x, unsigned short y, unsigned short count,
                          unsigned short page);
void dwm_video_copy_row(unsigned short y, unsigned short first_byte, const unsigned char __far *source, unsigned bytes);
/* The interface of hgc_asm.h, for gui.c. */
void dwm_video_set_mode(void);
void dwm_video_set_page(unsigned short page);
void dwm_video_wait_vsync(void);
void dwm_video_clear(unsigned short page);
void dwm_video_flush_row(unsigned short sourceSegment, unsigned short sourceOffset, unsigned short sourceWidth,
                         unsigned short sourceRow, unsigned short sourceColumn, unsigned short x1, unsigned short x2,
                         unsigned short y, unsigned short page);
/* Screen to screen copy by the card (S3 in 256 colours): 0 when there is no such engine, and the caller redraws. */
extern unsigned char dwm_video_no_acceleration;   /* 1: never use it (/noaccel) */
int dwm_video_accelerated(void);
int dwm_video_move(int x, int y, int width, int height, int to_x, int to_y);
void dwm_video_copy_rect(unsigned short sourcePage, unsigned short destinationPage, unsigned short x1,
                         unsigned short y1, unsigned short x2, unsigned short y2);
void dwm_video_shutdown(void);

#if !defined(DWM_VIDEO_IMPLEMENTATION)
#undef GUI_WIDTH
#undef GUI_HEIGHT
#define GUI_WIDTH dwm_video_width
#define GUI_HEIGHT dwm_video_height
#define hgc_asm_set_mode dwm_video_set_mode
#define hgc_asm_set_page dwm_video_set_page
#define hgc_asm_wait_vsync dwm_video_wait_vsync
#define hgc_asm_clear dwm_video_clear
#define hgc_asm_flush_row dwm_video_flush_row
#define hgc_asm_copy_rect dwm_video_copy_rect
#define hgc_asm_shutdown dwm_video_shutdown
#endif

#endif
