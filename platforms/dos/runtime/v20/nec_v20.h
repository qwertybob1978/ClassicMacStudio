/*
 * nec_v20.h - the instructions of the NEC V20 and V30 that Intel's 8086 and 80186 do not have, for Open Watcom (16-bit).
 *
 * Include it in a program built for the NEC V20 (Run > Processor in ClassicStudio; the build then defines
 * RETRO_CPU_V20). The instructions use the 0Fh prefix, which an 8088 takes for POP CS and crashes on: call
 * nec_v20_present() first and only use the others when it returns 1.
 */
#ifndef NEC_V20_H
#define NEC_V20_H

/* 1 on a V20 or V30. AAD with base 16: an Intel processor uses the base, a NEC processor always uses 10. */
unsigned short nec_v20_aad16(void);
#pragma aux nec_v20_aad16 = "mov ax,0101h" 0xd5 0x10 value [ax];
#define nec_v20_present() (nec_v20_aad16() == 11)

/* TEST1, SET1, CLR1, NOT1: test, set, clear or invert bit 0..15 of a word. */
unsigned short nec_test1(unsigned short value, unsigned char bit);
#pragma aux nec_test1 = 0x0f 0x11 0xc0 "mov ax,0" "jz done" "inc ax" "done:" parm [ax] [cl] value [ax];
unsigned short nec_set1(unsigned short value, unsigned char bit);
#pragma aux nec_set1 = 0x0f 0x15 0xc0 parm [ax] [cl] value [ax];
unsigned short nec_clr1(unsigned short value, unsigned char bit);
#pragma aux nec_clr1 = 0x0f 0x13 0xc0 parm [ax] [cl] value [ax];
unsigned short nec_not1(unsigned short value, unsigned char bit);
#pragma aux nec_not1 = 0x0f 0x17 0xc0 parm [ax] [cl] value [ax];

/*
 * ADD4S and SUB4S: add or subtract two packed BCD numbers of `digits` digits (an even number, 2..254), lowest byte
 * first; the result replaces `to`. Returns the carry (or borrow). CMP4S is the same with the result thrown away.
 */
unsigned char nec_add4s(void __far *to, const void __far *from, unsigned char digits);
#pragma aux nec_add4s = \
    "push ds" "mov ds,dx" "cld" 0x0f 0x20 "mov al,0" "adc al,0" "pop ds" \
    parm [es di] [dx si] [cl] value [al] modify [ch di si];
unsigned char nec_sub4s(void __far *to, const void __far *from, unsigned char digits);
#pragma aux nec_sub4s = \
    "push ds" "mov ds,dx" "cld" 0x0f 0x22 "mov al,0" "adc al,0" "pop ds" \
    parm [es di] [dx si] [cl] value [al] modify [ch di si];

#endif
