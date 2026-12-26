/*
 * dospcm.c - digital output: a software mixer for the tracks, streamed to a Sound Blaster (1.x, 2.0, Pro, 16),
 * Windows Sound System codec, Ensoniq AudioPCI (ES1371), Covox (mono and stereo), Disney Sound Source or the PC
 * speaker (pulse width); and the Gravis UltraSound, which mixes the samples itself.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <malloc.h>
#include <i86.h>
#include "dosaudio.h"
#include "song_data.h"

#define BLOCK 256               /* most frames mixed in one go */
#define PIT_HZ 1193182UL

volatile unsigned long irq_count;
unsigned long played_samples, mixed_samples, underruns;
int sb_dsp_major;

int cpu_class_value(void);
#pragma aux cpu_class_value = \
    "pushf"             \
    "pop ax"            \
    "and ax,0FFFh"      \
    "push ax"           \
    "popf"              \
    "pushf"             \
    "pop ax"            \
    "and ax,0F000h"     \
    "cmp ax,0F000h"     \
    "mov ax,0"          \
    "je done"           \
    "mov ax,7000h"      \
    "push ax"           \
    "popf"              \
    "pushf"             \
    "pop ax"            \
    "and ax,7000h"      \
    "mov ax,2"          \
    "je done"           \
    "mov ax,3"          \
    "done:"             \
    value [ax] modify [ax];

int cpu_class(void) { return cpu_class_value(); }

unsigned char sound_late;

/* ---------------------------------------------------------------- timer */
/* In MS-DOS Panels (RETRO_DWM) the timer belongs to the kernel: no card that needs it is offered. */
#ifndef RETRO_DWM
static void (__interrupt __far* old_timer)(void);
static void (*timer_handler)(void);
static unsigned long timer_divisor, timer_elapsed;

static void __interrupt __far timer_irq(void)
{
    if (timer_handler) timer_handler();
    timer_elapsed += timer_divisor;
    if (timer_elapsed >= 65536UL) {
        timer_elapsed -= 65536UL;
        _chain_intr(old_timer);
    }
    outp(0x20, 0x20);
}

static void timer_program(unsigned int divisor)
{
    _disable();
    outp(0x43, 0x36);
    outp(0x40, divisor & 0xFF);
    outp(0x40, divisor >> 8);
    _enable();
}

void timer_start(unsigned long hz, void (*handler)(void))
{
    timer_divisor = PIT_HZ / hz;
    timer_elapsed = 0;
    timer_handler = handler;
    if (!old_timer) {
        old_timer = _dos_getvect(8);
        _dos_setvect(8, timer_irq);
    }
    timer_program((unsigned)timer_divisor);
}

void timer_stop(void)
{
    if (!old_timer) return;
    timer_program(0);
    _dos_setvect(8, old_timer);
    old_timer = 0;
}
#endif

/* ---------------------------------------------------------------- mixer */
typedef struct MixVoice {
    const signed char __far* sample;
    unsigned long pos, step;              /* 16.16 */
    unsigned long end, loop;              /* 16.16; loop = 0 for a one-shot */
    int left, right;                      /* 0..64 */
} MixVoice;

static MixVoice mix[TRACKS];
static int mix_tracks, mix_stereo;
static unsigned int mix_rate, tick_left, tick_remainder;
static int mixbuf[BLOCK * 2];

/* Stereo positions (0..16): lead and bass in the middle, the accompaniment spread. */
static const unsigned char pan_left[TRACKS] = { 14, 14, 16, 7, 12, 7, 16, 11, 7, 14, 7, 16, 14, 12, 14, 14 };
static const unsigned char pan_right[TRACKS] = { 14, 14, 7, 16, 12, 16, 7, 11, 16, 14, 16, 7, 14, 12, 14, 14 };

/* Samples per second the note plays at, times 256. */
static unsigned long sample_rate_of(const VoiceTick* v)
{
    const Instrument __far* ins = instrument_at(v->instrument);
    return (note_frequency(v->pitch) >> 4) * (ins->samples_per_cycle >> 4);
}

static void mix_update(void)
{
    int c;
    for (c = 0; c < mix_tracks; ++c) {
        const VoiceTick* v = &voice_tick[c];
        const Instrument __far* ins = instrument_at(v->instrument);
        MixVoice* m = &mix[c];
        unsigned long rate = sample_rate_of(v);
        int level;
        if (v->trigger) {
            m->sample = ins->sample;
            m->pos = 0;
            if (ins->loop_length) {
                m->end = (unsigned long)(ins->loop_start + ins->loop_length) << 16;
                m->loop = (unsigned long)ins->loop_length << 16;
            } else {
                m->end = (unsigned long)ins->length << 16;
                m->loop = 0;
            }
        }
        m->step = ((rate / mix_rate) << 8) + (((rate % mix_rate) << 8) / mix_rate);
        /* A recorded drum carries its own envelope; a looped wave takes the player's. */
        level = ins->loop_length ? v->level : v->volume;
        if (mix_stereo) {
            m->left = (level * pan_left[c]) >> 4;
            m->right = (level * pan_right[c]) >> 4;
        } else {
            m->left = m->right = level;
        }
    }
}

