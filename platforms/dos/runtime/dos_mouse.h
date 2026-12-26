#ifndef CMS_DOS_MOUSE_H
#define CMS_DOS_MOUSE_H

/* Mouse support for DOS programs through the INT 33h mouse driver interface (Open Watcom, 16-bit).
 *
 * Original code written from the public INT 33h function documentation. Any driver that provides INT 33h works:
 * the DOSBox-X built-in driver, CuteMouse/CTMouse (GPL), the Microsoft Mouse driver, MOUSE.COM from a PCem guest.
 * Nothing here needs a driver to be present: dosmouse_reset() reports "no mouse" and every other call is then a
 * no-op, so keyboard-only operation keeps working.
 *
 * The header has two parts.
 *   1. Pure logic (coordinate scaling, hit testing, button edges, click hotspots). It has no DOS calls, so the
 *      host tests compile it with -DDOSMOUSE_NO_HW and check it on the development machine.
 *   2. The INT 33h calls (reset/detect, show/hide cursor, position and buttons, range, text cursor, motion counters).
 *
 * Coordinates the driver reports ("virtual" coordinates):
 *   - text modes: pixels of a 640 x 200 grid whatever the number of columns, so an 80 column cell is 8 wide and a
 *     40 column cell is 16 wide; a text row is 8 high;
 *   - CGA 320 x 200 (modes 4 and 5) and VGA mode 13h: x is doubled (0..639), y is 0..199;
 *   - CGA 640 x 200 (mode 6), EGA and VGA 640 modes: the real pixel position;
 *   - a hardware-specific mode the driver does not know (Hercules graphics set up by a program): the program sets the
 *     range itself with dosmouse_set_range(), then the values are real pixels.
 */

#define DOSMOUSE_LEFT   1
#define DOSMOUSE_RIGHT  2
#define DOSMOUSE_MIDDLE 4

/* ---- Part 1: pure logic ------------------------------------------------------------------------------------- */

typedef struct DosMouse
{
    unsigned char present;   /* 1 when an INT 33h driver answered dosmouse_reset() */
    unsigned char buttons;   /* number of buttons, 2 when the driver says "two or more" */
    unsigned char state;     /* DOSMOUSE_* bits held now */
    unsigned char pressed;   /* bits that went down since the previous dosmouse_poll() */
    unsigned char released;  /* bits that went up since the previous dosmouse_poll() */
    unsigned short x;        /* driver ("virtual") position */
    unsigned short y;
} DosMouse;

/* A hotspot is a rectangle of screen cells (text columns/rows, or 8 x 8 tiles) that stands for a key. */
typedef struct DosMouseHotspot
{
    unsigned char col, row, w, h;
    int key;
} DosMouseHotspot;

/* Maps native screen pixels to logical pixels of a frame drawn at (origin_x, origin_y):
 * logical = (native - origin) * den / num, where num/den is the number of native pixels per logical pixel
 * (2/1 for pixel doubling, 3/2 for the Hercules vertical stretch). */
typedef struct DosMouseMap
{
    short origin_x, origin_y;
    short x_num, x_den, y_num, y_den;
} DosMouseMap;

/* Virtual driver x to native x for a mode that is native_width pixels wide: the driver doubles x in 320 pixel modes. */
static unsigned short dosmouse_native_x(unsigned short raw_x, unsigned short native_width)
{
    return native_width >= 640 ? raw_x : (unsigned short)(((unsigned long)raw_x * native_width) / 640UL);
}

/* The text cell under a virtual coordinate; columns is 40 or 80 for x (the grid is 640 wide), pass 80 (cell 8) for y. */
static unsigned short dosmouse_text_cell(unsigned short raw, unsigned short columns)
{
    unsigned short cell = (unsigned short)(640U / (columns ? columns : 80U));
    return (unsigned short)(raw / cell);
}

/* Logical coordinate of one axis, or -1 when it is outside 0..limit-1 (the border around a centred frame). */
static short dosmouse_axis(short native, short origin, short num, short den, short limit)
{
    long value;
    if (native < origin || num <= 0 || den <= 0) return -1;
    value = ((long)(native - origin) * den) / num;
    return value >= limit ? (short)-1 : (short)value;
}

/* Logical position of the pointer; returns 1 when it is inside the frame (logical_w x logical_h), else 0. The
 * coordinates are clamped into the frame either way, so a cursor can be drawn at the edge. */
