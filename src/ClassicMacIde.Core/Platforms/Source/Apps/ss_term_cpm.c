/*
 * ss_term_cpm.c - terminal layer for CP/M (Z88DK). The screen is a serial-style terminal driven by escape
 * sequences: ANSI/VT100 (the usual CP/M terminal) or ADM-31 (the console of the Commodore 128 in CP/M mode).
 * The program asks once which one to use. Keys: cursor keys (ANSI sequences or ^E ^X ^S ^D), RETURN, ESC, DEL.
 */
#include <cpm.h>
#include <string.h>
#include "ss_term.h"

static int ansi;

static void out(char c)
{
    bdos(CPM_WCON, (unsigned char)c);
}

static void outs(const char *text)
{
    while (*text) { out(*text++); }
}

static void out_num(int n)
{
    char tmp[6];
    int i = 0;
    do { tmp[i++] = (char)('0' + n % 10); n /= 10; } while (n > 0);
    while (i > 0) { out(tmp[--i]); }
}

static int poll(void)
{
    return bdos(CPM_DCIO, 0xFF) & 0xFF;
}

static int raw_key(void)
{
    int k;
    do { k = poll(); } while (k == 0);
    return k;
}

void term_init(void)
{
    int k;
    outs("\r\nSHEET  -  terminal type: 1 = ANSI/VT100, 2 = ADM-31 (Commodore 128 CP/M) [2]  ");
    k = raw_key();
    ansi = k == '1';
    term_clear();
}

void term_mixed_case(void)
{
}

void term_done(void)
{
    term_clear();
}

int term_width(void) { return 80; }

int term_height(void) { return 24; }

void term_clear(void)
{
    if (ansi) { outs("\033[2J\033[H"); }
    else { out(0x1A); }
}

static void goto_xy(int x, int y)
{
    if (ansi) {
        outs("\033[");
        out_num(y + 1);
        out(';');
        out_num(x + 1);
        out('H');
    } else {
        out(0x1B); out('='); out((char)(y + 32)); out((char)(x + 32));
    }
}

void term_at(int x, int y, const char *text, int inverse)
{
    goto_xy(x, y);
    if (inverse) { if (ansi) { outs("\033[7m"); } else { outs("\033G4"); } }
    outs(text);
    if (inverse) { if (ansi) { outs("\033[0m"); } else { outs("\033G0"); } }
}

int term_key(void)
{
    int k = raw_key(), k2;
    if (k == 0x1B) {
        long wait;
        k2 = 0;
        for (wait = 0; wait < 6000L && k2 == 0; wait++) { k2 = poll(); }
        if (k2 == '[' || k2 == 'O') {
            k2 = raw_key();
            if (k2 == 'A') { return K_UP; }
            if (k2 == 'B') { return K_DOWN; }
            if (k2 == 'C') { return K_RIGHT; }
            if (k2 == 'D') { return K_LEFT; }
            if (k2 == 'H') { return K_HOME; }
            return 0;
        }
        return K_ESC;
    }
    if (k == 0x7F || k == 0x08) { return K_BS; }
    if (k == 0x05 || k == 0x0B) { return K_UP; }      /* ^E (WordStar), ^K (ADM-3A up) */
    if (k == 0x18 || k == 0x0A) { return K_DOWN; }    /* ^X, ^J */
    if (k == 0x13) { return K_LEFT; }                 /* ^S */
    if (k == 0x04 || k == 0x0C) { return K_RIGHT; }   /* ^D, ^L */
    if (k == 0x1E) { return K_HOME; }                 /* ADM-3A home */
    if (k == 0x0D || k == 0x0A) { return K_ENTER; }
    return k;
}

const char *term_name(void)
{
    return "CP/M";
}
