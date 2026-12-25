/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/* SORCERERHELLO - a character screen program for the Exidy Sorcerer (Z88DK).
   The shapes are sorcerer_glyphs.cmchars: edit them in the Charset editor. */
#include "sorcerer_screen.h"
#include "sorcerer_glyphs.h"

#define GLYPH(n) ((unsigned char)(SORC_FIRST + (n)))

int main(void)
{
    unsigned char i;
    sorc_load(SORC_FIRST, SORC_COUNT, sorc_glyphs);
    sorc_clear();
    for (i = 0; i < 40; ++i) {
        sorc_put((unsigned char)(12 + i), 8, GLYPH(1));
        sorc_put((unsigned char)(12 + i), 21, GLYPH(1));
    }
    sorc_put(11, 8, GLYPH(0));
    sorc_put(52, 8, GLYPH(2));
    sorc_put(11, 21, GLYPH(4));
    sorc_put(52, 21, GLYPH(5));
    for (i = 9; i < 21; ++i) {
        sorc_put(11, i, GLYPH(3));
        sorc_put(52, i, GLYPH(3));
    }
    sorc_print(16, 11, "HELLO FROM");
    sorc_print(16, 12, "SORCERERHELLO");
    for (i = 6; i < 16; ++i) sorc_put((unsigned char)(16 + 2 * (i - 6)), 15, GLYPH(i));
    sorc_print(16, 18, "PRESS A KEY");
    while (!sorc_key()) {
    }
    return 0;
}