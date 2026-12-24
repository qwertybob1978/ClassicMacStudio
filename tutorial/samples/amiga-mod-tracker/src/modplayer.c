/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/*
 * modplayer.c - a ProTracker (M.K.) replayer for the Amiga's four Paula channels.
 * Effects: 0 arpeggio, 1/2 slide, 3 tone portamento, 4 vibrato, 5/6 portamento or vibrato with volume slide, 7 tremolo,
 * 9 sample offset, A volume slide, B jump, C volume, D break, E0 filter, E1/E2 fine slide, E6 loop, E9 retrigger,
 * EA/EB fine volume, EC cut, ED delay, EE pattern delay, F speed (< 32) or tempo in BPM.
 * Timing comes from a CIA-B timer, so tempo commands work and the screen cannot delay a note.
 */
#include <exec/types.h>
#include <exec/memory.h>
#include <exec/interrupts.h>
#include <devices/audio.h>
#include <resources/cia.h>
#include <hardware/custom.h>
#include <hardware/cia.h>
#include <hardware/dmabits.h>
#include <proto/exec.h>
#include <clib/alib_protos.h>
#include <proto/cia.h>
#include <string.h>
#include "modplayer.h"

#define HW      ((volatile struct Custom*)0xDFF000)
#define CIAA_HW ((volatile struct CIA*)0xBFE001)
#define CIAB_HW ((volatile struct CIA*)0xBFD000)

volatile struct ModState mod_state;

/* What a channel remembers between ticks. */
struct Voice {
    const BYTE* start;          /* sample data of the sounding note */
    ULONG length;
    const BYTE* loop;
    ULONG loop_length;          /* 0: one-shot */
    WORD period, target;        /* sounding period; tone portamento target */
    BYTE volume, finetune;
    UBYTE sample, effect, param;
    UBYTE porta_speed, vibrato, vibrato_pos, tremolo, tremolo_pos, offset;
    UBYTE loop_row, loop_count;
    UWORD note_period;          /* the cell's period, for delayed and retriggered notes */
};

static struct Voice voices[4];
static UBYTE* module;
static ULONG module_size;
static const BYTE* sample_start[32];
static UBYTE* silence;          /* a chip RAM word for one-shot samples to loop on */
static UBYTE tick, pattern_delay;
static WORD next_order, next_row;
static ULONG timer_clock;

static struct MsgPort* audio_port;
static struct IOAudio* audio_request;
static struct Library* ciab_resource;
static struct Interrupt timer_interrupt;
static int timer_bit = -1, audio_open;
static UBYTE filter_before;

/* Periods of the three ProTracker octaves, C-1 to B-3, finetune 0. */
static const UWORD periods[36] = {
    856, 808, 762, 720, 678, 640, 604, 570, 538, 508, 480, 453,
    428, 404, 381, 360, 339, 320, 302, 285, 269, 254, 240, 226,
    214, 202, 190, 180, 170, 160, 151, 143, 135, 127, 120, 113
};

/* 32768 * 2^(-finetune / 96) for finetune 0..7 and -8..-1. */
static const UWORD finetune_scale[16] = {
    32768, 32532, 32298, 32065, 31834, 31605, 31378, 31152,
    34716, 34467, 34219, 33973, 33728, 33486, 33245, 33005
};

static const UBYTE sine[32] = {
    0, 24, 49, 74, 97, 120, 141, 161, 180, 197, 212, 224, 235, 244, 250, 253,
    255, 253, 250, 244, 235, 224, 212, 197, 180, 161, 141, 120, 97, 74, 49, 24
};

const UBYTE* mod_cell(int pattern, int row, int channel)
{
    return module + 1084 + ((ULONG)pattern * 64 + row) * 16 + channel * 4;
}

const char* mod_sample_name(int sample)
{
    static char name[23];
    memcpy(name, module + 20 + (sample - 1) * 30, 22);
    name[22] = 0;
    return name;
}

static UWORD header_word(int sample, int at)
{
    const UBYTE* p = module + 20 + (sample - 1) * 30 + at;
    return (UWORD)((p[0] << 8) | p[1]);
}

