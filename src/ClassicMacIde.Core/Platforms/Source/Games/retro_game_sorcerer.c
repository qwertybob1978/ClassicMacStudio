/* Text backend of retro_game.h for the Exidy Sorcerer (Z88DK): the 40 x 16 grid in the middle of the 64 x 30 screen,
 * with a frame and the board tiles drawn in the machine's programmable characters. The shapes are the character set
 * sorcerer_glyphs.cmchars (Charset editor), exported to sorcerer_glyphs.h by the build. */
#include "retro_game.h"
#include "sorcerer_screen.h"
#include "sorcerer_glyphs.h"

#define LEFT 12
#define TOP 7

/* Offsets into the character set. */
#define GLYPH(n) ((unsigned char)(SORC_FIRST + (n)))

/* The tiles a game draws are recognised by their fallback character: the five of Depot Shift and its worker. */
static unsigned char tile_code(char fallback)
{
    switch (fallback) {
    case '#': return GLYPH(6);
    case '.': return GLYPH(7);
    case '$': return GLYPH(8);
    case '*': return GLYPH(9);
    case '@': return GLYPH(10);
    default: return (unsigned char)fallback;
    }
}

static void frame(void)
{
    unsigned char i;
    for (i = 0; i < 40; ++i) {
        sorc_put((unsigned char)(LEFT + i), TOP - 1, GLYPH(1));
        sorc_put((unsigned char)(LEFT + i), TOP + 16, GLYPH(1));
    }
    for (i = 0; i < 16; ++i) {
        sorc_put(LEFT - 1, (unsigned char)(TOP + i), GLYPH(3));
        sorc_put(LEFT + 40, (unsigned char)(TOP + i), GLYPH(3));
    }
    sorc_put(LEFT - 1, TOP - 1, GLYPH(0));
    sorc_put(LEFT + 40, TOP - 1, GLYPH(2));
    sorc_put(LEFT - 1, TOP + 16, GLYPH(4));
    sorc_put(LEFT + 40, TOP + 16, GLYPH(5));
}

/* A game redraws the whole grid for every tick: it is built here and copied to the screen when the game waits or reads
 * a key, so a half drawn picture is never shown. */
static unsigned char grid[16][40];

static void show(void)
{
    unsigned int at = SORC_SCREEN + TOP * SORC_COLS + LEFT;
    unsigned char row;
    for (row = 0; row < 16; ++row, at += SORC_COLS) memcpy((void *)at, grid[row], 40);
}

static void put(unsigned char x, unsigned char y, unsigned char code)
{
    if (x < 40 && y < 16) grid[y][x] = code;
}

void retro_clear(void)
{
    memset(grid, ' ', sizeof grid);
}

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    while (*text && x < 40) put(x++, y, (unsigned char)*text++);
}

void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)rows;
    put(x, y, tile_code(fallback));
}

void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    if (fallback) retro_tile(x, y, rows, fallback);
}

int retro_open(const char *title)
{
    (void)title;
    sorc_load(SORC_FIRST, SORC_COUNT, sorc_glyphs);
    sorc_clear();
    frame();
    retro_clear();
    return 1;
}

void retro_close(void)
{
    sorc_clear();
}

/* No timer interrupt: a delay of about a fiftieth of a second at 2.1 MHz. */
static void pause(void) __naked
{
#asm
    ld   bc,1600
wait_frame_loop:
    dec  bc
    ld   a,b
    or   c
    jr   nz,wait_frame_loop
    ret
#endasm
}

void retro_wait_frame(void)
{
    show();
    pause();
}

/* The Sorcerer has no sound hardware of its own. */
void retro_beep(void)
{
}

int retro_poll_key(void)
{
    show();
    return sorc_key();
}
