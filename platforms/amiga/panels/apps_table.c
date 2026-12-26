/* The programs of the Amiga desktop: the built-in ones that need no DOS calls. */
#include "dwm.h"

extern void app_taskman(void);
extern void app_control(void);
extern void app_clock(void);
extern void app_calc(void);

const DwmApp dwm_apps[] = {
    { "taskman", "Task Manager", app_taskman, 1536, 0, DWM_ICON_TASKMAN },
    { "control", "Control Panel", app_control, 1536, 0, DWM_ICON_CONTROL },
    { "clock", "Clock", app_clock, 1024, 0, DWM_ICON_CLOCK },
    { "calc", "Calculator", app_calc, 1024, 0, DWM_ICON_CALCULATOR },
    { 0, 0, 0, 0, 0, 0 }
};
