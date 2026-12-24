/* Mars Conquest on the Hercules graphics card: native 720 x 348, full screen, no CGA mode, no scaled canvas.
 * (Open Watcom, 16-bit, large model.)
 *
 * The game (mars_mono.h) draws into a 720 x 348 one-bit bitmap in far memory, one bit per pixel, MSB first, 1 = lit.
 * retro_gfx_present() copies the rows that changed into the Hercules graphics page at B000h (four interleaved banks
 * of 2000h bytes, 90 bytes per row) and waits for the next vertical retrace. The 6845 is programmed directly through
 * ports 3B4h/3B5h/3B8h/3BFh; text mode 7 comes back on exit.
 *
 * Keyboard through INT 16h (arrows are w a s d, Esc quits); the mouse (INT 33h, dos_mouse.h) gives the pointer in
 * screen pixels and the held buttons, and a small arrow is XOR-drawn on the page while a driver is present. The
 * pointer is taken off the page before rows are copied and put back afterwards, so it never leaves marks.
 * Hercules graphics is text mode to the driver (it reports a 640 x 200 text space); the fixed mapping of that space
 * onto 720 x 348 is what real hardware needs. In an emulator (DOS variable CSEMU=1, see dosmouse_emulator) the motion
 * counters refine the position, because host mouse integration reports none.
 */
#include <bios.h>
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <malloc.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "dos_mouse.h"

#define HERC_W 720
#define HERC_H 348
#define HERC_STRIDE 90

static unsigned char __far *herc_screen;
static short herc_dirty_top = HERC_H, herc_dirty_bottom = -1;

unsigned char *mars_mono_screen(void) { return (unsigned char *)herc_screen; }

void mars_mono_dirty(short top, short bottom)
{
    if (top < herc_dirty_top) herc_dirty_top = top;
    if (bottom > herc_dirty_bottom) herc_dirty_bottom = bottom;
}

/* ---- Mouse --------------------------------------------------------------------------------------------------- */

static DosMouse herc_mouse;
static short herc_mouse_x = 360, herc_mouse_y = 174;     /* Hercules pixels */
static unsigned short herc_raw_x = 639, herc_raw_y = 199;
static unsigned short herc_last_x, herc_last_y;
static unsigned char herc_emulator;
static short herc_cursor_x, herc_cursor_y;
static unsigned char herc_cursor_on;
static const unsigned char herc_cursor_mask[8] = { 0x80, 0xC0, 0xE0, 0xF0, 0xF8, 0xDC, 0x0C, 0x06 };

static unsigned herc_offset(short y) { return (unsigned)(y & 3) * 0x2000u + (unsigned)(y >> 2) * HERC_STRIDE; }

static void herc_cursor_xor(short x, short y)
{
    unsigned char row;
    unsigned column = (unsigned)x >> 3, word;
    unsigned char __far *page;
    for (row = 0; row < 8; ++row) {
        short py = (short)(y + row);
        if (py >= HERC_H) continue;
        word = ((unsigned)herc_cursor_mask[row] << 8) >> (x & 7);
        page = (unsigned char __far *)MK_FP(0xB000, herc_offset(py) + column);
        if (column < HERC_STRIDE) page[0] ^= (unsigned char)(word >> 8);
        if (column + 1 < HERC_STRIDE) page[1] ^= (unsigned char)word;
    }
}

static void herc_cursor_hide(void)
{
    if (herc_cursor_on) herc_cursor_xor(herc_cursor_x, herc_cursor_y);
    herc_cursor_on = 0;
}

static void herc_cursor_show(void)
{
#ifdef MONO_NO_POINTER
    return;     /* keyboard games show no pointer */
#endif
    if (!herc_mouse.present || herc_cursor_on) return;
    herc_cursor_x = herc_mouse_x;
    herc_cursor_y = herc_mouse_y;
    herc_cursor_xor(herc_cursor_x, herc_cursor_y);
    herc_cursor_on = 1;
}

static void herc_mouse_update(void)
{
    short dx, dy;
    if (!herc_mouse.present) return;
    dosmouse_poll(&herc_mouse);
    if (herc_emulator) {
        dosmouse_motion(&herc_mouse, &dx, &dy);
        dosmouse_follow(&herc_mouse_x, &herc_mouse_y, dx, dy,
                        dosmouse_scale(herc_mouse.x, herc_raw_x, HERC_W - 1), dosmouse_scale(herc_mouse.y, herc_raw_y, HERC_H - 1),
                        &herc_last_x, &herc_last_y, HERC_W - 1, HERC_H - 1);
    } else {
        herc_mouse_x = (short)dosmouse_scale(herc_mouse.x, herc_raw_x, HERC_W - 1);
        herc_mouse_y = (short)dosmouse_scale(herc_mouse.y, herc_raw_y, HERC_H - 1);
    }
}

/* Pointer in screen pixels and the held buttons (bit 0 left, bit 1 right); 0 without a driver. */
unsigned char mars_mono_pointer(short *x, short *y)
{
    if (!herc_mouse.present) return 0;
    herc_mouse_update();
    *x = herc_mouse_x;
    *y = herc_mouse_y;
    return (unsigned char)(herc_mouse.state & 3);
}

int retro_gfx_mouse(RetroGfxMouse *mouse)
{
    herc_mouse_update();
    mouse->present = herc_mouse.present;
    mouse->inside = 1;
    mouse->x = herc_mouse_x;
    mouse->y = herc_mouse_y;
    mouse->buttons = herc_mouse.state;
    mouse->pressed = herc_mouse.pressed;
    return herc_mouse.present;
}

