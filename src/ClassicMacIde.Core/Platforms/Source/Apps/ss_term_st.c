/*
 * ss_term_st.c - terminal layer for the Atari ST and STE (TOS VT52 console): 80 columns on the monochrome monitor, or
 * in medium resolution on a colour monitor. Keys: cursor keys, Return, Esc, Backspace, Delete and Clr Home.
 */
#include <mint/osbind.h>
#include "ss_term.h"

static short old_rez, old_paper, old_ink;

static void out(char c)
{
    Cconout((unsigned char)c);
}

static void escape(char code)
{
    out(27);
    out(code);
}

void term_init(void)
{
    old_rez = Getrez();
    if (old_rez == 0) {
        /* Medium resolution writes text in colour 3, which the low resolution palette has in yellow. */
        Setscreen((void *)-1L, (void *)-1L, 1);
        old_paper = Setcolor(0, -1);
        old_ink = Setcolor(3, -1);
        Setcolor(0, 0x777);
        Setcolor(3, 0x000);
    }
    Cursconf(0, 0);
    escape('w');                    /* no line wrap */
    term_clear();
}

void term_done(void)
{
    term_clear();
    escape('v');
    if (old_rez == 0) {
        Setcolor(0, old_paper);
        Setcolor(3, old_ink);
        Setscreen((void *)-1L, (void *)-1L, 0);
    }
    Cursconf(1, 0);
}

int term_width(void) { return 80; }

int term_height(void) { return 25; }

void term_clear(void)
{
    escape('E');
}

void term_at(int x, int y, const char *text, int inverse)
{
    escape('Y');
    out((char)(y + 32));
    out((char)(x + 32));
    if (inverse) escape('p');
    while (*text) out(*text++);
    if (inverse) escape('q');
}

int term_key(void)
{
    long key = Bconin(2);
    int scan = (int)((key >> 16) & 0xFF), ascii = (int)(key & 0xFF);
    switch (scan) {
    case 0x48: return K_UP;
    case 0x50: return K_DOWN;
    case 0x4B: return K_LEFT;
    case 0x4D: return K_RIGHT;
    case 0x47: return K_HOME;
    default: break;
    }
    if (ascii == 8 || ascii == 127) return K_BS;
    if (ascii == 27) return K_ESC;
    if (ascii == 13 || ascii == 10) return K_ENTER;
    return ascii;
}

const char *term_name(void)
{
    return "ATARI ST";
}
