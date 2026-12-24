/*
 * Text backend for the Osborne 1 (CP/M 2.2): the console codes of its BIOS on the 52 x 24 screen. The game grid is
 * centred across the screen and starts at the top, because some games use all 24 rows. Keys and characters go
 * through BDOS direct console I/O, so ^S and ^C are ordinary keys.
 */
#include <cpm.h>
#include "retro_game.h"

#define LEFT 6

static void out(unsigned char value)
{
    bdos(CPM_DCIO, value);
}

/* About a sixtieth of a second at 4 MHz (26 cycles a turn); CP/M has no frame timer. */
static void delay(void) __naked
{
#asm
    ld   bc,2560
osb_wait:
    dec  bc
    ld   a,b
    or   c
    jr   nz,osb_wait
    ret
#endasm
}

void retro_clear(void)
{
    out(0x1a);
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    out(0x1b);
    out('=');
    out((unsigned char)(y + 32));
    out((unsigned char)(x + LEFT + 32));
    while (*text) {
        out((unsigned char)*text++);
    }
}

int retro_poll_key(void)
{
    return bdos(CPM_DCIO, 0xff) & 0xff;
}

int retro_open(const char *title)
{
    (void)title;
    retro_clear();
    return 1;
}

void retro_close(void)
{
    retro_clear();
}

void retro_wait_frame(void)
{
    delay();
}

void retro_beep(void)
{
    out(7);
}

#include "retro_text_cells.h"
