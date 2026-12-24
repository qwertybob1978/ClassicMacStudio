/*
 * dossynth.c - sound cards that make the sound themselves: PC speaker (tones), AdLib OPL2, OPL3, Game Blaster / CMS,
 * Tandy / PCjr and PS/1 sound generator, Mindscape Music Board, Innovation SSI-2001 (SID) and General MIDI through an
 * MPU-401. Each gets voice_tick once per tick. Track order is priority: a card with fewer voices plays the first ones.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "dosaudio.h"

#define PIT_HZ 1193182UL

/* ---------------------------------------------------------------- PC speaker, one tone */
static unsigned int speaker_divisor;

static void speaker_off(void) { outp(0x61, inp(0x61) & 0xFC); speaker_divisor = 0; }

static void speaker_tone(unsigned long frequency)
{
    unsigned long divisor = (PIT_HZ << 8) / (frequency ? frequency : 1);
    if (divisor > 65535UL) divisor = 65535UL;
    if ((unsigned)divisor != speaker_divisor) {
        if (!speaker_divisor) outp(0x43, 0xB6);
        outp(0x42, (int)divisor & 0xFF);
        outp(0x42, (int)(divisor >> 8));
        outp(0x61, inp(0x61) | 3);
        speaker_divisor = (unsigned)divisor;
    }
}

static int speaker_start(void) { strcpy(driver_info, "PC SPEAKER, ONE VOICE"); return 1; }

/* The first sounding melodic track wins (the lead, else bass, else the arpeggio ...); drums are short clicks. */
static void speaker_tick(const VoiceTick* v, int count)
{
    int c;
    for (c = 0; c < count; ++c) {
        if (v[c].level > 6 && instrument_at(v[c].instrument)->wave != WAVE_NOISE) {
            speaker_tone(note_frequency(v[c].pitch));
            return;
        }
    }
    for (c = 0; c < count; ++c) {
        if (v[c].trigger && instrument_at(v[c].instrument)->wave == WAVE_NOISE) {
            speaker_tone(note_frequency(v[c].pitch));
            return;
        }
    }
    speaker_off();
}

/* ---------------------------------------------------------------- OPL2 and OPL3 */
static unsigned int opl_base = 0x388;
static unsigned char opl_three, opl_channels;
static unsigned char opl_instrument[18], opl_volume[18], opl_key_b0[18];
static const unsigned char opl_slot[9] = { 0, 1, 2, 8, 9, 10, 16, 17, 18 };
/* OPL3 left and right: lead and bass in the middle, the accompaniment spread. */
static const unsigned char track_pan[TRACKS] = { 0x30, 0x30, 0x10, 0x20, 0x30, 0x20, 0x10, 0x30, 0x20, 0x30, 0x20, 0x10, 0x10, 0x20, 0x30, 0x30 };

static void opl_write(int bank, unsigned char reg, unsigned char value)
{
    unsigned int port = opl_base + bank * 2;
    int i;
    outp(port, reg);
    for (i = 0; i < 6; ++i) inp(opl_base);
    outp(port + 1, value);
    for (i = 0; i < 35; ++i) inp(opl_base);
}

/* The timers of the chip answer only when one is there. */
static int opl_detect(void)
{
    int first, second, i;
    opl_write(0, 4, 0x60);
    opl_write(0, 4, 0x80);
    first = inp(opl_base);
    opl_write(0, 2, 0xFF);
    opl_write(0, 4, 0x21);
    for (i = 0; i < 400; ++i) inp(opl_base);
    second = inp(opl_base);
    opl_write(0, 4, 0x60);
    opl_write(0, 4, 0x80);
    return (first & 0xE0) == 0 && (second & 0xE0) == 0xC0;
}

static void opl_reset(void)
{
    int reg, bank;
    if (opl_three) opl_write(1, 5, 1);
    for (bank = 0; bank <= opl_three; ++bank)
        for (reg = 0x20; reg <= 0xF5; ++reg)
            opl_write(bank, (unsigned char)reg, (reg & 0xE0) == 0x40 ? 0x3F : 0);
    if (opl_three) opl_write(1, 4, 0);
    opl_write(0, 1, 0x20);
    opl_write(0, 8, 0);
    opl_write(0, 0xBD, 0);
}

