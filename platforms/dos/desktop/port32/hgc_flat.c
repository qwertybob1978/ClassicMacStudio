/* The 32-bit build has no Hercules routines (hgc.asm is 16-bit): the display driver never picks that card here. */
#include "hgc_asm.h"

void hgc_asm_set_mode(void) { }
void hgc_asm_set_page(unsigned short page) { (void)page; }
void hgc_asm_wait_vsync(void) { }
void hgc_asm_clear(unsigned short page) { (void)page; }
void hgc_asm_flush_row(unsigned short sourceSegment, unsigned short sourceOffset, unsigned short sourceWidth,
                       unsigned short sourceRow, unsigned short sourceColumn, unsigned short x1, unsigned short x2,
                       unsigned short y, unsigned short page)
{
    (void)sourceSegment; (void)sourceOffset; (void)sourceWidth; (void)sourceRow; (void)sourceColumn;
    (void)x1; (void)x2; (void)y; (void)page;
}
void hgc_asm_copy_rect(unsigned short sourcePage, unsigned short destinationPage, unsigned short x1,
                       unsigned short y1, unsigned short x2, unsigned short y2)
{
    (void)sourcePage; (void)destinationPage; (void)x1; (void)y1; (void)x2; (void)y2;
}
void hgc_asm_pixel(unsigned short x, unsigned short y, unsigned short color, unsigned short page)
{
    (void)x; (void)y; (void)color; (void)page;
}
void hgc_asm_line(unsigned short x1, unsigned short y1, unsigned short x2, unsigned short y2)
{
    (void)x1; (void)y1; (void)x2; (void)y2;
}
void hgc_asm_rectangle(unsigned short x, unsigned short y, unsigned short width, unsigned short height,
                       unsigned short filled)
{
    (void)x; (void)y; (void)width; (void)height; (void)filled;
}
void hgc_asm_circle(unsigned short centerX, unsigned short centerY, unsigned short radius, unsigned short filled)
{
    (void)centerX; (void)centerY; (void)radius; (void)filled;
}
void hgc_asm_shutdown(void) { }
