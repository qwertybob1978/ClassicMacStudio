/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
/* MSX1 and MSX2 (Z88DK): 40 x 24 text on the VDP, keys from the matrix. A copy of the screen in RAM makes scrolling
 * possible without reading video memory. */
#include <string.h>
#include "retro_console_hw.h"
#include "retro_msx_text.h"
#include "retro_msx_keys.h"

static char cells[MSX_COLS * MSX_ROWS];
static unsigned int started;

static void show(unsigned int at, char c)
{
    msx_vram_write_address(at);
    msx_vdp_data = (unsigned char)c;
}

void rcon_hw_open(void)
{
    msx_text_open();
    memset(cells, ' ', sizeof(cells));
    started = MSX_JIFFY;
}

void rcon_hw_close(unsigned char column, unsigned char row)
{
    (void)column;
    (void)row;
    /* A cartridge has nowhere to return to: the output stays. */
    for (;;) {
    }
}

unsigned char rcon_hw_columns(void)
{
    return MSX_COLS;
}

unsigned char rcon_hw_rows(void)
{
    return MSX_ROWS;
}

void rcon_hw_put(unsigned char column, unsigned char row, char c)
{
    unsigned int at = (unsigned int)row * MSX_COLS + column;
    cells[at] = c;
    show(at, c);
}

void rcon_hw_newline(unsigned char from_row)
{
    static unsigned int at;
    if (from_row < MSX_ROWS - 1) return;
    memmove(cells, cells + MSX_COLS, MSX_COLS * (MSX_ROWS - 1));
    memset(cells + MSX_COLS * (MSX_ROWS - 1), ' ', MSX_COLS);
    msx_vram_write_address(0);
    for (at = 0; at < MSX_COLS * MSX_ROWS; ++at) msx_vdp_data = (unsigned char)cells[at];
}

void rcon_hw_locate(unsigned char column, unsigned char row)
{
    (void)column;
    (void)row;
}

void rcon_hw_cursor(unsigned char column, unsigned char row, unsigned char visible)
{
    if (column < MSX_COLS) show((unsigned int)row * MSX_COLS + column, visible ? '_' : ' ');
}

void rcon_hw_clear(void)
{
    msx_text_clear();
    memset(cells, ' ', sizeof(cells));
}

void rcon_hw_color(unsigned char foreground, unsigned char background)
{
    (void)foreground;
    (void)background;
}

int rcon_hw_key(void)
{
    unsigned int key = msx_read_event();
    if (key == MSX_KEY_UP) return RCON_KEY_UP;
    if (key == MSX_KEY_DOWN) return RCON_KEY_DOWN;
    if (key == MSX_KEY_LEFT) return RCON_KEY_LEFT;
    if (key == MSX_KEY_RIGHT) return RCON_KEY_RIGHT;
    if (key == 13 || key == 8 || key == 27) return (int)key;
    return key >= 32 && key < 127 ? (int)key : 0;
}

unsigned int rcon_hw_seconds(void)
{
    return (unsigned int)(MSX_JIFFY - started) / 50u;
}

unsigned int rcon_hw_entropy(void)
{
    return MSX_JIFFY;
}

void rcon_hw_beep(void)
{
    unsigned int start = MSX_JIFFY;
    msx_psg(0, 180);
    msx_psg(1, 0);
    msx_psg(7, 0xBE);
    msx_psg(8, 12);
    while ((unsigned int)(MSX_JIFFY - start) < 6u) {
    }
    msx_psg(8, 0);
}
