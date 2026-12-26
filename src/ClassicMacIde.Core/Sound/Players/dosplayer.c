/*
 * dosplayer.c - the sequencer of the DOS tracker: it walks the order list of song_data.h tick by tick, applies the
 * effects and the envelopes and leaves in voice_tick what each track does now. The sound drivers only read that.
 */
#include <string.h>
#include "dosaudio.h"
#include "song_data.h"

typedef struct Track {
    int pitch, target, porta_speed, vib_speed, vib_depth, vib_pos;
    int fx, param, volume;            /* volume in halves: 0..30 */
    unsigned char instrument, gate, has_note, stage, since;
    unsigned int envelope;            /* 0..16384 */
} Track;

SongState song_state;
VoiceTick voice_tick[TRACKS];
unsigned char seq_volume = 64;

static Track tracks[TRACKS];
static int next_order, next_row, ticks_per_row;

static const signed char sine[64] = {
    0, 12, 25, 37, 49, 60, 71, 81, 90, 98, 106, 112, 117, 122, 125, 126,
    127, 126, 125, 122, 117, 112, 106, 98, 90, 81, 71, 60, 49, 37, 25, 12,
    0, -12, -25, -37, -49, -60, -71, -81, -90, -98, -106, -112, -117, -122, -125, -126,
    -127, -126, -125, -122, -117, -112, -106, -98, -90, -81, -71, -60, -49, -37, -25, -12
};

const Instrument __far* instrument_at(int index) { return &song_instruments[index < song.instruments ? index : 0]; }

unsigned long note_frequency(int pitch)
{
    if (pitch < 0) pitch = 0;
    if (pitch > 107 * 16 + 15) pitch = 107 * 16 + 15;
    return song_frequencies[pitch % 192] >> (8 - pitch / 192);    /* the table is the octave of MIDI 96..107 */
}

void seq_reset(int order)
{
    int c, paused = song_state.paused;
    unsigned char muted[TRACKS];
    memcpy(muted, song_state.muted, sizeof(muted));
    memset(tracks, 0, sizeof(tracks));
    memset(&song_state, 0, sizeof(song_state));
    memset(voice_tick, 0, sizeof(voice_tick));
    memcpy(song_state.muted, muted, sizeof(muted));
    song_state.paused = paused;
    for (c = 0; c < TRACKS; ++c) { tracks[c].volume = 30; tracks[c].fx = -1; }
    if (order < 0) order = SONG_ORDERS - 1;
    if (order >= SONG_ORDERS) order = 0;
    next_order = order;
    next_row = 0;
    ticks_per_row = SONG_SPEED;
    song_state.order = order;
    song_state.pattern = song_order[order];
    song_state.speed = ticks_per_row;
    song_state.tick = ticks_per_row;      /* the next seq_tick reads a row */
}

static void start_note(Track* t, int pitch)
{
    t->pitch = t->target = pitch;
    t->has_note = 1;
    t->gate = 1;
    t->since = 0;
    t->vib_pos = 0;
    t->stage = 1;
    t->envelope = 0;
}

static void read_row(void)
{
    const unsigned char __far* cell;
    int c, rows, jump_order = -1, break_row = -1;
    song_state.order = next_order;
    song_state.pattern = song_order[next_order];
    rows = song_pattern_rows[song_state.pattern];
    if (next_row >= rows) next_row = 0;
    song_state.row = next_row;
    cell = song_patterns[song_state.pattern] + (unsigned)next_row * (SONG_TRACKS * 5);
    for (c = 0; c < SONG_TRACKS; ++c, cell += 5) {
        Track* t = &tracks[c];
        int note = cell[0], fx = cell[2] == 0xFF ? -1 : cell[2], param = cell[3];
        t->fx = fx;
        t->param = param;
        if (note >= 2) {
            t->instrument = cell[1];
            t->volume = cell[4] * 2;
            if (fx == 0x03 && t->has_note) t->target = (note - 2) * 16;
            else start_note(t, (note - 2) * 16);
        } else if (note == 1) {
            t->gate = 0;
        }
        switch (fx) {
        case 0x01: case 0x02: case 0x03: if (param) t->porta_speed = param; break;
        case 0x04:
            if (param >> 4) t->vib_speed = param >> 4;
            if (param & 15) t->vib_depth = param & 15;
            break;
        case 0x0B: jump_order = param; break;
        case 0x0C: t->volume = (param & 15) * 2; break;
        case 0x0D: break_row = param; break;
        case 0x0F:
            if (param > 0 && param < 0x20) ticks_per_row = param;
            else if (param >= 0x20 && !SONG_SPEED_FIXED) {
                unsigned long beat = (unsigned long)param * SONG_ROWS_PER_BEAT;
                ticks_per_row = (int)((60UL * SONG_HZ + beat / 2) / beat);
                if (ticks_per_row < 1) ticks_per_row = 1;
            }
            break;
        }
    }
    song_state.speed = ticks_per_row;
    /* Where the next row is. */
    if (jump_order >= 0) {
        next_order = jump_order < SONG_ORDERS ? jump_order : SONG_LOOP;
        next_row = break_row >= 0 ? break_row : 0;
    } else if (break_row >= 0 || next_row + 1 >= rows) {
        next_order = next_order + 1 < SONG_ORDERS ? next_order + 1 : SONG_LOOP;
        next_row = break_row >= 0 ? break_row : 0;
    } else {
        ++next_row;
    }
}