static void mix_voices(int* out, unsigned int frames)
{
    int c;
    memset(out, 0, frames * (mix_stereo ? 4 : 2));
    for (c = 0; c < mix_tracks; ++c) {
        MixVoice* m = &mix[c];
        const signed char __far* sample = m->sample;
        unsigned long pos = m->pos, step = m->step, end = m->end, loop = m->loop;
        int left = m->left, right = m->right, *to = out;
        unsigned int n;
        if (!sample || (!left && !right)) continue;
        for (n = frames; n; --n) {
            int s;
            if (pos >= end) {
                if (!loop) { m->sample = 0; break; }
                do pos -= loop; while (pos >= end);
            }
            s = sample[(unsigned int)(pos >> 16)];
            *to++ += (s * left) >> 2;
            if (mix_stereo) *to++ += (s * right) >> 2;
            pos += step;
        }
        m->pos = pos;
    }
}

/* Mixes up to BLOCK frames into mixbuf, running the sequencer at every tick boundary. Returns the frames mixed. */
static unsigned int mix_render(unsigned int frames)
{
    if (frames > BLOCK) frames = BLOCK;
    if (!tick_left) {
        seq_tick();
        mix_update();
        seq_published(mixed_samples + 1);
        tick_remainder += mix_rate;
        tick_left = tick_remainder / SONG_HZ;
        tick_remainder %= SONG_HZ;
    }
    if (frames > tick_left) frames = tick_left;
    mix_voices(mixbuf, frames);
    tick_left -= frames;
    mixed_samples += frames;
    return frames;
}

static void mix_start(unsigned int rate, int stereo, int tracks)
{
    int most = cpu_class() >= 3 ? TRACKS : cpu_class() == 2 ? 8 : 4;
    memset(mix, 0, sizeof(mix));
    mix_rate = rate;
    mix_stereo = stereo;
    mix_tracks = tracks < SONG_TRACKS ? tracks : SONG_TRACKS;
    if (mix_tracks > most) mix_tracks = most;
    tick_left = tick_remainder = 0;
    mixed_samples = played_samples = underruns = 0;
}

static unsigned int default_rate(unsigned int fast)
{
    if (options.rate >= 4000 && options.rate <= 45454u) return options.rate;
    return cpu_class() >= 3 ? fast : cpu_class() == 2 ? 11025 : 8000;
}

/* ---------------------------------------------------------------- ISA DMA ring */
static unsigned char __far* ring;
static void __far* ring_memory;
static unsigned long ring_address;
static unsigned int ring_size, ring_write, ring_last, ring_queued;
static int ring_channel, ring_bits, ring_stereo, frame_bytes = 1;

static const unsigned char dma_page[8] = { 0x87, 0x83, 0x81, 0x82, 0, 0x8B, 0x89, 0x8A };

/* Where the DMA controller sees a far block, on a paragraph. */
static unsigned long physical(const void __far* block)
{
    return ((((unsigned long)FP_SEG(block) << 4) + FP_OFF(block)) + 15) & ~15UL;
}

static int crosses(unsigned long address, unsigned int size) { return (address >> 16) != ((address + size - 1) >> 16); }

#ifdef RETRO_DWM
/* In Panels the far heap holds DOS's memory, and memory is tight: a ring of the right size that does not cross a
 * 64 KB page is looked for first, twice the size taken only when two tries did. */
static void __far* ring_block(unsigned int size)
{
    void __far* first = _fmalloc(size + 16);
    void __far* second;
    if (!first || !crosses(physical(first), size)) return first;
    second = _fmalloc(size + 16);
    _ffree(first);
    if (!second || !crosses(physical(second), size)) return second;
    _ffree(second);
    return size < 0x7FF0u ? _fmalloc(size * 2 + 16) : 0;
}
#define ring_release(block) _ffree(block)
#else
#define ring_block(size) ((void __far*)halloc((unsigned long)(size) * 2 + 16, 1))
#define ring_release(block) hfree((void __huge*)(block))
#endif

static int ring_alloc(unsigned int size, int bits, int stereo)
{
    unsigned long address;
    void __far* raw = ring_block(size);
    if (!raw) return 0;
    ring_memory = raw;
    address = physical(raw);
    if (crosses(address, size)) address = ((address >> 16) + 1) << 16;
    ring = (unsigned char __far*)MK_FP((unsigned)(address >> 4), 0);
    ring_address = address;
    ring_size = size;
    ring_bits = bits;
    ring_stereo = stereo;
    frame_bytes = (bits / 8) * (stereo ? 2 : 1);
    _fmemset(ring, bits == 8 ? 0x80 : 0, size);
    ring_write = ring_last = ring_queued = 0;
    return 1;
}

static void ring_free(void)
{
    if (ring_memory) ring_release(ring_memory);
    ring_memory = 0;
}

static void dma_start(int channel)
{
    ring_channel = channel;
    if (channel < 4) {
        unsigned int count = ring_size - 1;
        outp(0x0A, 4 | channel);
        outp(0x0C, 0);
        outp(0x0B, 0x58 | channel);                 /* single, auto-initialize, memory to card */
        outp(channel * 2, (int)ring_address & 0xFF);
        outp(channel * 2, (int)(ring_address >> 8) & 0xFF);
        outp(dma_page[channel], (int)(ring_address >> 16));
        outp(channel * 2 + 1, count & 0xFF);
        outp(channel * 2 + 1, count >> 8);
        outp(0x0A, channel);
    } else {
        unsigned int count = ring_size / 2 - 1, address = (unsigned)(ring_address >> 1);
        int port = 0xC0 + (channel - 4) * 4;
        outp(0xD4, 4 | (channel - 4));
        outp(0xD8, 0);
        outp(0xD6, 0x58 | (channel - 4));
        outp(port, address & 0xFF);
        outp(port, address >> 8);
        outp(dma_page[channel], (int)(ring_address >> 16) & 0xFE);
        outp(port + 2, count & 0xFF);
        outp(port + 2, count >> 8);
        outp(0xD4, channel - 4);
    }
}

