/* ss_term_sorcerer.c - terminal layer for the Exidy Sorcerer: the 64 x 30 screen in memory. Inverse video is made of
 * programmable characters: codes 128-223 hold the ROM shapes of ASCII 32-127, inverted. */
#include <string.h>
#include "ss_term.h"
#include "sorcerer_screen.h"

void term_init(void)
{
    unsigned int from = SORC_ROM_FONT + 32 * 8;
    unsigned int to = SORC_PCG;
    unsigned int i;
    for (i = 0; i < 96 * 8; ++i) {
        *(unsigned char *)(to + i) = (unsigned char)~*(unsigned char *)(from + i);
    }
    sorc_clear();
}

void term_done(void)
{
    sorc_clear();
}

void term_mixed_case(void)
{
}

int term_width(void)
{
    return SORC_COLS;
}

int term_height(void)
{
    return SORC_ROWS;
}

void term_clear(void)
{
    sorc_clear();
}

void term_at(int x, int y, const char *text, int inverse)
{
    unsigned char c;
    while (*text && x < SORC_COLS) {
        c = (unsigned char)*text++;
        if (inverse && c >= 32 && c < 128) c = (unsigned char)(c + 96);
        sorc_put((unsigned char)x, (unsigned char)y, c);
        ++x;
    }
}

int term_key(void)
{
    int key;
    do {
        key = sorc_key();
    } while (!key);
    switch (key) {
    case 8:
    case 127: return K_BS;
    case 27: return K_ESC;
    case 5: return K_UP;                /* WordStar diamond: CTRL with E, X, S, D */
    case 24: return K_DOWN;
    case 19: return K_LEFT;
    case 4: return K_RIGHT;
    default: return key;
    }
}

const char *term_name(void)
{
    return "EXIDY SORCERER";
}
