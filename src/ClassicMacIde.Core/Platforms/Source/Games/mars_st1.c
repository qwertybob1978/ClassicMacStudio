/* Mars Conquest on the Atari ST and STE with a monochrome monitor: the full 640 x 400 screen, one bit per pixel,
 * no scaling, no dithering, no portable canvas.
 *
 * The game (mars_mono.h) draws into a 640 x 400 one-bit back buffer, 80 bytes per row, bit 7 leftmost, 1 = black (the
 * monochrome screen's own format). retro_gfx_present() waits for the vertical blank, copies the rows that changed to
 * screen memory and draws the mouse pointer on top. The mouse is read from the IKBD (left and right button); the
 * arrow keys and w a s d move the map cursor and Esc leaves. Sound is the YM2149. */
#include <mint/osbind.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "st_system.h"
#include "st_sound.h"

#define ST_W 640
#define ST_H 400
#define ST_STRIDE 80
#define POINTER_H 12

static unsigned short st_back[ST_H * ST_STRIDE / 2];
static unsigned char *st_front;
static short st_dirty_top = ST_H, st_dirty_bottom = -1;
static short st_pointer_row = -1;
static unsigned char st_opened;

unsigned char *mars_mono_screen(void) { return (unsigned char *)st_back; }

void mars_mono_dirty(short top, short bottom)
{
    if (top < 0) top = 0;
    if (bottom >= ST_H) bottom = ST_H - 1;
    if (top < st_dirty_top) st_dirty_top = top;
    if (bottom > st_dirty_bottom) st_dirty_bottom = bottom;
}

unsigned char mars_mono_pointer(short *x, short *y)
{
    *x = st_mouse_x;
    *y = st_mouse_y;
    return st_mouse_buttons;
}

/* A black arrow with a white edge, so it shows on both. */
static void st_draw_pointer(short x, short y)
{
    static const unsigned short edge[POINTER_H] = {
        0xC000, 0xE000, 0xF000, 0xF800, 0xFC00, 0xFE00, 0xFF00, 0xFF80, 0xFC00, 0xEC00, 0xC600, 0x0600 };
    static const unsigned short ink[POINTER_H] = {
        0x0000, 0x4000, 0x6000, 0x7000, 0x7800, 0x7C00, 0x7E00, 0x7800, 0x6800, 0x4400, 0x0400, 0x0000 };
    short row, shift = x & 7;
    for (row = 0; row < POINTER_H && y + row < ST_H; ++row) {
        unsigned char *at = st_front + (long)(y + row) * ST_STRIDE + (x >> 3);
        unsigned long clear = (unsigned long)edge[row] << (8 - shift), set = (unsigned long)ink[row] << (8 - shift);
        short byte;
        for (byte = 0; byte < 3 && (x >> 3) + byte < ST_STRIDE; ++byte) {
            unsigned char off = (unsigned char)(clear >> (16 - byte * 8)), on = (unsigned char)(set >> (16 - byte * 8));
            at[byte] = (unsigned char)((at[byte] & ~off) | on);
        }
    }
}

void retro_gfx_present(void)
{
    short x = st_mouse_x, y = st_mouse_y;
    if (!st_opened) return;
    /* The rows under the old pointer are copied again, which removes it. */
    if (st_pointer_row >= 0) mars_mono_dirty(st_pointer_row, (short)(st_pointer_row + POINTER_H - 1));
    Vsync();
    if (st_dirty_bottom >= st_dirty_top) {
        memcpy(st_front + (long)st_dirty_top * ST_STRIDE, (unsigned char *)st_back + (long)st_dirty_top * ST_STRIDE,
               (size_t)(st_dirty_bottom - st_dirty_top + 1) * ST_STRIDE);
        st_dirty_top = ST_H;
        st_dirty_bottom = -1;
    }
#ifndef MONO_NO_POINTER      /* keyboard games show no pointer */
    st_draw_pointer(x, y);
    st_pointer_row = y;
#else
    (void)x; (void)y;
#endif
}

int retro_gfx_open(const char *title)
{
    (void)title;
    if (st_opened) return 0;
    if (!st_monochrome()) return 1;
    st_front = st_screen_start(2);
    Setcolor(0, 0x777);
    st_input_start(1, ST_W / 2, ST_H / 2);
    st_opened = 1;
    mars_mono_dirty(0, ST_H - 1);
    retro_gfx_present();
    return 0;
}

void retro_gfx_close(void)
{
    if (!st_opened) return;
    st_sound_off();
    st_input_stop();
    st_screen_stop();
    st_opened = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = ST_W;
    info->native_height = ST_H;
    info->colors = 2;
    info->scale = 1;
    info->hardware_sprites = 0;
    info->dithered = 0;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    st_tone((unsigned char)(voice & 0x7F), note, noise, 12);
}

void retro_gfx_beep(void)
{
    short i;
    st_tone(2, 72, 0, 13);
    for (i = 0; i < 8; ++i) Vsync();
    st_tone(2, 0, 0, 0);
}

unsigned char retro_st_joystick(void) { return 0; }

static int st_key(int physical)
{
    unsigned short key = st_read_key();
    unsigned char scan = (unsigned char)(key >> 8), ascii = (unsigned char)key;
    if (!key) return 0;
    if (scan >= 0x3B && scan <= 0x44) return 276 + scan - 0x3B;
    switch (scan) {
    case 0x48: return physical ? 272 : 'w';
    case 0x50: return physical ? 273 : 's';
    case 0x4B: return physical ? 274 : 'a';
    case 0x4D: return physical ? 275 : 'd';
    default: break;
    }
    if (ascii == 27) return physical ? 27 : RETRO_QUIT;
    return ascii;
}

int retro_gfx_poll_key(void) { return st_key(0); }
int retro_gfx_input_key(void) { return st_key(1); }
