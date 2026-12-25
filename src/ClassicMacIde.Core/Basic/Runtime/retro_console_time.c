/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 * RetroBASIC runtime linking exception: you may link this file with your program and distribute the result under
 * terms of your choice. (The wording of the exception awaits legal advice.)
 */
#include "retro_console_hw.h"

unsigned int rcon_seconds(void)
{
    return rcon_hw_seconds();
}

void rcon_sleep(unsigned int seconds)
{
    unsigned int start = rcon_hw_seconds();
    unsigned int now = start;
    if (rcon_key()) return;
    while (seconds && now - start < seconds) {
        if (rcon_key()) return;
        now = rcon_hw_seconds();
        if (now == 0 && start == 0 && rcon_polls > 60000u) return; /* no clock */
    }
}

unsigned int rcon_entropy(void)
{
    return rcon_hw_entropy() + rcon_polls * 251u;
}