const BYTE* mod_sample_data(int sample, ULONG* length)
{
    if (sample < 1 || sample > 31) { *length = 0; return 0; }
    *length = (ULONG)header_word(sample, 22) * 2;
    return sample_start[sample];
}

static void delay_lines(int lines)
{
    while (lines--) {
        UBYTE line = (UBYTE)(HW->vhposr >> 8);
        while ((UBYTE)(HW->vhposr >> 8) == line) { }
    }
}

static WORD tuned(WORD period, BYTE finetune)
{
    return (WORD)(((ULONG)period * finetune_scale[finetune & 15]) >> 15);
}

static void use_sample(struct Voice* v, int sample)
{
    ULONG loop_start, loop_length;
    BYTE finetune;
    if (sample < 1 || sample > 31) return;
    finetune = (BYTE)(module[20 + (sample - 1) * 30 + 24] & 15);
    v->sample = (UBYTE)sample;
    v->finetune = finetune > 7 ? finetune - 16 : finetune;
    v->volume = (BYTE)module[20 + (sample - 1) * 30 + 25];
    if (v->volume > 64) v->volume = 64;
    v->start = mod_sample_data(sample, &v->length);
    loop_start = (ULONG)header_word(sample, 26) * 2;
    loop_length = (ULONG)header_word(sample, 28) * 2;
    if (loop_length > 2 && loop_start + loop_length <= v->length) {
        v->loop = v->start + loop_start;
        v->loop_length = loop_length;
        v->length = loop_start + loop_length;   /* play up to the loop end, then repeat the loop */
    } else {
        v->loop = (const BYTE*)silence;
        v->loop_length = 0;
    }
}

/* Starts the channels in "mask" from their sample start (plus offset): DMA off, set, DMA on, then queue the loop. */
static void start_notes(UBYTE mask, const ULONG* offsets)
{
    int c;
    if (!mask) return;
    HW->dmacon = mask;
    delay_lines(7);             /* Paula stops after its current word */
    for (c = 0; c < 4; ++c) {
        struct Voice* v = &voices[c];
        ULONG offset;
        if (!(mask & (1 << c))) continue;
        offset = offsets[c] < v->length ? offsets[c] : (v->length > 2 ? v->length - 2 : 0);
        HW->aud[c].ac_ptr = (UWORD*)(v->start + offset);
        HW->aud[c].ac_len = (UWORD)((v->length - offset) / 2);
        HW->aud[c].ac_per = v->period;
        mod_state.channel[c].hits++;
    }
    HW->dmacon = DMAF_SETCLR | mask;
    delay_lines(2);             /* the first pointer is taken; the next one is the loop */
    for (c = 0; c < 4; ++c) {
        struct Voice* v = &voices[c];
        if (!(mask & (1 << c))) continue;
        HW->aud[c].ac_ptr = (UWORD*)v->loop;
        HW->aud[c].ac_len = v->loop_length ? (UWORD)(v->loop_length / 2) : 1;
    }
}

static void set_tempo(UBYTE bpm)
{
    ULONG value = timer_clock / bpm;
    mod_state.bpm = bpm;
    if (timer_bit == CIAICRB_TA) {
        CIAB_HW->ciatalo = (UBYTE)value;
        CIAB_HW->ciatahi = (UBYTE)(value >> 8);
    } else {
        CIAB_HW->ciatblo = (UBYTE)value;
        CIAB_HW->ciatbhi = (UBYTE)(value >> 8);
    }
}

static void volume_slide(struct Voice* v)
{
    int volume = v->volume + (v->param >> 4) - (v->param & 15);
    v->volume = volume < 0 ? 0 : volume > 64 ? 64 : volume;
}

static void slide(struct Voice* v, int by)
{
    int period = v->period + by;
    v->period = period < 113 ? 113 : period > 856 ? 856 : period;
}

