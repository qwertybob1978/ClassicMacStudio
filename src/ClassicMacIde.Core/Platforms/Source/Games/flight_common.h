/* Small helpers shared by the flight games: a seeded random number, number formatting, centred text, the frame
 * pace and the frame counter of the native 1-bit editions. */
#ifndef CMS_FLIGHT_COMMON_H
#define CMS_FLIGHT_COMMON_H

#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "flight_edition.h"
#if FLIGHT_MONO
#include "flight_mono.h"
#endif
#if defined(RETRO_FPS) && FLIGHT_MONO && !defined(RETRO_TEST_HOOKS)
#if defined(__DOS__)
#include <i86.h>
#else
#include <Events.h>
#endif
#endif

#define FLIGHT_COLS (FLIGHT_W / 8)
#define FLIGHT_ROWS (FLIGHT_H / 8)

static unsigned short flight_seed = 7411;

static unsigned short flight_random(unsigned short range)
{
    flight_seed = (unsigned short)(flight_seed * 25173u + 13849u);
    return range ? (unsigned short)((flight_seed >> 3) % range) : 0;
}

/* Appends text and returns the new end. */
static char *flight_add(char *at, const char *text)
{
    while (*text) *at++ = *text++;
    *at = 0;
    return at;
}

static char *flight_add_number(char *at, long value)
{
    char digits[12];
    unsigned char n = 0;
    unsigned long v;
    if (value < 0) { *at++ = '-'; value = -value; }
    v = (unsigned long)value;
    do { digits[n++] = (char)('0' + v % 10); v /= 10; } while (v);
    while (n) *at++ = digits[--n];
    *at = 0;
    return at;
}

/* Text padded with blanks to a width, so a shorter value erases a longer one. */
static void flight_field(unsigned char col, unsigned char row, unsigned char color, const char *text, unsigned char width)
{
    char line[48];
    unsigned char i = 0;
    while (text[i] && i < width && i < 47) { line[i] = text[i]; ++i; }
    while (i < width && i < 47) line[i++] = ' ';
    line[i] = 0;
    retro_gfx_text(col, row, color, line);
}

static void flight_center(unsigned char row, unsigned char color, const char *text)
{
    retro_gfx_text((unsigned char)((FLIGHT_COLS - (short)strlen(text)) / 2), row, color, text);
}

/* The games are played with the keyboard: the DOS colour editions show no mouse pointer. */
static void flight_no_pointer(void)
{
#if defined(__DOS__) && !FLIGHT_MONO
    retro_gfx_mouse_show(0);
#endif
}

/* Shows the frame. Machines that draw faster than the game is meant to run wait for one more refresh. */
static void flight_present(void)
{
#if defined(RETRO_FPS) && FLIGHT_MONO && !defined(RETRO_TEST_HOOKS)
    static unsigned long start;
    static unsigned short frames;
    static char label[12] = "FPS --.-";
    unsigned long now, per_second;
#if defined(__DOS__)
    now = *(volatile unsigned long __far *)MK_FP(0x40, 0x6C);
    per_second = 182;           /* ticks in ten seconds */
#else
    now = TickCount();
    per_second = 600;
#endif
    ++frames;
    if (now - start >= (per_second == 182 ? 36UL : 120UL)) {
        unsigned long tenths = (unsigned long)frames * per_second / (now - start);
        char *at = flight_add(label, "FPS ");
        at = flight_add_number(at, (long)(tenths / 10));
        at = flight_add(at, ".");
        flight_add_number(at, (long)(tenths % 10));
        start = now;
        frames = 0;
    }
    flight_field(FLIGHT_COLS - 9, 0, RETRO_WHITE, label, 9);
#endif
    retro_gfx_present();
#if !defined(RETRO_TEST_HOOKS) && !defined(RETRO_FPS)
    retro_gfx_present();
#endif
}

#endif
