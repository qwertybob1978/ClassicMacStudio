#include <conio.h>
#include <dos.h>
#include <i86.h>
#include "retro_game.h"
#include "hgc_asm.h"

int retro_open(const char *title)
{
    (void)title;
    hgc_asm_set_mode();
    hgc_asm_set_page(0);
    return 1;
}

void retro_close(void)
{
    nosound();
    hgc_asm_shutdown();
}

void retro_clear(void)
{
    hgc_asm_clear(0);
}

static void retro_pixel(unsigned short x, unsigned short y, int on)
{
    hgc_asm_pixel(x, y, (unsigned short)on, 0);
}

#include "retro_bitmap.h"

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    /* IBM PC BIOS 8x8 glyphs for the first 128 character codes. */
    const unsigned char __far *font = (const unsigned char __far *)MK_FP(0xf000, 0xfa6e);
    unsigned char glyph[8];
    unsigned char row, code;

    while (*text && x < 40) {
        code = (unsigned char)*text++;
        if (code >= 128) code = '?';
        for (row = 0; row < 8; ++row) glyph[row] = font[code * 8u + row];
        retro_tile(x++, y, glyph, ' ');
    }
}

void retro_wait_frame(void)
{
    hgc_asm_wait_vsync();
}

void retro_beep(void)
{
    sound(880);
    delay(80);
    nosound();
}

int retro_poll_key(void)
{
    int key;
    if (!kbhit()) return 0;
    key = getch();
    if (key == 0) {
        (void)getch();
        return 0;
    }
    return key == 27 ? RETRO_QUIT : key;
}