static void dma_stop(void)
{
    if (ring_channel < 4) outp(0x0A, 4 | ring_channel);
    else outp(0xD4, 4 | (ring_channel - 4));
}

/* The byte of the ring the card reads now. */
static unsigned int dma_position(void)
{
    unsigned int left, again, port;
    int tries = 4;
    if (ring_channel < 4) { port = ring_channel * 2 + 1; }
    else port = 0xC0 + (ring_channel - 4) * 4 + 2;
    _disable();
    outp(ring_channel < 4 ? 0x0C : 0xD8, 0);
    do {
        left = inp(port); left |= inp(port) << 8;
        again = inp(port); again |= inp(port) << 8;
    } while (left - again > 64 && --tries);
    _enable();
    left = again + 1;                               /* 0 when the count wrapped */
    if (ring_channel >= 4) left <<= 1;
    return left > ring_size ? 0 : (ring_size - left) % ring_size;
}

/* The mix as an unsigned 8-bit sample, three times louder, clipped. */
static unsigned char sample8(int mixed)
{
    int s = (mixed >> 7) + (mixed >> 8);
    if (s > 127) s = 127;
    if (s < -128) s = -128;
    return (unsigned char)(s + 128);
}

/* Turns mixed frames into the ring's sample format at offset "at" (which may wrap). */
static void ring_store(const int* from, unsigned int frames, unsigned int at)
{
    unsigned int n = frames * (ring_stereo ? 2 : 1);
    if (ring_bits == 16) {
        while (n--) {
            long s = (long)*from++ * 3;
            if (s > 32767L) s = 32767L;
            if (s < -32768L) s = -32768L;
            *(int __far*)(ring + at) = (int)s;
            at += 2;
            if (at >= ring_size) at = 0;
        }
    } else {
        while (n--) {
            ring[at] = sample8(*from++);
            if (++at >= ring_size) at = 0;
        }
    }
}

/* Keeps the ring full behind the card's read position. */
static void ring_fill(unsigned int now)
{
    unsigned int used = now >= ring_last ? now - ring_last : ring_size - ring_last + now;
    unsigned int target = ring_size - 64;
    unsigned int most = ring_size / 4;       /* bounded: drawing calls this often and must not wait for a whole ring */
    ring_last = now;
    sound_late = used > ring_size / 4;
    played_samples += used / frame_bytes;
    if (used > ring_queued) {
        if (mixed_samples) ++underruns;
        ring_queued = 0;
        ring_write = now - now % frame_bytes;
    } else {
        ring_queued -= used;
    }
    while (ring_queued + 128 <= target && most >= 128) {
        unsigned int room = target - ring_queued;
        unsigned int frames = mix_render((room < most ? room : most) / frame_bytes);
        if (!frames) break;
        most -= (unsigned)frames * frame_bytes;
        ring_store(mixbuf, frames, ring_write);
        ring_write = (unsigned)(((unsigned long)ring_write + (unsigned long)frames * frame_bytes) % ring_size);
        ring_queued += frames * frame_bytes;
    }
}

static void dma_pump(void) { ring_fill(dma_position()); }

/* ---------------------------------------------------------------- interrupts */
static void (__interrupt __far* old_card_irq)(void);
static int hooked_irq = -1;
static void (*irq_action)(void);

static void __interrupt __far card_irq(void)
{
    ++irq_count;
    if (irq_action) irq_action();
    if (hooked_irq >= 8) outp(0xA0, 0x20);
    outp(0x20, 0x20);
}

static int irq_vector(int irq) { return irq < 8 ? 8 + irq : 0x70 + irq - 8; }
static unsigned char old_mask;

static void irq_hook(int irq, void (*action)(void))
{
    int port = irq < 8 ? 0x21 : 0xA1;
    hooked_irq = irq;
    irq_action = action;
    old_card_irq = _dos_getvect(irq_vector(irq));
    _dos_setvect(irq_vector(irq), card_irq);
    old_mask = (unsigned char)inp(port);
    outp(port, old_mask & ~(1 << (irq & 7)));
}

static void irq_unhook(void)
{
    int port;
    if (hooked_irq < 0) return;
    port = hooked_irq < 8 ? 0x21 : 0xA1;
    outp(port, (inp(port) & ~(1 << (hooked_irq & 7))) | (old_mask & (1 << (hooked_irq & 7))));
    _dos_setvect(irq_vector(hooked_irq), old_card_irq);
    hooked_irq = -1;
}

/* ---------------------------------------------------------------- Sound Blaster */
static unsigned int sb_base;
static int sb_irq = 7, sb_dma = 1, sb_high = -1, sb_model, sb_version;   /* model: the wanted class 1,2,3,4 (0 = any) */
static unsigned int sb_block;

static unsigned int env_number(const char* text, char key, int base, unsigned int otherwise)
{
    for (; text && *text; ++text) {
        if ((*text | 32) == key) return (unsigned)strtoul(text + 1, 0, base);
        while (*text && *text != ' ') ++text;
        if (!*text) break;
    }
    return otherwise;
}

