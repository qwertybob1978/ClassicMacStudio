#ifndef CMS_RETRO_SOUND_H
#define CMS_RETRO_SOUND_H

/* Portable game sound: one looping tune and short effects, played by a frame-driven sequencer on top of the
 * backend call retro_gfx_tone() (retro_gfx.h). C89, integers only.
 *
 * The data come from the game's sound document (<game>.cmsound, opened in the Music designer) through the generated
 * game_sound.h, which defines before it includes this header:
 *
 *   snd_song[]            the tune (only when RETRO_SOUND_SONG is defined)
 *   snd_sfx[]             table of effects, indexed by the SFX_* constants (RETRO_SOUND_SFX_COUNT entries)
 *
 * Every tune and effect is a list of byte pairs { note, frames }: note 0 is a rest, 1..127 a MIDI note, +128 asks for
 * noise instead of a tone, 255 ends the list (the tune then starts again, an effect stops). frames is how many
 * presented frames the note lasts (1..255). Effects win over the tune. Backends with three or more voices and the full music
 * edition (RETRO_SOUND_MULTI) play one tune track per voice with reserved effect voices (see below). Backends with two voices (RETRO_GFX_VOICES 2)
 * keep both sounding; with one voice the effect takes over the voice and the tune goes on after it; with none (0, the
 * Apple II) there is no tune and an effect holds the program while it plays.
 *
 * This header routes every retro_gfx_present() through retro_sound_tick() and retro_gfx_poll_key() through
 * retro_sound_key() (see the end), so a game only calls retro_sfx(id) and retro_music(on). The M key mutes and unmutes.
 * Builds with RETRO_NO_SOUND or RETRO_TEST_HOOKS get empty macros instead (see game_sound.h): the game test host
 * stays silent and deterministic. */

#include "retro_gfx.h"

#define RETRO_SND_END 255
#ifndef RETRO_SOUND_MUTE_KEY
#define RETRO_SOUND_MUTE_KEY 'm'
#endif

#define snd_note(voice, event) retro_gfx_tone((voice), (unsigned char)((event) & 127), (unsigned char)((event) >> 7))

static unsigned char snd_muted;

#if RETRO_GFX_VOICES == 0

/* Blocking: the effect plays at once, one frame per step. */
static void retro_sfx(unsigned char id)
{
    const unsigned char *at;
    unsigned char frame;
    if (snd_muted || id >= RETRO_SOUND_SFX_COUNT) return;
    for (at = snd_sfx[id]; at[0] != RETRO_SND_END; at += 2) {
        for (frame = 0; frame < at[1]; ++frame) snd_note(1, at[0]);
    }
}
#define retro_music(on) ((void)0)

#elif RETRO_GFX_VOICES == 1

/* One voice: snd_at is what sounds now (an effect, or the tune), snd_resume where the tune goes on after an effect. */
static const unsigned char *snd_at;
static unsigned char snd_wait;
#ifdef RETRO_SOUND_SONG
static const unsigned char *snd_resume;
static unsigned char snd_in_fx;
#endif

static void retro_sfx(unsigned char id)
{
    if (snd_muted || id >= RETRO_SOUND_SFX_COUNT) return;
#ifdef RETRO_SOUND_SONG
    if (!snd_in_fx) { snd_resume = snd_at; snd_in_fx = 1; }
#endif
    snd_at = snd_sfx[id];
    snd_wait = 0;
}

#ifdef RETRO_SOUND_SONG
static void retro_music(unsigned char on)
{
    snd_at = on ? snd_song : 0;
    snd_resume = snd_at;
    snd_in_fx = 0;
    snd_wait = 0;
    if (!on) retro_gfx_tone(0, 0, 0);
}
#else
#define retro_music(on) ((void)0)
#endif

static void retro_sound_tick(void)
{
    if (snd_muted || !snd_at) return;
    if (snd_wait && --snd_wait) return;
    if (snd_at[0] == RETRO_SND_END) {
#ifdef RETRO_SOUND_SONG
        if (snd_in_fx) {
            snd_in_fx = 0;
            snd_at = snd_resume;
            retro_gfx_tone(0, 0, 0);
            return;
        }
        snd_at = snd_song;
#else
        snd_at = 0;
        retro_gfx_tone(0, 0, 0);
        return;
#endif
    }
    snd_note(0, snd_at[0]);
    snd_wait = snd_at[1];
    snd_at += 2;
}

#elif defined(RETRO_SOUND_MULTI) && RETRO_GFX_VOICES >= 3

