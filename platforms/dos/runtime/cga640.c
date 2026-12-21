/* CGA 640x200 1-bpp display backend. Implements the same API as hgc.asm so
   gui.c is shared. One page only: page arguments are accepted and ignored. */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <stdlib.h>

#include "hgc_asm.h"

#define CGA_WIDTH  640
#define CGA_HEIGHT 200

static unsigned char __far * prvScreen(void)
{
    return (unsigned char __far *)MK_FP(0xB800U, 0U);
}

static unsigned short prvRowOffset(unsigned short y)
{
    return (unsigned short)(((y & 1U) ? 0x2000U : 0U) + (y >> 1) * 80U);
}

static void prvPlot(unsigned short x, unsigned short y, unsigned short on)
{
    unsigned char __far * screen = prvScreen();
    unsigned short offset;
    unsigned char mask;

    if ((x >= CGA_WIDTH) || (y >= CGA_HEIGHT))
    {
        return;
    }
    offset = (unsigned short)(prvRowOffset(y) + (x >> 3));
    mask = (unsigned char)(0x80U >> (x & 7U));
    if (on)
    {
        screen[offset] |= mask;
    }
    else
    {
        screen[offset] &= (unsigned char)~mask;
    }
}

void HGC_ASM_CALL hgc_asm_set_mode(void)
{
    union REGS registers;

    registers.x.ax = 0x0006U;
    int86(0x10, &registers, &registers);
}

void HGC_ASM_CALL hgc_asm_set_page(unsigned short page)
{
    (void)page;
}

void HGC_ASM_CALL hgc_asm_wait_vsync(void)
{
    while (inp(0x3DAU) & 8U) { }
    while (!(inp(0x3DAU) & 8U)) { }
}

void HGC_ASM_CALL hgc_asm_clear(unsigned short page)
{
    unsigned char __far * screen = prvScreen();
    unsigned short offset;

    (void)page;
    for (offset = 0U; offset < 0x4000U; offset++)
    {
        screen[offset] = 0U;
    }
}

void HGC_ASM_CALL hgc_asm_flush_row(
    unsigned short sourceSegment,
    unsigned short sourceOffset,
    unsigned short sourceWidth,
    unsigned short sourceRow,
    unsigned short sourceColumn,
    unsigned short x1,
    unsigned short x2,
    unsigned short y,
    unsigned short page)
{
    const unsigned char __far * source = (const unsigned char __far *)
        MK_FP(sourceSegment,
              (unsigned short)(sourceOffset +
                               sourceRow * sourceWidth + sourceColumn));
    unsigned char __far * row = prvScreen() + prvRowOffset(y);
    unsigned short x;

    (void)page;
    if (y >= CGA_HEIGHT)
    {
        return;
    }
    if (x2 >= CGA_WIDTH)
    {
        x2 = CGA_WIDTH - 1U;
    }
    for (x = x1; x <= x2; x++, source++)
    {
        unsigned char mask = (unsigned char)(0x80U >> (x & 7U));

        if (*source != 0U)
        {
            row[x >> 3] |= mask;
        }
        else
        {
            row[x >> 3] &= (unsigned char)~mask;
        }
    }
}

void HGC_ASM_CALL hgc_asm_copy_rect(
    unsigned short sourcePage, unsigned short destinationPage,
    unsigned short x1, unsigned short y1, unsigned short x2, unsigned short y2)
{
    (void)sourcePage; (void)destinationPage;
    (void)x1; (void)y1; (void)x2; (void)y2;
}

void HGC_ASM_CALL hgc_asm_pixel(unsigned short x, unsigned short y,
                                unsigned short color, unsigned short page)
{
    (void)page;
    prvPlot(x, y, color);
}

void HGC_ASM_CALL hgc_asm_line(unsigned short x1, unsigned short y1,
                               unsigned short x2, unsigned short y2)
{
    int dx = abs((int)x2 - (int)x1);
    int dy = -abs((int)y2 - (int)y1);
    int sx = (x1 < x2) ? 1 : -1;
    int sy = (y1 < y2) ? 1 : -1;
    int error = dx + dy;
    int x = (int)x1;
    int y = (int)y1;

    for (;;)
    {
        int doubled;

        prvPlot((unsigned short)x, (unsigned short)y, 1U);
        if ((x == (int)x2) && (y == (int)y2))
        {
            break;
        }
        doubled = 2 * error;
        if (doubled >= dy) { error += dy; x += sx; }
        if (doubled <= dx) { error += dx; y += sy; }
    }
}

void HGC_ASM_CALL hgc_asm_rectangle(unsigned short x, unsigned short y,
                                    unsigned short width, unsigned short height,
                                    unsigned short filled)
{
    unsigned short i;
    unsigned short j;

    if ((width == 0U) || (height == 0U))
    {
        return;
    }
    if (filled)
    {
        for (j = 0U; j < height; j++)
            for (i = 0U; i < width; i++)
                prvPlot((unsigned short)(x + i), (unsigned short)(y + j), 1U);
        return;
    }
    for (i = 0U; i < width; i++)
    {
        prvPlot((unsigned short)(x + i), y, 1U);
        prvPlot((unsigned short)(x + i), (unsigned short)(y + height - 1U), 1U);
    }
    for (j = 0U; j < height; j++)
    {
        prvPlot(x, (unsigned short)(y + j), 1U);
        prvPlot((unsigned short)(x + width - 1U), (unsigned short)(y + j), 1U);
    }
}

void HGC_ASM_CALL hgc_asm_circle(unsigned short centerX, unsigned short centerY,
                                 unsigned short radius, unsigned short filled)
{
    int x = (int)radius;
    int y = 0;
    int error = 1 - x;
    int cx = (int)centerX;
    int cy = (int)centerY;

    while (x >= y)
    {
        if (filled)
        {
            int i;
            for (i = cx - x; i <= cx + x; i++)
            {
                prvPlot((unsigned short)i, (unsigned short)(cy + y), 1U);
                prvPlot((unsigned short)i, (unsigned short)(cy - y), 1U);
            }
            for (i = cx - y; i <= cx + y; i++)
            {
                prvPlot((unsigned short)i, (unsigned short)(cy + x), 1U);
                prvPlot((unsigned short)i, (unsigned short)(cy - x), 1U);
            }
        }
        else
        {
            prvPlot((unsigned short)(cx + x), (unsigned short)(cy + y), 1U);
            prvPlot((unsigned short)(cx - x), (unsigned short)(cy + y), 1U);
            prvPlot((unsigned short)(cx + x), (unsigned short)(cy - y), 1U);
            prvPlot((unsigned short)(cx - x), (unsigned short)(cy - y), 1U);
            prvPlot((unsigned short)(cx + y), (unsigned short)(cy + x), 1U);
            prvPlot((unsigned short)(cx - y), (unsigned short)(cy + x), 1U);
            prvPlot((unsigned short)(cx + y), (unsigned short)(cy - x), 1U);
            prvPlot((unsigned short)(cx - y), (unsigned short)(cy - x), 1U);
        }
        y++;
        if (error < 0)
        {
            error += 2 * y + 1;
        }
        else
        {
            x--;
            error += 2 * (y - x) + 1;
        }
    }
}

void HGC_ASM_CALL hgc_asm_shutdown(void)
{
    union REGS registers;

    registers.x.ax = 0x0003U;
    int86(0x10, &registers, &registers);
}
