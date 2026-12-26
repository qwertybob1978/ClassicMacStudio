/* song_data.h - the song in memory, as ClassicStudio writes it for the DOS tracker (see song_data.c). */
#ifndef SONG_DATA_H
#define SONG_DATA_H
#include "dosaudio.h"
typedef struct SongInfo {
    char title[77], card[17];
    int tracks, hz, speed, speed_fixed, rows_per_beat, orders, loop, instruments, patterns;
    const unsigned char* order;
    const unsigned char* pattern_rows;
    const unsigned char* const* pattern_data;
    const Instrument* instrument_data;
    const char* const* track_names;
} SongInfo;
extern SongInfo song;
#define SONG_TITLE (song.title)
#define SONG_CARD (song.card)
#define SONG_TRACKS (song.tracks)
#define SONG_HZ (song.hz)
#define SONG_SPEED (song.speed)
#define SONG_SPEED_FIXED (song.speed_fixed)
#define SONG_ROWS_PER_BEAT (song.rows_per_beat)
#define SONG_ORDERS (song.orders)
#define SONG_LOOP (song.loop)
#define song_order (song.order)
#define song_pattern_rows (song.pattern_rows)
#define song_patterns (song.pattern_data)
#define song_instruments (song.instrument_data)
#define song_track_names (song.track_names)
extern const unsigned long song_frequencies[192];
#endif
