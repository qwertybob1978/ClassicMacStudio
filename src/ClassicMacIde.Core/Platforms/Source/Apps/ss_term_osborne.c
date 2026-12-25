/*
 * ss_term_osborne.c - terminal layer for the Osborne 1 (CP/M 2.2): 52 x 24, positioned with ESC = row column, the
 * selected cell and the title underlined (the console has no reverse video). The arrow keys send ^K ^J ^H ^L; the
 * left arrow also deletes while a line is being typed, because the spreadsheet treats both alike there.
 */
#include <cpm.h>
#include "ss_term.h"

static void out(char c)
{
    bdos(CPM_DCIO, (unsigned char)c);
}

static void escape(char c)
{
    out(0x1B);
    out(c);
}

void term_init(void)
{
    term_clear();
}

void term_mixed_case(void)
{
}

void term_done(void)
{
    term_clear();
}

int term_width(void) { return 52; }

int term_height(void) { return 24; }

void term_clear(void)
{
    out(0x1A);
}

void term_at(int x, int y, const char *text, int inverse)
{
    escape('=');
    out((char)(y + 32));
    out((char)(x + 32));
    if (inverse) escape('l');       /* start underline */
    while (*text) out(*text++);
    if (inverse) escape('m');       /* end underline */
}

int term_key(void)
{
    int k;
    do { k = bdos(CPM_DCIO, 0xFF) & 0xFF; } while (k == 0);
    switch (k) {
    case 0x0B: case 0x05: return K_UP;      /* up arrow, ^E */
    case 0x0A: case 0x18: return K_DOWN;    /* down arrow, ^X */
    case 0x08: case 0x13: return K_LEFT;    /* left arrow, ^S */
    case 0x0C: case 0x04: return K_RIGHT;   /* right arrow, ^D */
    case 0x7F: return K_BS;
    case 0x1B: return K_ESC;
    default: return k;
    }
}

const char *term_name(void)
{
    return "OSBORNE 1";
}