static int dosmouse_logical(const DosMouseMap *map, unsigned short native_x, unsigned short native_y,
                            short logical_w, short logical_h, short *lx, short *ly)
{
    short x = dosmouse_axis((short)native_x, map->origin_x, map->x_num, map->x_den, logical_w);
    short y = dosmouse_axis((short)native_y, map->origin_y, map->y_num, map->y_den, logical_h);
    int inside = x >= 0 && y >= 0;
    if (x < 0) x = native_x < (unsigned short)map->origin_x ? 0 : (short)(logical_w - 1);
    if (y < 0) y = native_y < (unsigned short)map->origin_y ? 0 : (short)(logical_h - 1);
    *lx = x;
    *ly = y;
    return inside;
}

/* Moves a position kept by the program by a motion in mickeys, clamped to 0..max. Display modes the driver does
 * not know (Hercules graphics programmed directly) look like text mode to it and AX = 0003h then reports whole
 * character cells, so such programs integrate the motion counters (AX = 000Bh) themselves. */
static short dosmouse_integrate(short position, short mickeys, short gain, short max)
{
    long value = (long)position + (long)mickeys * gain;
    if (value < 0) value = 0;
    if (value > max) value = max;
    return (short)value;
}

/* Per video mode: the coordinate space the driver reports (virtual) and the real screen (native). BIOS modes the
 * driver knows report 640 wide (x doubled in 320 pixel modes); a mode a program sets up itself (Hercules graphics) is
 * unknown to the driver, so the program sets the range with dosmouse_set_range() to the native size and learns what
 * the driver really honours with dosmouse_calibrate() or the corner calibration below. */
typedef struct DosMouseMode
{
    const char *name;
    unsigned short virtual_w, virtual_h, native_w, native_h;
} DosMouseMode;

static const DosMouseMode dosmouse_modes[] = {
    { "text80x25", 640, 200, 640, 200 },      /* BIOS 3 / 7: cells are 8 virtual pixels (Hercules text cells are 9 x 14 native) */
    { "text40x25", 640, 200, 640, 200 },      /* BIOS 1: a cell is 16 virtual pixels wide */
    { "cga320x200", 640, 200, 320, 200 },     /* BIOS 4 / 5 */
    { "cga640x200", 640, 200, 640, 200 },     /* BIOS 6 */
    { "ega320x200", 640, 200, 320, 200 },     /* BIOS 0Dh */
    { "ega640x200", 640, 200, 640, 200 },     /* BIOS 0Eh */
    { "ega640x350", 640, 350, 640, 350 },     /* BIOS 10h */
    { "vga640x480", 640, 480, 640, 480 },     /* BIOS 12h */
    { "vga320x200", 640, 200, 320, 200 },     /* BIOS 13h */
    { "herc720x348", 720, 348, 720, 348 }     /* set up by the program; the range is set to the native size */
};

static const DosMouseMode *dosmouse_find_mode(const char *name)
{
    unsigned i, j;
    for (i = 0; i < sizeof dosmouse_modes / sizeof dosmouse_modes[0]; ++i)
    {
        for (j = 0; name[j] && dosmouse_modes[i].name[j] == name[j]; ++j) { }
        if (name[j] == 0 && dosmouse_modes[i].name[j] == 0) return &dosmouse_modes[i];
    }
    return 0;
}

/* Driver coordinate to native pixel for one axis of a mode: raw * native / virtual, 0..native-1. */
static unsigned short dosmouse_to_native(unsigned short raw, unsigned short virtual_size, unsigned short native_size)
{
    unsigned long value = ((unsigned long)raw * native_size) / (virtual_size ? virtual_size : native_size);
    return value >= native_size ? (unsigned short)(native_size - 1) : (unsigned short)value;
}

/* Corner calibration: the user clicked a mark at native t0 and another at native t1 and the driver reported raw r0 and
 * r1 there. Maps any raw value to native pixels (linear, clamped to 0..max). Needs r0 != r1. */
static short dosmouse_cal_map(unsigned short raw, unsigned short r0, unsigned short r1, short t0, short t1, short max)
{
    long value;
    if (r0 == r1) return (short)raw;
    value = (long)t0 + ((long)raw - (long)r0) * (long)(t1 - t0) / (long)((long)r1 - (long)r0);
    if (value < 0) value = 0;
    if (value > max) value = max;
    return (short)value;
}

/* Scales a driver coordinate whose largest value is raw_max to a native range 0..native_max. */
static unsigned short dosmouse_scale(unsigned short raw, unsigned short raw_max, unsigned short native_max)
{
    unsigned long value;
    if (raw_max == 0) return raw;
    value = ((unsigned long)raw * native_max) / raw_max;
    return value > native_max ? native_max : (unsigned short)value;
}

/* Pointer position for a program that tracks it itself: motion counters win; a driver that reports no motion but a
 * new absolute position (DOSBox-X with host mouse integration) is followed through that position instead.
 * last_x/last_y hold the previous absolute position. max_x/max_y clamp. */
