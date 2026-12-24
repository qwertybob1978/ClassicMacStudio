/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/*
 * modplayer.h - a ProTracker (M.K.) replayer for Paula: four channels, the ProTracker effects, CIA-B timing.
 * Original ClassicStudio code. The music runs from the CIA interrupt, so drawing never delays it.
 */
#ifndef MODPLAYER_H
#define MODPLAYER_H

#include <exec/types.h>

struct ModChannel {
    /* what the tracker screen shows */
    UBYTE sample;           /* 1..31, 0 before the first note */
    UBYTE volume;           /* 0..64, as set in Paula */
    UWORD period;           /* 113..856, as set in Paula */
    UWORD hits;             /* counts note starts */
    UBYTE muted;
};

struct ModState {
    struct ModChannel channel[4];
    UBYTE order, row, pattern, speed, bpm, paused;
    UBYTE length;           /* orders in the song */
    UWORD ticks;            /* counts player ticks */
};

extern volatile struct ModState mod_state;

/* Copies the module to chip RAM, takes the audio channels and a CIA-B timer and starts playing. 0 on failure. */
int mod_start(const unsigned char* module, ULONG size, int ntsc);
void mod_stop(void);
void mod_pause(int paused);
void mod_jump(int order);
void mod_mute(int channel, int muted);

/* The module in chip RAM: a pattern's 4 bytes of (pattern, row, channel), a sample's name, data and length in bytes. */
const UBYTE* mod_cell(int pattern, int row, int channel);
const char* mod_sample_name(int sample);
const BYTE* mod_sample_data(int sample, ULONG* length);

#endif
