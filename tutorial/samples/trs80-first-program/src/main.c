/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/* FIRSTPROGRAM - a text and block-graphics program for the TRS-80 Model 4 and 4P (Z88DK). */
#include <stdio.h>
#include "trs80m4.h"

int main(void)
{
    unsigned char x;
    m4_init(80);                      /* 80 x 24; m4_init(40) gives wide characters */
    puts("HELLO FROM");
    puts("FIRSTPROGRAM");

    /* block graphics: 160 x 72 pixels */
    for (x = 0; x < 144; ++x) {
        m4_plot((unsigned char)(x + 8), (unsigned char)(60 - (x % 48 < 24 ? x % 48 : 47 - x % 48)), 1);
        m4_plot((unsigned char)(x + 8), 66, 1);
    }

    m4_text(0, 23, "PRESS A KEY", 0);
    m4_wait_key();
    m4_sound(60, 100);
    m4_text(0, 23, "DONE. PRESS RESET TO RESTART.", 0);
    return 0;                         /* the runtime halts here */
}