/*
 * dossongs.c - song files for the DOS tracker. The program holds the song of the project; the *.CTS files next to it
 * hold further songs, which ClassicStudio writes at every build. One song is in memory at a time.
 *
 * A .CTS file (little endian): "CTS1", then one byte each for tracks, timer rate, speed, speed fixed, rows per beat,
 * loop order, orders, patterns and instruments; the title (40 bytes) and a name of 9 bytes per track; the order list
 * and the rows of each pattern; per instrument its parameters followed by its sample; then the patterns, cell by cell,
 * five bytes a cell, where a byte of 128 + n stands for n + 1 empty cells.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <dos.h>
#include <malloc.h>
#include "dosaudio.h"
#include "song_data.h"

#define MAX_PATTERNS 128

static SongInfo built_in;
static int saved;
static void* blocks[MAX_PATTERNS + SONG_MAX_INSTRUMENTS + 4];
static int block_count;

static unsigned char* loaded_order;
static unsigned char* loaded_rows;
static unsigned char** loaded_patterns;
static Instrument* loaded_instruments;
static const char* track_names[TRACKS];
static char name_text[TRACKS][9];

static void release(void)
{
    while (block_count) free(blocks[--block_count]);
}

static void* block(unsigned int size)
{
    void* p = malloc(size ? size : 1);
    if (p) blocks[block_count++] = p;
    return p;
}

static int get(FILE* f, void* to, unsigned int size) { return fread(to, 1, size, f) == size; }

static unsigned int get16(FILE* f)
{
    unsigned int lo = (unsigned char)getc(f);
    return lo | ((unsigned int)(unsigned char)getc(f) << 8);
}

static unsigned long get32(FILE* f)
{
    unsigned long lo = get16(f);
    return lo | ((unsigned long)get16(f) << 16);
}

static int load_instrument(FILE* f, Instrument* ins)
{
    signed char* sample;
    memset(ins, 0, sizeof(*ins));
    if (!get(f, ins->name, 9)) return 0;
    ins->wave = (unsigned char)getc(f);
    ins->attack = get16(f);
    ins->decay = get16(f);
    ins->release = get16(f);
    ins->sustain = (unsigned char)getc(f);
    if (!get(f, ins->opl, 11)) return 0;
    ins->program = (unsigned char)getc(f);
    ins->drum = (unsigned char)getc(f);
    ins->sid_wave = (unsigned char)getc(f);
    ins->sid_ad = (unsigned char)getc(f);
    ins->sid_sr = (unsigned char)getc(f);
    ins->sid_pulse = get16(f);
    ins->length = get16(f);
    ins->loop_start = get16(f);
    ins->loop_length = get16(f);
    ins->samples_per_cycle = get32(f);
    sample = (signed char*)block(ins->length);
    if (!sample || !get(f, sample, ins->length)) return 0;
    ins->sample = sample;
    return 1;
}

static int load_pattern(FILE* f, unsigned char* cells, unsigned int count)
{
    unsigned int i = 0;
    while (i < count) {
        int first = getc(f);
        unsigned char* to = cells + i * 5;
        if (first < 0) return 0;
        if (first >= 128) {
            int run = first - 127;
            while (run-- && i < count) {
                to[0] = 0; to[1] = 0; to[2] = 0xFF; to[3] = 0; to[4] = 15;
                to += 5;
                ++i;
            }
        } else {
            to[0] = (unsigned char)first;
            if (!get(f, to + 1, 4)) return 0;
            ++i;
        }
    }
    return 1;
}

static int read_header(FILE* f, SongInfo* info)
{
    char id[4];
    if (!get(f, id, 4) || memcmp(id, "CTS1", 4)) return 0;
    info->tracks = getc(f);
    info->hz = getc(f);
    info->speed = getc(f);
    info->speed_fixed = getc(f);
    info->rows_per_beat = getc(f);
    info->loop = getc(f);
    info->orders = getc(f);
    info->patterns = getc(f);
    info->instruments = getc(f);
    if (!get(f, info->title, 40)) return 0;
    info->title[40] = 0;
    return info->tracks >= 1 && info->tracks <= TRACKS && info->hz >= 50 && info->orders >= 1 &&
           info->patterns >= 1 && info->patterns <= MAX_PATTERNS && info->instruments >= 1 && info->instruments <= SONG_MAX_INSTRUMENTS;
}

int song_title_of(const char* path, char* title)
{
    static SongInfo info;
    FILE* f = fopen(path, "rb");
    int ok;
    if (!f) return 0;
    ok = read_header(f, &info);
    fclose(f);
    if (ok) strcpy(title, info.title);
    return ok;
}

void song_built_in(void)
{
    if (!saved) return;
    song = built_in;
    release();
}

int song_load(const char* path)
{
    static SongInfo info;
    FILE* f;
    int i;

    if (!saved) { built_in = song; saved = 1; }
    f = fopen(path, "rb");
    if (!f) return 0;
    info = built_in;
    if (!read_header(f, &info)) { fclose(f); return 0; }

    /* The song in memory goes first: two do not fit every machine. A failure leaves the built-in song. */
    song_built_in();
    memset(name_text, 0, sizeof(name_text));
    for (i = 0; i < info.tracks; ++i) {
        if (!get(f, name_text[i], 9)) goto failed;
        name_text[i][8] = 0;
        track_names[i] = name_text[i];
    }

    loaded_order = (unsigned char*)block(info.orders);
    loaded_rows = (unsigned char*)block(info.patterns);
    loaded_patterns = (unsigned char**)block(info.patterns * sizeof(unsigned char*));
    loaded_instruments = (Instrument*)block(info.instruments * sizeof(Instrument));
    if (!loaded_order || !loaded_rows || !loaded_patterns || !loaded_instruments) goto failed;
    if (!get(f, loaded_order, info.orders) || !get(f, loaded_rows, info.patterns)) goto failed;
    for (i = 0; i < info.instruments; ++i)
        if (!load_instrument(f, &loaded_instruments[i])) goto failed;
    for (i = 0; i < info.patterns; ++i) {
        unsigned int cells = (unsigned int)loaded_rows[i] * info.tracks;
        loaded_patterns[i] = (unsigned char*)block(cells * 5);
        if (!loaded_patterns[i] || !load_pattern(f, loaded_patterns[i], cells)) goto failed;
    }

    fclose(f);
    info.order = loaded_order;
    info.pattern_rows = loaded_rows;
    info.pattern_data = (const unsigned char* const*)loaded_patterns;
    info.instrument_data = loaded_instruments;
    info.track_names = track_names;
    song = info;
    return 1;

failed:
    fclose(f);
    release();
    return 0;
}
