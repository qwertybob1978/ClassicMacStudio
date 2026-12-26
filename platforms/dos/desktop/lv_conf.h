#ifndef LV_CONF_H
#define LV_CONF_H

/* LVGL 8.3 configuration of the DOS desktop. Only the objects the window manager and its programs use are compiled. */
#define LV_COLOR_DEPTH 8          /* a colour value is a palette index, see dwm_color.h */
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
#ifdef __amigaos__
#define LV_FONT_DEFAULT &lv_font_unscii_8
#else
#define LV_FONT_CUSTOM_DECLARE LV_FONT_DECLARE(dwm_font_8)   /* unscii 8 with a short way to its glyphs */
#define LV_FONT_DEFAULT &dwm_font_8
#endif

#define LV_USE_THEME_DEFAULT 0
#define LV_USE_THEME_BASIC 0
#define LV_USE_THEME_MONO 1
#define LV_USE_FLEX 1
#define LV_USE_GRID 0       /* lv_grid.c does not compile with the 16-bit compiler */

/* Every widget a form can hold. LVGL is linked as a library, so only the ones a program uses take memory. */
#define LV_USE_ARC 1
#define LV_USE_ANIMIMG 1
#define LV_USE_BAR 1
#define LV_USE_BTN 1
#define LV_USE_BTNMATRIX 1
#define LV_USE_CANVAS 1
#define LV_USE_CHECKBOX 1
#define LV_USE_DROPDOWN 1
#define LV_USE_IMG 1
#define LV_USE_LABEL 1
#define LV_USE_LINE 1
#define LV_USE_ROLLER 1
#define LV_USE_SLIDER 1
#define LV_USE_SWITCH 1
#define LV_USE_TEXTAREA 1
#define LV_USE_TABLE 1
#define LV_USE_CALENDAR 1
#define LV_USE_CHART 1
#define LV_USE_COLORWHEEL 1
#define LV_USE_IMGBTN 1
#define LV_USE_KEYBOARD 1
#define LV_USE_LED 1
#define LV_USE_LIST 1
#define LV_USE_MENU 1
#define LV_USE_METER 1
#define LV_USE_MSGBOX 1
#define LV_USE_SPAN 1
#define LV_USE_SPINBOX 1
#define LV_USE_SPINNER 1
#define LV_USE_TABVIEW 1
#define LV_USE_TILEVIEW 1
#define LV_USE_WIN 1

#endif
