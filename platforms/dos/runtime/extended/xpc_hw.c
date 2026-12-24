/* DOS (Open Watcom 16-bit, large model) access to ports, interrupts and memory. */
#include <conio.h>
#include <i86.h>

#include "xpc_hw.h"

#pragma aux xpc_asm_irq_save = "pushf" "pop ax" "cli" value [ax];
#pragma aux xpc_asm_irq_restore = "push ax" "popf" parm [ax];
extern unsigned short xpc_asm_irq_save(void);
extern void xpc_asm_irq_restore(unsigned short flags);

unsigned char xpc_hw_in(unsigned short port)
{
    return (unsigned char)inp(port);
}

void xpc_hw_out(unsigned short port, unsigned char value)
{
    outp(port, value);
}

void xpc_hw_int(unsigned char number, xpc_regs *regs)
{
    union REGS in, out;
    struct SREGS segments;

    segread(&segments);
    in.w.ax = regs->ax;
    in.w.bx = regs->bx;
    in.w.cx = regs->cx;
    in.w.dx = regs->dx;
    in.w.si = 0;
    in.w.di = 0;
    segments.es = regs->es;
    int86x(number, &in, &out, &segments);
    regs->ax = out.w.ax;
    regs->bx = out.w.bx;
    regs->cx = out.w.cx;
    regs->dx = out.w.dx;
    regs->es = segments.es;
}

unsigned char *xpc_hw_pointer(unsigned short segment, unsigned short offset)
{
    return (unsigned char *)MK_FP(segment, offset);
}

unsigned char *xpc_hw_advance(unsigned char *pointer, unsigned short count)
{
    unsigned long linear = ((unsigned long)FP_SEG(pointer) << 4) + FP_OFF(pointer) + count;

    return (unsigned char *)MK_FP((unsigned short)(linear >> 4), (unsigned short)(linear & 15));
}

unsigned short xpc_hw_irq_save(void)
{
    return xpc_asm_irq_save();
}

void xpc_hw_irq_restore(unsigned short flags)
{
    xpc_asm_irq_restore(flags);
}
