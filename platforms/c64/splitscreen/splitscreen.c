/* splitscreen - see splitscreen.h. */
#include <string.h>
#include "splitscreen.h"

#define REG(a) (*(volatile unsigned char *)(a))
#define VECTOR (*(unsigned int *)0x0314)
#ifdef __C128__
#define GRAPHM REG(0x00D8)          /* $FF: the KERNAL editor leaves the VIC alone */
#define TRAMPOLINE ((unsigned char *)0x1300)
#endif

/* Read by the interrupt (splitscreen_irq.s). Order: $D011, $D016, $D018, $D020, $D021. */
unsigned char split_top_regs[5];
unsigned char split_bottom_regs[5];
unsigned char split_line;           /* raster line of the split interrupt */
unsigned char split_phase;

extern void split_irq(void);

static unsigned char current;
static unsigned int saved_vector;
static unsigned char saved[8];

static void values(unsigned char *regs, const split_part *part)
{
    unsigned char matrix = (unsigned char)((part->screen >> 10) & 15);
    regs[0] = part->mode == SPLIT_TEXT ? 0x1B : 0x3B;
    regs[1] = part->mode == SPLIT_MULTI ? 0x18 : 0x08;
    if (part->mode == SPLIT_TEXT) {
        regs[2] = (unsigned char)((matrix << 4) | ((part->data >> 10) & 14));
    } else {
        regs[2] = (unsigned char)((matrix << 4) | ((part->data & 0x2000) ? 8 : 0));
    }
    regs[3] = part->border;
    regs[4] = part->background;
}

/* The first raster line of text row r is 51 + 8 r; the interrupt comes two lines before it. */
static unsigned char line_of(unsigned char row)
{
    return (unsigned char)(49 + 8 * row);
}

void split_set_row(unsigned char row)
{
    if (row < 1 || row >= SPLIT_ROWS || current == 0) return;
    current = row;
    split_line = line_of(row);
}

unsigned char split_row(void)
{
    return current;
}

unsigned char split_start(unsigned char row, const split_part *top, const split_part *bottom)
{
    unsigned char bank = (unsigned char)(top->screen >> 14);

    if (row < 1 || row >= SPLIT_ROWS || (unsigned char)(top->data >> 14) != bank ||
        (unsigned char)(bottom->screen >> 14) != bank || (unsigned char)(bottom->data >> 14) != bank) {
        return 0;
    }
    split_stop();
    values(split_top_regs, top);
    values(split_bottom_regs, bottom);
    current = row;
    split_line = line_of(row);
    split_phase = 0;
    __asm__("sei");
    saved[0] = REG(0xD011);
    saved[1] = REG(0xD016);
    saved[2] = REG(0xD018);
    saved[3] = REG(0xD020);
    saved[4] = REG(0xD021);
    saved[5] = REG(0xDD00);
    saved[6] = REG(0xD012);
    saved_vector = VECTOR;
    REG(0xDD02) = (unsigned char)(REG(0xDD02) | 3);
    REG(0xDD00) = (unsigned char)((REG(0xDD00) & 0xFC) | (3 - bank));
    REG(0xD011) = split_top_regs[0];
    REG(0xD016) = split_top_regs[1];
    REG(0xD018) = split_top_regs[2];
    REG(0xD020) = split_top_regs[3];
    REG(0xD021) = split_top_regs[4];
#ifdef __C128__
    saved[7] = GRAPHM;
    GRAPHM = 0xFF;
    TRAMPOLINE[0] = 0xA9;                       /* lda #$0E : bank 0 RAM, I/O, KERNAL */
    TRAMPOLINE[1] = 0x0E;
    TRAMPOLINE[2] = 0x8D;                       /* sta $FF00 */
    TRAMPOLINE[3] = 0x00;
    TRAMPOLINE[4] = 0xFF;
    TRAMPOLINE[5] = 0x4C;                       /* jmp split_irq */
    TRAMPOLINE[6] = (unsigned char)(unsigned int)split_irq;
    TRAMPOLINE[7] = (unsigned char)((unsigned int)split_irq >> 8);
    VECTOR = (unsigned int)TRAMPOLINE;
#else
    REG(0xDC0D) = 0x7F;                         /* no CIA timer interrupt: the raster drives the keyboard scan */
    VECTOR = (unsigned int)split_irq;
#endif
    REG(0xD012) = split_line;
    REG(0xD019) = 0x0F;
    REG(0xD01A) = (unsigned char)(REG(0xD01A) | 1);
    __asm__("cli");
    return 1;
}

void split_stop(void)
{
    if (current == 0) return;
    __asm__("sei");
    VECTOR = saved_vector;
#ifdef __C128__
    GRAPHM = saved[7];
    REG(0xD012) = saved[6];
#else
    REG(0xD01A) = (unsigned char)(REG(0xD01A) & 0xFE);
    REG(0xDC0D) = 0x81;
#endif
    REG(0xD019) = 0x0F;
    REG(0xDD00) = saved[5];
    REG(0xD011) = (unsigned char)(saved[0] & 0x7F);
    REG(0xD016) = saved[1];
    REG(0xD018) = saved[2];
    REG(0xD020) = saved[3];
    REG(0xD021) = saved[4];
    current = 0;
    __asm__("cli");
}
