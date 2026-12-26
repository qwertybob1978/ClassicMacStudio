/*
 * Sound of the desktop: the PC speaker, an AdLib (OPL2 FM at 388h) or a Sound Blaster (its FM chip, plus the DSP for the
 * test sample). Two voices (tune and effects); only the focused program is heard. The speaker has one voice.
 */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <stdlib.h>
#include <string.h>

#include "dwm_internal.h"

enum { CARD_SPEAKER, CARD_ADLIB, CARD_SB, CARD_COUNT };

static const char *const names[CARD_COUNT] = { "PC speaker", "AdLib (OPL2)", "Sound Blaster" };
static int present[CARD_COUNT] = { 1, 0, 0 };
static unsigned sb_base;
static int claimed;                       /* DWM_CLAIM_*: the music has these */
void (*dwm_music_halt)(void);
void (*dwm_music_released)(DwmSlot *slot);
void (*dwm_music_report)(void *file);
static const unsigned short octave8_hz[12] = { 2093, 2217, 2349, 2489, 2637, 2794, 2960, 3136, 3322, 3520, 3729, 3951 };

static void opl_write(unsigned char reg, unsigned char value)
{
    int i;
    outp(0x388, reg);
    for (i = 0; i < 6; ++i) (void)inp(0x388);
    outp(0x389, value);
    for (i = 0; i < 35; ++i) (void)inp(0x388);
}

static int opl_detect(void)
{
    int first, second, i;
    opl_write(4, 0x60);
    opl_write(4, 0x80);
    first = inp(0x388);
    opl_write(2, 0xFF);
    opl_write(4, 0x21);
    for (i = 0; i < 400; ++i) (void)inp(0x388);
    second = inp(0x388);
    opl_write(4, 0x60);
    opl_write(4, 0x80);
    return (first & 0xE0) == 0 && (second & 0xE0) == 0xC0;
}

static void opl_setup(void)
{
    static const unsigned char slot[2] = { 0, 1 };
    int reg, i;
    for (reg = 0x20; reg <= 0xF5; ++reg) opl_write((unsigned char)reg, (reg & 0xE0) == 0x40 ? 0x3F : 0);
    opl_write(0x01, 0x20);
    opl_write(0x08, 0);
    opl_write(0xBD, 0);
    for (i = 0; i < 2; ++i) {
        unsigned char s = slot[i];
        opl_write((unsigned char)(0x20 + s), 0x01);
        opl_write((unsigned char)(0x40 + s), 0x1A);
        opl_write((unsigned char)(0x60 + s), 0xF2);
        opl_write((unsigned char)(0x80 + s), 0x55);
        opl_write((unsigned char)(0x23 + s), 0x01);
        opl_write((unsigned char)(0x43 + s), 0x04);
        opl_write((unsigned char)(0x63 + s), 0xF2);
        opl_write((unsigned char)(0x83 + s), 0x55);
        opl_write((unsigned char)(0xC0 + i), 0x06);
    }
}

static int dsp_write(unsigned char value)
{
    unsigned i;
    for (i = 0; i < 60000U; ++i)
        if (!(inp(sb_base + 0xC) & 0x80)) { outp(sb_base + 0xC, value); return 1; }
    return 0;
}

static int dsp_reset(unsigned base)
{
    unsigned i;
    outp(base + 6, 1);
    for (i = 0; i < 100; ++i) (void)inp(base + 6);
    outp(base + 6, 0);
    for (i = 0; i < 2000U; ++i)
        if ((inp(base + 0xE) & 0x80) && inp(base + 0xA) == 0xAA) return 1;
    return 0;
}

static int sb_detect(void)
{
    const char *blaster = getenv("BLASTER");
    const char *address = blaster != NULL ? strchr(blaster, 'A') : NULL;
    unsigned base;
    if (address != NULL) {
        sb_base = (unsigned)strtoul(address + 1, NULL, 16);
        if (sb_base != 0 && dsp_reset(sb_base)) return 1;
    }
    for (base = 0x220; base <= 0x280; base += 0x20)
        if (dsp_reset(base)) { sb_base = base; return 1; }
    return 0;
}

int dwm_sound_cards(void) { return CARD_COUNT; }
const char *dwm_sound_name(int card) { return names[card]; }
int dwm_sound_available(int card) { return card >= 0 && card < CARD_COUNT && present[card]; }

static int taken(void)
{
    return claimed & (dwm_settings.sound_card == CARD_SPEAKER ? DWM_CLAIM_SPEAKER : DWM_CLAIM_OPL);
}

static void silence(void)
{
    if (!(claimed & DWM_CLAIM_SPEAKER)) nosound();
    if (present[CARD_ADLIB] && !(claimed & DWM_CLAIM_OPL)) {
        opl_write(0xB0, 0);
        opl_write(0xB1, 0);
    }
}

