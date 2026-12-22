/* Shaded-text pictures for the character-cell editions: beside the text on wide screens, below it on 40 columns. */
#include "hcm_ascii.h"

static void hcm_illustrate(unsigned char picture)
{
    unsigned char row;
    for (row = 0; row < HCM_ASCII_ROWS; ++row) {
#ifdef HCM_WIDE
        retro_text(41, (unsigned char)(2 + row), hcm_ascii[picture][row]);
#else
        retro_text(1, (unsigned char)(16 + row), hcm_ascii[picture][row]);
#endif
    }
}