static int opl_start_common(int three)
{
    opl_base = options.port ? options.port : 0x388;
    opl_three = 0;
    if (!opl_detect()) return 0;
    if (three && (inp(opl_base) & 0x06) != 0) return 0;      /* an OPL2 reads 06 here */
    opl_three = (unsigned char)three;
    opl_channels = three ? 18 : 9;
    opl_reset();
    memset(opl_instrument, 0xFF, sizeof(opl_instrument));
    memset(opl_key_b0, 0, sizeof(opl_key_b0));
    sprintf(driver_info, "%s AT %03X, %d VOICES", three ? "OPL3" : "OPL2", opl_base, opl_channels);
    return 1;
}

static int opl2_start(void) { return opl_start_common(0); }
static int opl3_start(void) { return opl_start_common(1); }

static void opl_set_volume(int channel, const Instrument __far* ins, int volume)
{
    int bank = channel / 9, ch = channel % 9;
    int base = ins->opl[6] & 0x3F;
    int level = base + (int)((long)(63 - base) * (64 - volume) / 64);
    opl_write(bank, (unsigned char)(0x43 + opl_slot[ch]), (unsigned char)((ins->opl[6] & 0xC0) | level));
    if (ins->opl[10] & 1) {
        base = ins->opl[1] & 0x3F;
        level = base + (int)((long)(63 - base) * (64 - volume) / 64);
        opl_write(bank, (unsigned char)(0x40 + opl_slot[ch]), (unsigned char)((ins->opl[1] & 0xC0) | level));
    }
}

static void opl_load(int channel, const Instrument __far* ins)
{
    static const unsigned char regs[5] = { 0x20, 0x40, 0x60, 0x80, 0xE0 };
    int bank = channel / 9, ch = channel % 9, i;
    for (i = 0; i < 5; ++i) {
        unsigned char mod = ins->opl[i], car = ins->opl[5 + i];
        if (i == 4 && !opl_three) { mod &= 3; car &= 3; }
        opl_write(bank, (unsigned char)(regs[i] + opl_slot[ch]), mod);
        opl_write(bank, (unsigned char)(regs[i] + 3 + opl_slot[ch]), car);
    }
    opl_write(bank, (unsigned char)(0xC0 + ch), (unsigned char)((ins->opl[10] & 0x0F) | (opl_three ? track_pan[channel % TRACKS] : 0)));
}

static void opl_tick(const VoiceTick* v, int count)
{
    int c;
    for (c = 0; c < opl_channels && c < count; ++c) {
        int bank = c / 9, ch = c % 9, block;
        unsigned long f = note_frequency(v[c].pitch), fnum = 1023;
        unsigned char b0;
        const Instrument __far* ins = instrument_at(v[c].instrument);
        /* fnum = Hz * 2^(20 - block) / 49716, f being Hz * 256 */
        for (block = 0; block < 8; ++block) {
            fnum = (f << (12 - block)) / 49716UL;
            if (fnum < 1024) break;
        }
        if (block > 7) { block = 7; fnum = 1023; }
        if (v[c].trigger) {
            opl_write(bank, (unsigned char)(0xB0 + ch), (unsigned char)(opl_key_b0[c] & ~0x20));
            if (opl_instrument[c] != v[c].instrument) {
                opl_load(c, ins);
                opl_instrument[c] = v[c].instrument;
                opl_volume[c] = 0xFF;
            }
        }
        if (opl_instrument[c] == 0xFF) continue;
        if (opl_volume[c] != v[c].volume) {
            opl_set_volume(c, ins, v[c].volume);
            opl_volume[c] = v[c].volume;
        }
        b0 = (unsigned char)((block << 2) | (int)(fnum >> 8) | (v[c].gate ? 0x20 : 0));
        if (v[c].trigger || v[c].gate || b0 != opl_key_b0[c]) {
            opl_write(bank, (unsigned char)(0xA0 + ch), (unsigned char)fnum);
            opl_write(bank, (unsigned char)(0xB0 + ch), b0);
            opl_key_b0[c] = b0;
        }
    }
}

