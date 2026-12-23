#include "u64_detect.h"
#include "u64_turbo.h"

#define TURBO_REG (*(volatile unsigned char *)U64_TURBO_CTRL_ADDR)
#define RASTER_REG (*(volatile unsigned char *)0xD012)

const unsigned char U64_MHZ[16] = {
    1, 2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 20, 24, 32, 40, 48
};

const unsigned char ELITE2_MHZ[16] = {
    1, 2, 3, 4, 6, 8, 10, 12, 14, 16, 20, 24, 32, 40, 48, 64
};

static unsigned char saved_value;
static unsigned char saved_valid;

unsigned char u64_turbo_mhz(unsigned char board, unsigned char index)
{
    index &= 0x0F;
    return board == U64_BOARD_ID_ELITE2 ? ELITE2_MHZ[index] : U64_MHZ[index];
}

unsigned char u64_turbo_for_mhz(unsigned char board, unsigned char mhz)
{
    unsigned char i, best;

    best = 0;
    for (i = 0; i < 16; ++i) {
        if (u64_turbo_mhz(board, i) <= mhz) {
            best = i;
        }
    }
    return best;
}

void u64_turbo_set_ex(unsigned char index, unsigned char no_badlines)
{
    if (!saved_valid) {
        saved_value = TURBO_REG;
        saved_valid = 1;
    }
    TURBO_REG = (unsigned char)((index & 0x0F) | (no_badlines ? U64_NO_BADLINES : 0));
}

void u64_turbo_set(unsigned char index)
{
    u64_turbo_set_ex(index, 0);
}

unsigned char u64_turbo_get(void)
{
    return (unsigned char)(TURBO_REG & 0x0F);
}

void u64_turbo_restore(void)
{
    if (saved_valid) {
        TURBO_REG = saved_value;
        saved_valid = 0;
    }
}

/* Counters shared with the assembler loop (globals so the inline assembler can name them). */
volatile unsigned int u64_m_blocks;
volatile unsigned char u64_m_prev;

/*
 * One block is a fixed number of CPU cycles: a spin of 64 times DEX/BNE (64 * 5 - 1 + 2 = 321 cycles) plus about 26
 * cycles of bookkeeping, counted by hand as 347 cycles per pass. The loop runs from raster line 248 until the raster
 * crosses line 248 again, which is exactly one PAL frame of 312 lines (the low byte of $D012 only, so the crossing is
 * "previous reading below $F8, this reading at or above"). Over 312 lines the CPU at 1 MHz executes 19656 cycles, so
 * MHz = blocks * 347 / 19656 * 0.985 (the C64 clock). The loop ends within one block of the line: about 1.8 percent
 * long at 1 MHz and negligible at turbo speeds.
 */
#define MEASURE_BLOCK_CYCLES 347UL
#define MEASURE_FRAME_CYCLES 19656UL

unsigned char u64_measure_mhz(void)
{
    unsigned long cycles, mhz;

    u64_m_blocks = 0;
    __asm__("php");
    __asm__("sei");
    /* leave raster line 248, then wait for its start: the measurement begins on a line edge */
    __asm__("@leave: lda $d012");
    __asm__("cmp #$f8");
    __asm__("beq @leave");
    __asm__("@enter: lda $d012");
    __asm__("cmp #$f8");
    __asm__("bne @enter");
    __asm__("sta _u64_m_prev");
    __asm__("@block: ldx #64");
    __asm__("@spin: dex");
    __asm__("bne @spin");
    __asm__("inc _u64_m_blocks");
    __asm__("bne @b1");
    __asm__("inc _u64_m_blocks+1");
    __asm__("@b1: lda $d012");
    __asm__("ldy _u64_m_prev");
    __asm__("sta _u64_m_prev");
    __asm__("cmp #$f8");
    __asm__("bcc @block");
    __asm__("cpy #$f8");
    __asm__("bcs @block");
    __asm__("plp");

    cycles = (unsigned long)u64_m_blocks * MEASURE_BLOCK_CYCLES;
    mhz = (cycles * 985UL + MEASURE_FRAME_CYCLES * 500UL) / (MEASURE_FRAME_CYCLES * 1000UL);
    if (mhz > 255UL) {
        mhz = 255UL;
    }
    return (unsigned char)mhz;
}
