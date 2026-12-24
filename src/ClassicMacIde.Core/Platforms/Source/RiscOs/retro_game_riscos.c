/* RISC OS backend of retro_game.h: the 40 x 16 grid of 8 x 8 cells on a 320 x 128 canvas in a 256-colour mode. */
#include <string.h>
#include "retro_game.h"
#include "riscos.h"
#include "riscos_screen.h"
#include "riscos_font.h"

static unsigned char canvas[128][320];
static int changed;
static const unsigned char palette[16][3] = { {0, 0, 0}, {0xff, 0xff, 0xff} };

static void retro_pixel(unsigned short x, unsigned short y, int on)
{
    if (x < 320 && y < 128) { canvas[y][x] = (unsigned char)(on != 0); changed = 1; }
}

#include "retro_bitmap.h"

static void show(void)
{
    if (changed) riscos_screen_show(&canvas[0][0]);
    changed = 0;
}

int retro_open(const char *title)
{
    (void)title;
    memset(canvas, 0, sizeof canvas);
    if (!riscos_screen_open(320, 128, palette)) return 0;
    riscos_sound_open();
    changed = 1;
    return 1;
}

void retro_close(void)
{
    riscos_screen_close();
}

void retro_clear(void)
{
    memset(canvas, 0, sizeof canvas);
    changed = 1;
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    unsigned char row, column, glyph;
    if (y >= 16) return;
    for (; *text && x < 40; ++text, ++x) {
        glyph = (unsigned char)*text;
        if (glyph < 32 || glyph > 126) glyph = '?';
        for (row = 0; row < 8; ++row)
            for (column = 0; column < 8; ++column)
                retro_pixel((unsigned short)(x * 8 + column), (unsigned short)(y * 8 + row), riscos_font[glyph - 32][row] & (0x80 >> column));
    }
}

void retro_wait_frame(void)
{
    riscos_wait_vsync();
    show();
}

void retro_beep(void)
{
    riscos_sound(1, 72, 3);
}

int retro_poll_key(void)
{
    static const int arrows[4] = { 'a', 'd', 's', 'w' };
    int key;
    show();
    key = riscos_inkey();
    if (key >= 136 && key <= 139) return arrows[key - 136];
    if (key == 127) return 8;
    return key < 0 || key >= 128 ? 0 : key;
}
