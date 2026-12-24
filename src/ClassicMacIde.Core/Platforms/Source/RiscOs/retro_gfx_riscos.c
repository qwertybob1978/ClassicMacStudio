/* RISC OS backend of retro_gfx.h for the Acorn Archimedes (26-bit) and the Risc PC / A7000 (32-bit): a 256 x 192 canvas
 * shown in a 256-colour screen mode (riscos_screen.c), keyboard and mouse input and two sound channels. */
#include <string.h>
#include "retro_gfx.h"
#include "riscos.h"
#include "riscos_screen.h"
#include "riscos_font.h"

typedef struct {
    short x, y;
    unsigned char id, w, h;
} CanvasSprite;

static unsigned char frame[RETRO_GFX_HEIGHT][RETRO_GFX_WIDTH];
static unsigned char shown[RETRO_GFX_HEIGHT][RETRO_GFX_WIDTH];
static unsigned char tiles[RETRO_GFX_MAX_TILES][64];
static CanvasSprite sprites[RETRO_GFX_MAX_SPRITES];
static int opened, held_buttons;

#ifndef RETRO_QUIT
#define RETRO_QUIT 257
#endif

static const unsigned char palette[16][3] = {
    {0x00, 0x00, 0x00}, {0xff, 0xff, 0xff}, {0x88, 0x00, 0x00}, {0xaa, 0xff, 0xee},
    {0xcc, 0x44, 0xcc}, {0x00, 0xcc, 0x55}, {0x22, 0x22, 0xaa}, {0xee, 0xee, 0x77},
    {0xdd, 0x88, 0x55}, {0x66, 0x44, 0x00}, {0xff, 0x77, 0x77}, {0x44, 0x44, 0x44},
    {0x77, 0x77, 0x77}, {0xaa, 0xff, 0x66}, {0x00, 0x88, 0xff}, {0xbb, 0xbb, 0xbb}
};

static void plot(short x, short y, unsigned char color)
{
    if (x >= 0 && y >= 0 && x < RETRO_GFX_WIDTH && y < RETRO_GFX_HEIGHT) frame[y][x] = color & 15;
}

int retro_gfx_open(const char *title)
{
    int i;
    (void)title;
    memset(frame, 0, sizeof frame);
    memset(sprites, 0, sizeof sprites);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
    if (!riscos_screen_open(RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, palette)) return -1;
    riscos_sound_open();
    opened = 1;
    return 0;
}

void retro_gfx_close(void)
{
    if (!opened) return;
    riscos_sound(0, 0, 0);
    riscos_sound(1, 0, 0);
    riscos_screen_close();
    opened = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = (unsigned short)(RETRO_GFX_WIDTH * riscos_screen_scale_x());
    info->native_height = (unsigned short)(RETRO_GFX_HEIGHT * riscos_screen_scale_y());
    info->colors = 255;
    info->scale = (unsigned char)riscos_screen_scale_x();
    info->hardware_sprites = 0;
    info->dithered = 0;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    memcpy(tiles[id], pixels, 64);
}

void retro_gfx_clear(unsigned char color)
{
    memset(frame, color & 15, sizeof frame);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    short x, y;
    for (y = 0; y < 8; ++y)
        for (x = 0; x < 8; ++x)
            if (tiles[id][y * 8 + x] != RETRO_TRANSPARENT) plot(col * 8 + x, row * 8 + y, tiles[id][y * 8 + x]);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short i, j;
    for (j = 0; j < h; ++j)
        for (i = 0; i < w; ++i) plot(x + i, y + j, color);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill(x + w - 1, y, 1, h, color);
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short dx = x2 > x1 ? x2 - x1 : x1 - x2, dy = y2 > y1 ? y1 - y2 : y2 - y1;
    short sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
    short error = dx + dy, doubled;
    for (;;) {
        plot(x1, y1, color);
        if (x1 == x2 && y1 == y2) break;
        doubled = 2 * error;
        if (doubled >= dy) { error += dy; x1 += sx; }
        if (doubled <= dx) { error += dx; y1 += sy; }
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned char glyph, x, y;
    /* A text cell replaces the whole 8 x 8 cell: glyph pixels in the colour, the rest black. */
    while (*text && col < RETRO_GFX_COLS) {
        glyph = (unsigned char)*text++;
        if (glyph < 32 || glyph > 126) glyph = '?';
        for (y = 0; y < 8; ++y)
            for (x = 0; x < 8; ++x)
                plot(col * 8 + x, row * 8 + y, (riscos_font[glyph - 32][y] & (0x80 >> x)) ? color : RETRO_BLACK);
        ++col;
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    sprites[slot].x = x; sprites[slot].y = y; sprites[slot].id = id; sprites[slot].w = w; sprites[slot].h = h;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

/* The visible image: the drawn frame with the sprites on top, in slot order. */
static void compose(void)
{
    int s, tx, ty, px, py;
    short x, y;
    unsigned char c;
    memcpy(shown, frame, sizeof shown);
    for (s = 0; s < RETRO_GFX_MAX_SPRITES; ++s) {
        if (sprites[s].id == 255) continue;
        for (ty = 0; ty < sprites[s].h; ++ty)
            for (tx = 0; tx < sprites[s].w; ++tx)
                for (py = 0; py < 8; ++py)
                    for (px = 0; px < 8; ++px) {
                        c = tiles[sprites[s].id + ty * sprites[s].w + tx][py * 8 + px];
                        x = sprites[s].x + tx * 8 + px;
                        y = sprites[s].y + ty * 8 + py;
                        if (c != RETRO_TRANSPARENT && x >= 0 && y >= 0 && x < RETRO_GFX_WIDTH && y < RETRO_GFX_HEIGHT)
                            shown[y][x] = c & 15;
                    }
    }
}

void retro_gfx_present(void)
{
    riscos_wait_vsync();
    compose();
    riscos_screen_show(&shown[0][0]);
}

void retro_gfx_beep(void)
{
    riscos_sound(1, 72, 2);
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    (void)noise;
    voice &= 0x7F;
    riscos_sound(voice ? 1 : 0, note, 255);
}

/* physical: arrows are 272..275 and F1..F10 276..285; otherwise arrows are w a s d and Escape quits. */
static int poll_key(int physical)
{
    static const int arrows[4] = { 'a', 'd', 's', 'w' };
    static const int codes[4] = { 274, 275, 273, 272 };    /* 136 left, 137 right, 138 down, 139 up */
    int key = riscos_inkey();
    int x, y, buttons, pressed;
    if (key >= 136 && key <= 139) return physical ? codes[key - 136] : arrows[key - 136];
    if (key >= 193 && key <= 202) return physical ? 276 + key - 193 : 0;
    if (key == 27) return physical ? 27 : RETRO_QUIT;
    if (key == 127) return 8;
    if (key >= 0) return key;
    riscos_mouse(&x, &y, &buttons);
    pressed = buttons & ~held_buttons;
    held_buttons = buttons;
    if (pressed & 4) return ' ';   /* Select */
    if (pressed & 1) return 'e';   /* Adjust */
    return 0;
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }
