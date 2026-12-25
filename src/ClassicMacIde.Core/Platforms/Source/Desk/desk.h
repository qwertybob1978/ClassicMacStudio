/*
 * desk.h - one small C interface to a native desktop: a window with a title, close and move, menus, events, text and
 * rectangles, an indexed-colour canvas, dialogs and file names. Two implementations:
 *
 *   desk_gem.c   Atari ST / STE GEM (AES and VDI, gemlib; link with -lgem): menu bar, evnt_multi loop, file selector.
 *                Colour low and medium resolution and monochrome.
 *   desk_wimp.c  RISC OS (26-bit RISC OS 3.1 and 32-bit RISC OS 5): icon bar icon, menu, window, polite Wimp_PollIdle.
 *                Needs riscos.h, riscos_wimp.c, riscos_screen.c (sound) and riscos_libc.c.
 *
 * Coordinates are "desk pixels" inside the window's work area, x to the right and y down. On the ST they are screen
 * pixels; on RISC OS one desk pixel is two OS units (a 640 x 480 screen is 640 x 480 desk pixels).
 *
 * A program either draws itself (set a draw handler, call desk_refresh when something changes) or shows a canvas
 * (desk_canvas before desk_open, then desk_canvas_dirty and desk_canvas_present). See docs/developerManual.md,
 * "Desktop windows".
 */
#ifndef CMS_DESK_H
#define CMS_DESK_H

enum { DESK_WHITE, DESK_BLACK, DESK_GREY, DESK_BLUE, DESK_RED, DESK_GREEN };
enum { DESK_BOLD = 1, DESK_ITALIC = 2, DESK_UNDERLINE = 4 };

/* Menus. An item with the text "-" is a separator. Item lists end with a null text, menu lists with a null title.
 * At most 6 menus, 14 items each and 48 items altogether. */
typedef struct { const char *text; int id; } desk_item;
typedef struct { const char *title; const desk_item *items; } desk_menu;

/* Keys of DESK_KEY events. Printable characters and the control codes 1..26 are themselves. */
enum {
    DESK_K_BACKSPACE = 8, DESK_K_TAB = 9, DESK_K_ENTER = 13, DESK_K_ESC = 27, DESK_K_DELETE = 127,
    DESK_K_UP = 0x100, DESK_K_DOWN, DESK_K_LEFT, DESK_K_RIGHT, DESK_K_HOME, DESK_K_END,
    DESK_K_F1 = 0x110                       /* F1 .. F10 are DESK_K_F1 .. DESK_K_F1 + 9 */
};

/* Event types. */
enum {
    DESK_NONE,          /* the time is up */
    DESK_KEY,           /* key, shift */
    DESK_CLICK,         /* x, y, shift; buttons 1 */
    DESK_DRAG,          /* x, y while the button is held after a click */
    DESK_MENU,          /* id of the chosen item */
    DESK_QUIT,          /* close box (GEM), Quit on the icon bar menu (RISC OS), or a shutdown */
    DESK_RESIZE,        /* the work area has a new size (desk_size) */
    DESK_SCROLL,        /* position: the new first line chosen with the scroll bar */
    DESK_DROP           /* path: a file was dragged onto the window (RISC OS) */
};

typedef struct {
    int type, key, shift, x, y, id, position;
    char path[128];
} desk_event;

/* Opens the window. width and height are the wanted work area (0: as large as the desktop allows); menus may be 0.
 * scroll: the window has a vertical scroll bar, and a size control where the desktop offers one. 0 on success. */
int  desk_open(const char *title, const desk_menu *menus, int width, int height, int scroll);
void desk_close(void);
void desk_title(const char *title);

/* Drawing. The handler paints the whole work area with desk_fill and desk_text; the library clips it. */
void desk_draw_handler(void (*draw)(void));
void desk_size(int *width, int *height);
int  desk_char_width(void);
int  desk_char_height(void);
void desk_fill(int x, int y, int width, int height, int colour);
/* length characters of a fixed-width font (length < 0: the whole string), transparent background. */
void desk_text(int x, int y, const char *text, int length, int colour, int style);
void desk_refresh(int x, int y, int width, int height);        /* redraw this part now */

/* The scroll bar: total lines, lines shown and the first one shown. */
void desk_scroll_range(int total, int page, int position);

/* Waits for the next event; timeout in milliseconds (0: do not wait, -1: for ever). Returns the event type. */
int  desk_wait(desk_event *event, int timeout);
/* One frame of a running game: waits for the next tick while the other tasks get their time. */
void desk_frame(void);
/* Seconds since the program started, for timers. */
unsigned int desk_seconds(void);
/* The pointer in work area coordinates; returns the buttons (1 select, 2 menu or adjust), 0 outside the window. */
int  desk_pointer(int *x, int *y);

/* The canvas: width x height colour indices 0..15, rgb their 16 colours. Call before desk_open (with width and height
 * 0 there): the window then gets the canvas at the largest whole scale the desktop allows. */
void desk_canvas(const unsigned char *pixels, int width, int height, const unsigned char (*rgb)[3]);
void desk_canvas_dirty(int x, int y, int width, int height);
void desk_canvas_present(void);
void desk_canvas_pointer(int *x, int *y);                      /* converts desk coordinates to canvas pixels */

/* Dialogs. ask functions return 1 for OK; alert takes buttons like "OK" or "Yes|No" and returns the index. */
int  desk_ask_text(const char *question, char *text, int size);
int  desk_ask_file(const char *title, char *path, int size, int save);
int  desk_alert(const char *message, const char *buttons);

/* Sound: voice 0 or 1, a MIDI note (0: silence). */
void desk_tone(int voice, int note, int noise);

#endif
