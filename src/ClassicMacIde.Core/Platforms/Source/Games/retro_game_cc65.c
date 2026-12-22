/* Text backend shared by the Commodore 64 and Apple II cc65 targets. */
#include <conio.h>
#if defined(__C128__)
#include <c128.h>
#elif defined(__C64__)
#include <c64.h>
#else
#include <apple2.h>
#endif
#include "retro_game.h"

#ifdef HCM_C128_80
static unsigned previous_mode;
#endif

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
#ifdef HCM_C128_80
    previous_mode = videomode(VIDEOMODE_80COL);
#endif
    return 1;
}

void retro_close(void)
{
    retro_clear();
#ifdef HCM_C128_80
    videomode(previous_mode);
#endif
}

void retro_wait_frame(void)
{
    waitvsync();
}

void retro_beep(void)
{
#if defined(__C64__)
    unsigned char frame;
    SID.v1.freq = 0x2000;
    SID.v1.ad = 0;
    SID.v1.sr = 0xf0;
    SID.amp = 8;
    SID.v1.ctrl = 0x11;
    for (frame = 0; frame < 5; ++frame) retro_wait_frame();
    SID.v1.ctrl = 0;
    SID.amp = 0;
#else
    /* Apple II Monitor BELLI. */
    __asm__("jsr $FBDD");
#endif
}

#include "retro_text_cells.h"
