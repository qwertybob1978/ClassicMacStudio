/*
 * petwin - a small character-cell windowing toolkit for the Commodore 64 and Commodore 128 (cc65), the VIC-20 with
 * the 32 KB cartridge (cc65, 22 x 23), the Atari 8-bit (cc65, 40 x 24, one colour) and the ZX Spectrum (Z88DK,
 * 32 x 24). The theme's colour numbers are the VIC-II ones; each machine maps them to what it has.
 *
 * Original work for ClassicStudio (MIT). Ideas, not code, come from the public concepts of text-mode
 * toolkits (window / widget / focus ring / damage restore) such as Contiki CTK, Turbo Vision and newt.
 *
 * Screen model: every cell holds one screen code and one colour. The VIC-II and the VDC have a single
 * background colour for the whole screen, so a "role" is a foreground colour plus a reverse flag: a reverse
 * role paints its colour as the cell background and shows the glyph in the screen background colour.
 * Targets: c64 (40x25 VIC-II), c128 40 columns (VIC-IIe) and c128 80 columns (VDC).
 */
#ifndef PETWIN_H
#define PETWIN_H

#define PW_MODE_22 22
#define PW_MODE_32 32
#define PW_MODE_40 40
#define PW_MODE_80 80

/* The text screen of the machine being compiled for (the C128 switches to 80 columns at run time). */
#if defined(__C64__) || defined(__C128__)
#define PW_CBM
#define PW_COLUMNS 40
#define PW_ROWS 25
#elif defined(__VIC20__)
#define PW_CBM
#define PW_COLUMNS 22
#define PW_ROWS 23
#elif defined(__ATARI__)
#define PW_COLUMNS 40
#define PW_ROWS 24
#else
#define PW_COLUMNS 32
#define PW_ROWS 24
#define PW_HEAP 2500        /* bytes for the screen contents saved under windows and popups */
#endif

#define PW_CHARSET_GRAPHICS 0   /* upper case + all graphics (rounded corners available) */
#define PW_CHARSET_LOWER    1   /* lower / upper case (single and block frames only)      */

/* ---- colours (VIC-II numbering, also used on the VDC through a table) ---- */
#define PW_BLACK 0
#define PW_WHITE 1
#define PW_RED 2
#define PW_CYAN 3
#define PW_PURPLE 4
#define PW_GREEN 5
#define PW_BLUE 6
#define PW_YELLOW 7
#define PW_ORANGE 8
#define PW_BROWN 9
#define PW_LRED 10
#define PW_DGREY 11
#define PW_MGREY 12
#define PW_LGREEN 13
#define PW_LBLUE 14
#define PW_LGREY 15
#define PW_REV 0x80             /* role flag: reverse video */

/* ---- colour roles (the theme is an array of these) ---- */
#define PW_R_DESKTOP 0
#define PW_R_WINDOW 1
#define PW_R_TITLE 2
#define PW_R_FRAME 3
#define PW_R_TEXT 4
#define PW_R_BUTTON 5
#define PW_R_FOCUS 6
#define PW_R_DISABLED 7
#define PW_R_INPUT 8
#define PW_R_SELECT 9
#define PW_R_MENU 10
#define PW_R_MENUSEL 11
#define PW_R_BAR 12
#define PW_R_BARFILL 13
#define PW_R_SHADOW 14
#define PW_R_STATUS 15
#define PW_R_COUNT 16

/* ---- frame styles (window and panel) ---- */
#define PW_FRAME_NONE 0
#define PW_FRAME_SINGLE 1
#define PW_FRAME_DOUBLE 2       /* heavy block frame (the C64 has no double-line glyphs) */
#define PW_FRAME_ROUND 3        /* rounded corners; falls back to SINGLE in the lower-case set */

/* ---- window flags ---- */
#define PW_WF_SHADOW 1
#define PW_WF_MODAL 2
#define PW_WF_BASE 4            /* full-screen base window: nothing underneath is saved */

/* ---- widget kinds ---- */
#define PW_K_LABEL 0
#define PW_K_BUTTON 1
#define PW_K_CHECK 2
#define PW_K_RADIO 3
#define PW_K_INPUT 4
#define PW_K_SPIN 5
#define PW_K_LIST 6
#define PW_K_DROPDOWN 7
#define PW_K_MENUBAR 8
#define PW_K_PROGRESS 9
#define PW_K_SCROLLBAR 10
#define PW_K_TABS 11
#define PW_K_STATUS 12
#define PW_K_HRULE 13
#define PW_K_VRULE 14
#define PW_K_PANEL 15
#define PW_K_COUNT 16

/* ---- widget flags ---- */
#define PW_F_DISABLED 1
#define PW_F_CHECKED 2
#define PW_F_HIDDEN 4
#define PW_F_VERT 8             /* scroll bar / progress: vertical */

#define PW_PAGE_ALL 255

