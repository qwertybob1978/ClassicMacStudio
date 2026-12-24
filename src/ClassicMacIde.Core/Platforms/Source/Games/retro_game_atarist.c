/* Atari ST / STE backend of retro_game.h (the character-cell games): a 40 x 16 grid of cells on the whole screen.
 * On a colour monitor a cell is 8 x 8 pixels in low resolution (yellow on black, centred). On a monochrome monitor
 * it is 16 x 16 pixels of the 640 x 400 screen (black on white), with the ROM 8 x 8 font doubled. */
#include <mint/osbind.h>
#include <string.h>
#include "retro_game.h"
#include "st_system.h"
#include "st_sound.h"

static unsigned char *screen_base;
static unsigned char mono, opened;

#define TOP_MONO 72                          /* (400 - 16 * 16) / 2 */
#define TOP_COLOR 36                         /* (200 - 16 * 8) / 2 */

/* One row of eight pixels (bit 7 leftmost) of the cell at (x, y); keep leaves the pixels already set. */
static void put_row(unsigned char x, unsigned char y, unsigned char row, unsigned char bits, unsigned char keep)
{
    if (mono) {
        /* 80 bytes per line: each pixel twice across and each row on two lines. */
        unsigned short wide = 0;
        unsigned char i, *line = screen_base + (TOP_MONO + y * 16 + row * 2) * 80 + x * 2;
        for (i = 0; i < 8; ++i)
            if (bits & (0x80 >> i)) wide |= (unsigned short)(0xC000u >> (i * 2));
        if (keep) wide |= (unsigned short)((line[0] << 8) | line[1]);
        line[0] = line[80] = (unsigned char)(wide >> 8);
        line[1] = line[81] = (unsigned char)wide;
    } else {
        unsigned char *line = screen_base + (TOP_COLOR + y * 8 + row) * 160 + (x >> 1) * 8 + (x & 1);
        line[0] = keep ? (unsigned char)(line[0] | bits) : bits;   /* plane 0 only: colour 1 on colour 0 */
        if (!keep) line[2] = line[4] = line[6] = 0;
    }
}

int retro_open(const char *title)
{
    (void)title;
    st_find_font();
    mono = (unsigned char)st_monochrome();
    screen_base = st_screen_start(0);
    if (!mono) {
        Setcolor(0, 0x000);
        Setcolor(1, (short)st_color(255, 255, 110));
    } else {
        Setcolor(0, 0x777);                  /* white paper, black ink */
    }
    opened = 1;
    st_input_start(0, 0, 0);
    retro_clear();
    return 1;
}

void retro_close(void)
{
    if (!opened) return;
    st_sound_off();
    st_input_stop();
    st_screen_stop();
    opened = 0;
}

void retro_clear(void)
{
    memset(screen_base, 0, 32000);
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    unsigned char row;
    if (y >= 16) return;
    for (; x < 40 && *text; ++x, ++text) {
        const unsigned char *glyph = st_font8 + (unsigned char)*text;
        for (row = 0; row < 8; ++row) put_row(x, y, row, glyph[row * st_font8_width], 0);
    }
}

static void bitmap(unsigned char x, unsigned char y, const unsigned char rows[8], int transparent)
{
    unsigned char row;
    if (x >= 40 || y >= 16) return;
    for (row = 0; row < 8; ++row) put_row(x, y, row, rows[row], (unsigned char)transparent);
}

void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)fallback;
    bitmap(x, y, rows, 0);
}

void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)fallback;
    bitmap(x, y, rows, 1);
}

void retro_wait_frame(void)
{
    Vsync();
}

void retro_beep(void)
{
    short i;
    st_tone(2, 72, 0, 13);
    for (i = 0; i < 8; ++i) Vsync();
    st_tone(2, 0, 0, 0);
}

unsigned char retro_st_joystick(void) { return st_joy_state; }

int retro_poll_key(void)
{
    unsigned short key = st_read_key();
    unsigned char scan = (unsigned char)(key >> 8), ascii = (unsigned char)key;
    if (!key) return st_joy_key();
    switch (scan) {
    case 0x48: return 'w';
    case 0x50: return 's';
    case 0x4B: return 'a';
    case 0x4D: return 'd';
    default: break;
    }
    if (ascii == 27) return RETRO_QUIT;
    return ascii;
}
