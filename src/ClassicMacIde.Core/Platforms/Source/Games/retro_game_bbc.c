/* Text backend for the BBC Micro and Master 128: MODE 7 (40 x 25 teletext) through the operating system calls. */
#include "retro_game.h"

static void vdu(unsigned char value)
{
    __A__ = value;
    __asm__("jsr $FFEE"); /* OSWRCH */
}

/* OSBYTE with A, X and Y; returns Y in the high byte and X in the low byte. */
static unsigned int osbyte(unsigned char a, unsigned char x, unsigned char y)
{
    static unsigned char number, low, high;
    number = a;
    low = x;
    high = y;
    __asm__("lda %v", number);
    __asm__("ldx %v", low);
    __asm__("ldy %v", high);
    __asm__("jsr $FFF4");
    __asm__("stx %v", low);
    __asm__("sty %v", high);
    return ((unsigned int)high << 8) | low;
}

void retro_clear(void)
{
    vdu(12);
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    vdu(31);
    vdu(x);
    vdu(y);
    while (*text) {
        vdu((unsigned char)*text++);
    }
}

int retro_poll_key(void)
{
    /* INKEY with no wait: Y = 0 and X = the character, or Y = 255 when no key is waiting (27 is Escape). */
    unsigned int result = osbyte(129, 0, 0);
    if ((result >> 8) == 27) {
        osbyte(126, 0, 0); /* acknowledge Escape */
        return 27;
    }
    return (result >> 8) == 0 ? (int)(result & 0xff) : 0;
}

int retro_open(const char *title)
{
    static const unsigned char cursor_off[] = { 23, 1, 0, 0, 0, 0, 0, 0, 0, 0 };
    unsigned char i;
    (void)title;
    osbyte(229, 1, 0); /* Escape is an ordinary key */
    vdu(22);
    vdu(7);
    for (i = 0; i < sizeof(cursor_off); ++i) vdu(cursor_off[i]);
    return 1;
}

void retro_close(void)
{
    retro_clear();
    osbyte(229, 0, 0);
}

void retro_wait_frame(void)
{
    osbyte(19, 0, 0);
}

void retro_beep(void)
{
    vdu(7);
}

#include "retro_text_cells.h"
