#ifndef XPC_HW_H
#define XPC_HW_H

/* The only place the library touches hardware. xpc_hw.c implements it for DOS; the IDE's host tests link a
 * simulated card and memory manager instead, so the protocol logic is checked on the development machine. */

typedef struct {
    unsigned short ax, bx, cx, dx, es;
} xpc_regs;

unsigned char xpc_hw_in(unsigned short port);
void xpc_hw_out(unsigned short port, unsigned char value);
/* Software interrupt: registers in and out. */
void xpc_hw_int(unsigned char number, xpc_regs *regs);
/* A pointer to segment:offset (a far pointer in the DOS large model). */
unsigned char *xpc_hw_pointer(unsigned short segment, unsigned short offset);
/* The same buffer moved forward, with the segment adjusted so that a 16 KB copy cannot wrap. */
unsigned char *xpc_hw_advance(unsigned char *pointer, unsigned short count);
unsigned short xpc_hw_irq_save(void);
void xpc_hw_irq_restore(unsigned short flags);

#endif
