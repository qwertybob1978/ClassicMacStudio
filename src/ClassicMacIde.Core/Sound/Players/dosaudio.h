/*
 * dosaudio.h - the parts of the DOS tracker: the sequencer (dosplayer.c), the sound card drivers
 * (dossynth.c for synthesizer chips, dospcm.c for digital output and the Gravis UltraSound) and the
 * screen (dostracker.c). Real mode, large memory model, Open Watcom.
 */
#ifndef DOSAUDIO_H
#define DOSAUDIO_H

#include <conio.h>
#include <dos.h>

#define TRACKS 16

enum { WAVE_PULSE, WAVE_TRIANGLE, WAVE_SAW, WAVE_NOISE, WAVE_SINE };

typedef struct Instrument {
    char name[9];
    unsigned char wave;
    unsigned int attack, decay, release;      /* envelope steps per tick, 0..16384 = silent..full */
    unsigned char sustain;                    /* 0..64 */
    unsigned char opl[11];                    /* 20 40 60 80 E0 of the modulator, then of the carrier, then C0 */
    unsigned char program, drum;              /* General MIDI program; drum: percussion key, 0 = melodic */
    unsigned char sid_wave, sid_ad, sid_sr;
    unsigned int sid_pulse;
    const signed char __far* sample;
    unsigned int length, loop_start, loop_length;
    unsigned long samples_per_cycle;          /* 24.8: samples played per cycle of the note's frequency */
} Instrument;

/* What one track does during one tick. */
typedef struct VoiceTick {
    unsigned char gate;       /* the key is down */
    unsigned char trigger;    /* a new note starts on this tick */
    unsigned char instrument;
    int pitch;                /* MIDI note * 16 */
    unsigned char volume;     /* note volume 0..64 (no envelope; for chips with their own envelopes) */
    unsigned char level;      /* volume and envelope 0..64 (for chips without) */
} VoiceTick;

typedef struct Driver {
    const char* id;           /* the sound card id of the IDE, also the /C: option */
    const char* name;
    unsigned char voices;     /* tracks the card can play */
    unsigned char digital;    /* 1: mixed in software and streamed; the driver runs the sequencer from pump() */
    int (*start)(void);       /* 0 = not there */
    void (*tick)(const VoiceTick* v, int count);
    void (*pump)(void);       /* digital drivers: keep the output buffer filled */
    void (*stop)(void);
} Driver;

typedef struct Options {
    unsigned int port;        /* /A:xxx, 0 = default or environment */
    unsigned int rate;        /* /R:hz mixing rate, 0 = the driver's choice */
    int irq, dma;             /* /I: /D:, -1 = environment or default */
} Options;

/* The song that is played (SongInfo in song_data.h) is the project's own or one loaded from a .CTS file (dossongs.c). */
#define SONG_MAX_INSTRUMENTS 32
int song_load(const char* path);                  /* 0 = not a song file or no memory; the built-in song then plays */
void song_built_in(void);
int song_title_of(const char* path, char* title);

extern Options options;
extern char driver_info[64];  /* what the started driver found, for the screen and the log */

/* ---- dosplayer.c ---- */
typedef struct SongState {
    int order, pattern, row, speed, tick, paused;
    unsigned char muted[TRACKS];
    unsigned char levels[TRACKS];   /* 0..64, for the meters */
    unsigned char instruments[TRACKS];
    int pitches[TRACKS];            /* MIDI note * 16 */
    unsigned long ticks;
} SongState;

extern SongState song_state;
extern VoiceTick voice_tick[TRACKS];
extern unsigned char seq_volume;                  /* master volume, 0..64 */

void seq_reset(int order);
void seq_tick(void);                              /* advances one tick and fills voice_tick */
unsigned long note_frequency(int pitch);          /* MIDI note * 16 -> Hz * 256 */
const Instrument __far* instrument_at(int index);

/* ---- snapshots, so that the screen shows what is heard rather than what is being mixed ---- */
void seq_published(unsigned long sample_time);
void seq_show(unsigned long played_time, SongState* to);

/* ---- drivers ---- */
extern Driver synth_drivers[];
extern Driver pcm_drivers[];
extern int synth_driver_count, pcm_driver_count;
extern volatile unsigned long irq_count;          /* sound card interrupts seen */
extern unsigned long played_samples, mixed_samples, underruns;
extern int sb_dsp_major;                          /* generation of the Sound Blaster that answered, 0 = none */
extern unsigned char sound_late;                  /* the machine is only just keeping up: draw less */

/* The programmable interval timer: rate 0 restores the 18.2 Hz of DOS. */
void timer_start(unsigned long hz, void (*handler)(void));
void timer_stop(void);

int cpu_class(void);                              /* 0 = 8086/186, 2 = 286, 3 = 386 or better */

/* "C-4 01 A0F": a pattern cell of five bytes as ten characters and a zero (dosplayer.c). */
void format_cell(char* to, const unsigned char __far* cell);

/* ---- dosherc.c and dosvga.c: the tracker's own graphics screens ---- */
typedef struct GraphicScreen {
    const char* id;                               /* for the log */
    int tracks;                                   /* tracks of pattern it shows */
    int (*present)(void);
    void (*open)(void);
    void (*close)(void);
    void (*frame)(const char* card);
    void (*headers)(const SongState* view, int first, int audible);
    void (*status)(const SongState* view);
    void (*pattern)(const SongState* view, int first, int redraw);
    void (*meters)(const SongState* view, int reset);
    void (*list)(const char* heading, const char* const* names, int count, int at);
    void (*message)(const char* message);
} GraphicScreen;

extern const GraphicScreen herc_screen;           /* 720 x 348, one bit per pixel */
extern const GraphicScreen vga_screen;            /* 640 x 480, sixteen colours */
extern void (*screen_service)(void);              /* keeps the sound going; called while drawing */

#endif
