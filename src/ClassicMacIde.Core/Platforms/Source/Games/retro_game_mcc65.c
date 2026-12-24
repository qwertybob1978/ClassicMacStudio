/* Text backend for the other cc65 machines: Commodore PET, Plus/4 and C16, Oric. 40 columns through conio. */
#include <conio.h>
#include <time.h>
#if defined(__PLUS4__) || defined(__C16__)
#include <peekpoke.h>
#endif
#include "retro_game.h"

void retro_clear(void)
{
    clrscr();
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    cputsxy(x, y, text);
}

int retro_poll_key(void)
{
    return kbhit() ? (unsigned char)cgetc() : 0;
}

int retro_open(const char *title)
{
    (void)title;
    cursor(0);
    return 1;
}

void retro_close(void)
{
    retro_clear();
    cursor(1);
}

void retro_wait_frame(void)
{
    clock_t start = clock();
    while (clock() == start) {
    }
}

void retro_beep(void)
{
#if defined(__PLUS4__) || defined(__C16__)
    /* TED voice 1: a short tone at full volume. */
    unsigned char frame;
    POKE(0xFF0E, 0x50);
    POKE(0xFF12, (PEEK(0xFF12) & 0xFC) | 0x03);
    POKE(0xFF11, 0x18);
    for (frame = 0; frame < 5; ++frame) retro_wait_frame();
    POKE(0xFF11, 0);
#else
    /* The PET's CB2 speaker and the Oric's sound chip are not driven. */
#endif
}

#include "retro_text_cells.h"
