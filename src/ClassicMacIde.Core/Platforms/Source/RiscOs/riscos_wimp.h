/* A small layer over the RISC OS Window Manager (Wimp): desktop tasks that multitask cooperatively. Works on RISC OS 3.1
 * (26-bit) and RISC OS 5 (32-bit). */
#ifndef CMS_RISCOS_WIMP_H
#define CMS_RISCOS_WIMP_H

/* Events returned by wimp_poll(). */
enum { WIMP_REDRAW = 1, WIMP_OPEN = 2, WIMP_CLOSE = 3, WIMP_CLICK = 6, WIMP_KEY = 8, WIMP_MENU = 9, WIMP_MESSAGE = 17 };

typedef union WimpBlock { int w[64]; char c[256]; } WimpBlock;

void wimp_start(const char *task_name);
void wimp_stop(void);
/* A window with a title bar, close and back icons; width x height in OS units (a 640 x 480 screen is 1280 x 960). */
int wimp_create_window(const char *title, int width, int height);
void wimp_open_centred(int window, int width, int height);
void wimp_open(WimpBlock *block);                     /* answer to WIMP_OPEN */
void wimp_close(int window);
int wimp_iconbar(const char *sprite);                 /* an icon on the right of the icon bar */
/* items: menu lines; the last one is closed by the Wimp. Show at the pointer position of a click. */
void wimp_menu(const char *title, const char *const *items, int count, int x, int y);
int wimp_poll(WimpBlock *block);                      /* blocks until an event, never returns null events */
int wimp_quit_requested(const WimpBlock *block);      /* a WIMP_MESSAGE that asks the task to quit */
/* Redraw loop: while (more) { draw at the origin; more = wimp_next_rectangle(&block); } */
int wimp_redraw(WimpBlock *block, int *origin_x, int *origin_y);
int wimp_update(int window, int x0, int y0, int x1, int y1, WimpBlock *block, int *origin_x, int *origin_y);
int wimp_next_rectangle(WimpBlock *block);
void wimp_force_redraw(int window, int x0, int y0, int x1, int y1);
void wimp_colour(int colour);                         /* 0 white ... 7 black, 8 blue, 11 red */
void wimp_fill(int x0, int y0, int x1, int y1);       /* in OS units, screen coordinates */
void wimp_text(int x, int y, const char *text, int length);  /* x, y: top left */
void wimp_caret(int window);                          /* take the input focus (the caret stays invisible) */
void wimp_key_pass(int key);                          /* a key the task does not use */
#endif