static void opl_stop(void)
{
    opl_reset();
    if (opl_three) opl_write(1, 5, 0);
}

/* ---------------------------------------------------------------- Creative Music System / Game Blaster (two SAA1099) */
static unsigned int cms_base = 0x220;
static const unsigned char cms_left[TRACKS] = { 16, 16, 16, 7, 16, 7, 16, 9, 9, 16, 16, 7, 16, 9, 16, 16 };
static const unsigned char cms_right[TRACKS] = { 16, 16, 7, 16, 16, 16, 7, 9, 9, 16, 7, 16, 7, 16, 16, 16 };

static void cms_write(int chip, unsigned char reg, unsigned char value)
{
    outp(cms_base + chip * 2 + 1, reg);
    outp(cms_base + chip * 2, value);
}

static int cms_start(void)
{
    int chip, reg;
    cms_base = options.port ? options.port : 0x220;
    for (chip = 0; chip < 2; ++chip) {
        cms_write(chip, 0x1C, 2);
        for (reg = 0; reg < 0x1C; ++reg) cms_write(chip, (unsigned char)reg, 0);
        cms_write(chip, 0x1C, 1);
    }
    sprintf(driver_info, "GAME BLASTER AT %03X, 12 VOICES", cms_base);
    return 1;
}

static void cms_tick(const VoiceTick* v, int count)
{
    unsigned char tone[2], noise[2], octaves[2][3];
    int c;
    memset(tone, 0, sizeof(tone));
    memset(noise, 0, sizeof(noise));
    memset(octaves, 0, sizeof(octaves));
    for (c = 0; c < 12 && c < count; ++c) {
        int chip = c / 6, voice = c % 6, octave, left, right;
        unsigned long f = note_frequency(v[c].pitch), n = 256;
        const Instrument __far* ins = instrument_at(v[c].instrument);
        /* the tone is (13982 << octave) / (511 - N) Hz, with 511 - N from 256 to 511 */
        for (octave = 0; octave < 8; ++octave) {
            n = (((13982UL << octave) << 8) + f / 2) / (f ? f : 1);
            if (n >= 256) break;
        }
        if (octave > 7) { octave = 7; n = 256; }
        if (n > 511) n = 511;
        left = (v[c].level * cms_left[c]) >> 6;
        right = (v[c].level * cms_right[c]) >> 6;
        if (left > 15) left = 15;
        if (right > 15) right = 15;
        cms_write(chip, (unsigned char)(0x08 + voice), (unsigned char)(511 - n));
        octaves[chip][voice / 2] |= (unsigned char)((voice & 1) ? octave << 4 : octave);
        if (voice & 1) cms_write(chip, (unsigned char)(0x10 + voice / 2), octaves[chip][voice / 2]);
        cms_write(chip, (unsigned char)voice, (unsigned char)(left | (right << 4)));
        if (ins->wave == WAVE_NOISE) noise[chip] |= 1 << voice;
        else tone[chip] |= 1 << voice;
    }
    for (c = 0; c < 2; ++c) {
        cms_write(c, 0x14, tone[c]);
        cms_write(c, 0x15, noise[c]);
        cms_write(c, 0x16, 0x00);
    }
}

static void cms_stop(void)
{
    cms_write(0, 0x1C, 0);
    cms_write(1, 0x1C, 0);
}

/* ---------------------------------------------------------------- SN76489: Tandy 1000 / PCjr (and PSSJ), PS/1 */
static unsigned int psg_port = 0xC0;
static unsigned long psg_clock = 3579545UL;

