#ifndef CMS_RETRO_MSX_TEXT_H
#define CMS_RETRO_MSX_TEXT_H

/* 40 x 24 text screen (screen 0, TMS9918A text mode) for MSX1 and MSX2. Characters 128..255 are the inverse of
 * 0..127, so a program can highlight (the VDP has no attributes in this mode). */

#include "retro_msx.h"
#include "retro_hgr_font.h"

#define MSX_COLS 40
#define MSX_ROWS 24

static const unsigned char msx_reverse4[16] = {0, 8, 4, 12, 2, 10, 6, 14, 1, 9, 5, 13, 3, 11, 7, 15};

static void msx_text_clear(void)
{
    msx_vram_fill(0x0000u, ' ', MSX_COLS * MSX_ROWS);
}

static void msx_text_open(void)
{
    unsigned char row, bits;
    unsigned int i;
    msx_ei();
    msx_vdp_reg(1, 0xA0);
    msx_vdp_reg(0, 0x00);
    msx_vdp_reg(2, 0x00);
    msx_vdp_reg(4, 0x01);
    msx_vdp_reg(7, 0xF4);
#if RETRO_MSX2
    msx_vdp_reg(8, 0x08);
    msx_vdp_reg(9, 0x00);
    msx_vdp_reg(23, 0);
#endif
    msx_vram_fill(0x0800u, 0, 2048);
    for (i = 32; i < 127; ++i) {
        msx_vram_write_address(0x0800u + i * 8);
        for (row = 0; row < 8; ++row) {
            bits = font[(i - 32) * 8 + row];
            msx_vdp_data = (unsigned char)(msx_reverse4[bits & 15] << 4 | msx_reverse4[bits >> 4]);
        }
        msx_vram_write_address(0x0800u + (i + 128) * 8);
        for (row = 0; row < 8; ++row) {
            bits = font[(i - 32) * 8 + row];
            msx_vdp_data = (unsigned char)~(msx_reverse4[bits & 15] << 4 | msx_reverse4[bits >> 4]);
        }
    }
    msx_text_clear();
    msx_vdp_reg(1, 0xF0);
}

/* Writes a string; it is cut at the right edge. */
static void msx_text_put(unsigned char column, unsigned char row, const char *text, unsigned char inverse)
{
    if (row >= MSX_ROWS || column >= MSX_COLS) return;
    msx_vram_write_address((unsigned int)row * MSX_COLS + column);
    for (; *text && column < MSX_COLS; ++text, ++column) {
        unsigned char c = (unsigned char)*text;
        if (c < 32 || c > 126) c = '?';
        msx_vdp_data = (unsigned char)(inverse ? c + 128 : c);
    }
}

#endif
