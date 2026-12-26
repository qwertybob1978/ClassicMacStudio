/* See flat.h. DPMI 0.9 calls, which DOS/32A provides whether or not a DPMI host is below it. */
#include <conio.h>
#include <i86.h>
#include <string.h>

#include "flat.h"

typedef struct RealRegisters {
    unsigned long edi, esi, ebp, reserved, ebx, edx, ecx, eax;
    unsigned short flags, es, ds, fs, gs, ip, cs, sp, ss;
} RealRegisters;

static unsigned short dos_segment, dos_selector;

/* 256 bytes of memory below 1 MB, which the BIOS can write to. Returns 0 when there is none. */
static int dos_buffer(void)
{
    union REGS regs;
    if (dos_segment != 0) return 1;
    regs.x.eax = 0x0100;
    regs.x.ebx = 16;                     /* paragraphs */
    int386(0x31, &regs, &regs);
    if (regs.x.cflag) return 0;
    dos_segment = regs.w.ax;
    dos_selector = regs.w.dx;
    return 1;
}

static int real_interrupt(int number, RealRegisters *real)
{
    union REGS regs;
    struct SREGS segments;
    segread(&segments);
    memset(&regs, 0, sizeof regs);
    regs.x.eax = 0x0300;
    regs.x.ebx = number;
    regs.x.edi = (unsigned)real;
    int386x(0x31, &regs, &regs, &segments);
    return !regs.x.cflag;
}

unsigned short flat_vbe_mode_info(unsigned short mode, unsigned char *info)
{
    RealRegisters real;
    unsigned char *low;
    if (!dos_buffer()) return 0;
    low = (unsigned char *)((unsigned long)dos_segment << 4);
    memset(low, 0, 256);
    memset(&real, 0, sizeof real);
    real.eax = 0x4F01;
    real.ecx = mode;
    real.es = dos_segment;
    if (!real_interrupt(0x10, &real)) return 0;
    memcpy(info, low, 256);
    return (unsigned short)real.eax;
}

void flat_palette(const unsigned char *colours, int count, int planar)
{
    int i;
    if (planar) {
        for (i = 0; i < 16; ++i) {
            (void)inp(0x3DA);            /* the attribute port takes an index next */
            outp(0x3C0, i);
            outp(0x3C0, i);
        }
        (void)inp(0x3DA);
        outp(0x3C0, 0x20);               /* video on again */
    }
    outp(0x3C8, 0);
    for (i = 0; i < count * 3; ++i) outp(0x3C9, colours[i]);
}

void *flat_map_physical(unsigned long physical, unsigned long bytes)
{
    union REGS regs;
    if (physical == 0) return 0;
    memset(&regs, 0, sizeof regs);
    regs.x.eax = 0x0800;
    regs.w.bx = (unsigned short)(physical >> 16);
    regs.w.cx = (unsigned short)physical;
    regs.w.si = (unsigned short)(bytes >> 16);
    regs.w.di = (unsigned short)bytes;
    int386(0x31, &regs, &regs);
    if (regs.x.cflag) return 0;
    return (void *)(((unsigned long)regs.w.bx << 16) | regs.w.cx);
}

unsigned long flat_free_memory(void)
{
    static unsigned long info[12];
    union REGS regs;
    struct SREGS segments;
    segread(&segments);
    memset(&regs, 0, sizeof regs);
    regs.x.eax = 0x0500;
    regs.x.edi = (unsigned)info;
    int386x(0x31, &regs, &regs, &segments);
    return regs.x.cflag ? 0 : info[0];
}
