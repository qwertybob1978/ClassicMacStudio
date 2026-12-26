#ifndef DWM_MUSIC_H
#define DWM_MUSIC_H

/*
 * The music engine of Panels: one song at a time, played by the sequencer and the sound card drivers of the DOS tracker
 * (dosplayer.c, dossynth.c, dospcm.c, dossongs.c) on the music card of the Control Panel. The Tracker and Tune Deck
 * windows are two views of it, so only one thing ever plays. A task above the others keeps the card fed.
 *
 * Every function is called by a program task. Those that read the song (music_view, music_cell) may also be used while
 * drawing: the song only changes with the scheduler suspended.
 */
#include "dosaudio.h"

#define MUSIC_MAX_SONGS 32

enum { MUSIC_STOPPED, MUSIC_PLAYING, MUSIC_PAUSED };

/* A window of the calling program uses the engine. The music stops, and the song and card are released, when the last
 * such program ends (the window manager reports that). */
void music_attach(void);

int music_count(void);                  /* the *.CTS files next to DWM.EXE */
const char *music_title(int index);
int music_current(void);                /* the song in memory, -1: none */

int music_load(int index);              /* stops, then loads; 0 when the file or the memory fails */
int music_play(void);                   /* from the start when stopped; 0 when no card answers */
void music_pause(void);                 /* and resume */
void music_stop(void);                  /* silent; the card is released, the song stays */
int music_state(void);
void music_step(int delta);             /* to the previous or next song of the list, playing when it played */
void music_seek(int order);
void music_toggle_mute(int track);

void music_set_volume(int volume);      /* 0..64 */
int music_volume(void);
int music_repeat(void);
void music_set_repeat(int repeat);      /* 1: the same song again, 0: the next one */

/* What is heard now; returns the song's ticks, so a change can be seen. Also moves on at the end of a song. */
unsigned long music_view(SongState *view);
unsigned long music_seconds(void);      /* played since the song started */
/* A pattern cell of the song in memory, five bytes, or 0. */
const unsigned char __far *music_cell(int pattern, int row, int track);
int music_rows(int pattern);

const char *music_device(void);         /* what the card that plays reported */
const char *music_message(void);        /* the last problem, "" when none */

#endif