static int dsp_write(unsigned char value)
{
    unsigned int wait;
    for (wait = 0; wait < 60000u; ++wait) {
        if (!(inp(sb_base + 0xC) & 0x80)) { outp(sb_base + 0xC, value); return 1; }
    }
    return 0;
}

static int dsp_read(void)
{
    unsigned int wait;
    for (wait = 0; wait < 60000u; ++wait) {
        if (inp(sb_base + 0xE) & 0x80) return inp(sb_base + 0xA);
    }
    return -1;
}

static int dsp_reset(unsigned int base)
{
    unsigned int i;
    sb_base = base;
    outp(base + 6, 1);
    for (i = 0; i < 20; ++i) inp(base + 6);
    outp(base + 6, 0);
    for (i = 0; i < 1000; ++i) {
        if ((inp(base + 0xE) & 0x80) && inp(base + 0xA) == 0xAA) return 1;
    }
    return 0;
}

static void sb_mixer(unsigned char reg, unsigned char value) { outp(sb_base + 4, reg); outp(sb_base + 5, value); }

static void sb_ack(void) { inp(sb_base + (ring_bits == 16 ? 0xF : 0xE)); }

static void sb_single_cycle(void)
{
    inp(sb_base + 0xE);
    dsp_write(0x14);
    dsp_write((unsigned char)(sb_block - 1));
    dsp_write((unsigned char)((sb_block - 1) >> 8));
}

/* Without BLASTER the DSP is asked to raise its interrupt, and the line that fires is taken. */
static int sb_find_irq(void)
{
    static const int candidates[4] = { 7, 5, 2, 3 };
    int i;
    for (i = 0; i < 4; ++i) {
        unsigned long before = irq_count;
        unsigned int wait;
        irq_hook(candidates[i], 0);
        dsp_write(0xF2);
        for (wait = 0; wait < 20000u && irq_count == before; ++wait) inp(0x61);
        inp(sb_base + 0xE);
        irq_unhook();
        if (irq_count != before) return candidates[i];
    }
    return 7;
}

static int sb_start(void)
{
    const char* blaster = getenv("BLASTER");
    unsigned int rate, base;
    int major, stereo = 0, bits = 8, i;
    unsigned char constant = 0;
    base = options.port ? options.port : env_number(blaster, 'a', 16, 0);
    if (base) { if (!dsp_reset(base)) return 0; }
    else {
        for (i = 0; i < 4 && !dsp_reset(0x220 + i * 0x20); ++i) { }
        if (i == 4) return 0;
    }
    dsp_write(0xE1);
    major = dsp_read();
    sb_version = (major << 8) | dsp_read();
    if (major < 1) return 0;
    sb_dsp_major = major;
    if (sb_model && major > sb_model) major = sb_model;           /* /C:sb2.0 on an SB16: the older way */
    sb_irq = options.irq >= 0 ? options.irq : (int)env_number(blaster, 'i', 10, 0);
    sb_dma = options.dma >= 0 ? options.dma : (int)env_number(blaster, 'd', 10, 1);
    sb_high = (int)env_number(blaster, 'h', 10, 0xFFFF);
    if (!sb_irq) sb_irq = sb_find_irq();
    if (sb_irq == 2) sb_irq = 9;
    irq_count = 0;

    rate = default_rate(22050);
    if (major >= 4) {
        stereo = cpu_class() >= 3;
        bits = sb_high >= 5 && sb_high <= 7 && cpu_class() >= 2 ? 16 : 8;
    } else if (major == 3) {
        stereo = cpu_class() >= 3 && rate <= 22050;
    } else if (rate > 22050) {
        rate = 22050;
    }
    if (major < 4) {
        /* The time constant only gives some rates: mix at the one the card will really play, or the pitch is off. */
        unsigned long byte_rate = (unsigned long)rate * (stereo ? 2 : 1);
        constant = (unsigned char)(256 - (1000000UL + byte_rate / 2) / byte_rate);
        rate = (unsigned)(1000000UL / (256 - constant) / (stereo ? 2 : 1));
    }
    if (!ring_alloc(bits == 16 ? 16384u : 8192u, bits, stereo)) return 0;
    mix_start(rate, stereo, TRACKS);
    sb_block = ring_size / 4;
    irq_hook(sb_irq, major >= 2 ? sb_ack : sb_single_cycle);
    ring_fill(0);
    dma_start(bits == 16 ? sb_high : sb_dma);
    dsp_write(0xD1);

    if (major >= 4) {
        unsigned int count = ring_size / 2 / (bits / 8) - 1;       /* samples (not frames) in half the ring, minus one */
        sb_mixer(0x30, 0xF0); sb_mixer(0x31, 0xF0); sb_mixer(0x32, 0xF0); sb_mixer(0x33, 0xF0);
        dsp_write(0x41);
        dsp_write((unsigned char)(rate >> 8));
        dsp_write((unsigned char)rate);
        dsp_write(bits == 16 ? 0xB6 : 0xC6);
        dsp_write((unsigned char)((stereo ? 0x20 : 0) | (bits == 16 ? 0x10 : 0)));
        dsp_write((unsigned char)count);
        dsp_write((unsigned char)(count >> 8));
    } else {
        if (major == 3) {
            sb_mixer(0x22, 0xEE); sb_mixer(0x04, 0xEE);
            sb_mixer(0x0E, stereo ? 0x22 : 0x20);                  /* stereo, output filter off */
        }
        dsp_write(0x40);
        dsp_write(constant);
        if (major >= 2) {
            dsp_write(0x48);
            dsp_write((unsigned char)(sb_block - 1));
            dsp_write((unsigned char)((sb_block - 1) >> 8));
            dsp_write((unsigned char)(stereo || rate > 22222u ? 0x90 : 0x1C));   /* high speed above 22 kHz */
        } else {
            sb_single_cycle();
        }
    }
    sprintf(driver_info, "DSP %d.%02d A%03X I%d D%d %uHZ %d-BIT %s", sb_version >> 8, sb_version & 0xFF, sb_base, sb_irq,
            ring_channel, rate, bits, stereo ? "STEREO" : "MONO");
    return 1;
}

