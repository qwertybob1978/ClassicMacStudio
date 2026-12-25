/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

/* HELLO - a text screen program for the Osborne 1 (CP/M 2.2, Z88DK). */
#include <stdio.h>
#include <cpm.h>

int main(void)
{
    putchar(26); /* clear the screen */
    puts("HELLO FROM");
    puts("HELLO");
    puts("");
    puts("PRESS A KEY");
    while ((bdos(CPM_DCIO, 0xFF) & 0xFF) == 0) { }
    return 0;
}