static void dosmouse_follow(short *x, short *y, short mickeys_x, short mickeys_y, unsigned short raw_x,
                            unsigned short raw_y, unsigned short *last_x, unsigned short *last_y,
                            short max_x, short max_y)
{
    if (mickeys_x || mickeys_y)
    {
        *x = dosmouse_integrate(*x, mickeys_x, 1, max_x);
        *y = dosmouse_integrate(*y, mickeys_y, 1, max_y);
    }
    else if (raw_x != *last_x || raw_y != *last_y)
    {
        *x = dosmouse_integrate((short)raw_x, 0, 1, max_x);
        *y = dosmouse_integrate((short)raw_y, 0, 1, max_y);
    }
    *last_x = raw_x;
    *last_y = raw_y;
}

/* 1 when (x, y) lies in the rectangle at (rx, ry) of size rw x rh. */
static int dosmouse_hit(short x, short y, short rx, short ry, short rw, short rh)
{
    return x >= rx && y >= ry && x < rx + rw && y < ry + rh;
}

/* Index of the span x falls in, for spans that start at starts[0..count-1] and run to the next start (the last one to
 * end); -1 when x is outside. Toolbars of buttons use it: starts are the button positions. */
static short dosmouse_span_index(short x, const short *starts, short count, short end)
{
    short i;
    if (count <= 0 || x < starts[0] || x >= end) return -1;
    for (i = count - 1; i > 0; --i)
        if (x >= starts[i]) return i;
    return 0;
}

/* Index of the column at x for columns of the given pixel widths laid out from x0; -1 when x is outside them. */
static short dosmouse_col_at(short x, short x0, const short *widths, short count)
{
    short i;
    if (x < x0) return -1;
    for (i = 0; i < count; ++i)
    {
        if (x < x0 + widths[i]) return i;
        x0 = (short)(x0 + widths[i]);
    }
    return -1;
}

/* Index of the row at y for count rows of row_h pixels from y0; -1 when y is outside them. */
static short dosmouse_row_at(short y, short y0, short row_h, short count)
{
    short row;
    if (y < y0 || row_h <= 0) return -1;
    row = (short)((y - y0) / row_h);
    return row < count ? row : (short)-1;
}

/* Buttons that went down between two samples. */
static unsigned char dosmouse_edges(unsigned char before, unsigned char now)
{
    return (unsigned char)(now & (unsigned char)~before);
}

/* The key of the first hotspot containing cell (col, row), or 0 when none does. */
static int dosmouse_find_hotspot(const DosMouseHotspot *list, unsigned char count, short col, short row)
{
    unsigned char i;
    for (i = 0; i < count; ++i)
        if (dosmouse_hit(col, row, list[i].col, list[i].row, list[i].w, list[i].h)) return list[i].key;
    return 0;
}

/* ---- Part 2: INT 33h ---------------------------------------------------------------------------------------- */

#ifndef DOSMOUSE_NO_HW
#include <dos.h>
#include <i86.h>
#include <stdio.h>
#include <stdlib.h>

static void dosmouse_call(union REGS *regs)
{
    int86(0x33, regs, regs);
}

/* AX = 0000h: detects the driver and resets it. Fills *mouse; returns 1 when a driver is present.
 * An unhooked INT 33h (null vector or a bare IRET) means "no driver": calling it would do nothing useful. */
static int dosmouse_reset(DosMouse *mouse)
{
    union REGS regs;
    struct SREGS segs;
    unsigned char __far *handler;
    mouse->present = 0;
    mouse->buttons = 0;
    mouse->state = mouse->pressed = mouse->released = 0;
    mouse->x = mouse->y = 0;
#if defined(__386__)
    /* Under a 32-bit extender int 33h may simply be called: an unhooked vector leaves AX alone. */
    (void)segs;
    (void)handler;
#else
    regs.h.ah = 0x35;   /* get interrupt vector 33h */
    regs.h.al = 0x33;
    segread(&segs);
    int86x(0x21, &regs, &regs, &segs);
    if (segs.es == 0 && regs.w.bx == 0) return 0;
    handler = (unsigned char __far *)MK_FP(segs.es, regs.w.bx);
    if (*handler == 0xCF) return 0;   /* IRET */
#endif
    regs.w.ax = 0;
    dosmouse_call(&regs);
    if (regs.w.ax != 0xFFFF) return 0;
    mouse->present = 1;
    mouse->buttons = regs.w.bx == 0xFFFF || regs.w.bx == 0 ? 2 : (unsigned char)regs.w.bx;
    return 1;
}

/* 1 when the program runs in an emulator that needs the position workarounds (host mouse integration, a driver that
 * ignores the range): the IDE's emulator run sets the DOS variable CSEMU=1, and a MOUSE.CAL file beside the program
 * (written by the F9 calibration) also counts. On real hardware this is 0: the program then trusts the driver and
 * applies only the fixed virtual-to-pixel mapping that INT 33h itself defines (dosmouse_modes). */
