/* Text backend of the portable game layer for MSX1 and MSX2: the 40 x 24 screen 0, keyboard and joystick port 1.
 * Cursor keys and the stick give w, a, s, d; Return and button A give a space, button B gives 'e'. */
#include "retro_game.h"
#include "retro_msx_text.h"
#include "retro_msx_keys.h"

void retro_clear(void)
{
    msx_text_clear();
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    msx_text_put(x, y, text, 0);
}

int retro_poll_key(void)
{
    static unsigned char joy_previous;
    unsigned char joy, fresh;
    unsigned int key = msx_read_event();
    if (key) {
        switch (key) {
        case MSX_KEY_UP: return 'w';
        case MSX_KEY_DOWN: return 's';
        case MSX_KEY_LEFT: return 'a';
        case MSX_KEY_RIGHT: return 'd';
        case MSX_KEY_STOP: return RETRO_QUIT;
        case 13: return ' ';
        default: return (int)key;
        }
    }
    joy = msx_joystick(0);
    fresh = (unsigned char)(joy & ~joy_previous);
    joy_previous = joy;
    if (fresh & 1) return 'w';
    if (fresh & 2) return 's';
    if (fresh & 4) return 'a';
    if (fresh & 8) return 'd';
    if (fresh & 16) return ' ';
    if (fresh & 32) return 'e';
    return 0;
}

int retro_open(const char *title)
{
    unsigned char i;
    (void)title;
    msx_ei();
    for (i = 0; i < 9; ++i) msx_previous[i] = msx_key_row(i);
    msx_text_open();
    return 1;
}

/* A cartridge program cannot return to BASIC and MSX-DOS would need the screen rebuilt through the BIOS: restart. */
void retro_close(void)
{
    msx_di();
    __asm__("jp 0");
}

void retro_wait_frame(void)
{
    msx_wait_frame();
}

void retro_beep(void)
{
    unsigned char i;
    msx_psg(7, 0xBE);
    msx_psg(0, 254);
    msx_psg(1, 0);
    msx_psg(8, 12);
    for (i = 0; i < 5; ++i) msx_wait_frame();
    msx_psg(8, 0);
}

#include "retro_text_cells.h"
