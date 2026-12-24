/* Text backend of retro_game.h for the Atari 8-bit (cc65 conio): the 40 x 16 grid in the 40 x 24 text screen. */
#include <conio.h>
#include <atari.h>
#include "retro_game.h"

#define BYTE(address) (*(volatile unsigned char *)(address))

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
    return kbhit() ? cgetc() : 0;
}

int retro_open(const char *title)
{
    (void)title;
    cursor(0);
    clrscr();
    return 1;
}

void retro_close(void)
{
    retro_clear();
}

void retro_wait_frame(void)
{
    unsigned char frame = BYTE(0x14);
    while (BYTE(0x14) == frame) {}
}

void retro_beep(void)
{
    unsigned char frame;
    BYTE(0xD20F) = 3;
    BYTE(0xD200) = 60;
    BYTE(0xD201) = 0xA8;
    for (frame = 0; frame < 5; ++frame) retro_wait_frame();
    BYTE(0xD201) = 0;
}

#include "retro_text_cells.h"