static void sb_stop(void)
{
    if (ring_bits == 16) dsp_write(0xD9); else dsp_write(0xDA);
    dsp_reset(sb_base);                      /* also leaves high speed mode */
    dsp_write(0xD3);
    if (sb_version >= 0x300 && sb_version < 0x400) sb_mixer(0x0E, 0);
    dma_stop();
    irq_unhook();
    ring_free();
}

static int sb1_start(void) { sb_model = 1; return sb_start(); }
static int sb2_start(void) { sb_model = 2; return sb_start(); }
static int sbpro_start(void) { sb_model = 3; return sb_start(); }
static int sb16_start(void) { sb_model = 0; return sb_start(); }

/* ---------------------------------------------------------------- Windows Sound System (AD1848 codec) */
static unsigned int wss_base = 0x530;

static void codec_write(unsigned char index, unsigned char value)
{
    unsigned int wait;
    for (wait = 0; wait < 60000u && (inp(wss_base + 4) & 0x80); ++wait) { }
    outp(wss_base + 4, index);
    outp(wss_base + 5, value);
}

static int wss_start(void)
{
    static const unsigned char irq_code[12] = { 0, 0, 0, 0, 0, 0, 0, 0x08, 0, 0x10, 0x18, 0x20 };
    int irq = options.irq >= 0 ? options.irq : 7, dma = options.dma >= 0 ? options.dma : 1;
    unsigned int rate = cpu_class() >= 3 ? 22050 : 11025, wait, count;
    int stereo = cpu_class() >= 3;
    wss_base = options.port ? options.port : 0x530;
    if ((inp(wss_base + 3) & 0x3F) != 0x04) return 0;
    if (irq > 11 || dma > 3) return 0;
    if (!ring_alloc(16384u, 16, stereo)) return 0;
    mix_start(rate, stereo, TRACKS);
    outp(wss_base, irq_code[irq] | (dma == 0 ? 1 : dma == 1 ? 2 : 3));
    /* 16.9344 MHz crystal: /768 = 22050 Hz, /1536 = 11025 Hz. 16-bit linear. */
    codec_write(0x48, (unsigned char)(0x40 | (stereo ? 0x10 : 0) | (rate == 22050 ? 0x07 : 0x03)));
    codec_write(0x49, 0x04);
    codec_write(0x00, 0);
    for (wait = 0; wait < 60000u && (inp(wss_base + 4) & 0x80); ++wait) { }
    codec_write(6, 0);
    codec_write(7, 0);
    count = ring_size / frame_bytes - 1;
    codec_write(15, (unsigned char)count);
    codec_write(14, (unsigned char)(count >> 8));
    ring_fill(0);
    dma_start(dma);
    codec_write(9, 0x05);                    /* playback on, one DMA channel */
    sprintf(driver_info, "AD1848 AT %03X D%d %uHZ 16-BIT %s", wss_base, dma, rate, stereo ? "STEREO" : "MONO");
    return 1;
}

static void wss_stop(void)
{
    codec_write(9, 0x04);
    dma_stop();
    ring_free();
}

/* ---------------------------------------------------------------- Ensoniq AudioPCI (ES1371, Sound Blaster PCI 128) */
static unsigned int es_base;

static void es_out32(unsigned int port, unsigned int low, unsigned int high);
#pragma aux es_out32 = ".386" "mov ax,cx" "shl eax,16" "mov ax,bx" "out dx,eax" parm [dx] [bx] [cx] modify [ax];
static unsigned int es_in_high(unsigned int port);
#pragma aux es_in_high = ".386" "in eax,dx" "shr eax,16" parm [dx] value [ax];

static void es_long(unsigned int offset, unsigned long value) { es_out32(es_base + offset, (unsigned)value, (unsigned)(value >> 16)); }

/* Sample rate converter RAM: address in bits 31..25, write enable in bit 24. */
static void es_src(unsigned int address, unsigned int value)
{
    unsigned int wait;
    for (wait = 0; wait < 2000; ++wait) inp(0x61);
    es_out32(es_base + 0x10, value, (address << 9) | 0x100);
}

static int es_find(void)
{
    static const unsigned short devices[3] = { 0x1371, 0x5880, 0x1371 };
    static const unsigned short vendors[3] = { 0x1274, 0x1274, 0x1102 };
    union REGS r;
    int i;
    for (i = 0; i < 3; ++i) {
        unsigned int where;
        memset(&r, 0, sizeof(r));
        r.w.ax = 0xB102; r.w.cx = devices[i]; r.w.dx = vendors[i]; r.w.si = 0;
        int86(0x1A, &r, &r);
        if (r.w.cflag || r.h.ah) continue;
        where = r.w.bx;
        r.w.ax = 0xB109; r.w.bx = where; r.w.di = 0x10; int86(0x1A, &r, &r);     /* base address register */
        es_base = r.w.cx & 0xFFC0;
        r.w.ax = 0xB109; r.w.bx = where; r.w.di = 0x04; int86(0x1A, &r, &r);     /* command: I/O and bus master */
        r.w.cx |= 5;
        r.w.ax = 0xB10C; r.w.bx = where; r.w.di = 0x04; int86(0x1A, &r, &r);
        return es_base != 0;
    }
    return 0;
}