/* Full music edition: every voice of the platform. The voice budget (retro_gfx.h): voices 0 .. V-F-1 carry the tune tracks
 * (track n on voice n; the last RETRO_GFX_SHARED_VOICES of them are stealable), the last F voices are reserved for effects.
 * An effect takes a free reserved voice, then a free shared voice; when none is free it replaces the busy effect of the
 * lowest priority (snd_sfx_pri, 1..3) if its own priority is at least as high, otherwise it is dropped. A voice that changes
 * hands is released for one frame first (no click). A tune track on a voice an effect holds keeps counting its notes and
 * sounds again from its next note. */
#define SND_TUNEV (RETRO_GFX_VOICES - RETRO_GFX_FX_VOICES)
#define SND_CAND (RETRO_GFX_FX_VOICES + RETRO_GFX_SHARED_VOICES)

static const unsigned char *snd_fx_at[RETRO_GFX_VOICES];
static unsigned char snd_fx_wait[RETRO_GFX_VOICES];
static unsigned char snd_fx_pri[RETRO_GFX_VOICES];
#ifdef RETRO_SOUND_SONG
static unsigned char snd_music_on;
static const unsigned char *snd_music_at[SND_TUNEV];
static unsigned char snd_music_wait[SND_TUNEV];
#endif

static unsigned char snd_fx_voice(unsigned char slot)
{
    return (unsigned char)(slot < RETRO_GFX_FX_VOICES ? RETRO_GFX_VOICES - RETRO_GFX_FX_VOICES + slot : SND_TUNEV - RETRO_GFX_SHARED_VOICES + (slot - RETRO_GFX_FX_VOICES));
}

static void retro_sfx(unsigned char id)
{
    unsigned char slot, voice, pick = 255, low = 255;
    if (snd_muted || id >= RETRO_SOUND_SFX_COUNT) return;
    for (slot = 0; slot < SND_CAND; ++slot) {
        voice = snd_fx_voice(slot);
        if (!snd_fx_at[voice]) { pick = voice; low = 0; break; }
        if (snd_fx_pri[voice] < low) { low = snd_fx_pri[voice]; pick = voice; }
    }
    if (pick == 255) return;
    if (snd_fx_at[pick] && low > snd_sfx_pri[id]) return;
    retro_gfx_tone(pick, 0, 0);
    snd_fx_at[pick] = snd_sfx[id];
    snd_fx_wait[pick] = 2;
    snd_fx_pri[pick] = snd_sfx_pri[id];
}

#ifdef RETRO_SOUND_SONG
static void retro_music(unsigned char on)
{
    unsigned char v;
    snd_music_on = on;
    for (v = 0; v < SND_TUNEV; ++v) {
        snd_music_at[v] = v < RETRO_SOUND_TUNES ? snd_songs[v] : 0;
        snd_music_wait[v] = 0;
        if (!on && !snd_fx_at[v]) retro_gfx_tone(v, 0, 0);
    }
}
#else
#define retro_music(on) ((void)0)
#endif

static void retro_sound_tick(void)
{
    unsigned char slot, v;
    if (snd_muted) return;
    for (slot = 0; slot < SND_CAND; ++slot) {
        v = snd_fx_voice(slot);
        if (!snd_fx_at[v]) continue;
        if (snd_fx_wait[v]) --snd_fx_wait[v];
        if (snd_fx_wait[v]) continue;
        if (snd_fx_at[v][0] == RETRO_SND_END) {
            snd_fx_at[v] = 0;
            retro_gfx_tone(v, 0, 0);
        } else {
            retro_gfx_tone((unsigned char)(v | RETRO_GFX_VOICE_FX), (unsigned char)(snd_fx_at[v][0] & 127), (unsigned char)(snd_fx_at[v][0] >> 7));
            snd_fx_wait[v] = snd_fx_at[v][1];
            snd_fx_at[v] += 2;
        }
    }
#ifdef RETRO_SOUND_SONG
    if (!snd_music_on) return;
    for (v = 0; v < SND_TUNEV && v < RETRO_SOUND_TUNES; ++v) {
        if (snd_music_wait[v]) --snd_music_wait[v];
        if (snd_music_wait[v]) continue;
        if (snd_music_at[v][0] == RETRO_SND_END) snd_music_at[v] = snd_songs[v];
        if (!snd_fx_at[v]) snd_note(v, snd_music_at[v][0]);
        snd_music_wait[v] = snd_music_at[v][1];
        snd_music_at[v] += 2;
    }
#endif
}

#else

/* Two voices: voice 0 plays the tune, voice 1 the effects. */
static const unsigned char *snd_fx_at;
static unsigned char snd_fx_wait;
#ifdef RETRO_SOUND_SONG
static unsigned char snd_music_on;
static const unsigned char *snd_music_at;
static unsigned char snd_music_wait;
#endif

