/*
 * gfxwin - a small pixel-graphics windowing toolkit for the Commodore 64 and Commodore 128 (cc65).
 *
 * Original work for ClassicStudio (MIT). It draws a GEOS-like desktop: title-barred windows, buttons, check boxes,
 * radio buttons, text fields, list boxes, drop-downs, sliders, progress bars, menu bars with drop-down menus and
 * icons, in the VIC-II hires bitmap (320 x 200, one colour pair per 8 x 8 cell) or, on the C128 80-column display,
 * in the VDC 640 x 200 bitmap. Text is set in a proportional 5 x 7 bitmap font, so a label can be measured
 * (gw_text_width) and always fits its widget. Input: keyboard, joystick in port 2 and a 1351 mouse in port 1; the
 * pointer is a hardware sprite on the VIC-II and an XOR arrow on the VDC.
 * The concepts (window stack, focus ring, damage repaint by clip rectangle) are the common ones of GUI toolkits;
 * no third-party code is used.
 */
#ifndef GFXWIN_H
#define GFXWIN_H

#include "gfxwin_cfg.h"

#define GW_CELL 8

/* ---- colours (VIC-II numbering) and colour roles: a role is a foreground (ink) and background (paper) colour ---- */
#define GW_BLACK 0
#define GW_WHITE 1
#define GW_RED 2
#define GW_CYAN 3
#define GW_PURPLE 4
#define GW_GREEN 5
#define GW_BLUE 6
#define GW_YELLOW 7
#define GW_ORANGE 8
#define GW_BROWN 9
#define GW_LRED 10
#define GW_DGREY 11
#define GW_MGREY 12
#define GW_LGREEN 13
#define GW_LBLUE 14
#define GW_LGREY 15
#define GW_ATTR(ink, paper) ((unsigned char)(((ink) << 4) | (paper)))

#define GW_R_DESKTOP 0
#define GW_R_WINDOW 1
#define GW_R_TITLE 2
#define GW_R_BUTTON 3
#define GW_R_INPUT 4
#define GW_R_MENU 5
#define GW_R_STATUS 6
#define GW_R_COUNT 7

/* ---- window flags ---- */
#define GW_WF_SHADOW 1
#define GW_WF_BASE 4            /* full-screen base window (the desktop) */

/* ---- widget kinds ---- */
#define GW_K_LABEL 0
#define GW_K_BUTTON 1
#define GW_K_CHECK 2
#define GW_K_RADIO 3
#define GW_K_INPUT 4
#define GW_K_LIST 5
#define GW_K_DROPDOWN 6
#define GW_K_SLIDER 7
#define GW_K_PROGRESS 8
#define GW_K_MENUBAR 9
#define GW_K_STATUS 10
#define GW_K_HRULE 11
#define GW_K_PANEL 12
#define GW_K_ICON 13

/* ---- widget flags ---- */
#define GW_F_DISABLED 1
#define GW_F_CHECKED 2
#define GW_F_HIDDEN 4

/* ---- keys (cgetc codes) ---- */
#define GW_KEY_NONE 0
#define GW_KEY_CLICK 1          /* internal: the pointer button was pressed (position in gw_click_x / gw_click_y) */
#define GW_KEY_STOP 3
#define GW_KEY_RETURN 13
#define GW_KEY_DOWN 17
#define GW_KEY_DEL 20
#define GW_KEY_RIGHT 29
#define GW_KEY_F1 133
#define GW_KEY_UP 145
#define GW_KEY_LEFT 157

struct gw_win;

/*
 * One widget; positions are absolute screen pixels (multiples of 8). Field use per kind:
 *   label/button/check/radio/status/panel : text          radio: b = group number
 *   input    : buf, maxlen                                  list/dropdown: items, nitems, sel, top
 *   slider   : value, min, max, a = step                    progress: value, max
 *   menubar  : items (titles), nitems, menus, sel           icon: a = icon number, text = caption
 */
typedef struct gw_widget {
    unsigned char kind, flags, a, b;
    unsigned x, y, w, h;
    const char *text;
    int value, min, max;
    const char *const *items;
    unsigned char nitems, sel, top;
    char *buf;
    unsigned char maxlen;
    const void *menus;
    void (*on)(void);
    struct gw_win *win;
} gw_widget;

typedef struct gw_menu {
    const char *const *items;
    unsigned char count;
} gw_menu;

/* Static widget initialiser used by generated forms. */
#define GW_W(kind, x, y, w, h, flags, a, b, text, value, min, max, items, nitems, sel, buf, maxlen, menus, on) \
    { (kind), (flags), (a), (b), (x), (y), (w), (h), (text), (value), (min), (max), (items), (nitems), (sel), 0, \
      (buf), (maxlen), (menus), (on), 0 }

typedef struct gw_win {
    unsigned x, y, w, h;                /* outer rectangle */
    unsigned char flags;
    const char *title;
    gw_widget *widgets;
    unsigned char count;
    unsigned char focus;                /* index of the focused widget */
    unsigned char shown;
} gw_win;

/* ---- screen ---- */
extern unsigned gw_screen_w, gw_screen_h;
extern unsigned char gw_theme[GW_R_COUNT];
int gw_init(void);                      /* 0 = ok; enters the graphics mode */
void gw_done(void);
unsigned gw_text_width(const char *s);  /* pixels the text needs (without the trailing gap) */
void gw_clip(unsigned x, unsigned y, unsigned w, unsigned h);
void gw_unclip(void);

/* ---- windows ---- */
void gw_win_show(gw_win *win);
void gw_win_hide(gw_win *win);
void gw_win_raise(gw_win *win);
void gw_repaint(unsigned x, unsigned y, unsigned w, unsigned h);
gw_win *gw_top(void);

/* ---- widgets ---- */
void gw_widget_draw(gw_widget *w);
void gw_set_text(gw_widget *w, const char *text);
void gw_set_value(gw_widget *w, int value);
int gw_get_value(const gw_widget *w);
void gw_set_checked(gw_widget *w, unsigned char checked);
unsigned char gw_is_checked(const gw_widget *w);
void gw_set_enabled(gw_widget *w, unsigned char enabled);
void gw_set_sel(gw_widget *w, unsigned char sel);
void gw_focus(gw_widget *w);

/* ---- event loop ---- */
extern void (*gw_idle)(void);           /* called while waiting for input */
extern unsigned char gw_menu_index;     /* last chosen menu / item (menu bar OnSelect) */
extern unsigned char gw_item_index;
extern unsigned gw_click_x, gw_click_y;
void gw_run(void);                      /* runs until gw_quit() */
void gw_quit(void);

/* ---- dialogs ---- */
void gw_msgbox(const char *title, const char *message);
unsigned char gw_confirm(const char *title, const char *message);   /* 1 = yes */

/* ---- hardware layer (gfxwin_hw.c) ---- */
int gwb_open(void);
void gwb_close(void);
void gwb_span(unsigned x, unsigned y, unsigned w, unsigned char pat, unsigned char xor);
void gwb_bits(unsigned x, unsigned y, unsigned char bits, unsigned char n, unsigned char inv);
void gwb_attr(unsigned x, unsigned y, unsigned w, unsigned h, unsigned char attr);
void gwb_pointer(unsigned x, unsigned y, unsigned char show);

#endif
