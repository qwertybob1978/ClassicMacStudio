#include <string.h>
#include <stdlib.h>
#include "riscos.h"
#include "riscos_wimp.h"

static int task;
static int menu_block[64];

/* The Wimp calls that take R1 = block are written out one by one: the SWI number is part of the instruction. */
#define WIMP_R1(name, swi) \
    static int name(void *block) \
    { \
        register int r0 asm("r0") = 0; \
        register void *r1 asm("r1") = block; \
        asm volatile("swi " swi : "+r"(r0), "+r"(r1) : : "r2", "r3", "lr", "cc", "memory"); \
        return r0; \
    }

WIMP_R1(create_window, "0x400c1")
WIMP_R1(open_window, "0x400c5")
WIMP_R1(close_window, "0x400c6")
WIMP_R1(redraw_window, "0x400c8")
WIMP_R1(update_window, "0x400c9")
WIMP_R1(get_rectangle, "0x400ca")

/* The messages the task asks for beyond Message_Quit, which is always sent. */
static const int messages[] = { 0 };

void wimp_start(const char *task_name)
{
    register int r0 asm("r0") = 310;
    register int r1 asm("r1") = 0x4b534154;        /* "TASK" */
    register const char *r2 asm("r2") = task_name;
    register const int *r3 asm("r3") = messages;
    asm volatile("swi 0x400c0" : "+r"(r0), "+r"(r1), "+r"(r2), "+r"(r3) : : "lr", "cc", "memory");
    task = r1;
}

void wimp_stop(void)
{
    register int r0 asm("r0") = task;
    register int r1 asm("r1") = 0x4b534154;
    asm volatile("swi 0x400dd" : "+r"(r0), "+r"(r1) : : "lr", "cc", "memory");
}

int wimp_create_window(const char *title, int width, int height)
{
    static int block[23];
    static char titles[4][40];
    static int used;
    char *kept = titles[used++ & 3];
    strncpy(kept, title, 39);
    memset(block, 0, sizeof block);
    block[0] = 0; block[1] = -height; block[2] = width; block[3] = 0;
    block[6] = -1;
    block[7] = (int)0x87000002;                    /* new flags, title bar, close and back icons, movable */
    ((char *)&block[8])[0] = 7; ((char *)&block[8])[1] = 2; ((char *)&block[8])[2] = 7; ((char *)&block[8])[3] = 0;
    ((char *)&block[8])[4] = 3; ((char *)&block[8])[5] = 1; ((char *)&block[8])[6] = 12;
    block[10] = 0; block[11] = -height; block[12] = width; block[13] = 0;
    block[14] = 0x119;                             /* indirected, centred text title */
    block[15] = 3 << 12;                           /* clicks are reported */
    block[16] = 1;
    block[18] = (int)kept; block[19] = -1; block[20] = 40;
    return create_window(block);
}

void wimp_open(WimpBlock *block)
{
    open_window(block);
}

void wimp_open_centred(int window, int width, int height)
{
    static const int wanted[] = { 11, 4, 12, 5, -1 };
    int values[4], screen_w, screen_h, block[8];
    riscos_vdu_variables(wanted, values);
    screen_w = (values[0] + 1) << values[1];
    screen_h = (values[2] + 1) << values[3];
    block[0] = window;
    block[1] = (screen_w - width) / 2 & ~3;
    block[2] = (screen_h - height) / 2 & ~3;
    block[3] = block[1] + width;
    block[4] = block[2] + height;
    block[5] = 0; block[6] = 0; block[7] = -1;
    open_window(block);
}

void wimp_close(int window)
{
    close_window(&window);
}

int wimp_iconbar(const char *sprite)
{
    static int block[9];
    block[0] = -1;                                 /* right of the icon bar */
    block[1] = 0; block[2] = 0; block[3] = 68; block[4] = 68;
    block[5] = 0x301a;                             /* sprite, centred, click button type */
    memset(&block[6], 0, 12);
    strncpy((char *)&block[6], sprite, 12);
    {
    /* The registers are loaded after the calls above: a function call may change r0 and r1. */
    register int r0 asm("r0") = 0;
    register int *r1 asm("r1") = block;
    asm volatile("swi 0x400c2" : "+r"(r0), "+r"(r1) : : "lr", "cc", "memory");
    return r0;
    }
}