/* ---- keys (cgetc codes) ---- */
#define PW_KEY_NONE 0
#define PW_KEY_STOP 3
#define PW_KEY_RETURN 13
#define PW_KEY_DOWN 17
#define PW_KEY_DEL 20
#define PW_KEY_RIGHT 29
#define PW_KEY_F1 133
#define PW_KEY_F3 134
#define PW_KEY_F5 135
#define PW_KEY_F7 136
#define PW_KEY_UP 145
#define PW_KEY_LEFT 157

struct pw_win;

/*
 * One widget. Positions are absolute screen cells. Field use per kind:
 *   label/button/check/radio/status/panel : text
 *   input    : buf, maxlen (a, c-string editing buffer)
 *   spin     : value, min, max, step in a
 *   list     : items, nitems, sel, top (scroll offset)
 *   dropdown : items, nitems, sel
 *   menubar  : items (titles), nitems, menus (one struct pw_menu per title), sel
 *   progress : value, max (min is 0)
 *   scrollbar: value, min, max
 *   tabs     : items (titles), nitems, sel (selected page)
 *   radio    : b = group number
 */
typedef struct pw_widget {
    unsigned char kind, x, y, w, h, flags, page, a, b;
    const char *text;
    int value, min, max;
    const char *const *items;
    unsigned char nitems, sel, top;
    char *buf;
    unsigned char maxlen;
    const void *menus;
    void (*on)(void);
    struct pw_win *win;
} pw_widget;

typedef struct pw_menu {
    const char *const *items;
    unsigned char count;
} pw_menu;

/* Static widget initialiser used by generated forms:
   kind, x, y, w, h, flags, page, a, b, text, value, min, max, items, nitems, sel, buf, maxlen, menus, on */
#define PW_W(kind, x, y, w, h, flags, page, a, b, text, value, min, max, items, nitems, sel, buf, maxlen, menus, on) \
    { (kind), (x), (y), (w), (h), (flags), (page), (a), (b), (text), (value), (min), (max), (items), (nitems), (sel), 0, \
      (buf), (maxlen), (menus), (on), 0 }

typedef struct pw_win {
    unsigned char x, y, w, h;           /* outer rectangle including the frame */
    unsigned char frame, flags, role;   /* role: PW_R_WINDOW normally */
    const char *title;
    pw_widget *widgets;
    unsigned char count;
    unsigned char focus;                /* index of the focused widget */
    unsigned char page;                 /* visible tab page */
    unsigned char *save;                /* screen contents under the window */
    unsigned char shown;
} pw_win;

/* ---- screen layer ---- */
extern unsigned char pw_cols, pw_rows;
extern unsigned char pw_theme[PW_R_COUNT];
void pw_init(unsigned char mode, unsigned char charset);
void pw_done(void);
void pw_theme_default(void);
void pw_theme_mono(unsigned char fg);
void pw_put(unsigned char x, unsigned char y, unsigned char sc, unsigned char role);
void pw_fill(unsigned char x, unsigned char y, unsigned char w, unsigned char h, unsigned char sc, unsigned char role);
void pw_text(unsigned char x, unsigned char y, const char *s, unsigned char maxw, unsigned char role);
void pw_frame(unsigned char x, unsigned char y, unsigned char w, unsigned char h, unsigned char style, unsigned char role);
unsigned char pw_sc(unsigned char petscii);

/* ---- windows ---- */
void pw_win_show(pw_win *win);
void pw_win_hide(pw_win *win);
void pw_win_raise(pw_win *win);
void pw_win_redraw(pw_win *win);
pw_win *pw_top(void);

/* ---- widgets ---- */
void pw_widget_draw(pw_widget *w);
void pw_set_text(pw_widget *w, const char *text);
void pw_set_value(pw_widget *w, int value);
int pw_get_value(const pw_widget *w);
void pw_set_checked(pw_widget *w, unsigned char checked);
unsigned char pw_is_checked(const pw_widget *w);
void pw_set_enabled(pw_widget *w, unsigned char enabled);
void pw_set_sel(pw_widget *w, unsigned char sel);
void pw_focus(pw_widget *w);
void pw_set_page(pw_win *win, unsigned char page);

/* ---- event loop ---- */
extern void (*pw_idle)(void);           /* called while waiting for a key */
extern unsigned char pw_menu_index;     /* last chosen menu / item (menu bar OnSelect) */
extern unsigned char pw_item_index;
unsigned char pw_getkey(void);          /* keyboard, plus joystick 2 / 1351 mouse when enabled */
void pw_run(void);                      /* runs until pw_quit() */
void pw_quit(void);
void pw_dispatch_key(unsigned char key);

/* ---- popups and dialogs ---- */
unsigned char pw_popup(unsigned char x, unsigned char y, unsigned char w, const char *const *items, unsigned char count, unsigned char sel);
void pw_msgbox(const char *title, const char *message);
unsigned char pw_confirm(const char *title, const char *message);   /* 1 = yes */

/* ---- optional input devices (compile with -DPW_JOYSTICK / -DPW_MOUSE1351) ---- */

#endif
