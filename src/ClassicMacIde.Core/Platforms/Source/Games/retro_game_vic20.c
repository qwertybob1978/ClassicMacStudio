/* Text backend of retro_game.h for the VIC-20 (cc65 conio). The screen is 22 x 23: games built for it keep their
 * lines within 22 columns, and anything further right is cut off. Tiles are characters in colour. */
#include <conio.h>
#include <vic20.h>
#include "retro_game.h"

#define COLUMNS 22

void retro_clear(void)
{
    clrscr();
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    if (x >= COLUMNS) return;
    gotoxy(x, y);
    while (*text && x < COLUMNS) {
        cputc(*text++);
        ++x;
    }
}

void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)rows;
    if (x >= COLUMNS || y >= 16) return;
    textcolor(fallback == '#' ? COLOR_BLUE : fallback == '$' ? COLOR_RED : fallback == '.' ? COLOR_GREEN :
              fallback == '*' ? COLOR_PURPLE : COLOR_BLACK);
    cputcxy(x, y, fallback);
    textcolor(COLOR_BLACK);
}

void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    if (fallback) retro_tile(x, y, rows, fallback);
}

int retro_poll_key(void)
{
    return kbhit() ? cgetc() : 0;
}

int retro_open(const char *title)
{
    (void)title;
    bgcolor(COLOR_WHITE);
    textcolor(COLOR_BLACK);
    clrscr();
    return 1;
}

void retro_close(void)
{
    clrscr();
}

void retro_wait_frame(void)
{
    waitvsync();
}

void retro_beep(void)
{
    unsigned char frame;
    VIC.volume_color = (unsigned char)((VIC.volume_color & 0xF0) | 8);
    VIC.voice2 = 225;
    for (frame = 0; frame < 5; ++frame) waitvsync();
    VIC.voice2 = 0;
}
