#include "u64_detect.h"

unsigned char u64_present(void)
{
    volatile unsigned char *reg = (volatile unsigned char *)U64_TURBO_CTRL_ADDR;
    unsigned char old, back;

    old = *reg;
    if (old == 0xFF) {
        /* $FF may also mean "writable, index 15 with bit 7 set"; the write test below decides. */
    }
    *reg = 0x80;
    back = (unsigned char)(*reg & 0x8F);
    *reg = old;
    return (unsigned char)(back == 0x80);
}
