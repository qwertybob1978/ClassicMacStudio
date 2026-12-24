/*
 * ss_term_zx.c - the terminal layer of the text applications on the ZX Spectrum (Z88DK), 32 x 24 characters.
 *
 * It writes straight into the display file with the font of the Spectrum ROM, so inverse video and a fixed position
 * need no terminal codes, and it reads the keyboard matrix itself: cursor keys are CAPS SHIFT + 5 6 7 8, DELETE is
 * CAPS SHIFT + 0, ESC (cancel / menu) is BREAK (CAPS SHIFT + SPACE), and SYMBOL SHIFT gives the punctuation printed
 * in red on the keys.
 */
#include <string.h>
#include "ss_term.h"

#define COLS 32
#define LINES 24
#define ATTR 0x38              /* black ink on white paper */

static unsigned char inport(unsigned int port) __z88dk_fastcall
{
#asm
    ld b,h
    ld c,l
    in l,(c)
    ld h,0
#endasm
}

static void wait_frame(void)
{
#asm
    ei
    halt
#endasm
}

static void draw_char(unsigned char x, unsigned char y, unsigned char ch, unsigned char inverse)
{
    unsigned char *screen = (unsigned char *)(0x4000 + ((y & 0x18) << 8) + ((y & 7) << 5) + x);
    const unsigned char *glyph;
    unsigned char line, mask = inverse ? 0xFF : 0;
    if (ch < 32 || ch > 127) { ch = '?'; }
    glyph = (const unsigned char *)(0x3D00 + ((unsigned int)(ch - 32) << 3));
    for (line = 0; line < 8; line++) {
        *screen = (unsigned char)(glyph[line] ^ mask);
        screen += 256;
    }
}

void term_clear(void)
{
    memset((void *)0x4000, 0, 6144);
    memset((void *)0x5800, ATTR, 768);
}

void term_init(void)
{
#asm
    ld a,7
    out (254),a
#endasm
    term_clear();
}

void term_done(void)
{
    term_clear();
}

void term_mixed_case(void)
{
}

int term_width(void) { return COLS; }

int term_height(void) { return LINES; }

void term_at(int x, int y, const char *text, int inverse)
{
    while (*text && x < COLS) {
        draw_char((unsigned char)x, (unsigned char)y, (unsigned char)*text, (unsigned char)inverse);
        ++text;
        ++x;
    }
}

/* The eight half rows: the port of each and the characters of its five keys, plain and with SYMBOL SHIFT. */
static const unsigned int ports[8] = { 0xFEFE, 0xFDFE, 0xFBFE, 0xF7FE, 0xEFFE, 0xDFFE, 0xBFFE, 0x7FFE };
static const char plain[8][6] = { "\001zxcv", "asdfg", "qwert", "12345", "09876", "poiuy", "\rlkjh", " \002mnb" };
static const char symbol[8][6] = { "\001:\0?/", "~|\\{}", "\0\0\0<>", "!@#$%", "_)('&", "\";\0][", "\r=+-^", " \002.,*" };

/* One scan of the keyboard: the key code, or 0 when nothing (or only a shift key) is down. */
static int scan(void)
{
    unsigned char row, bit, state;
    unsigned char caps, sym;
    char c;
    caps = (unsigned char)!(inport(ports[0]) & 1);
    sym = (unsigned char)!(inport(ports[7]) & 2);
    for (row = 0; row < 8; row++) {
        state = (unsigned char)~inport(ports[row]);
        for (bit = 0; bit < 5; bit++) {
            if (!(state & (1 << bit))) { continue; }
            if ((row == 0 && bit == 0) || (row == 7 && bit == 1)) { continue; }
            c = sym ? symbol[row][bit] : plain[row][bit];
            if (c == 0) { continue; }
            if (caps) {
                if (c == ' ') { return K_ESC; }
                if (c == '5') { return K_LEFT; }
                if (c == '6') { return K_DOWN; }
                if (c == '7') { return K_UP; }
                if (c == '8') { return K_RIGHT; }
                if (c == '0') { return K_BS; }
                if (c >= 'a' && c <= 'z') { c = (char)(c - 32); }
            }
            if (c == '\r') { return K_ENTER; }
            return (unsigned char)c;
        }
    }
    return 0;
}

/* The key that was just pressed (with auto repeat while it stays down), or 0; call once a frame. */
static int next_key(void)
{
    static int last = 0;
    static unsigned char held = 0;
    int key = scan();
    if (key != last) {
        last = key;
        held = 0;
        return key;
    }
    if (key != 0 && ++held >= 25) {
        held = 22;                 /* auto repeat after half a second, then about 16 per second */
        return key;
    }
    return 0;
}

int term_poll(void)
{
    wait_frame();
    return next_key();
}

int term_key(void)
{
    int key;
#ifdef SS_DEMO
    /* Test builds only: scripted keystrokes are returned before the real keyboard is read. */
#include "ss_demo.h"
    static const char *demo = SS_DEMO_KEYS;
    if (*demo != 0) { return (unsigned char)*demo++; }
#endif
    do {
        key = term_poll();
    } while (key == 0);
    return key;
}

const char *term_name(void)
{
    return "ZX SPECTRUM";
}