static unsigned int es_position(void)
{
    es_long(0x0C, 0x0C);
    return (unsigned)(((unsigned long)es_in_high(es_base + 0x3C) * 4) % ring_size);
}

static void es_pump(void) { ring_fill(es_position()); }

static int es_start(void)
{
    unsigned int rate = 22050, i;
    unsigned long step;
    if (cpu_class() < 3 || !es_find()) return 0;
    if (options.rate >= 4000 && options.rate <= 45454u) rate = options.rate;
    if (!ring_alloc(16384u, 16, 1)) return 0;
    mix_start(rate, 1, TRACKS);
    ring_fill(0);
    es_long(0x00, 0);
    es_long(0x10, 0x00400000UL);             /* sample rate converter off while its RAM is written */
    for (i = 0; i < 128; ++i) es_src(i, 0);
    step = ((unsigned long)rate << 15) / 48000UL;
    es_src(0x75, (unsigned)((step >> 15) << 10));
    es_src(0x76, 0);
    es_src(0x77, (unsigned)(step & 0x7FFF));
    es_src(0x7E, 0x1000);
    es_src(0x7F, 0x1000);
    es_long(0x10, 0);
    es_long(0x14, 0x00020000UL);             /* AC97 codec: master volume and PCM volume at full */
    es_long(0x14, 0x00180808UL);
    es_long(0x0C, 0x0C);
    es_long(0x38, ring_address);
    es_long(0x3C, ring_size / 4 - 1);
    es_long(0x28, ring_size / 4 - 1);
    es_long(0x20, 0x0C);                     /* DAC2: 16-bit stereo */
    es_long(0x00, 0x20);                     /* DAC2 on */
    sprintf(driver_info, "ES1371 AT %04X %uHZ 16-BIT STEREO", es_base, rate);
    return 1;
}

static void es_stop(void)
{
    es_long(0x00, 0);
    ring_free();
}

/* ---------------------------------------------------------------- timer driven: Covox, Disney, PC speaker */
#ifndef RETRO_DWM
#define FIFO 4096u
static unsigned char fifo[FIFO];
static volatile unsigned int fifo_in, fifo_out;
static unsigned int lpt_base = 0x378;
static unsigned int speaker_levels;

static void covox_irq(void)
{
    if (fifo_out != fifo_in) { outp(lpt_base, fifo[fifo_out]); fifo_out = (fifo_out + 1) & (FIFO - 1); ++played_samples; }
}

/* Stereo-on-1: the strobe line selects the channel. */
static void covox_stereo_irq(void)
{
    if (fifo_out != fifo_in) {
        outp(lpt_base + 2, 0); outp(lpt_base, fifo[fifo_out]); fifo_out = (fifo_out + 1) & (FIFO - 1);
        outp(lpt_base + 2, 1); outp(lpt_base, fifo[fifo_out]); fifo_out = (fifo_out + 1) & (FIFO - 1);
        ++played_samples;
    }
}

/* The Sound Source takes bytes into a 16 byte FIFO (clocked in by the select line) and plays them at 7 kHz. */
static void disney_irq(void)
{
    int n;
    for (n = 0; n < 16 && fifo_out != fifo_in && !(inp(lpt_base + 1) & 0x40); ++n) {
        outp(lpt_base, fifo[fifo_out]);
        outp(lpt_base + 2, 0x0C);
        outp(lpt_base + 2, 0x04);
        fifo_out = (fifo_out + 1) & (FIFO - 1);
        ++played_samples;
    }
}

static void speaker_irq(void)
{
    if (fifo_out != fifo_in) { outp(0x42, fifo[fifo_out]); fifo_out = (fifo_out + 1) & (FIFO - 1); ++played_samples; }
}

static int timed_stereo, timed_speaker;

static void timed_pump(void)
{
    unsigned int want = mix_rate / 8, width = timed_stereo ? 2 : 1;          /* an eighth of a second ahead */
    int blocks = 8;                               /* bounded: a slow machine must still get back to the keys */
    if (want * width > FIFO - 512) want = (FIFO - 512) / width;
    sound_late = ((fifo_in - fifo_out) & (FIFO - 1)) / width < want / 2;
    while (blocks--) {
        unsigned int queued = (fifo_in - fifo_out) & (FIFO - 1), frames, i, at = fifo_in;
        const int* from = mixbuf;
        if (queued / width + 32 > want) break;
        if (!queued && mixed_samples > 1) ++underruns;
        frames = mix_render(want - queued / width);
        if (!frames) break;
        for (i = 0; i < frames * width; ++i) {
            int s = sample8(*from++);
            if (timed_speaker) s = 1 + (int)(((unsigned long)s * speaker_levels) >> 8);
            fifo[at] = (unsigned char)s;
            at = (at + 1) & (FIFO - 1);
        }
        fifo_in = at;
    }
}

static int lpt_find(void)
{
    unsigned int __far* bios = (unsigned int __far*)MK_FP(0x40, 8);
    lpt_base = options.port ? options.port : bios[0];
    return lpt_base != 0;
}