static void envelope_tick(Track* t, const Instrument __far* ins)
{
    unsigned int sustain = (unsigned)ins->sustain << 8;
    if (!t->gate && t->stage) t->stage = 3;
    switch (t->stage) {
    case 1:
        if (16384u - t->envelope <= ins->attack) { t->envelope = 16384u; t->stage = 2; }
        else t->envelope += ins->attack;
        break;
    case 2:
        if (t->envelope <= sustain + ins->decay) t->envelope = sustain;
        else t->envelope -= ins->decay;
        break;
    case 3:
        if (t->envelope <= ins->release) { t->envelope = 0; t->stage = 0; }
        else t->envelope -= ins->release;
        break;
    }
}

void seq_tick(void)
{
    int c, tick;
    if (song_state.paused) {
        for (c = 0; c < SONG_TRACKS; ++c) {
            voice_tick[c].gate = voice_tick[c].trigger = voice_tick[c].level = voice_tick[c].volume = 0;
            song_state.levels[c] = 0;
        }
        return;
    }
    if (++song_state.tick >= ticks_per_row) {
        read_row();
        song_state.tick = 0;
    }
    tick = song_state.tick;
    ++song_state.ticks;
    for (c = 0; c < SONG_TRACKS; ++c) {
        Track* t = &tracks[c];
        VoiceTick* v = &voice_tick[c];
        const Instrument __far* ins;
        int offset = 0, volume;
        int trigger = tick == 0 && t->has_note && t->since == 0 && t->fx != 0x03;
        if (tick > 0) {
            switch (t->fx) {
            case 0x01: t->pitch += t->porta_speed; t->target = t->pitch; break;
            case 0x02: t->pitch -= t->porta_speed; t->target = t->pitch; break;
            case 0x03:
                if (t->pitch < t->target) t->pitch = t->pitch + t->porta_speed < t->target ? t->pitch + t->porta_speed : t->target;
                else t->pitch = t->pitch - t->porta_speed > t->target ? t->pitch - t->porta_speed : t->target;
                break;
            case 0x04: t->vib_pos = (t->vib_pos + t->vib_speed) & 63; break;
            case 0x0A:
                t->volume += (t->param >> 4) ? (t->param >> 4) : -(t->param & 15);
                if (t->volume > 30) t->volume = 30;
                if (t->volume < 0) t->volume = 0;
                break;
            }
        }
        if (t->fx == 0x00 && t->param) offset = tick % 3 == 1 ? (t->param >> 4) * 16 : tick % 3 == 2 ? (t->param & 15) * 16 : 0;
        if (t->fx == 0x04) offset += sine[t->vib_pos] * t->vib_depth / 95;    /* depth / 12 semitones at the peak */
        if (t->fx == 0x13 && tick >= (t->param & 15)) t->gate = 0;
        if (t->fx == 0x12 && (t->param & 15) && tick > 0 && tick % (t->param & 15) == 0) { start_note(t, t->pitch); trigger = 1; }
        ins = instrument_at(t->instrument);
        envelope_tick(t, ins);
        volume = song_state.muted[c] ? 0 : (((t->volume * 64 + 15) / 30) * seq_volume) >> 6;
        v->instrument = t->instrument;
        v->pitch = t->pitch + offset;
        v->gate = t->gate && !song_state.muted[c];
        v->trigger = trigger && !song_state.muted[c];
        v->volume = (unsigned char)volume;
        v->level = (unsigned char)(((unsigned long)t->envelope * volume) >> 14);
        song_state.levels[c] = v->level;
        song_state.instruments[c] = v->instrument;
        song_state.pitches[c] = v->pitch;
        if (t->since < 255) ++t->since;
    }
}

/* No printf here, an 8088 redraws up to 150 of these. */
void format_cell(char* to, const unsigned char __far* cell)
{
    static const char note_names[] = "C-C#D-D#E-F-F#G-G#A-A#B-";
    static const char digits[] = "0123456789ABCDEF";
    int note = cell[0];
    memcpy(to, "... .. ...", 11);
    if (note == 1) memcpy(to, "===", 3);
    else if (note >= 2) {
        int midi = note - 2;
        to[0] = note_names[(midi % 12) * 2];
        to[1] = note_names[(midi % 12) * 2 + 1];
        to[2] = (char)('0' + midi / 12 - 1);
        to[4] = digits[((cell[1] + 1) >> 4) & 15];
        to[5] = digits[(cell[1] + 1) & 15];
    }
    if (cell[2] != 0xFF) {
        to[7] = cell[2] < 16 ? digits[cell[2]] : (char)('G' + cell[2] - 16);
        to[8] = digits[cell[3] >> 4];
        to[9] = digits[cell[3] & 15];
    }
}

#define SHOWN 48
static SongState shown[SHOWN];
static unsigned long shown_at[SHOWN];
static int shown_head;

void seq_published(unsigned long sample_time)
{
    shown[shown_head] = song_state;
    shown_at[shown_head] = sample_time;
    shown_head = (shown_head + 1) % SHOWN;
}

void seq_show(unsigned long played_time, SongState* to)
{
    int i, best = -1;
    unsigned long best_time = 0;
    for (i = 0; i < SHOWN; ++i) {
        if (shown_at[i] && shown_at[i] <= played_time && shown_at[i] >= best_time) { best = i; best_time = shown_at[i]; }
    }
    *to = best >= 0 ? shown[best] : song_state;
    memcpy(to->muted, song_state.muted, sizeof(to->muted));
    to->paused = song_state.paused;
}
