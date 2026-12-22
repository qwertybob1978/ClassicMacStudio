/* C128 CP/M Plus uses ADM-31 console control codes. */
#include <cpm.h>
#include "retro_game.h"

#if defined(RETRO_HCM) && defined(HCM_ANSI_TERMINAL)
#include <stdio.h>
#endif

void retro_clear(void)
{
#if defined(RETRO_HCM) && defined(HCM_ANSI_TERMINAL)
    printf("\033[2J\033[H");
#else
    bdos(CPM_WCON, 0x1a);
#endif
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
#if defined(RETRO_HCM) && defined(HCM_ANSI_TERMINAL)
    printf("\033[%u;%uH%s", (unsigned)y + 1, (unsigned)x + 1, text);
#else
    bdos(CPM_WCON, 0x1b);
    bdos(CPM_WCON, '=');
    bdos(CPM_WCON, y + 32);
    bdos(CPM_WCON, x + 32);
    while (*text) {
        bdos(CPM_WCON, (unsigned char)*text++);
    }
#endif
}

int retro_poll_key(void)
{
    /* Direct console I/O with 0xff reads a key without blocking or echo. */
    return bdos(CPM_DCIO, 0xff) & 0xff;
}

int retro_open(const char *title)
{
    (void)title;
    return 1;
}

void retro_close(void)
{
    retro_clear();
}

void retro_wait_frame(void)
{
    /* BDOS provides no portable frame timer. */
}

void retro_beep(void)
{
    bdos(CPM_WCON, 7);
}

#include "retro_text_cells.h"