/* ---- Screen -------------------------------------------------------------------------------------------------- */

static void herc_wait_tick(void)
{
    unsigned long guard = 0;
    while ((inp(0x3BA) & 8) && ++guard < 200000UL) { }
    guard = 0;
    while (!(inp(0x3BA) & 8) && ++guard < 200000UL) { }
}

void retro_gfx_present(void)
{
    short y;
    herc_wait_tick();
    herc_cursor_hide();
    if (herc_dirty_bottom >= herc_dirty_top) {
        for (y = herc_dirty_top; y <= herc_dirty_bottom && y < HERC_H; ++y)
            _fmemcpy(MK_FP(0xB000, herc_offset(y)), herc_screen + (unsigned)y * HERC_STRIDE, HERC_STRIDE);
        herc_dirty_top = HERC_H;
        herc_dirty_bottom = -1;
    }
    herc_mouse_update();
    herc_cursor_show();
}

int retro_gfx_open(const char *title)
{
    static const unsigned char crtc[12] = { 0x35, 0x2D, 0x2E, 0x07, 0x5B, 0x02, 0x57, 0x57, 0x02, 0x03, 0x00, 0x00 };
    unsigned i;
    (void)title;
    herc_screen = (unsigned char __far *)_fmalloc((unsigned)HERC_STRIDE * HERC_H);
    if (!herc_screen) return -1;
    _fmemset(herc_screen, 0, (unsigned)HERC_STRIDE * HERC_H);
    outp(0x3BF, 0x03);   /* allow the graphics page */
    outp(0x3B8, 0x00);
    for (i = 0; i < 12; ++i) {
        outp(0x3B4, (int)i);
        outp(0x3B5, crtc[i]);
    }
    _fmemset(MK_FP(0xB000, 0), 0, 32768u);
    outp(0x3B8, 0x0A);   /* graphics mode, page 0, display on */
    herc_cursor_on = 0;
    if (dosmouse_reset(&herc_mouse)) {
        herc_raw_x = dosmouse_find_mode("text80x25")->virtual_w - 1;
        herc_raw_y = dosmouse_find_mode("text80x25")->virtual_h - 1;
        herc_emulator = (unsigned char)dosmouse_emulator();
        if (herc_emulator) {
            dosmouse_set_ratio(&herc_mouse, 8, 8);
            dosmouse_poll(&herc_mouse);
            herc_last_x = herc_mouse.x;
            herc_last_y = herc_mouse.y;
        }
        herc_mouse_update();
    }
    mars_mono_dirty(0, HERC_H - 1);
    retro_gfx_present();
    return 0;
}

void retro_gfx_close(void)
{
    union REGS regs;
    herc_cursor_hide();
    nosound();
    outp(0x3B8, 0x00);
    outp(0x3BF, 0x00);
    regs.x.ax = 7;   /* text mode 7: the monochrome adapter */
    int86(0x10, &regs, &regs);
    if (herc_screen) _ffree(herc_screen);
    herc_screen = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = HERC_W; info->native_height = HERC_H; info->colors = 2; info->scale = 1;
    info->hardware_sprites = 0; info->dithered = 0; info->pixel_aspect_x100 = 86;
}

void retro_gfx_beep(void)
{
    sound(880);
    delay(80);
    nosound();
}

/* PC speaker, one voice for tune and effects. dos_hz holds the notes C..B of octave 8 (MIDI 96..107). */
static const unsigned short herc_hz[12] = { 2093, 2217, 2349, 2489, 2637, 2794, 2960, 3136, 3322, 3520, 3729, 3951 };

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    static unsigned short seed = 12345;
    unsigned long hz;
    unsigned char octave;
    (void)voice;
    if (!note) { nosound(); return; }
    octave = (unsigned char)(note / 12);
    hz = herc_hz[note % 12];
    hz = octave >= 8 ? hz << (octave - 8) : hz >> (8 - octave);
    if (noise) {
        seed = (unsigned short)(seed * 25173u + 13849u);
        hz = hz / 2 + (seed >> 7);
    }
    if (hz < 40) hz = 40;
    if (hz > 12000) hz = 12000;
    sound((unsigned)hz);
}

static int herc_key(int physical)
{
    unsigned key, ascii, scan;
    if (!_bios_keybrd(_KEYBRD_READY)) return 0;
    key = _bios_keybrd(_KEYBRD_READ);
    ascii = key & 0xFF;
    scan = key >> 8;
    if (physical) {
        if (ascii != 0 && ascii != 0xE0) return (int)ascii;
        if (scan >= 0x3B && scan <= 0x44) return 276 + (int)scan - 0x3B;
        switch (scan) {
        case 0x48: return 272;
        case 0x50: return 273;
        case 0x4B: return 274;
        case 0x4D: return 275;
        }
        return 0;
    }
    if (ascii == 27) return RETRO_QUIT;
    if (ascii == 0 || ascii == 0xE0) {
        switch (scan) {
        case 0x48: return 'w';
        case 0x4B: return 'a';
        case 0x50: return 's';
        case 0x4D: return 'd';
        }
        return 0;
    }
    return (int)ascii;
}

int retro_gfx_poll_key(void) { return herc_key(0); }
int retro_gfx_input_key(void) { return herc_key(1); }