/* The first three melodic tracks (lead, bass, arpeggio) take the tone generators, the loudest drum the noise. */
static void psg_tick(const VoiceTick* v, int count)
{
    static const unsigned char attenuation[17] = { 15, 12, 10, 8, 7, 6, 5, 4, 4, 3, 2, 2, 1, 1, 1, 0, 0 };
    static int last_noise;
    int c, voice = 0, noise = 0, noise_pitch = 0;
    for (c = 0; c < count; ++c) {
        const Instrument __far* ins = instrument_at(v[c].instrument);
        if (ins->wave == WAVE_NOISE) {
            if (v[c].level > noise) { noise = v[c].level; noise_pitch = v[c].pitch; }
            continue;
        }
        if (voice < 3) {
            unsigned long f = note_frequency(v[c].pitch);
            unsigned long period = f ? ((psg_clock / 32) << 8) / f : 1023;
            while (period > 1023) period >>= 1;            /* below the chip's range: an octave up */
            if (period < 1) period = 1;
            outp(psg_port, 0x80 | (voice << 5) | ((int)period & 15));
            outp(psg_port, (int)(period >> 4) & 0x3F);
            outp(psg_port, 0x90 | (voice << 5) | attenuation[v[c].level >> 2]);
            ++voice;
        }
    }
    while (voice < 3) { outp(psg_port, 0x9F | (voice << 5)); ++voice; }
    if (noise) {
        int mode = noise_pitch < 48 * 16 ? 0x06 : 0x04;    /* low drums rumble, high ones hiss */
        if (mode != last_noise) { outp(psg_port, 0xE0 | mode); last_noise = mode; }
    }
    outp(psg_port, 0xF0 | attenuation[noise >> 2]);
}

static void psg_stop(void)
{
    outp(psg_port, 0x9F); outp(psg_port, 0xBF); outp(psg_port, 0xDF); outp(psg_port, 0xFF);
}

static int tandy_start(void)
{
    unsigned char __far* model = (unsigned char __far*)MK_FP(0xF000, 0xFFFE);
    psg_port = options.port ? options.port : 0xC0;
    psg_clock = 3579545UL;
    if (*model == 0xFD) outp(0x61, inp(0x61) | 0x60);      /* PCjr: connect the sound chip */
    outp(psg_port, 0xE4);
    psg_stop();
    sprintf(driver_info, "TANDY/PCJR PSG AT %03X, 3 VOICES AND NOISE", psg_port);
    return 1;
}

static int ps1_start(void)
{
    psg_port = options.port ? options.port : 0x205;
    psg_clock = 4000000UL;
    outp(psg_port, 0xE4);
    psg_stop();
    sprintf(driver_info, "PS/1 AUDIO PSG AT %03X, 3 VOICES AND NOISE", psg_port);
    return 1;
}

/* ---------------------------------------------------------------- Mindscape Music Board (two AY-3-8910) */
static unsigned int mmb_base = 0x300;

static void mmb_write(int chip, unsigned char reg, unsigned char value)
{
    outp(mmb_base + chip * 2, reg);
    outp(mmb_base + chip * 2 + 1, value);
}

static void mmb_tick(const VoiceTick* v, int count)
{
    unsigned char mixer[2];
    int c;
    mixer[0] = mixer[1] = 0x3F;
    for (c = 0; c < 6 && c < count; ++c) {
        int chip = c / 3, voice = c % 3;
        const Instrument __far* ins = instrument_at(v[c].instrument);
        unsigned long f = note_frequency(v[c].pitch);
        unsigned long period = f ? ((2386363UL / 16) << 8) / f : 4095;
        if (period > 4095) period = 4095;
        mmb_write(chip, (unsigned char)(voice * 2), (unsigned char)period);
        mmb_write(chip, (unsigned char)(voice * 2 + 1), (unsigned char)(period >> 8));
        if (ins->wave == WAVE_NOISE) {
            mixer[chip] &= ~(8 << voice);
            if (v[c].level) mmb_write(chip, 6, (unsigned char)(v[c].pitch < 48 * 16 ? 31 : 8));
        } else {
            mixer[chip] &= ~(1 << voice);
        }
        mmb_write(chip, (unsigned char)(8 + voice), (unsigned char)(v[c].level > 60 ? 15 : v[c].level >> 2));
    }
    mmb_write(0, 7, mixer[0]);
    mmb_write(1, 7, mixer[1]);
}