static int dosmouse_emulator(void)
{
    FILE *file;
    const char *flag = getenv("CSEMU");
    if (flag && flag[0] == '1') return 1;
    file = fopen("MOUSE.CAL", "r");
    if (file) { fclose(file); return 1; }
    return 0;
}

/* AX = 0001h / 0002h: show or hide the driver's cursor (text modes and the BIOS graphics modes it knows). */
static void dosmouse_show(const DosMouse *mouse)
{
    union REGS regs;
    if (!mouse->present) return;
    regs.w.ax = 1;
    dosmouse_call(&regs);
}

static void dosmouse_hide(const DosMouse *mouse)
{
    union REGS regs;
    if (!mouse->present) return;
    regs.w.ax = 2;
    dosmouse_call(&regs);
}

/* AX = 0003h: position and buttons. Updates state, pressed and released relative to the previous poll. */
static void dosmouse_poll(DosMouse *mouse)
{
    union REGS regs;
    unsigned char now;
    if (!mouse->present) return;
    regs.w.ax = 3;
    dosmouse_call(&regs);
    now = (unsigned char)(regs.w.bx & 7);
    mouse->pressed = dosmouse_edges(mouse->state, now);
    mouse->released = dosmouse_edges(now, mouse->state);
    mouse->state = now;
    mouse->x = regs.w.cx;
    mouse->y = regs.w.dx;
}

/* AX = 0004h: moves the pointer. */
static void dosmouse_set_position(const DosMouse *mouse, unsigned short x, unsigned short y)
{
    union REGS regs;
    if (!mouse->present) return;
    regs.w.ax = 4;
    regs.w.cx = x;
    regs.w.dx = y;
    dosmouse_call(&regs);
}

/* AX = 0007h and 0008h: the area the pointer can move in, in driver coordinates. */
static void dosmouse_set_range(const DosMouse *mouse, unsigned short max_x, unsigned short max_y)
{
    union REGS regs;
    if (!mouse->present) return;
    regs.w.ax = 7;
    regs.w.cx = 0;
    regs.w.dx = max_x;
    dosmouse_call(&regs);
    regs.w.ax = 8;
    regs.w.cx = 0;
    regs.w.dx = max_y;
    dosmouse_call(&regs);
}

/* For display modes the driver does not know (Hercules graphics): drivers differ in whether they honour the range set
 * with dosmouse_set_range(). This moves the pointer to the far corner (want_x, want_y) and reads back what the driver
 * reports there, so dosmouse_scale() can map its coordinates to the screen. Leaves the pointer in the middle. */
static void dosmouse_calibrate(DosMouse *mouse, unsigned short want_x, unsigned short want_y,
                               unsigned short *max_x, unsigned short *max_y)
{
    union REGS regs;
    *max_x = want_x;
    *max_y = want_y;
    if (!mouse->present) return;
    dosmouse_set_position(mouse, want_x, want_y);
    regs.w.ax = 3;
    dosmouse_call(&regs);
    if (regs.w.cx > 0) *max_x = regs.w.cx;
    if (regs.w.dx > 0) *max_y = regs.w.dx;
    dosmouse_set_position(mouse, want_x / 2, want_y / 2);
}

/* AX = 000Fh: mickeys per 8 pixels, horizontal and vertical (the driver default is 8 and 16). */
static void dosmouse_set_ratio(const DosMouse *mouse, unsigned short horizontal, unsigned short vertical)
{
    union REGS regs;
    if (!mouse->present) return;
    regs.w.ax = 0x0F;
    regs.w.cx = horizontal;
    regs.w.dx = vertical;
    dosmouse_call(&regs);
}

/* AX = 000Ah: text mode cursor. software != 0 gives the inverse-colour block (the usual pointer in text mode);
 * otherwise the hardware cursor is used. */
static void dosmouse_text_cursor(const DosMouse *mouse, int software)
{
    union REGS regs;
    if (!mouse->present) return;
    regs.w.ax = 0x0A;
    regs.w.bx = software ? 0 : 1;
    regs.w.cx = software ? 0x77FF : 0;
    regs.w.dx = software ? 0x7700 : 7;
    dosmouse_call(&regs);
}

/* AX = 000Bh: motion since the previous call, in mickeys (signed). */
static void dosmouse_motion(const DosMouse *mouse, short *dx, short *dy)
{
    union REGS regs;
    *dx = *dy = 0;
    if (!mouse->present) return;
    regs.w.ax = 0x0B;
    dosmouse_call(&regs);
    *dx = (short)regs.w.cx;
    *dy = (short)regs.w.dx;
}
#endif /* DOSMOUSE_NO_HW */

#endif