static void tone_portamento(struct Voice* v)
{
    if (!v->target) return;
    if (v->period < v->target) {
        v->period += v->porta_speed;
        if (v->period >= v->target) { v->period = v->target; v->target = 0; }
    } else {
        v->period -= v->porta_speed;
        if (v->period <= v->target) { v->period = v->target; v->target = 0; }
    }
}

static int wave(UBYTE position, UBYTE depth, int shift)
{
    int value = (sine[position & 31] * depth) >> shift;
    return (position & 32) ? -value : value;
}

/* The note number of a period (the nearest table entry at or above its pitch). */
static int note_of(UWORD period)
{
    int i;
    for (i = 0; i < 35; ++i) if (period >= periods[i]) break;
    return i;
}

static void row_start(void)
{
    UBYTE mask = 0;
    ULONG offsets[4] = { 0, 0, 0, 0 };
    int c;

    mod_state.order = (UBYTE)next_order;
    mod_state.row = (UBYTE)next_row;
    mod_state.pattern = module[952 + mod_state.order];

    for (c = 0; c < 4; ++c) {
        struct Voice* v = &voices[c];
        const UBYTE* cell = mod_cell(mod_state.pattern, mod_state.row, c);
        int sample = (cell[0] & 0xF0) | (cell[2] >> 4);
        UWORD period = (UWORD)(((cell[0] & 15) << 8) | cell[1]);
        v->effect = cell[2] & 15;
        v->param = cell[3];
        v->note_period = period;

        if (sample) use_sample(v, sample);
        if (period && v->start) {
            if ((v->effect == 3 || v->effect == 5)) {
                v->target = tuned(period, v->finetune);
            } else {
                v->period = tuned(period, v->finetune);
                v->vibrato_pos = v->tremolo_pos = 0;
                if (!(v->effect == 14 && (v->param >> 4) == 13 && (v->param & 15))) mask |= 1 << c;
            }
        }

        switch (v->effect) {
        case 3: if (v->param) v->porta_speed = v->param; break;
        case 4: if (v->param & 0xF0) v->vibrato = (v->vibrato & 15) | (v->param & 0xF0);
                if (v->param & 15) v->vibrato = (v->vibrato & 0xF0) | (v->param & 15);
                break;
        case 7: if (v->param & 0xF0) v->tremolo = (v->tremolo & 15) | (v->param & 0xF0);
                if (v->param & 15) v->tremolo = (v->tremolo & 0xF0) | (v->param & 15);
                break;
        case 9: if (v->param) v->offset = v->param;
                offsets[c] = (ULONG)v->offset << 8; break;
        case 11: next_order = v->param; next_row = -1; break;
        case 12: v->volume = v->param > 64 ? 64 : v->param; break;
        case 13: next_row = -2 - ((v->param >> 4) * 10 + (v->param & 15)); break;
        case 14:
            switch (v->param >> 4) {
            case 0: CIAA_HW->ciapra = (v->param & 1) ? CIAA_HW->ciapra | 2 : CIAA_HW->ciapra & ~2; break;
            case 1: slide(v, -(v->param & 15)); break;
            case 2: slide(v, v->param & 15); break;
            case 6:
                if (!(v->param & 15)) v->loop_row = mod_state.row;
                else if (!v->loop_count) { v->loop_count = v->param & 15; next_row = -100 - v->loop_row; }
                else if (--v->loop_count) next_row = -100 - v->loop_row;
                break;
            case 10: v->volume = v->volume + (v->param & 15) > 64 ? 64 : v->volume + (v->param & 15); break;
            case 11: v->volume = v->volume < (v->param & 15) ? 0 : v->volume - (v->param & 15); break;
            case 14: if (!pattern_delay) pattern_delay = (v->param & 15) + 1; break;
            }
            break;
        case 15:
            if (v->param >= 32) set_tempo(v->param);
            else if (v->param) mod_state.speed = v->param;
            break;
        }
    }

    start_notes(mask, offsets);
}

