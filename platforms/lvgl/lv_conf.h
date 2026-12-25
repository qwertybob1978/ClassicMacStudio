/*
 * LVGL v8.3 configuration of the Atari ST / STE and Acorn (RISC OS) editions. The build defines LV_COLOR_DEPTH:
 * 1 for the Atari monochrome monitor, 8 (RGB332) everywhere else.
 */
#ifndef LV_CONF_H
#define LV_CONF_H

#ifndef LV_COLOR_DEPTH
#define LV_COLOR_DEPTH 8
#endif
#define LV_COLOR_16_SWAP 0
#ifndef __arm__
#define LV_BIG_ENDIAN_SYSTEM 1
#endif
#define LV_COLOR_SCREEN_TRANSP 0

/* LVGL's own heap (a static array), so no C library heap is needed: the RISC OS runtime's free() does nothing. */
#define LV_MEM_CUSTOM 0
#ifndef CS_LVGL_HEAP_KB
#define CS_LVGL_HEAP_KB 96
#endif
#define LV_MEM_SIZE (CS_LVGL_HEAP_KB * 1024U)
#define LV_MEM_ADR 0
/* The 68000 aligns 32-bit arrays to 2 bytes only, but LVGL's allocator wants its pool on a 4 byte boundary. */
#ifndef __arm__
#define LV_ATTRIBUTE_LARGE_RAM_ARRAY __attribute__((aligned(4)))
#endif

#define LV_DISP_DEF_REFR_PERIOD 30
#define LV_INDEV_DEF_READ_PERIOD 20
#define LV_TICK_CUSTOM 0
#define LV_DPI_DEF 72

#define LV_USE_LOG 0
#define LV_USE_ASSERT_NULL 0
#define LV_USE_ASSERT_MALLOC 0
#define LV_USE_ASSERT_STYLE 0
#define LV_USE_ASSERT_MEM_INTEGRITY 0
#define LV_USE_ASSERT_OBJ 0

#define LV_FONT_MONTSERRAT_12 1
#define LV_FONT_MONTSERRAT_14 1
#define LV_FONT_UNSCII_8 1
#define LV_FONT_DEFAULT &lv_font_montserrat_14

#define LV_USE_THEME_DEFAULT 1
#define LV_THEME_DEFAULT_DARK 0
#define LV_THEME_DEFAULT_GROW 0
#define LV_THEME_DEFAULT_TRANSITION_TIME 0
#define LV_USE_THEME_BASIC 1
#define LV_USE_THEME_MONO 1

#define LV_USE_FLEX 1
#define LV_USE_GRID 1
#define LV_USE_USER_DATA 1

#define LV_USE_ARC 1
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
#define LV_USE_SPINBOX 1
#define LV_USE_LED 1
#define LV_USE_LIST 1
#define LV_USE_MSGBOX 1
#define LV_USE_TABVIEW 1
#define LV_USE_TILEVIEW 1
#define LV_USE_WIN 1
#define LV_USE_SPINNER 1
#define LV_USE_MENU 1
#define LV_USE_KEYBOARD 1
#define LV_USE_ANIMIMG 1
#define LV_USE_CALENDAR 1
#define LV_USE_CALENDAR_HEADER_ARROW 1
#define LV_USE_CALENDAR_HEADER_DROPDOWN 1
#define LV_USE_CHART 1
#define LV_USE_COLORWHEEL 1
#define LV_USE_IMGBTN 1
#define LV_USE_METER 1
#define LV_USE_SPAN 1

#endif
