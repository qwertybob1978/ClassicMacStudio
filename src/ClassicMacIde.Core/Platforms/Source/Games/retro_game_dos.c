#include <conio.h>
#include <dos.h>
#include <i86.h>
#include "retro_game.h"
#include "hgc_asm.h"
#include "dos_mouse.h"

/* Mouse (INT 33h through dos_mouse.h): a pointer arrow is XOR-drawn on the Hercules page while a driver is present,
 * a left click gives ' ' (or the cell through retro_mouse_click()), a right click 'e'. The pointer is taken off
 * the screen before the game draws and put back when the game polls again, so it never leaves marks. */
static DosMouse game_mouse;
static short game_mouse_x = 160, game_mouse_y = 64;   /* Hercules pixels, tracked from the motion counters */
static unsigned short game_mouse_raw_x = 639, game_mouse_raw_y = 199;
static unsigned short game_mouse_last_x, game_mouse_last_y;
static unsigned char game_mouse_pending;
static unsigned char game_emulator;
static short game_cursor_x, game_cursor_y;
static unsigned char game_cursor_on;
static const unsigned char game_cursor_mask[8] = { 0x80, 0xC0, 0xE0, 0xF0, 0xF8, 0xDC, 0x0C, 0x06 };

static void game_cursor_xor(short x, short y)
{
    unsigned char row;
    unsigned offset, column = (unsigned)x >> 3;
    unsigned word;
    unsigned char __far *page;
    for (row = 0; row < 8; ++row) {
        short py = y + row;
        if (py >= 348) continue;
        offset = (unsigned)(py & 3) * 0x2000u + (unsigned)(py >> 2) * 90u + column;
        word = ((unsigned)game_cursor_mask[row] << 8) >> (x & 7);
        page = (unsigned char __far *)MK_FP(0xB000, offset);
        if (column < 90) page[0] ^= (unsigned char)(word >> 8);
        if (column + 1 < 90) page[1] ^= (unsigned char)word;
    }
}

static void game_cursor_hide(void)
{
    if (game_cursor_on) game_cursor_xor(game_cursor_x, game_cursor_y);
    game_cursor_on = 0;
}

static void game_cursor_show(void)
{
    if (!game_mouse.present || game_cursor_on) return;
    game_cursor_x = game_mouse_x;
    game_cursor_y = game_mouse_y;
    game_cursor_xor(game_cursor_x, game_cursor_y);
    game_cursor_on = 1;
}

static void game_mouse_update(void)
{
    short dx, dy;
    if (!game_mouse.present) return;
    dosmouse_poll(&game_mouse);
    game_mouse_pending |= game_mouse.pressed;
    if (game_emulator) {
        /* Emulator only: the motion counters refine the position (host mouse integration reports none). */
        dosmouse_motion(&game_mouse, &dx, &dy);
        dosmouse_follow(&game_mouse_x, &game_mouse_y, dx, dy,
                        dosmouse_scale(game_mouse.x, game_mouse_raw_x, 719), dosmouse_scale(game_mouse.y, game_mouse_raw_y, 347),
                        &game_mouse_last_x, &game_mouse_last_y, 719, 347);
    } else {
        /* Real hardware: the driver's 640 x 200 text space (Hercules graphics is text mode to it), fixed mapping. */
        game_mouse_x = (short)dosmouse_scale(game_mouse.x, game_mouse_raw_x, 719);
        game_mouse_y = (short)dosmouse_scale(game_mouse.y, game_mouse_raw_y, 347);
    }
    if (game_cursor_on && (game_mouse_x != game_cursor_x || game_mouse_y != game_cursor_y)) game_cursor_hide();
    game_cursor_show();
}

/* 1 when the left button was clicked since the last call; *x, *y are the cell on the 40 x 16 grid (or 255 outside it). */
int retro_mouse_click(unsigned char *x, unsigned char *y)
{
    short cx, cy;
    game_mouse_update();
    if (!(game_mouse_pending & DOSMOUSE_LEFT)) return 0;
    game_mouse_pending &= (unsigned char)~DOSMOUSE_LEFT;
    cx = game_mouse_x / 8;
    cy = game_mouse_y / 8;
    *x = (unsigned char)(cx < 40 && cy < 16 ? cx : 255);
    *y = (unsigned char)(cx < 40 && cy < 16 ? cy : 255);
    return 1;
}

int retro_open(const char *title)
{
    (void)title;
    hgc_asm_set_mode();
    hgc_asm_set_page(0);
    game_cursor_on = 0;
    game_mouse_pending = 0;
    if (dosmouse_reset(&game_mouse)) {
        game_mouse_raw_x = 639;   /* the driver keeps its 640 x 200 text space: Hercules graphics is text mode to it */
        game_mouse_raw_y = 199;
        game_mouse_x = 160;
        game_mouse_y = 64;
        game_emulator = (unsigned char)dosmouse_emulator();
        if (game_emulator) {
            dosmouse_set_ratio(&game_mouse, 8, 8);
            dosmouse_poll(&game_mouse);
            game_mouse_last_x = game_mouse.x;
            game_mouse_last_y = game_mouse.y;
        }
        game_mouse_update();
    }
    return 1;
}

void retro_close(void)
{
    game_cursor_hide();
    nosound();
    hgc_asm_shutdown();
}

void retro_clear(void)
{
    game_cursor_on = 0;   /* the page is wiped, nothing left to take off */
    hgc_asm_clear(0);
}

static void retro_pixel(unsigned short x, unsigned short y, int on)
{
    if (game_cursor_on) game_cursor_hide();
    hgc_asm_pixel(x, y, (unsigned short)on, 0);
}

#include "retro_bitmap.h"

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    /* IBM PC BIOS 8x8 glyphs for the first 128 character codes. */
    const unsigned char __far *font = (const unsigned char __far *)MK_FP(0xf000, 0xfa6e);
    unsigned char glyph[8];
    unsigned char row, code;

    while (*text && x < 40) {
        code = (unsigned char)*text++;
        if (code >= 128) code = '?';
        for (row = 0; row < 8; ++row) glyph[row] = font[code * 8u + row];
        retro_tile(x++, y, glyph, ' ');
    }
}

void retro_wait_frame(void)
{
    hgc_asm_wait_vsync();
}

void retro_beep(void)
{
    sound(880);
    delay(80);
    nosound();
}

int retro_poll_key(void)
{
    int key;
    if (!kbhit()) {
        if (game_mouse.present) {
            game_mouse_update();
            if (game_mouse_pending & DOSMOUSE_LEFT) {
                game_mouse_pending &= (unsigned char)~DOSMOUSE_LEFT;
                return game_mouse_x < 320 && game_mouse_y < 128 ? ' ' : 0;
            }
            if (game_mouse_pending & DOSMOUSE_RIGHT) {
                game_mouse_pending &= (unsigned char)~DOSMOUSE_RIGHT;
                return 'e';
            }
            game_mouse_pending = 0;
        }
        return 0;
    }
    key = getch();
    if (key == 0) {
        (void)getch();
        return 0;
    }
    return key == 27 ? RETRO_QUIT : key;
}
