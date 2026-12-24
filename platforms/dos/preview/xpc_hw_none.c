/* Host stand-in for the extended PC hardware layer in the native preview: no card and no EMS driver, so a project
 * with the package enabled still links and its code takes the "hardware absent" path. */
#include <stddef.h>

#include "xpc_hw.h"

static unsigned char nothing[64];

unsigned char xpc_hw_in(unsigned short port) { (void)port; return 0xFF; }
void xpc_hw_out(unsigned short port, unsigned char value) { (void)port; (void)value; }
void xpc_hw_int(unsigned char number, xpc_regs *regs) { (void)number; regs->es = 0; }
unsigned char *xpc_hw_pointer(unsigned short segment, unsigned short offset) { (void)segment; (void)offset; return nothing; }
unsigned char *xpc_hw_advance(unsigned char *pointer, unsigned short count) { return pointer + count; }
unsigned short xpc_hw_irq_save(void) { return 0; }
void xpc_hw_irq_restore(unsigned short flags) { (void)flags; }