static void mmb_stop(void)
{
    int chip, r;
    for (chip = 0; chip < 2; ++chip) {
        for (r = 8; r <= 10; ++r) mmb_write(chip, (unsigned char)r, 0);
        mmb_write(chip, 7, 0x3F);
    }
}

static int mmb_start(void)
{
    mmb_base = options.port ? options.port : 0x300;
    mmb_stop();
    sprintf(driver_info, "MINDSCAPE MUSIC BOARD AT %03X, 6 VOICES", mmb_base);
    return 1;
}

/* ---------------------------------------------------------------- Innovation SSI-2001 (SID) */
static unsigned int sid_base = 0x280;
static unsigned char sid_control[3];

static void sid_stop(void)
{
    int r;
    for (r = 0; r <= 24; ++r) outp(sid_base + r, 0);
}

static int sid_start(void)
{
    sid_base = options.port ? options.port : 0x280;
    sid_stop();
    outp(sid_base + 24, 15);
    sprintf(driver_info, "SSI-2001 (SID) AT %03X, 3 VOICES", sid_base);
    return 1;
}

static void sid_tick(const VoiceTick* v, int count)
{
    int c;
    for (c = 0; c < 3 && c < count; ++c) {
        unsigned int base = sid_base + c * 7;
        const Instrument __far* ins = instrument_at(v[c].instrument);
        /* register = Hz * 2^24 / 894886 (the card's clock, 14.318 MHz / 16); note_frequency is Hz * 256 */
        unsigned long reg = (note_frequency(v[c].pitch) * 75UL) >> 10;
        unsigned char sustain = (unsigned char)(((ins->sid_sr >> 4) * v[c].volume) >> 6);
        if (reg > 65535UL) reg = 65535UL;
        outp(base, (int)reg & 0xFF);
        outp(base + 1, (int)(reg >> 8));
        outp(base + 2, ins->sid_pulse & 0xFF);
        outp(base + 3, ins->sid_pulse >> 8);
        if (v[c].trigger) {
            outp(base + 4, sid_control[c] & 0xFE);
            outp(base + 5, ins->sid_ad);
            outp(base + 6, (sustain << 4) | (ins->sid_sr & 15));
        }
        sid_control[c] = (unsigned char)((ins->sid_wave << 4) | (v[c].gate && v[c].volume ? 1 : 0));
        outp(base + 4, sid_control[c]);
    }
}

/* ---------------------------------------------------------------- General MIDI through an MPU-401 in UART mode */
static unsigned int mpu_base = 0x330;
static int midi_key[TRACKS], midi_program[TRACKS], midi_bend[TRACKS];
static unsigned char midi_channel[TRACKS];

static int mpu_out(unsigned int port, unsigned char value)
{
    unsigned int wait;
    for (wait = 0; wait < 30000u; ++wait) {
        if (!(inp(mpu_base + 1) & 0x40)) { outp(port, value); return 1; }
        if (!(inp(mpu_base + 1) & 0x80)) inp(mpu_base);
    }
    return 0;
}

static void midi_send(int status, int a, int b)
{
    mpu_out(mpu_base, (unsigned char)status);
    mpu_out(mpu_base, (unsigned char)a);
    if (b >= 0) mpu_out(mpu_base, (unsigned char)b);
}

