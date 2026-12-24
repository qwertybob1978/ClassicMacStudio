/*
 * ss_term_msx.c - terminal layer of the spreadsheet for MSX1 and MSX2: the 40 x 24 text screen written directly to
 * the VDP (inverse characters for the cursor) and the keyboard matrix. Cursor keys, RETURN, BS or DEL, ESC, HOME.
 */
#include "ss_term.h"
#include "retro_msx_text.h"
#include "retro_msx_keys.h"

void term_init(void)
{
    unsigned char i;
    msx_ei();
    for (i = 0; i < 9; ++i) msx_previous[i] = msx_key_row(i);
    msx_text_open();
}

/* Back to MSX-DOS: a warm boot restores the screen. */
void term_done(void)
{
    __asm__("jp 0");
}

int term_width(void) { return MSX_COLS; }

int term_height(void) { return MSX_ROWS; }

void term_clear(void)
{
    msx_text_clear();
}

void term_at(int x, int y, const char *text, int inverse)
{
    msx_text_put((unsigned char)x, (unsigned char)y, text, (unsigned char)inverse);
}

int term_key(void)
{
    unsigned int key;
    do {
        msx_wait_frame();
        key = msx_read_event();
    } while (!key);
    switch (key) {
    case MSX_KEY_UP: return K_UP;
    case MSX_KEY_DOWN: return K_DOWN;
    case MSX_KEY_LEFT: return K_LEFT;
    case MSX_KEY_RIGHT: return K_RIGHT;
    case MSX_KEY_HOME: return K_HOME;
    case MSX_KEY_STOP:
    case 27: return K_ESC;
    case 8:
    case 127: return K_BS;
    case 13: return K_ENTER;
    default: return (int)key;
    }
}

const char *term_name(void)
{
    return "MSX";
}
