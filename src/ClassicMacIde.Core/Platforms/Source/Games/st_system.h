#ifndef CMS_ST_SYSTEM_H
#define CMS_ST_SYSTEM_H

/* Atari ST / STE helpers of the portable game backends (m68k-atari-mintelf GCC): screen and palette, keyboard,
 * the joystick in port 1 and the mouse through the IKBD vectors, and the 8 x 8 system font. Include it in one
 * source file only. Everything goes through TOS (GEMDOS, BIOS, XBIOS), so the programs also run from the desktop. */

#include <mint/osbind.h>
#include <mint/ostruct.h>
#include <string.h>

/* ---- the joystick (port 1, the second port of the IKBD) ---- */

static volatile unsigned char st_joy_state;              /* bits 0 up, 1 down, 2 left, 3 right, 7 fire */
static volatile short st_mouse_x, st_mouse_y;
static volatile unsigned char st_mouse_buttons;          /* bit 0 left, bit 1 right */
static void (*st_old_joyvec)(void *);
static void (*st_old_mousevec)(void *);
static _KBDVECS *st_vectors;
static unsigned char st_uses_mouse, st_input_open;
static short st_mouse_max_x = 639, st_mouse_max_y = 399;   /* the pointer stays on the current screen */

/* TOS calls these from the IKBD interrupt with the packet address on the stack. */
static void st_joy_handler(void *packet)
{
    const unsigned char *bytes = (const unsigned char *)packet;
    if (bytes[0] == 0xFF) st_joy_state = bytes[2];
}

static void st_mouse_handler(void *packet)
{
    const signed char *bytes = (const signed char *)packet;
    unsigned char header = (unsigned char)bytes[0];
    short x = (short)(st_mouse_x + bytes[1]), y = (short)(st_mouse_y + bytes[2]);
    st_mouse_x = x < 0 ? 0 : (x > st_mouse_max_x ? st_mouse_max_x : x);
    st_mouse_y = y < 0 ? 0 : (y > st_mouse_max_y ? st_mouse_max_y : y);
    st_mouse_buttons = (unsigned char)(((header & 2) ? 1 : 0) | ((header & 1) ? 2 : 0));
}

/* mouse 0: the joystick is read (the IKBD then reports no mouse). mouse 1: the mouse is read, at (x, y) to start with. */
static void st_input_start(unsigned char mouse, short x, short y)
{
    static const char joystick_events[2] = { 0x12, 0x14 };   /* mouse off, joystick event reporting */
    st_vectors = (_KBDVECS *)Kbdvbase();
    st_uses_mouse = mouse;
    st_mouse_x = x;
    st_mouse_y = y;
    st_mouse_max_x = Getrez() == 0 ? 319 : 639;
    st_mouse_max_y = Getrez() == 2 ? 399 : 199;
    if (mouse) {
        st_old_mousevec = st_vectors->mousevec;
        st_vectors->mousevec = st_mouse_handler;
    } else {
        st_old_joyvec = st_vectors->joyvec;
        st_vectors->joyvec = st_joy_handler;
        Ikbdws(1, joystick_events);
    }
    st_input_open = 1;
}

static void st_input_stop(void)
{
    static const char relative_mouse[1] = { 0x08 };
    if (!st_input_open) return;
    if (st_uses_mouse) st_vectors->mousevec = st_old_mousevec;
    else {
        Ikbdws(0, relative_mouse);
        st_vectors->joyvec = st_old_joyvec;
    }
    st_input_open = 0;
}

/* The newly pushed joystick directions and fire as the keys the games use; 0 when nothing changed. */
static int st_joy_key(void)
{
    static unsigned char last;
    unsigned char now = st_joy_state, newly = (unsigned char)(now & ~last);
    last = now;
    if (newly & 0x08) return 'd';
    if (newly & 0x04) return 'a';
    if (newly & 0x02) return 's';
    if (newly & 0x01) return 'w';
    if (newly & 0x80) return ' ';
    return 0;
}

/* One key from the keyboard buffer: the ASCII code in the low byte and the scan code in bits 8..15, or 0. */
static unsigned short st_read_key(void)
{
    unsigned long raw;
    if (!Bconstat(2)) return 0;
    raw = (unsigned long)Bconin(2);
    return (unsigned short)((raw & 0xFF) | ((raw >> 8) & 0xFF00));
}

static long st_hz200_value;

static long st_read_hz200(void)
{
    st_hz200_value = *(volatile long *)0x4BA;
    return 0;
}

/* The 200 Hz system timer. */
static unsigned long st_ticks(void)
{
    Supexec(st_read_hz200);
    return (unsigned long)st_hz200_value;
}

/* ---- the screen ---- */

static short st_old_rez;
static short st_old_palette[16];
static unsigned char st_screen_open;

static unsigned short *st_line_a_hide_show(int show)
{
    if (show) __asm__ volatile(".dc.w 0xa009" ::: "d0", "d1", "d2", "a0", "a1", "a2", "cc", "memory");
    else __asm__ volatile(".dc.w 0xa00a" ::: "d0", "d1", "d2", "a0", "a1", "a2", "cc", "memory");
    return 0;
}

static int st_monochrome(void) { return Getrez() == 2; }

/* Switches a colour monitor to the wanted resolution (0 low, 1 medium); a monochrome monitor stays at 640 x 400. */
static unsigned char *st_screen_start(short rez)
{
    short i;
    st_old_rez = Getrez();
    for (i = 0; i < 16; ++i) st_old_palette[i] = Setcolor(i, -1);
    if (st_old_rez != 2 && st_old_rez != rez) Setscreen((void *)-1L, (void *)-1L, rez);
    Cursconf(0, 0);
    st_line_a_hide_show(0);
    st_screen_open = 1;
    return (unsigned char *)Physbase();
}

static void st_screen_stop(void)
{
    if (!st_screen_open) return;
    Vsync();
    memset(Physbase(), 0, 32000);
    if (st_old_rez != 2) Setscreen((void *)-1L, (void *)-1L, st_old_rez);
    Setpalette(st_old_palette);
    st_line_a_hide_show(1);
    Cursconf(1, 0);
    st_screen_open = 0;
}

/* An STE colour from 8-bit red, green and blue: four bits per gun, with the lowest bit of each gun on top of its
 * nibble. An ST ignores that bit, so one value is right for both machines. */
static unsigned short st_color(unsigned char r, unsigned char g, unsigned char b)
{
    unsigned short result = 0;
    unsigned char gun[3], i;
    gun[0] = r; gun[1] = g; gun[2] = b;
    for (i = 0; i < 3; ++i) {
        unsigned short v = (unsigned short)((gun[i] * 15u + 127u) / 255u);
        result = (unsigned short)((result << 4) | ((v & 1) << 3) | (v >> 1));
    }
    return result;
}

/* The ROM 8 x 8 font (all 256 characters): row r of character c is at font[r * width + c]. */
static const unsigned char *st_font8;
static unsigned short st_font8_width;

static void st_find_font(void)
{
    register void **headers __asm__("a1");
    const unsigned char *header;
    __asm__ volatile(".dc.w 0xa000" : "=r"(headers) :: "d0", "d1", "d2", "a0", "a2", "cc", "memory");
    header = (const unsigned char *)headers[1];          /* 0: 6 x 6, 1: 8 x 8, 2: 8 x 16 */
    st_font8 = *(const unsigned char *const *)(header + 76);
    st_font8_width = *(const unsigned short *)(header + 80);
}

#endif
