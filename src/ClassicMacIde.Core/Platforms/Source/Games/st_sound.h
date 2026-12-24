#ifndef CMS_ST_SOUND_H
#define CMS_ST_SOUND_H

/* Atari ST / STE sound: the three tone channels and the noise generator of the YM2149 (through XBIOS Giaccess, so
 * no supervisor mode is needed for it) and the DMA sound of the STE (8-bit signed mono samples). */

#include <mint/osbind.h>

static void st_ym(unsigned char reg, unsigned char value) { Giaccess(value, reg | 128); }

static unsigned char st_ym_get(unsigned char reg) { return (unsigned char)Giaccess(0, reg); }

/* YM periods of the notes C..B of MIDI octave 7 (MIDI 84..95) with the ST's 2 MHz clock; lower octaves double them. */
static const unsigned short st_periods[12] = { 119, 113, 106, 100, 95, 89, 84, 80, 75, 71, 67, 63 };

/* voice 0..2, note a MIDI note (0 silences the voice), noise: use the noise generator instead of the tone. */
static void st_tone(unsigned char voice, unsigned char note, unsigned char noise, unsigned char volume)
{
    unsigned char mixer, octave;
    unsigned short period;
    if (voice > 2) voice = 2;
    mixer = st_ym_get(7);
    mixer |= (unsigned char)((1 << voice) | (8 << voice));       /* tone and noise off, ports untouched */
    if (note) {
        octave = (unsigned char)(note / 12);
        period = st_periods[note % 12];
        period = octave <= 7 ? (unsigned short)(period << (7 - octave)) : (unsigned short)(period >> (octave - 7));
        if (period > 4095) period = 4095;
        if (noise) {
            st_ym(6, (unsigned char)(period >> 3 > 31 ? 31 : period >> 3));
            mixer &= (unsigned char)~(8 << voice);
        } else {
            st_ym((unsigned char)(voice * 2), (unsigned char)period);
            st_ym((unsigned char)(voice * 2 + 1), (unsigned char)(period >> 8));
            mixer &= (unsigned char)~(1 << voice);
        }
    }
    st_ym(7, mixer);
    st_ym((unsigned char)(8 + voice), note ? volume : 0);
}

static void st_sound_off(void)
{
    unsigned char i;
    for (i = 0; i < 3; ++i) st_tone(i, 0, 0, 0);
}

/* ---- STE DMA sound ---- */

static unsigned long st_mch;

static long st_read_cookie(void)
{
    unsigned long *jar = *(unsigned long **)0x5A0;
    st_mch = 0;
    for (; jar && jar[0]; jar += 2)
        if (jar[0] == 0x5F4D4348UL) { st_mch = jar[1]; break; }   /* "_MCH" */
    return 0;
}

/* 1 on an STE (or Mega STE); 0 on an ST. */
static int st_is_ste(void)
{
    static signed char known = -1;
    if (known < 0) {
        Supexec(st_read_cookie);
        known = (signed char)((st_mch >> 16) == 1);
    }
    return known;
}

static const signed char *st_dma_at;
static unsigned long st_dma_length;
static unsigned char st_dma_rate;

static void st_dma_address(volatile unsigned char *base, const signed char *address)
{
    unsigned long value = (unsigned long)address;
    base[0] = (unsigned char)(value >> 16);
    base[2] = (unsigned char)(value >> 8);
    base[4] = (unsigned char)value;
}

static long st_dma_start_super(void)
{
    *(volatile unsigned char *)0xFFFF8901 = 0;
    st_dma_address((volatile unsigned char *)0xFFFF8903, st_dma_at);
    st_dma_address((volatile unsigned char *)0xFFFF890F, st_dma_at + st_dma_length);
    *(volatile unsigned char *)0xFFFF8921 = (unsigned char)(0x80 | st_dma_rate);   /* mono */
    *(volatile unsigned char *)0xFFFF8901 = 1;                                     /* play once */
    return 0;
}

static long st_dma_stop_super(void)
{
    *(volatile unsigned char *)0xFFFF8901 = 0;
    return 0;
}

/* rate 0: 6258 Hz, 1: 12517 Hz, 2: 25033 Hz, 3: 50066 Hz. The sample must have an even length and stay in memory. */
static void st_dma_play(const signed char *sample, unsigned long length, unsigned char rate)
{
    if (!st_is_ste()) return;
    st_dma_at = sample;
    st_dma_length = length & ~1UL;
    st_dma_rate = rate;
    Supexec(st_dma_start_super);
}

static void st_dma_stop(void)
{
    if (st_is_ste()) Supexec(st_dma_stop_super);
}

#endif
