/*
 * Built using ClassicStudio, the retro IDE by Maarten Roest (https://github.com/qwertybob1978/ClassicMacStudio).
 * Licensed under the GNU General Public License v3 (GPLv3). See LICENSE-NOTICE.md.
 */

#include "Dialogs.r"

resource 'DLOG' (128) {
    { 32, 24, 316, 488 },
    noGrowDocProc,
    visible,
    goAway,
    0,
    128,
    "Tiny Notepad",
    noAutoCenter
};

resource 'DITL' (128) {
    {
        { 32, 12, 48, 450 }, StaticText { enabled, "Write up to 255 characters. Save stores Note.txt beside the app." };
        { 56, 12, 188, 450 }, EditText { enabled, "" };
        { 204, 16, 228, 88 }, Button { enabled, "Save" };
        { 204, 96, 228, 168 }, Button { enabled, "Load" };
        { 204, 184, 228, 256 }, Button { enabled, "Clear" };
        { 240, 12, 260, 402 }, StaticText { enabled, "Ready." }
    }
};

#include "Processes.r"

resource 'SIZE' (-1) {
    reserved,
    acceptSuspendResumeEvents,
    reserved,
    canBackground,
    doesActivateOnFGSwitch,
    backgroundAndForeground,
    dontGetFrontClicks,
    ignoreChildDiedEvents,
    is32BitCompatible,
    notHighLevelEventAware,
    onlyLocalHLEvents,
    notStationeryAware,
    dontUseTextEditServices,
    reserved,
    reserved,
    reserved,
    256 * 1024,
    256 * 1024
};
