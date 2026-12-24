/* ss_term_trs80.c - terminal layer for the TRS-80 Model 4 and 4P: the native 80 x 24 screen. */
#include "ss_term.h"
#include "trs80m4.h"

void term_init(void)
{
    m4_init(80);
    m4_inverse_mode(1);
}

void term_done(void)
{
    m4_inverse_mode(0);
    m4_clear();
    m4_text(28, 11, "PRESS RESET TO RESTART", 0);
}

int term_width(void)
{
    return 80;
}

int term_height(void)
{
    return 24;
}

void term_clear(void)
{
    m4_clear();
}

void term_at(int x, int y, const char *text, int inverse)
{
    m4_text((unsigned char)x, (unsigned char)y, text, (unsigned char)inverse);
}

int term_key(void)
{
    int key;
#ifdef SS_DEMO
    /* Test builds only: scripted keystrokes (term key codes) are returned before the real keyboard is read. */
#include "ss_demo.h"
    static const char *demo = SS_DEMO_KEYS;
    if (*demo != 0) { return (unsigned char)*demo++; }
#endif
    key = m4_wait_key();
    switch (key) {
    case M4_KEY_UP: return K_UP;
    case M4_KEY_DOWN: return K_DOWN;
    case M4_KEY_LEFT: return K_LEFT;
    case M4_KEY_RIGHT: return K_RIGHT;
    case M4_KEY_BACK: return K_BS;
    case M4_KEY_CLEAR: return K_HOME;
    case M4_KEY_BREAK: return K_ESC;
    default: return key;
    }
}

const char *term_name(void)
{
    return "TRS-80 MODEL 4";
}