static int timed_start(unsigned int rate, int stereo, void (*handler)(void), unsigned long interrupt_rate)
{
    timed_stereo = stereo;
    fifo_in = fifo_out = 0;
    /* The timer divides 1193182 Hz: mix at the rate its interrupts really have. */
    if (interrupt_rate == rate) rate = (unsigned)(PIT_HZ / (PIT_HZ / rate));
    mix_start(rate, stereo, TRACKS);
    timed_pump();
    timer_start(interrupt_rate, handler);
    return 1;
}

static unsigned int lpt_rate(void)
{
    if (options.rate >= 4000 && options.rate <= 32000u) return options.rate;
    return cpu_class() >= 3 ? 18000 : cpu_class() == 2 ? 11025 : 7000;
}

static int covox_start(void)
{
    unsigned int rate = lpt_rate();
    if (!lpt_find()) return 0;
    timed_speaker = 0;
    sprintf(driver_info, "COVOX AT %03X %uHZ 8-BIT MONO", lpt_base, rate);
    return timed_start(rate, 0, covox_irq, rate);
}

static int covox_stereo_start(void)
{
    unsigned int rate = lpt_rate();
    if (!lpt_find()) return 0;
    timed_speaker = 0;
    sprintf(driver_info, "STEREO LPT DAC AT %03X %uHZ 8-BIT", lpt_base, rate);
    return timed_start(rate, 1, covox_stereo_irq, rate);
}

static int disney_start(void)
{
    if (!lpt_find()) return 0;
    timed_speaker = 0;
    outp(lpt_base + 2, 0x04);                 /* power */
    sprintf(driver_info, "DISNEY SOUND SOURCE AT %03X 7000HZ", lpt_base);
    return timed_start(7000, 0, disney_irq, 600);
}

static void timed_stop(void) { timer_stop(); }

static int pwm_start(void)
{
    unsigned int rate = options.rate >= 8000 && options.rate <= 22050 ? options.rate : 16000;
    if (cpu_class() < 2) return 0;            /* an 8088 cannot take 16000 interrupts a second and mix */
    if (cpu_class() == 2 && !options.rate) rate = 11025;
    timed_speaker = 1;
    speaker_levels = (unsigned)(PIT_HZ / rate) - 1;
    if (speaker_levels > 255) speaker_levels = 255;
    outp(0x43, 0x90);                         /* channel 2: low byte, one-shot per write: a pulse per sample */
    outp(0x42, 1);
    outp(0x61, inp(0x61) | 3);
    sprintf(driver_info, "PC SPEAKER DIGITAL %uHZ", rate);
    return timed_start(rate, 0, speaker_irq, rate);
}

static void pwm_stop(void)
{
    timer_stop();
    outp(0x61, inp(0x61) & 0xFC);
    outp(0x43, 0xB6);
}
#endif

/* ---------------------------------------------------------------- Gravis UltraSound */
#define GUS_VOICES 14            /* the fewest the chip runs: 44100 Hz output */

static unsigned int gus_base;
static unsigned long gus_start_at[SONG_MAX_INSTRUMENTS];
static unsigned char gus_playing[TRACKS];

static void gus_delay(void) { int i; for (i = 0; i < 7; ++i) inp(gus_base + 0x107); }
static void gus_select(unsigned char reg) { outp(gus_base + 0x103, reg); }
static void gus_byte(unsigned char reg, unsigned char value) { gus_select(reg); outp(gus_base + 0x105, value); }
static void gus_word(unsigned char reg, unsigned int value) { gus_select(reg); outpw(gus_base + 0x104, value); }

static void gus_poke(unsigned long address, unsigned char value)
{
    gus_word(0x43, (unsigned)address);
    gus_byte(0x44, (unsigned char)(address >> 16));
    outp(gus_base + 0x107, value);
}

static unsigned char gus_peek(unsigned long address)
{
    gus_word(0x43, (unsigned)address);
    gus_byte(0x44, (unsigned char)(address >> 16));
    return (unsigned char)inp(gus_base + 0x107);
}

static void gus_address(unsigned char reg, unsigned long address)
{
    gus_word(reg, (unsigned)(address >> 7) & 0x1FFF);
    gus_word((unsigned char)(reg + 1), (unsigned)address << 9);
}

/* 0..64 to the chip's logarithmic volume (4-bit exponent, 8-bit mantissa). */
static unsigned int gus_volume(int level)
{
    int exponent = 0, l = level;
    if (level <= 0) return 0;
    while (l > 1) { l >>= 1; ++exponent; }
    return ((unsigned)(8 + exponent) << 8) | (((unsigned)level << (8 - exponent)) & 0xFF);
}

static void gus_ramp(int voice, unsigned int target)
{
    unsigned int now;
    outp(gus_base + 0x102, voice);
    gus_byte(0x0D, 3);                                  /* stop the previous ramp */
    gus_select(0x89);
    now = inpw(gus_base + 0x104) >> 4;
    if ((now >> 4) == (target >> 4)) { gus_word(0x09, target << 4); return; }
    gus_byte(0x06, 0x3F);
    gus_byte(0x07, (unsigned char)((now < target ? now : target) >> 4));
    gus_byte(0x08, (unsigned char)((now < target ? target : now) >> 4));
    gus_byte(0x0D, (unsigned char)(now < target ? 0 : 0x40));
}

