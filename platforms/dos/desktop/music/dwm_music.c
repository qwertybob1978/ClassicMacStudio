/*
 * The music engine of Panels (see dwm_music.h). The DOS tracker's main program drives its drivers from its own loop and
 * timer; here a FreeRTOS task above every program does, so the song keeps time while windows are drawn and other
 * programs run. The kernel owns the timer, so the cards that need timer interrupts are not offered.
 */
#include <conio.h>
#include <direct.h>
#include <dos.h>
#include <i86.h>
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "dwm_internal.h"
#include "dwm_music.h"
#include "song_data.h"

#define AUDIO_PRIORITY 3
#define AUDIO_STACK 1536

/* The names the drivers expect from their program. */
Options options;
char driver_info[64];

static TaskHandle_t audio_task;
static Driver *card;                        /* the driver that runs, 0: silent */
static volatile int state;
static int current = -1, volume = 56, repeat;
static char song_files[MUSIC_MAX_SONGS][13];
static char titles[MUSIC_MAX_SONGS][41];
static int song_count = -1;
static const char *message = "";
static DwmSlot *users[DWM_MAX_TASKS];
static unsigned long started_ticks;         /* song ticks at which this song began */
static unsigned long last_position;
static int position_valid;

/* ---- the songs --------------------------------------------------------------------------------------------- */

static void song_path(const char *name, char *path)
{
    const char *program = __argv[0];
    const char *slash = strrchr(program, '\\');
    if (slash != NULL) sprintf(path, "%.*s%s", (int)(slash - program + 1), program, name);
    else strcpy(path, name);
}

static void find_songs(void)
{
    static struct find_t found;
    static char path[144];
    unsigned result;
    int i, j;
    if (song_count >= 0) return;
    vTaskSuspendAll();
    song_count = 0;
    song_path("*.CTS", path);
    for (result = _dos_findfirst(path, _A_NORMAL, &found); !result && song_count < MUSIC_MAX_SONGS;
         result = _dos_findnext(&found)) {
        static char title[41];
        song_path(found.name, path);
        if (!song_title_of(path, title)) continue;
        /* In the order of the titles. */
        for (i = 0; i < song_count && stricmp(titles[i], title) <= 0; ++i) { }
        for (j = song_count; j > i; --j) {
            strcpy(titles[j], titles[j - 1]);
            strcpy(song_files[j], song_files[j - 1]);
        }
        strcpy(titles[i], title);
        strcpy(song_files[i], found.name);
        ++song_count;
    }
    _dos_findclose(&found);
    (void)xTaskResumeAll();
    if (!song_count) message = "No *.CTS songs next to DWM.EXE";
}

int music_count(void) { find_songs(); return song_count; }
const char *music_title(int index) { return index >= 0 && index < song_count ? titles[index] : ""; }
int music_current(void) { return current; }
int music_state(void) { return state; }
int music_volume(void) { return volume; }
int music_repeat(void) { return repeat; }
void music_set_repeat(int on) { repeat = on != 0; }
const char *music_device(void) { return card != NULL ? driver_info : ""; }
const char *music_message(void) { return message; }

/* ---- the card ---------------------------------------------------------------------------------------------- */

static Driver *driver_by_id(const char *id)
{
    int i;
    for (i = 0; i < pcm_driver_count; ++i)
        if (stricmp(pcm_drivers[i].id, id) == 0) return &pcm_drivers[i];
    for (i = 0; i < synth_driver_count; ++i)
        if (stricmp(synth_drivers[i].id, id) == 0) return &synth_drivers[i];
    return NULL;
}

/* Which devices of the desktop's own tones a driver takes over. */
static int claims(const Driver *driver)
{
    if (strcmp(driver->id, "speaker-tone") == 0) return DWM_CLAIM_SPEAKER;
    if (strcmp(driver->id, "adlib") == 0 || strcmp(driver->id, "opl3") == 0) return DWM_CLAIM_OPL;
    return 0;
}

static void card_close(void)
{
    if (card == NULL) return;
    card->stop();
    card = NULL;
    dwm_sound_claim(0);
}

/* The last word on the way out, without the kernel: DMA, interrupt vector and notes. */
static void halt(void)
{
    Driver *running = card;
    card = NULL;
    state = MUSIC_STOPPED;
    if (running != NULL) running->stop();
}