/* Works out the row after the current one, honouring jump, break, pattern loop and pattern delay. */
static void advance(void)
{
    int order = mod_state.order, row = mod_state.row;
    if (pattern_delay) {
        if (--pattern_delay) { next_order = order; next_row = row; return; }
    }

    if (next_row <= -100) {                     /* E6x: back to the loop start */
        next_order = order;
        next_row = -100 - next_row;
    } else if (next_row <= -2) {                /* Dxx: next order (or the Bxx order) at a row */
        next_row = -2 - next_row;
        if (next_order == order) next_order = order + 1;
        if (next_row > 63) next_row = 0;
    } else if (next_row == -1) {                /* Bxx */
        next_row = 0;
    } else if (row >= 63) {
        next_order = order + 1;
        next_row = 0;
    } else {
        next_order = order;
        next_row = row + 1;
    }

    if (next_order >= mod_state.length) next_order = 0;
}

static void tick_effects(struct Voice* v, int c)
{
    int period = v->period, volume = v->volume;
    switch (v->effect) {
    case 0:
        if (v->param) {
            int step = tick % 3;
            int up = step == 1 ? v->param >> 4 : step == 2 ? v->param & 15 : 0;
            if (up) {
                int note = note_of(v->period) + up;
                period = tuned(periods[note > 35 ? 35 : note], v->finetune);
            }
        }
        break;
    case 1: if (tick) slide(v, -v->param); period = v->period; break;
    case 2: if (tick) slide(v, v->param); period = v->period; break;
    case 3: if (tick) tone_portamento(v); period = v->period; break;
    case 4: period += wave(v->vibrato_pos, v->vibrato & 15, 7); if (tick) v->vibrato_pos += v->vibrato >> 4; break;
    case 5: if (tick) { tone_portamento(v); volume_slide(v); } period = v->period; volume = v->volume; break;
    case 6:
        if (tick) volume_slide(v);
        period += wave(v->vibrato_pos, v->vibrato & 15, 7);
        if (tick) v->vibrato_pos += v->vibrato >> 4;
        volume = v->volume;
        break;
    case 7: volume += wave(v->tremolo_pos, v->tremolo & 15, 6); if (tick) v->tremolo_pos += v->tremolo >> 4; break;
    case 10: if (tick) volume_slide(v); volume = v->volume; break;
    case 14:
        switch (v->param >> 4) {
        case 9:
        case 13: {
            static const ULONG none[4] = { 0, 0, 0, 0 };
            int every = v->param & 15;
            if (every && v->start && ((v->param >> 4) == 9 ? tick && !(tick % every) : tick == every && v->note_period))
                start_notes(1 << c, none);
            break;
        }
        case 12: if (tick == (v->param & 15)) v->volume = 0; volume = v->volume; break;
        }
        break;
    }

    if (volume < 0) volume = 0;
    if (volume > 64) volume = 64;
    if (mod_state.channel[c].muted) volume = 0;
    if (period) HW->aud[c].ac_per = (UWORD)period;
    HW->aud[c].ac_vol = (UWORD)volume;
    mod_state.channel[c].volume = (UBYTE)volume;
    mod_state.channel[c].period = (UWORD)period;
    mod_state.channel[c].sample = v->sample;
}

static void play_tick(void)
{
    int c;
    if (mod_state.paused) return;
    if (tick == 0) {
        if (pattern_delay == 0) row_start();
    }

    for (c = 0; c < 4; ++c) tick_effects(&voices[c], c);
    mod_state.ticks++;
    if (++tick >= mod_state.speed) {
        tick = 0;
        advance();
    }
}

static void restart(int order)
{
    int c;
    HW->dmacon = 0x000F;
    memset(voices, 0, sizeof(voices));
    for (c = 0; c < 4; ++c) HW->aud[c].ac_vol = 0;
    mod_state.speed = 6;
    tick = 0;
    pattern_delay = 0;
    next_order = order;
    next_row = 0;
}

