#ifndef CMS_RETRO_TEXT_CELLS_H
#define CMS_RETRO_TEXT_CELLS_H

void retro_tile(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    char text[2];
    (void)rows;
    if (x >= 40 || y >= 16) return;
    text[0] = fallback;
    text[1] = 0;
    retro_text(x, y, text);
}

void retro_sprite(unsigned char x, unsigned char y, const unsigned char rows[8], char fallback)
{
    if (fallback) retro_tile(x, y, rows, fallback);
}

#endif