void wimp_menu(const char *title, const char *const *items, int count, int x, int y)
{
    int i, width = 160;
    int *item;
    if (count > 8) count = 8;
    memset(menu_block, 0, sizeof menu_block);
    strncpy((char *)menu_block, title, 12);
    ((char *)menu_block)[12] = 7; ((char *)menu_block)[13] = 2; ((char *)menu_block)[14] = 7; ((char *)menu_block)[15] = 0;
    for (i = 0; i < count; ++i) if ((int)strlen(items[i]) * 16 + 24 > width) width = (int)strlen(items[i]) * 16 + 24;
    menu_block[4] = width; menu_block[5] = 44; menu_block[6] = 0;
    for (i = 0; i < count; ++i) {
        item = menu_block + 7 + i * 6;
        item[0] = i == count - 1 ? 0x80 : 0;
        item[1] = -1;
        item[2] = 0x07000021;                      /* text, filled, black on white */
        strncpy((char *)&item[3], items[i], 12);
    }
    {
    register const int *r1 asm("r1") = menu_block;
    register int r2 asm("r2") = x - 64;
    register int r3 asm("r3") = y;
    asm volatile("swi 0x400d4" : "+r"(r1), "+r"(r2), "+r"(r3) : : "r0", "lr", "cc", "memory");
    }
}

int wimp_poll(WimpBlock *block)
{
    register int r0 asm("r0") = 1;                 /* mask out null events */
    register void *r1 asm("r1") = block;
    register int r3 asm("r3") = 0;
    asm volatile("swi 0x400c7" : "+r"(r0), "+r"(r1), "+r"(r3) : : "r2", "lr", "cc", "memory");
    return r0 == 18 ? WIMP_MESSAGE : r0;
}

int wimp_quit_requested(const WimpBlock *block)
{
    return block->w[4] == 0;                       /* Message_Quit */
}

static void origin(const WimpBlock *block, int *x, int *y)
{
    *x = block->w[1] - block->w[5];
    *y = block->w[4] - block->w[6];
}

int wimp_redraw(WimpBlock *block, int *origin_x, int *origin_y)
{
    int more = redraw_window(block);
    origin(block, origin_x, origin_y);
    return more;
}

int wimp_update(int window, int x0, int y0, int x1, int y1, WimpBlock *block, int *origin_x, int *origin_y)
{
    int more;
    block->w[0] = window;
    block->w[1] = x0; block->w[2] = y0; block->w[3] = x1; block->w[4] = y1;
    more = update_window(block);
    origin(block, origin_x, origin_y);
    return more;
}

int wimp_next_rectangle(WimpBlock *block)
{
    return get_rectangle(block);
}

void wimp_force_redraw(int window, int x0, int y0, int x1, int y1)
{
    register int r0 asm("r0") = window;
    register int r1 asm("r1") = x0;
    register int r2 asm("r2") = y0;
    register int r3 asm("r3") = x1;
    register int r4 asm("r4") = y1;
    asm volatile("swi 0x400d1" : "+r"(r0), "+r"(r1), "+r"(r2), "+r"(r3), "+r"(r4) : : "lr", "cc", "memory");
}

void wimp_colour(int colour)
{
    register int r0 asm("r0") = colour;
    asm volatile("swi 0x400e6" : "+r"(r0) : : "lr", "cc");
}

void wimp_fill(int x0, int y0, int x1, int y1)
{
    riscos_plot(4, x0, y0);
    riscos_plot(101, x1 - 1, y1 - 1);
}

void wimp_text(int x, int y, const char *text, int length)
{
    riscos_plot(4, x, y - 1);
    riscos_write(text, length);
}

void wimp_caret(int window)
{
    register int r0 asm("r0") = window;
    register int r1 asm("r1") = -1;
    register int r2 asm("r2") = 0;
    register int r3 asm("r3") = 0;
    register int r4 asm("r4") = 0x02000000;        /* invisible */
    register int r5 asm("r5") = -1;
    asm volatile("swi 0x400d2" : "+r"(r0), "+r"(r1), "+r"(r2), "+r"(r3), "+r"(r4), "+r"(r5) : : "lr", "cc");
}

void wimp_key_pass(int key)
{
    register int r0 asm("r0") = key;
    asm volatile("swi 0x400dc" : "+r"(r0) : : "lr", "cc");
}
