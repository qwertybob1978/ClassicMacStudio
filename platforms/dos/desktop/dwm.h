#ifndef DWM_H
#define DWM_H

/*
 * The DOS desktop window manager. Every program is a FreeRTOS task. The shell task owns the screen, the menu bar, the
 * Start menu and the windows; a program opens a window and then either
 *
 *   - builds LVGL objects in the window's client area (hold dwm_lock() around every LVGL call) and waits for events,
 *   - or draws into its own 1-bit surface (dwm_surface()) and calls dwm_present() for the changed rows.
 *
 * Keys and clicks of the focused window arrive in that window's event queue. A program must return from its entry
 * function when it receives DWM_EV_CLOSE; the window is destroyed and the task deleted afterwards.
 */

#include "dwm_mem.h"
#include "dwm_icon_names.h"

typedef struct DwmWindow DwmWindow;

enum {
    DWM_EV_NONE,
    DWM_EV_KEY,        /* code: a character, or 0x100 + the BIOS scan code of an extended key */
    DWM_EV_CLICK,      /* x, y in the client area or surface; code 1 = left, 2 = right button */
    DWM_EV_COMMAND,    /* code: the id of a button made with dwm_button() */
    DWM_EV_RESIZE,     /* the user resized the window: x, y are the new client width and height */
    DWM_EV_CLOSE       /* leave now */
};

typedef struct DwmEvent {
    unsigned char type;
    int code;
    int x, y;
} DwmEvent;

#define DWM_KEY_UP    0x148
#define DWM_KEY_DOWN  0x150
#define DWM_KEY_LEFT  0x14B
#define DWM_KEY_RIGHT 0x14D

/* A program in the Start menu. flags: DWM_APP_*. */
typedef struct DwmApp {
    const char *id;                 /* up to 11 characters: the task name */
    const char *title;
    void (*entry)(void);
    unsigned short stack_words;     /* 16-bit words */
    unsigned char flags;
    unsigned char icon;             /* DWM_ICON_* of dwm_icon_names.h */
} DwmApp;

#define DWM_APP_AUTOSTART 1         /* opened when the desktop starts */

extern const DwmApp dwm_apps[];     /* ends with a null id; generated from apps.cfg */

/* Screen */
typedef struct DwmScreen {
    int width, height;
    int menu_height;                /* the work area starts below the menu bar */
    const char *display;            /* "Hercules", "CGA 640x200" ... */
} DwmScreen;

const DwmScreen *dwm_screen(void);

/* LVGL lock (recursive). */
void dwm_lock(void);
void dwm_unlock(void);

/* Opens the calling program's window with a client area of width x height pixels (clipped to the screen; 0: as large
 * as the work area). A window that does not fit below the menu bar with a title bar loses the title bar and is closed
 * from the menu bar instead. Returns 0 when there is no memory. */
DwmWindow *dwm_open(const char *title, int width, int height);
void dwm_title(DwmWindow *window, const char *title);
/* The client area as an LVGL object (white, no padding). */
void *dwm_client(DwmWindow *window);

/* Widgets in the client area; call inside dwm_lock(). dwm_label returns the lv_obj_t of the label. */
void *dwm_label(DwmWindow *window, int x, int y, const char *text);
void *dwm_button(DwmWindow *window, int x, int y, int width, int height, const char *text, int id);
void dwm_set_text(void *label, const char *text);
/* A button with a 16 x 16 icon, and an icon on its own (size 12 or 16); both in the text colour. */
void *dwm_icon_button(DwmWindow *window, int x, int y, int width, int height, int icon, int id);
void *dwm_icon_label(DwmWindow *window, int x, int y, int icon, int size);

/* Waits up to milliseconds (0: only look, -1: for ever). Returns the event type. */
int dwm_wait(DwmWindow *window, DwmEvent *event, long milliseconds);
/* After DWM_EV_CLOSE: the program is not leaving yet (it asks about unsaved changes first). Without this call a
 * program that has not returned within 3 seconds is ended. */
void dwm_close_refuse(DwmWindow *window);
/* Lets the other tasks run for a while. */
void dwm_sleep(unsigned milliseconds);

/* A 1-bit surface the program owns (bit 7 leftmost, 1 = lit), shown at the client area's top left corner. bits may
 * be 0: the window manager then allocates it from the program's memory (see dwm_alloc). */
unsigned char __far *dwm_surface(DwmWindow *window, unsigned char __far *bits, int width, int height, int stride);
/* Shows rows top .. bottom - 1 of the surface. */
void dwm_present(DwmWindow *window, int top, int bottom);

/* Memory of the calling program, released when it ends. With EMS it lives in the program's own pages, which are
 * mapped into the page frame while its task runs; without EMS it comes from the far heap. */
void __far *dwm_alloc(unsigned size);

/* Sound: the focused program's tone (voice 0 tune, 1 effects), a MIDI note, 0 = silence. */
void dwm_tone(int voice, int note, int noise);
void dwm_beep(void);

/* The pointer over the focused window: the held buttons (1 left, 2 right) with its position in the client area, or -1
 * when the pointer is not over it. */
int dwm_pointer(DwmWindow *window, int *x, int *y);

/* 1 while the calling program's window is the focused one. */
int dwm_focused(DwmWindow *window);

#endif