static void retro_sfx(unsigned char id)
{
    if (snd_muted || id >= RETRO_SOUND_SFX_COUNT) return;
    snd_fx_at = snd_sfx[id];
    snd_fx_wait = 0;
}

#ifdef RETRO_SOUND_SONG
static void retro_music(unsigned char on)
{
    snd_music_on = on;
    snd_music_at = snd_song;
    snd_music_wait = 0;
    if (!on) retro_gfx_tone(0, 0, 0);
}
#else
#define retro_music(on) ((void)0)
#endif

static void retro_sound_tick(void)
{
    if (snd_muted) return;
    if (snd_fx_at) {
        if (snd_fx_wait) --snd_fx_wait;
        if (!snd_fx_wait) {
            if (snd_fx_at[0] == RETRO_SND_END) {
                snd_fx_at = 0;
                retro_gfx_tone(1, 0, 0);
            } else {
                snd_note(1, snd_fx_at[0]);
                snd_fx_wait = snd_fx_at[1];
                snd_fx_at += 2;
            }
        }
    }
#ifdef RETRO_SOUND_SONG
    if (snd_music_on) {
        if (snd_music_wait) --snd_music_wait;
        if (!snd_music_wait) {
            if (snd_music_at[0] == RETRO_SND_END) snd_music_at = snd_song;
            snd_note(0, snd_music_at[0]);
            snd_music_wait = snd_music_at[1];
            snd_music_at += 2;
        }
    }
#endif
}

#endif

/* Filters the keys of retro_poll_key(): the mute key (M, or RETRO_SOUND_MUTE_KEY when a game uses M itself) toggles the
 * mute and is swallowed. */
static int retro_sound_key(int key)
{
    if (key == RETRO_SOUND_MUTE_KEY || key == RETRO_SOUND_MUTE_KEY - 32) {
        snd_muted = (unsigned char)!snd_muted;
#if RETRO_GFX_VOICES == 1
        if (snd_muted) retro_gfx_tone(0, 0, 0);
#elif defined(RETRO_SOUND_MULTI) && RETRO_GFX_VOICES >= 3
        if (snd_muted) {
            unsigned char v;
            for (v = 0; v < RETRO_GFX_VOICES; ++v) { retro_gfx_tone(v, 0, 0); snd_fx_at[v] = 0; }
        }
#elif RETRO_GFX_VOICES > 1
        if (snd_muted) {
            retro_gfx_tone(0, 0, 0);
            retro_gfx_tone(1, 0, 0);
            snd_fx_at = 0;
        }
#endif
        return 0;
    }
    return key;
}

/* Every presented frame advances the tune and every polled key passes the mute filter, wherever a game calls them:
 * retro_gfx_present() and retro_gfx_poll_key() are wrapped here (a macro does not expand itself again, so the call
 * inside still reaches the real function). A game only includes game_sound.h before its graphics header. */
#define retro_gfx_poll_key() retro_sound_key(retro_gfx_poll_key())
#if RETRO_GFX_VOICES
#if defined(__NES__)
/* NES games often take two or three video frames for one present(): the sequencer is stepped once for every frame
 * that has passed, so the tune keeps its tempo. */
#include "retro_nes.h"
static unsigned char snd_frame;
static void retro_sound_frames(void)
{
    unsigned char count = (unsigned char)(nes_frames - snd_frame);
    snd_frame = (unsigned char)(snd_frame + count);
    if (count > 4) count = 4; /* after a full redraw do not rush through the tune */
    while (count--) retro_sound_tick();
}
#define retro_gfx_present() (retro_gfx_present(), retro_sound_frames())
#elif defined(__SMS__)
/* The same on the Sega consoles, whose start-up code counts the video frames. */
#include "retro_sega.h"
static unsigned char snd_frame;
static void retro_sound_frames(void)
{
    unsigned char count = (unsigned char)((unsigned char)timer - snd_frame);
    snd_frame = (unsigned char)(snd_frame + count);
    if (count > 4) count = 4;
    while (count--) retro_sound_tick();
}
#define retro_gfx_present() (retro_gfx_present(), retro_sound_frames())
#elif defined(__LYNX__)
/* A Lynx game can take two or three video frames for one present(): the sequencer is stepped once for every frame
 * that has passed, so the tune keeps its tempo. */
#include <time.h>
static clock_t snd_clock;
static void retro_sound_frames(void)
{
    clock_t now = clock();
    unsigned char count = (unsigned char)(now - snd_clock);
    snd_clock = now;
    if (count > 4) count = 4; /* after a pause do not rush through the tune */
    while (count--) retro_sound_tick();
}
#define retro_gfx_present() (retro_gfx_present(), retro_sound_frames())
#else
#define retro_gfx_present() (retro_gfx_present(), retro_sound_tick())
#endif
#endif

#endif
