#ifndef CMS_METRO_SOUND_H
#define CMS_METRO_SOUND_H

/* Metro Planner sound: the UI click, build, alarm and error effects and the calm city tune of metro.cmsound, exported
 * to metro_snd.h by the Sound editor's tables (hz sweeps for the effects, one frequency per row for the tune).
 *
 * The effects and the tune are played one frame at a time from the main loop (metro_snd_frame), so nothing blocks the
 * game. A platform that can sound a tone without waiting defines METRO_HW_TONE and metro_hw_tone(): the Commodore 64
 * (SID voice 1), MS-DOS (PC speaker through the timer chip) and the Amiga (Paula channel 0). Where the system only has
 * a beep (Macintosh, Apple II), a build and an alarm give one beep and there is no tune. */
#include "metro_snd.h"

static unsigned char snd_music = 1;

#if !defined(RETRO_TEST_HOOKS) && defined(__C64__)
#include <c64.h>
#define METRO_HW_TONE 1
static void metro_hw_tone(unsigned short hz)
{
    if (hz == 0) { SID.v1.ctrl = 0x10; return; }
    SID.amp = 12;
    SID.v1.ad = 0x08;
    SID.v1.sr = 0xA8;
    SID.v1.freq = (unsigned)(hz * 17u);
    SID.v1.ctrl = 0x11;
}
static void metro_snd_close(void) { SID.v1.ctrl = 0; SID.amp = 0; }
#elif !defined(RETRO_TEST_HOOKS) && defined(__DOS__)
#include <conio.h>
#define METRO_HW_TONE 1
static void metro_hw_tone(unsigned short hz)
{
    unsigned short divisor;
    if (hz == 0) { outp(0x61, inp(0x61) & 0xFC); return; }
    divisor = (unsigned short)(1193182UL / hz);
    outp(0x43, 0xB6);
    outp(0x42, divisor & 0xFF);
    outp(0x42, divisor >> 8);
    outp(0x61, inp(0x61) | 3);
}
static void metro_snd_close(void) { outp(0x61, inp(0x61) & 0xFC); }
#elif !defined(RETRO_TEST_HOOKS) && (defined(__AMIGA__) || defined(__amigaos__) || defined(AMIGA))
#include <exec/memory.h>
#include <proto/exec.h>
#define METRO_HW_TONE 1
static signed char *snd_wave;
static void metro_hw_tone(unsigned short hz)
{
    volatile unsigned short *chip = (volatile unsigned short *)0xDFF000;
    unsigned long address;
    unsigned char i;
    if (hz == 0) { chip[0x96 / 2] = 0x0001; return; }
    if (!snd_wave) {
        snd_wave = (signed char *)AllocMem(16, MEMF_CHIP);
        if (!snd_wave) return;
        for (i = 0; i < 16; ++i) snd_wave[i] = (signed char)(i < 8 ? 56 : -56);
    }
    address = (unsigned long)snd_wave;
    chip[0xA0 / 2] = (unsigned short)(address >> 16);
    chip[0xA2 / 2] = (unsigned short)(address & 0xFFFF);
    chip[0xA4 / 2] = 8;
    chip[0xA6 / 2] = (unsigned short)(221680UL / hz);
    chip[0xA8 / 2] = 36;
    chip[0x96 / 2] = 0x8201;
}
static void metro_snd_close(void)
{
    volatile unsigned short *chip = (volatile unsigned short *)0xDFF000;
    chip[0x96 / 2] = 0x0001;
    if (snd_wave) { FreeMem(snd_wave, 16); snd_wave = 0; }
}
#else
static void metro_snd_close(void) { }
#endif

#ifdef METRO_HW_TONE
static unsigned char snd_sfx, snd_pos, tune_row, tune_wait;
static unsigned short snd_last = 0xFFFF;
#endif

static void metro_snd_event(unsigned char event)
{
#ifdef METRO_HW_TONE
    if (event == EV_NONE) return;
    snd_sfx = event;
    snd_pos = 0;
#else
    if (event == EV_BUILD || event == EV_ALARM) retro_gfx_beep();
#endif
}

static void metro_snd_frame(void)
{
#ifdef METRO_HW_TONE
    unsigned short hz = 0;
    if (snd_sfx) {
        hz = (unsigned short)((long)metro_sfx[snd_sfx - 1].hz0 +
            ((long)metro_sfx[snd_sfx - 1].hz1 - (long)metro_sfx[snd_sfx - 1].hz0) * snd_pos / metro_sfx[snd_sfx - 1].frames);
        if (++snd_pos >= metro_sfx[snd_sfx - 1].frames) snd_sfx = 0;
    } else if (snd_music) {
        hz = metro_tune[tune_row];
        if (++tune_wait >= METRO_TUNE_ROW_FRAMES) {
            tune_wait = 0;
            if (++tune_row >= METRO_TUNE_ROWS) tune_row = 0;
        }
    }
    if (hz != snd_last) { snd_last = hz; metro_hw_tone(hz); }
#endif
}

#endif