static int gus_start(void)
{
    const char* env = getenv("ULTRASND");
    unsigned long at = 32;
    unsigned int i, n;
    int voice;
    gus_base = options.port ? options.port : env ? (unsigned)strtoul(env, 0, 16) : 0;
    for (i = 0; i < 5; ++i) {
        if (!gus_base) gus_base = 0x220 + i * 0x10;
        gus_byte(0x4C, 0);
        for (n = 0; n < 50; ++n) gus_delay();
        gus_byte(0x4C, 1);
        for (n = 0; n < 50; ++n) gus_delay();
        gus_poke(0, 0x55);
        gus_poke(1, 0xAA);
        if (gus_peek(0) == 0x55 && gus_peek(1) == 0xAA) break;
        if (options.port || env) return 0;
        gus_base = 0;
    }
    if (i == 5) return 0;
    for (i = 0; i < song.instruments; ++i) {
        const Instrument __far* ins = &song_instruments[i];
        unsigned int length = ins->loop_length ? ins->loop_start + ins->loop_length : ins->length;
        gus_start_at[i] = at;
        for (n = 0; n < length; ++n) gus_poke(at + n, (unsigned char)ins->sample[n]);
        gus_poke(at + length, ins->loop_length ? (unsigned char)ins->sample[ins->loop_start] : 0);
        at = (at + length + 32) & ~31UL;
    }
    gus_byte(0x0E, (GUS_VOICES - 1) | 0xC0);
    for (voice = 0; voice < 32; ++voice) {
        outp(gus_base + 0x102, voice);
        gus_byte(0x00, 3);
        gus_byte(0x0D, 3);
        gus_delay();
        gus_word(0x09, 0);
        gus_byte(0x0C, voice < TRACKS ? (unsigned char)(8 + (pan_right[voice] - pan_left[voice]) * 7 / 16) : 8);
    }
    gus_byte(0x4C, 7);                                  /* run, DAC on, interrupts enabled */
    outp(gus_base, 0x09);                               /* line out on */
    memset(gus_playing, 0, sizeof(gus_playing));
    sprintf(driver_info, "GRAVIS ULTRASOUND AT %03X, %lu BYTES OF SAMPLES", gus_base, at);
    return 1;
}

static void gus_tick(const VoiceTick* v, int count)
{
    int c;
    for (c = 0; c < GUS_VOICES && c < count; ++c) {
        const Instrument __far* ins = instrument_at(v[c].instrument);
        unsigned long rate = sample_rate_of(&v[c]) >> 8;
        unsigned long frequency = (rate << 10) / 44100UL;
        if (frequency > 65535UL) frequency = 65535UL;
        outp(gus_base + 0x102, c);
        if (v[c].trigger) {
            unsigned long start = gus_start_at[v[c].instrument];
            unsigned long end = start + (ins->loop_length ? ins->loop_start + ins->loop_length : ins->length - 1);
            gus_byte(0x00, 3);
            gus_delay();
            gus_address(0x02, ins->loop_length ? start + ins->loop_start : start);
            gus_address(0x04, end);
            gus_address(0x0A, start);
            gus_word(0x01, (unsigned)frequency);
            gus_byte(0x00, (unsigned char)(ins->loop_length ? 0x08 : 0x00));
            gus_delay();
            gus_byte(0x00, (unsigned char)(ins->loop_length ? 0x08 : 0x00));
            gus_playing[c] = 1;
        }
        if (!gus_playing[c]) continue;
        gus_word(0x01, (unsigned)frequency);
        gus_ramp(c, gus_volume(ins->loop_length ? v[c].level : v[c].volume));
    }
}

static void gus_stop(void)
{
    int voice;
    for (voice = 0; voice < GUS_VOICES; ++voice) {
        outp(gus_base + 0x102, voice);
        gus_byte(0x00, 3);
        gus_byte(0x0D, 3);
        gus_word(0x09, 0);
    }
    gus_byte(0x4C, 0);
}

Driver pcm_drivers[] = {
    { "gus", "Gravis UltraSound", GUS_VOICES, 0, gus_start, gus_tick, 0, gus_stop },
    { "sb16", "Sound Blaster 16 / AWE32 (or older)", TRACKS, 1, sb16_start, 0, dma_pump, sb_stop },
    { "sbprov2", "Sound Blaster Pro", TRACKS, 1, sbpro_start, 0, dma_pump, sb_stop },
    { "sb2.0", "Sound Blaster 2.0", TRACKS, 1, sb2_start, 0, dma_pump, sb_stop },
    { "sb", "Sound Blaster 1.x", TRACKS, 1, sb1_start, 0, dma_pump, sb_stop },
    { "es1371", "Ensoniq AudioPCI / SB PCI 128", TRACKS, 1, es_start, 0, es_pump, es_stop },
    { "wss", "Windows Sound System", TRACKS, 1, wss_start, 0, dma_pump, wss_stop }
#ifndef RETRO_DWM
    ,
    { "covox", "Covox LPT DAC", TRACKS, 1, covox_start, 0, timed_pump, timed_stop },
    { "covox-stereo", "Stereo LPT DAC", TRACKS, 1, covox_stereo_start, 0, timed_pump, timed_stop },
    { "dss", "Disney Sound Source", TRACKS, 1, disney_start, 0, timed_pump, timed_stop },
    { "speaker", "PC speaker (digital)", TRACKS, 1, pwm_start, 0, timed_pump, pwm_stop }
#endif
};
int pcm_driver_count = sizeof(pcm_drivers) / sizeof(pcm_drivers[0]);
