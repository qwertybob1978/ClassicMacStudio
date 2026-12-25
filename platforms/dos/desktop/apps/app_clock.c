/* Clock: the time of day and the time since the desktop started. */
#include <bios.h>
#include <stdio.h>
#include "FreeRTOS.h"
#include "task.h"
#include "dwm.h"

void app_clock(void)
{
    DwmWindow *window = dwm_open("Clock", 134, 40);
    DwmEvent event;
    void *time_label, *up_label;
    unsigned long start, now, seconds;
    char text[24];

    if (window == NULL) return;
    dwm_lock();
    time_label = dwm_label(window, 36, 8, "--:--:--");
    up_label = dwm_label(window, 12, 24, "up 0 s");
    dwm_unlock();
    _bios_timeofday(_TIME_GETCLOCK, (long *)&start);
    do {
        _bios_timeofday(_TIME_GETCLOCK, (long *)&now);
        seconds = now * 10UL / 182UL;
        dwm_lock();
        sprintf(text, "%02lu:%02lu:%02lu", (seconds / 3600UL) % 24UL, (seconds / 60UL) % 60UL, seconds % 60UL);
        dwm_set_text(time_label, text);
        sprintf(text, "up %lu s", (now - start) * 10UL / 182UL);
        dwm_set_text(up_label, text);
        dwm_unlock();
    } while (dwm_wait(window, &event, 500) != DWM_EV_CLOSE);
}
