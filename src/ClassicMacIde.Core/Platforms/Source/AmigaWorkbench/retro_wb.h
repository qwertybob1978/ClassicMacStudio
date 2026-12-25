/*
 * retro_wb - a small C library for Workbench programs on the Commodore Amiga (amiga-gcc).
 *
 * It opens a window on the Workbench screen with the usual gadgets (close, drag, depth and, on request, size),
 * builds a menu strip from a plain table, delivers keyboard, mouse, menu and window events from the message port,
 * gives the pens of the running Workbench (4 colours on an OCS Amiga 500, whatever the user chose on AGA and RTG)
 * and shows its own requesters (message, text input, file). Nothing takes over the machine: the program sleeps in
 * Wait() when it has nothing to do.
 *
 * Only Intuition and graphics.library V33 calls are needed, so it runs on Kickstart 1.3 and later; DrawInfo pens are
 * used on 2.0 and later. Keys are translated with the user's keymap (console.device RawKeyConvert).
 *
 *   RwbWindow *w = rwb_open(&spec);                  // 0 when no window could be opened
 *   for (;;) {
 *       RwbEvent ev;
 *       rwb_wait(w);
 *       while (rwb_next_event(w, &ev)) { ... }        // RWB_EV_CLOSE, RWB_EV_KEY, RWB_EV_MENU, ...
 *   }
 *   rwb_close(w);
 *
 * Coordinates are relative to the inner area of the window (0,0 is the pixel under the title bar).
 */
#ifndef CMS_RETRO_WB_H
#define CMS_RETRO_WB_H

#include <exec/types.h>
#include <intuition/intuition.h>
#include <intuition/screens.h>
#include <graphics/rastport.h>

/* A menu table: a RWB_MENU(title) entry starts a menu, RWB_ITEM entries follow, RWB_END closes the table. */
typedef struct RwbMenuItem
{
    const char *label;
    char key;              /* right-Amiga shortcut, 0 for none */
    int id;                /* reported in RWB_EV_MENU; above 0 */
} RwbMenuItem;

#define RWB_MENU(title) { (title), 0, -1 }
#define RWB_ITEM(label, key, id) { (label), (key), (id) }
#define RWB_SEPARATOR { "--------", 0, -2 }
#define RWB_END { 0, 0, 0 }

#define RWB_SIZABLE 1      /* size gadget; RWB_EV_RESIZE is reported */
#define RWB_MOUSEMOVE 2    /* RWB_EV_MOVE is reported */

typedef struct RwbSpec
{
    const char *title;
    short width, height;           /* wanted inner size; 0 = as large as the screen allows */
    short min_width, min_height;   /* inner size limits of a sizable window */
    unsigned char flags;
    const RwbMenuItem *menu;       /* 0 = no menus */
} RwbSpec;

enum
{
    RWB_EV_NONE, RWB_EV_CLOSE, RWB_EV_KEY, RWB_EV_MENU, RWB_EV_MOUSEDOWN, RWB_EV_MOUSEUP, RWB_EV_MOVE,
    RWB_EV_REFRESH, RWB_EV_RESIZE, RWB_EV_ACTIVE, RWB_EV_INACTIVE
};

typedef struct RwbEvent
{
    unsigned char type;
    unsigned char ascii;       /* RWB_EV_KEY: the character from the keymap, 0 for cursor, function and help keys */
    unsigned char raw;         /* RWB_EV_KEY: raw key code (RWB_KEY_*) */
    unsigned char button;      /* mouse events: 1 left, 2 right */
    UWORD qualifier;           /* IEQUALIFIER_* */
    short x, y;                /* mouse position, inner coordinates */
    int id;                    /* RWB_EV_MENU */
} RwbEvent;

#define RWB_KEY_DEL 0x46
#define RWB_KEY_ESC 0x45
#define RWB_KEY_UP 0x4C
#define RWB_KEY_DOWN 0x4D
#define RWB_KEY_RIGHT 0x4E
#define RWB_KEY_LEFT 0x4F
#define RWB_KEY_F1 0x50
#define RWB_KEY_HELP 0x5F

/* Pens of the running screen. paper is the brightest and ink the darkest pen, the others follow DrawInfo. */
typedef struct RwbPens
{
    unsigned char background, text, shine, shadow, fill, filltext, paper, ink, accent, error;
} RwbPens;

typedef struct RwbWindow
{
    struct Window *window;
    struct Screen *screen;
    struct RastPort *rp;
    struct TextFont *font;       /* Topaz 8: every character is 8 x 8, set in rp */
    RwbPens pens;
    short left, top;             /* inner area inside the window */
    short width, height;         /* inner size, updated on RWB_EV_RESIZE */
    short colors;                /* pens of the screen, at most 256 */
    struct Menu *menus;
    UWORD pending_menu;
    unsigned char active;
} RwbWindow;

/* Size and depth of the Workbench screen before a window is opened. Returns 0 when it cannot be read. */
int rwb_screen_info(short *width, short *height, short *depth, short *title_height, short *border_x, short *border_bottom);

RwbWindow *rwb_open(const RwbSpec *spec);
void rwb_close(RwbWindow *w);

/* Sleeps until a message arrives; returns at once while a menu selection is still queued. */
void rwb_wait(RwbWindow *w);
/* Fetches the next event without waiting; 0 when there is none. */
int rwb_next_event(RwbWindow *w, RwbEvent *event);
void rwb_set_title(RwbWindow *w, const char *title);

/* Colours: the RGB (8 bits each) of a pen and the pen nearest to a colour. */
void rwb_pen_rgb(const RwbWindow *w, int pen, unsigned char *r, unsigned char *g, unsigned char *b);
int rwb_match_pen(const RwbWindow *w, int r, int g, int b);

/* Drawing in inner coordinates, clipped to the inner area. */
void rwb_fill(RwbWindow *w, short x, short y, short width, short height, int pen);
void rwb_text(RwbWindow *w, short x, short y, const char *text, int length, int pen, int paper); /* y = top of the 8 pixel cell */
void rwb_box(RwbWindow *w, short x, short y, short width, short height, int raised);           /* 3D frame */

/* String building without printf, which would make libnix require the floating point libraries from the disk:
   append text (at most limit characters) or a number to a buffer and return its new end. */
char *rwb_append(char *end, const char *text, int limit);
char *rwb_append_number(char *end, unsigned long value);

/* Requesters: modal windows on the same screen; they work with the mouse and the keyboard (Return and Esc). */
/* buttons is a "|" separated list; returns the index of the chosen button, -1 for Esc or the close gadget. */
int rwb_message(RwbWindow *w, const char *title, const char *text, const char *buttons);
/* Edits buffer (size bytes) in place; returns 1 for OK. */
int rwb_ask(RwbWindow *w, const char *title, const char *prompt, char *buffer, int size);
/* A file requester: a list of the drawer of path, a name field and OK/Cancel. path (size bytes) gets the choice. */
int rwb_file_request(RwbWindow *w, const char *title, char *path, int size);

#endif