static int mpu_start(void)
{
    const char* blaster = getenv("BLASTER");
    const char* p = blaster ? strchr(blaster, 'P') : 0;
    unsigned int wait;
    int c;
    mpu_base = options.port ? options.port : p ? (unsigned)strtoul(p + 1, 0, 16) : 0x330;
    if (inp(mpu_base + 1) == 0xFF) return 0;
    if (!mpu_out(mpu_base + 1, 0xFF)) return 0;            /* reset; no answer when in UART mode already */
    for (wait = 0; wait < 30000u; ++wait) if (!(inp(mpu_base + 1) & 0x80) && inp(mpu_base) == 0xFE) break;
    if (!mpu_out(mpu_base + 1, 0x3F)) return 0;            /* UART mode */
    for (c = 0; c < TRACKS; ++c) {
        midi_key[c] = -1;
        midi_program[c] = -1;
        midi_bend[c] = 0x2000;
        midi_channel[c] = (unsigned char)(c < 9 ? c : c + 1);   /* channel 10 is percussion */
    }
    for (c = 0; c < 16; ++c) { midi_send(0xB0 | c, 121, 0); midi_send(0xB0 | c, 7, 100); }
    for (c = 0; c < 15; ++c) midi_send(0xB0 | midi_channel[c], 10, c == 2 || c == 6 ? 34 : c == 3 || c == 5 ? 94 : 64);
    sprintf(driver_info, "GENERAL MIDI ON MPU-401 AT %03X", mpu_base);
    return 1;
}

static void midi_release(int c)
{
    if (midi_key[c] >= 0) midi_send(0x80 | (midi_key[c] >> 8), midi_key[c] & 0x7F, 64);
    midi_key[c] = -1;
}

static void mpu_tick(const VoiceTick* v, int count)
{
    int c;
    for (c = 0; c < count && c < 15; ++c) {
        const Instrument __far* ins = instrument_at(v[c].instrument);
        int channel = ins->drum ? 9 : midi_channel[c];
        int note = v[c].pitch >> 4, velocity = v[c].volume * 2 > 127 ? 127 : v[c].volume * 2;
        if (v[c].trigger && velocity) {
            midi_release(c);
            if (!ins->drum && midi_program[c] != ins->program) {
                midi_send(0xC0 | channel, ins->program, -1);
                midi_program[c] = ins->program;
            }
            if (ins->drum) note = ins->drum;
            midi_send(0x90 | channel, note, velocity);
            midi_key[c] = (channel << 8) | note;
        }
        if (midi_key[c] >= 0 && (!v[c].gate || !v[c].volume)) midi_release(c);
        if (midi_key[c] >= 0 && !ins->drum) {
            /* Slides and vibrato as pitch bend (General MIDI's default range: two semitones). */
            long bend = 0x2000L + (long)(v[c].pitch - (midi_key[c] & 0x7F) * 16) * 256;
            if (bend < 0) bend = 0;
            if (bend > 0x3FFF) bend = 0x3FFF;
            if ((int)bend != midi_bend[c]) {
                midi_bend[c] = (int)bend;
                midi_send(0xE0 | channel, (int)bend & 0x7F, (int)(bend >> 7));
            }
        }
    }
}

static void mpu_stop(void)
{
    int c;
    for (c = 0; c < TRACKS; ++c) midi_release(c);
    for (c = 0; c < 16; ++c) { midi_send(0xB0 | c, 123, 0); midi_send(0xB0 | c, 121, 0); }
}

Driver synth_drivers[] = {
    { "speaker-tone", "PC speaker (tones)", 1, 0, speaker_start, speaker_tick, 0, speaker_off },
    { "adlib", "AdLib / OPL2", 9, 0, opl2_start, opl_tick, 0, opl_stop },
    { "opl3", "OPL3 FM", 16, 0, opl3_start, opl_tick, 0, opl_stop },
    { "cms", "Game Blaster / CMS", 12, 0, cms_start, cms_tick, 0, cms_stop },
    { "pssj", "Tandy / PCjr PSG", 3, 0, tandy_start, psg_tick, 0, psg_stop },
    { "ps1", "IBM PS/1 audio (PSG)", 3, 0, ps1_start, psg_tick, 0, psg_stop },
    { "mmb", "Mindscape Music Board", 6, 0, mmb_start, mmb_tick, 0, mmb_stop },
    { "ssi2001", "Innovation SSI-2001 (SID)", 3, 0, sid_start, sid_tick, 0, sid_stop },
    { "mpu401", "General MIDI (MPU-401)", 15, 0, mpu_start, mpu_tick, 0, mpu_stop }
};
int synth_driver_count = sizeof(synth_drivers) / sizeof(synth_drivers[0]);
