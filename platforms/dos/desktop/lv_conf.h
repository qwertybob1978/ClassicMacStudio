#ifndef LV_CONF_H
#define LV_CONF_H

/* LVGL 8.3 configuration of the DOS desktop. Only the objects the window manager and its programs use are compiled. */
#define LV_COLOR_DEPTH 1
#define LV_MEM_CUSTOM 1
#define LV_MEM_CUSTOM_INCLUDE "dwm_mem.h"
#define LV_MEM_CUSTOM_ALLOC dwm_lv_alloc
#define LV_MEM_CUSTOM_FREE dwm_lv_free
#define LV_MEM_CUSTOM_REALLOC dwm_lv_realloc
#define LV_USE_LOG 0
#define LV_USE_ASSERT_NULL 0
#define LV_USE_ASSERT_MALLOC 0
#define LV_USE_ASSERT_STYLE 0
#define LV_USE_ASSERT_MEM_INTEGRITY 0
#define LV_USE_ASSERT_OBJ 0

#define LV_DISP_DEF_REFR_PERIOD 55
#define LV_INDEV_DEF_READ_PERIOD 55

#define LV_FONT_UNSCII_8 1
#define LV_FONT_MONTSERRAT_14 0
#define LV_FONT_DEFAULT &lv_font_unscii_8

#define LV_USE_THEME_DEFAULT 0
#define LV_USE_THEME_BASIC 0
#define LV_USE_THEME_MONO 0
#define LV_USE_FLEX 0
#define LV_USE_GRID 0

#define LV_USE_ARC 0
#define LV_USE_ANIMIMG 0
#define LV_USE_BAR 0
#define LV_USE_BTN 1
#define LV_USE_BTNMATRIX 0
#define LV_USE_CANVAS 0
#define LV_USE_CHECKBOX 0
#define LV_USE_DROPDOWN 0
#define LV_USE_IMG 0
#define LV_USE_LABEL 1
#define LV_USE_LINE 0
#define LV_USE_ROLLER 0
#define LV_USE_SLIDER 0
#define LV_USE_SWITCH 0
#define LV_USE_TEXTAREA 0
#define LV_USE_TABLE 0
#define LV_USE_CALENDAR 0
#define LV_USE_CHART 0
#define LV_USE_COLORWHEEL 0
#define LV_USE_IMGBTN 0
#define LV_USE_KEYBOARD 0
#define LV_USE_LED 0
#define LV_USE_LIST 0
#define LV_USE_MENU 0
#define LV_USE_METER 0
#define LV_USE_MSGBOX 0
#define LV_USE_SPAN 0
#define LV_USE_SPINBOX 0
#define LV_USE_SPINNER 0
#define LV_USE_TABVIEW 0
#define LV_USE_TILEVIEW 0
#define LV_USE_WIN 0

#endif
