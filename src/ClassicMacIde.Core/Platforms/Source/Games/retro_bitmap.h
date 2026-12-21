#ifndef CMS_RETRO_BITMAP_H
#define CMS_RETRO_BITMAP_H

/* Native backends provide retro_pixel() in their own translation unit. */
static void retro_bitmap(unsigned char x, unsigned char y, const unsigned char rows[8], int transparent)
{
    unsigned char row, column;
    if (x >= 40 || y >= 16) return;
    for (row = 0; row < 8; ++row) {
        for (column = 0; column < 8; ++column) {
            int on = (rows[row] & (0x80u >> column)) != 0;
            if (on || !transparent) retro_pixel(x * 8 + column, y * 8 + row, on);
        }
    }
}

void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)fallback;
    retro_bitmap(x, y, rows, 0);
}

void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    (void)fallback;
    retro_bitmap(x, y, rows, 1);
}

#endif
