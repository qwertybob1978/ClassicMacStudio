/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* Plain stream output through the C library: the host compiler, sim65, z88dk-ticks, and any machine where only
 * stdio is wanted. LOCATE, COLOR, BEEP and CLS cannot move a stream; with -DRCON_TRACE they are written as marks,
 * which is how the tests check them. With -DRCON_SCRIPT the keys come from rcon_script.h instead of the keyboard. */
#include <stdio.h>
#include <stdlib.h>
#include "retro_console_hw.h"

#ifndef RCON_COLUMNS
#define RCON_COLUMNS 80
#endif
#ifndef RCON_ROWS
#define RCON_ROWS 25
#endif

#ifdef RCON_SCRIPT
#include "rcon_script.h"
static unsigned int script_at;
#else
#include <time.h>
static time_t started;
#endif

#ifdef RCON_TRACE
static void number(unsigned int value)
{
    if (value >= 10) number(value / 10);
    putchar('0' + value % 10);
}

static void mark(const char *name, unsigned int a, unsigned int b)
{
    putchar('<');
    while (*name) putchar(*name++);
    putchar(' ');
    number(a);
    putchar(',');
    number(b);
    putchar('>');
}
#endif

static void text(const char *s)
{
    while (*s) putchar(*s++);
}

void rcon_hw_open(void)
{
#ifndef RCON_SCRIPT
    started = time(NULL);
#endif
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    (void)column;
    (void)row;
    fflush(stdout);
}

unsigned char rcon_hw_columns(void)
{
    return RCON_COLUMNS;
}

unsigned char rcon_hw_rows(void)
{
    return RCON_ROWS;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    (void)column;
    (void)row;
    putchar(c);
}

void rcon_hw_newline(unsigned char from_row)
{
    (void)from_row;
    putchar('\n');
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
#ifdef RCON_TRACE
    mark("at", column, row);
#else
    (void)column;
    (void)row;
#endif
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    (void)column;
    (void)row;
    if (visible) fflush(stdout);
}

void rcon_hw_clear(void)
{
    text("<cls>\n");
}

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
#ifdef RCON_TRACE
    mark("color", foreground, background);
#else
    (void)foreground;
    (void)background;
#endif
}

int rcon_hw_key(void)
{
#ifdef RCON_SCRIPT
    if (!rcon_script[script_at]) {
        /* A program that still waits for keys after the script has ended is stopped. */
        if (rcon_polls > 2000u) {
            text("<end of input>\n");
            exit(3);
        }
        return 0;
    }
    if (rcon_script[script_at] == '\n') {
        ++script_at;
        return RCON_KEY_ENTER;
    }
    return (unsigned char)rcon_script[script_at++];
#else
    int key = getchar();
    if (key == EOF) exit(3);
    return key == '\n' ? RCON_KEY_ENTER : key;
#endif
}

unsigned int rcon_hw_seconds(void)
{
#ifdef RCON_SCRIPT
    return 0;
#else
    return (unsigned int)(time(NULL) - started);
#endif
}

unsigned int rcon_hw_entropy(void)
{
#ifdef RCON_SCRIPT
    return 1;
#else
    return (unsigned int)time(NULL);
#endif
}

void rcon_hw_beep(void)
{
#ifdef RCON_TRACE
    text("<beep>");
#endif
}