static int try_card(const char *id)
{
    Driver *driver = driver_by_id(id);
    int fm = driver != NULL && claims(driver) == DWM_CLAIM_OPL;
    if (driver == NULL) return 0;
    options.port = fm ? 0 : (unsigned)dwm_settings.music_port;      /* the port is the card's, not the FM chip's */
    options.irq = dwm_settings.music_irq;
    options.dma = dwm_settings.music_dma;
    options.rate = dwm_settings.music_rate ? (unsigned)dwm_settings.music_rate : 11025;
    driver_info[0] = 0;
    dwm_sound_claim(claims(driver));
    if (!driver->start()) {
        dwm_sound_claim(0);
        return 0;
    }
    card = driver;
    return 1;
}

/* "blaster", the default: the Sound Blaster the BLASTER variable names (or one that answers), driven the way its
 * DSP allows. A processor below a 286 cannot mix in software: it gets the FM chip. */
static int card_open(void)
{
    static const char *const fallback[] = { "opl3", "adlib", "speaker-tone" };
    const char *wanted = dwm_settings.music_card;
    int i;
    message = "";
    if (stricmp(wanted, "blaster") != 0) {
        if (try_card(wanted)) return 1;
        message = "The music card did not answer";
        return 0;
    }
    if (cpu_class() >= 2 && try_card("sb16")) return 1;
    for (i = 0; i < 3; ++i)
        if (try_card(fallback[i])) return 1;
    message = "No sound device answered";
    return 0;
}

/* ---- the audio task ---------------------------------------------------------------------------------------- */

/* The sequencer of a synthesizer card: its timer rate from the kernel's 72 Hz ticks. */
static void run_ticks(unsigned passed)
{
    static unsigned due;
    unsigned char started[TRACKS];
    int c, n = 0;
    due += passed * (unsigned)SONG_HZ;
    memset(started, 0, sizeof started);
    while (due >= configTICK_RATE_HZ && n < 4) {
        due -= configTICK_RATE_HZ;
        seq_tick();
        ++n;
        for (c = 0; c < SONG_TRACKS; ++c) started[c] |= voice_tick[c].trigger;
    }
    if (n == 4) due = 0;                    /* far behind: drop the rest */
    if (!n) return;
    for (c = 0; c < SONG_TRACKS; ++c) voice_tick[c].trigger = started[c];
    card->tick(voice_tick, SONG_TRACKS);
}

static void audio(void *parameter)
{
    TickType_t last = xTaskGetTickCount();
    (void)parameter;
    for (;;) {
        TickType_t now = xTaskGetTickCount();
        unsigned passed = (unsigned)(TickType_t)(now - last);
        last = now;
        seq_volume = (unsigned char)(dwm_settings.sound ? volume : 0);
        if (card != NULL) {
            if (card->digital) card->pump();
            else run_ticks(passed > 8 ? 8 : passed);
        }
        vTaskDelay(1);
    }
}

/* ---- commands: each with the scheduler suspended, so the audio task and the screen see whole changes -------- */

void music_stop(void)
{
    vTaskSuspendAll();
    card_close();
    state = MUSIC_STOPPED;
    song_state.paused = 0;
    if (current >= 0) seq_reset(0);
    position_valid = 0;
    (void)xTaskResumeAll();
}

int music_load(int index)
{
    static char path[144];
    int ok;
    if (index < 0 || index >= music_count()) return 0;
    music_stop();
    vTaskSuspendAll();
    message = "";
    song_path(song_files[index], path);
    ok = song_load(path);
    current = ok ? index : -1;
    if (!ok) message = "Song not loaded: out of memory?";
    memset(song_state.muted, 0, sizeof song_state.muted);
    seq_reset(0);
    position_valid = 0;
    (void)xTaskResumeAll();
    return ok;
}

int music_play(void)
{
    int ok = 1;
    if (state == MUSIC_PLAYING) return 1;
    if (state == MUSIC_PAUSED) { music_pause(); return 1; }
    if (current < 0 && !music_load(0)) return 0;
    if (audio_task == NULL &&
        xTaskCreate(audio, "Music", AUDIO_STACK, NULL, AUDIO_PRIORITY, &audio_task) != pdPASS) {
        audio_task = NULL;
        message = "Not enough memory to play";
        return 0;
    }
    vTaskSuspendAll();
    song_state.paused = 0;
    seq_reset(0);
    seq_volume = (unsigned char)(dwm_settings.sound ? volume : 0);
    if (card_open()) {
        state = MUSIC_PLAYING;
        started_ticks = 0;
        position_valid = 0;
    } else {
        ok = 0;
    }
    (void)xTaskResumeAll();
    return ok;
}