int mod_start(const unsigned char* source, ULONG size, int ntsc)
{
    ULONG at;
    int i, patterns = 0;
    static UBYTE every_channel[] = { 15 };

    timer_clock = ntsc ? 1789773UL : 1773447UL;
    module_size = size;
    module = AllocMem(size, MEMF_CHIP);
    silence = AllocMem(4, MEMF_CHIP | MEMF_CLEAR);
    if (!module || !silence) { mod_stop(); return 0; }
    CopyMem((APTR)source, module, size);

    for (i = 0; i < 128; ++i) if (module[952 + i] >= patterns) patterns = module[952 + i] + 1;
    at = 1084 + (ULONG)patterns * 1024;
    for (i = 1; i <= 31; ++i) {
        sample_start[i] = (const BYTE*)(module + at);
        at += (ULONG)header_word(i, 22) * 2;
    }
    mod_state.length = module[950];

    audio_port = CreatePort(0, 0);       /* amiga.lib calls: Kickstart 1.3 has no CreateMsgPort */
    audio_request = audio_port ? (struct IOAudio*)CreateExtIO(audio_port, sizeof(struct IOAudio)) : 0;
    if (!audio_request) { mod_stop(); return 0; }
    audio_request->ioa_Request.io_Message.mn_Node.ln_Pri = 90;
    audio_request->ioa_Data = every_channel;
    audio_request->ioa_Length = sizeof(every_channel);
    audio_open = OpenDevice((STRPTR)AUDIONAME, 0, (struct IORequest*)audio_request, 0) == 0;
    if (!audio_open) { mod_stop(); return 0; }

    restart(0);
    filter_before = CIAA_HW->ciapra & 2;
    CIAA_HW->ciapra |= 2;       /* the low-pass ("LED") filter off; E00 in a song turns it on */

    ciab_resource = (struct Library*)OpenResource((STRPTR)CIABNAME);
    timer_interrupt.is_Node.ln_Type = NT_INTERRUPT;
    timer_interrupt.is_Node.ln_Name = (char*)"ClassicStudio mod player";
    timer_interrupt.is_Code = (void (*)())play_tick;
    if (ciab_resource && !AddICRVector(ciab_resource, CIAICRB_TA, &timer_interrupt)) timer_bit = CIAICRB_TA;
    else if (ciab_resource && !AddICRVector(ciab_resource, CIAICRB_TB, &timer_interrupt)) timer_bit = CIAICRB_TB;
    else { mod_stop(); return 0; }

    set_tempo(125);
    if (timer_bit == CIAICRB_TA) CIAB_HW->ciacra = (CIAB_HW->ciacra & 0x80) | 0x11;
    else CIAB_HW->ciacrb = (CIAB_HW->ciacrb & 0x80) | 0x11;
    return 1;
}

void mod_stop(void)
{
    if (timer_bit >= 0) {
        if (timer_bit == CIAICRB_TA) CIAB_HW->ciacra &= 0x80;
        else CIAB_HW->ciacrb &= 0x80;
        RemICRVector(ciab_resource, timer_bit, &timer_interrupt);
        timer_bit = -1;
    }

    if (audio_open) {
        int c;
        HW->dmacon = 0x000F;
        for (c = 0; c < 4; ++c) HW->aud[c].ac_vol = 0;
        if (!filter_before) CIAA_HW->ciapra &= ~2;
        CloseDevice((struct IORequest*)audio_request);
        audio_open = 0;
    }

    if (audio_request) { DeleteExtIO((struct IORequest*)audio_request); audio_request = 0; }
    if (audio_port) { DeletePort(audio_port); audio_port = 0; }
    if (module) { FreeMem(module, module_size); module = 0; }
    if (silence) { FreeMem(silence, 4); silence = 0; }
}

void mod_pause(int paused)
{
    int c;
    Disable();
    mod_state.paused = (UBYTE)paused;
    if (paused) for (c = 0; c < 4; ++c) HW->aud[c].ac_vol = 0;
    Enable();
}

void mod_jump(int order)
{
    Disable();
    if (order >= 0 && order < mod_state.length) restart(order);
    Enable();
}

void mod_mute(int channel, int muted)
{
    mod_state.channel[channel].muted = (UBYTE)muted;
    if (muted) HW->aud[channel].ac_vol = 0;
}