void dwm_sound_initialize(void)
{
    present[CARD_ADLIB] = opl_detect();
    present[CARD_SB] = sb_detect();
    if (present[CARD_ADLIB]) opl_setup();
    if (dwm_settings.sound_card < 0 || !dwm_sound_available(dwm_settings.sound_card))
        dwm_settings.sound_card = present[CARD_SB] ? CARD_SB : present[CARD_ADLIB] ? CARD_ADLIB : CARD_SPEAKER;
}

void dwm_sound_shutdown(void)
{
    if (dwm_music_halt != NULL) dwm_music_halt();
    claimed = 0;
    silence();
}

void dwm_sound_claim(int devices)
{
    int before;
    if (devices) silence();
    before = claimed;
    claimed = devices;
    /* The music has reprogrammed the FM chip: its two tone voices are set up again. */
    if ((before & DWM_CLAIM_OPL) && !(devices & DWM_CLAIM_OPL) && present[CARD_ADLIB]) opl_setup();
}

void dwm_sound_select(int card)
{
    if (!dwm_sound_available(card)) return;
    silence();
    dwm_settings.sound_card = card;
}

static void note_on(int voice, int note, int noise)
{
    static unsigned short seed = 12345;
    unsigned long hz = 0, fnum;
    int block, octave;

    if (note > 0) {
        octave = note / 12;
        hz = octave8_hz[note % 12];
        hz = octave >= 8 ? hz << (octave - 8) : hz >> (8 - octave);
        if (noise) {
            seed = (unsigned short)(seed * 25173U + 13849U);
            hz = hz / 2 + (seed >> 7);
        }
        if (hz < 40) hz = 40;
        if (hz > 6000) hz = 6000;
    }
    if (dwm_settings.sound_card == CARD_SPEAKER) {
        if (hz == 0) nosound();
        else sound((unsigned)hz);
        return;
    }
    voice &= 1;
    if (hz == 0) {
        opl_write((unsigned char)(0xB0 + voice), 0);
        return;
    }
    fnum = 1023;
    for (block = 0; block < 8; ++block) {
        fnum = (hz << (20 - block)) / 49716UL;
        if (fnum < 1024) break;
    }
    if (block > 7) { block = 7; fnum = 1023; }
    opl_write((unsigned char)(0xB0 + voice), 0);
    opl_write((unsigned char)(0xA0 + voice), (unsigned char)fnum);
    opl_write((unsigned char)(0xB0 + voice), (unsigned char)(0x20 | (block << 2) | (int)(fnum >> 8)));
}

void dwm_tone(int voice, int note, int noise)
{
    static int last_note[2];
    static DwmSlot *owner;
    DwmSlot *self = dwm_self();
    DwmWindow *top = dwm_top_window();

    /* The focused program only; a program that loses the focus is silenced by the next one. */
    if (self != NULL && (top == NULL || top->slot != self)) return;
    if (!dwm_settings.sound) note = 0;
    voice &= 1;
    if (taken()) return;
    if (self != owner) {
        last_note[0] = last_note[1] = -1;
        owner = self;
    }
    if (last_note[voice] == note && !noise) return;
    last_note[voice] = note;
    vTaskSuspendAll();
    note_on(voice, note, noise);
    (void)xTaskResumeAll();
}

void dwm_beep(void)
{
    if (!dwm_settings.sound || taken()) return;
    note_on(1, 81, 0);
    dwm_sleep(80);
    note_on(1, 0, 0);
}

/* The Control Panel's test: three notes, and on a Sound Blaster also a short sample through its DSP. */
void dwm_sound_test(void)
{
    static const int notes[3] = { 60, 64, 67 };
    int i;
    if (dwm_music_halt != NULL) {                  /* the test needs the card to itself */
        vTaskSuspendAll();
        dwm_music_halt();
        dwm_sound_claim(0);
        (void)xTaskResumeAll();
    }
    for (i = 0; i < 3; ++i) {
        note_on(0, notes[i], 0);
        dwm_sleep(160);
        note_on(0, 0, 0);
    }
    if (dwm_settings.sound_card == CARD_SB) {
        unsigned n, wait;
        vTaskSuspendAll();
        (void)dsp_write(0xD1);                     /* speaker on */
        for (n = 0; n < 1200U; ++n) {              /* square wave through the DAC, direct mode */
            if (!dsp_write(0x10) || !dsp_write((unsigned char)((n & 8) ? 0xC0 : 0x40))) break;
            for (wait = 0; wait < 40; ++wait) (void)inp(sb_base + 0xC);
        }
        (void)dsp_write(0x10);
        (void)dsp_write(0x80);
        (void)xTaskResumeAll();
    }
}