void music_pause(void)
{
    if (state == MUSIC_STOPPED) return;
    vTaskSuspendAll();
    state = state == MUSIC_PAUSED ? MUSIC_PLAYING : MUSIC_PAUSED;
    song_state.paused = state == MUSIC_PAUSED;
    (void)xTaskResumeAll();
}

void music_step(int delta)
{
    int playing = state == MUSIC_PLAYING, count = music_count(), next;
    if (count == 0) return;
    next = current < 0 ? 0 : (current + delta + count) % count;
    if (music_load(next) && playing) (void)music_play();
}

void music_seek(int order)
{
    if (current < 0) return;
    vTaskSuspendAll();
    seq_reset(order);
    position_valid = 0;
    (void)xTaskResumeAll();
}

void music_toggle_mute(int track)
{
    if (current >= 0 && track >= 0 && track < SONG_TRACKS) song_state.muted[track] ^= 1;
}

void music_set_volume(int value)
{
    volume = value < 0 ? 0 : value > 64 ? 64 : value;
}

unsigned long music_view(SongState *view)
{
    unsigned long position;
    int ended = 0;
    vTaskSuspendAll();               /* both windows ask: only one of them may find the end of a song */
    if (card != NULL && card->digital) seq_show(played_samples + 1, view);
    else *view = song_state;
    /* Songs loop for ever: going back to an earlier order is the end, and the list goes on. */
    if (state == MUSIC_PLAYING && view->ticks) {
        position = (unsigned long)view->order * 256UL + (unsigned)view->row;
        if (position_valid && (SONG_ORDERS > 1 ? (position >> 8) < (last_position >> 8) : position < last_position)) {
            position_valid = 0;
            if (repeat) started_ticks = view->ticks;
            else ended = 1;
        } else {
            last_position = position;
            position_valid = 1;
        }
    }
    (void)xTaskResumeAll();
    if (ended) {
        music_step(1);
        return 0;
    }
    return view->ticks;
}

unsigned long music_seconds(void)
{
    if (state == MUSIC_STOPPED || current < 0 || song_state.ticks < started_ticks) return 0;
    return (song_state.ticks - started_ticks) / (unsigned)SONG_HZ;
}

int music_rows(int pattern)
{
    return current >= 0 && pattern >= 0 && pattern < song.patterns ? song_pattern_rows[pattern] : 0;
}

const unsigned char __far *music_cell(int pattern, int row, int track)
{
    if (row < 0 || row >= music_rows(pattern) || track < 0 || track >= SONG_TRACKS) return NULL;
    return song_patterns[pattern] + ((unsigned)row * SONG_TRACKS + track) * 5;
}

/* ---- who uses it ------------------------------------------------------------------------------------------- */

/* A program ended, however it ended: the last user takes the music, the task and the song's memory with it. */
static void released(DwmSlot *slot)
{
    int i, left = 0;
    for (i = 0; i < DWM_MAX_TASKS; ++i) {
        if (users[i] == slot) users[i] = NULL;
        else if (users[i] != NULL) ++left;
    }
    if (left) return;
    music_stop();
    if (audio_task != NULL) {
        vTaskDelete(audio_task);
        audio_task = NULL;
    }
    vTaskSuspendAll();
    song_built_in();
    current = -1;
    song_count = -1;
    (void)xTaskResumeAll();
}

static void report(void *file)
{
    fprintf((FILE *)file, "music state=%d song=%d card=%s ticks=%lu seconds=%lu underruns=%lu irqs=%lu info=%s\n", state, current,
            card != NULL ? card->id : "none", song_state.ticks, music_seconds(), underruns, irq_count,
            card != NULL ? driver_info : "");
}

void music_attach(void)
{
    static int hooked;
    DwmSlot *slot = dwm_self();
    int i;
    if (!hooked) {
        hooked = 1;
        atexit(halt);
        dwm_music_halt = halt;
        dwm_music_released = released;
        dwm_music_report = report;
    }
    for (i = 0; i < DWM_MAX_TASKS; ++i)
        if (users[i] == slot) return;
    for (i = 0; i < DWM_MAX_TASKS; ++i)
        if (users[i] == NULL) { users[i] = slot; return; }
}
