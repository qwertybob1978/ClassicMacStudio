/*
 * The DOS desktop's LVGL settings, without the widgets no Amiga program uses: a 1 MB Amiga 500 needs the memory.
 * Switch one on again here when a program that uses it joins the Amiga desktop.
 */
#include "../../dos/desktop/lv_conf.h"

#ifndef PANELS_AMIGA_LV_CONF_H
#define PANELS_AMIGA_LV_CONF_H
#undef LV_USE_CALENDAR
#define LV_USE_CALENDAR 0
#undef LV_USE_CHART
#define LV_USE_CHART 0
#undef LV_USE_COLORWHEEL
#define LV_USE_COLORWHEEL 0
#undef LV_USE_IMGBTN
#define LV_USE_IMGBTN 0
#undef LV_USE_KEYBOARD
#define LV_USE_KEYBOARD 0
#undef LV_USE_LED
#define LV_USE_LED 0
#undef LV_USE_LIST
#define LV_USE_LIST 0
#undef LV_USE_MENU
#define LV_USE_MENU 0
#undef LV_USE_METER
#define LV_USE_METER 0
#undef LV_USE_MSGBOX
#define LV_USE_MSGBOX 0
#undef LV_USE_SPAN
#define LV_USE_SPAN 0
#undef LV_USE_SPINBOX
#define LV_USE_SPINBOX 0
#undef LV_USE_SPINNER
#define LV_USE_SPINNER 0
#undef LV_USE_TABVIEW
#define LV_USE_TABVIEW 0
#undef LV_USE_TILEVIEW
#define LV_USE_TILEVIEW 0
#undef LV_USE_WIN
#define LV_USE_WIN 0
#define LV_USE_QRCODE 0
#define LV_USE_FFMPEG 0
#endif
