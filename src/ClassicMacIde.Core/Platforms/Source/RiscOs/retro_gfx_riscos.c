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

#ifdef RETRO_HIRES
#define ZOOM 2                      /* canvas pixels per logical pixel */
#else
#define ZOOM 1
#endif
#define CANVAS_WIDTH (RETRO_GFX_WIDTH * ZOOM)
#define CANVAS_HEIGHT (RETRO_GFX_HEIGHT * ZOOM)
#define CELL (8 * ZOOM)             /* canvas pixels of a cell */

static unsigned char frame[CANVAS_HEIGHT][CANVAS_WIDTH];
static unsigned char shown[CANVAS_HEIGHT][CANVAS_WIDTH];
static unsigned char tiles[RETRO_GFX_MAX_TILES][CELL * CELL];
#ifdef RETRO_HIRES
static unsigned char native_tile[RETRO_GFX_MAX_TILES];   /* 1: the id has art of its own, define_tile leaves it */
static unsigned char font16[96][16][2];                  /* a 16 x 16 font, one bit per pixel */
#endif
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
    if (x >= 0 && y >= 0 && x < CANVAS_WIDTH && y < CANVAS_HEIGHT) frame[y][x] = color & 15;
}

#ifdef RETRO_HIRES
/* A 16 x 16 font made from the 8 x 8 one with the Scale2x rule, which keeps diagonals smooth. */
static int font_bit(int c, int x, int y)
{
    return x < 0 || x > 7 || y < 0 || y > 7 ? 0 : (riscos_font[c][y] >> (7 - x)) & 1;
}

static void smooth_font(void)
{
    int c, x, y;
    for (c = 0; c < 96 - 1; ++c)
        for (y = 0; y < 8; ++y) {
            unsigned top = 0, bottom = 0;
            for (x = 0; x < 8; ++x) {
                int e = font_bit(c, x, y), b = font_bit(c, x, y - 1), d = font_bit(c, x - 1, y);
                int f = font_bit(c, x + 1, y), h = font_bit(c, x, y + 1);
                int e0 = e, e1 = e, e2 = e, e3 = e;
                if (b != h && d != f) {
                    e0 = d == b ? d : e;
                    e1 = b == f ? f : e;
                    e2 = d == h ? d : e;
                    e3 = h == f ? f : e;
                }
                top = top << 2 | (unsigned)(e0 << 1 | e1);
                bottom = bottom << 2 | (unsigned)(e2 << 1 | e3);
            }
            font16[c][2 * y][0] = (unsigned char)(top >> 8);
            font16[c][2 * y][1] = (unsigned char)top;
            font16[c][2 * y + 1][0] = (unsigned char)(bottom >> 8);
            font16[c][2 * y + 1][1] = (unsigned char)bottom;
        }
}

void retro_gfx_native_picture(unsigned char id, const unsigned char *pixels, unsigned char cells_wide, unsigned char cells_high)
{
    int x, y, row;
    for (y = 0; y < cells_high; ++y)
        for (x = 0; x < cells_wide; ++x) {
            unsigned char cell = (unsigned char)(id + y * cells_wide + x);
            for (row = 0; row < 16; ++row)
                memcpy(tiles[cell] + row * 16, pixels + (long)(y * 16 + row) * 16 * cells_wide + x * 16, 16);
            native_tile[cell] = 1;
        }
}
#endif

int retro_gfx_open(const char *title)
{
    int i;
    (void)title;
    memset(frame, 0, sizeof frame);
    memset(sprites, 0, sizeof sprites);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
#ifdef RETRO_HIRES
    memset(native_tile, 0, sizeof native_tile);
    smooth_font();
#endif
    if (!riscos_screen_open(CANVAS_WIDTH, CANVAS_HEIGHT, palette)) return -1;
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
    info->native_width = (unsigned short)(CANVAS_WIDTH * riscos_screen_scale_x());
    info->native_height = (unsigned short)(CANVAS_HEIGHT * riscos_screen_scale_y());
    info->colors = 255;
    info->scale = (unsigned char)riscos_screen_scale_x();
    info->hardware_sprites = 0;
    info->dithered = 0;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
#ifdef RETRO_HIRES
    int x, y;
    if (native_tile[id]) return;
    for (y = 0; y < 16; ++y)
        for (x = 0; x < 16; ++x) tiles[id][y * 16 + x] = pixels[(y >> 1) * 8 + (x >> 1)];
#else
    memcpy(tiles[id], pixels, 64);
#endif
}

void retro_gfx_clear(unsigned char color)
{
    memset(frame, color & 15, sizeof frame);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    short x, y;
    for (y = 0; y < CELL; ++y)
        for (x = 0; x < CELL; ++x)
            if (tiles[id][y * CELL + x] != RETRO_TRANSPARENT) plot(col * CELL + x, row * CELL + y, tiles[id][y * CELL + x]);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x1 = x + w, y1 = y + h, row;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
    if (x >= x1 || y >= y1) return;
    for (row = y * ZOOM; row < y1 * ZOOM; ++row) memset(frame[row] + x * ZOOM, color & 15, (x1 - x) * ZOOM);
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
    short dx, dy, sx, sy, error, doubled;
    x1 *= ZOOM; y1 *= ZOOM; x2 *= ZOOM; y2 *= ZOOM;
    dx = x2 > x1 ? x2 - x1 : x1 - x2;
    dy = y2 > y1 ? y1 - y2 : y2 - y1;
    sx = x1 < x2 ? 1 : -1;
    sy = y1 < y2 ? 1 : -1;
    error = dx + dy;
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
        for (y = 0; y < CELL; ++y)
            for (x = 0; x < CELL; ++x)
#ifdef RETRO_HIRES
                plot(col * CELL + x, row * CELL + y,
                     (font16[glyph - 32][y][x >> 3] & (0x80 >> (x & 7))) ? color : RETRO_BLACK);
#else
                plot(col * 8 + x, row * 8 + y, (riscos_font[glyph - 32][y] & (0x80 >> x)) ? color : RETRO_BLACK);
#endif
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
                for (py = 0; py < CELL; ++py)
                    for (px = 0; px < CELL; ++px) {
                        c = tiles[sprites[s].id + ty * sprites[s].w + tx][py * CELL + px];
                        x = sprites[s].x * ZOOM + tx * CELL + px;
                        y = sprites[s].y * ZOOM + ty * CELL + py;
                        if (c != RETRO_TRANSPARENT && x >= 0 && y >= 0 && x < CANVAS_WIDTH && y < CANVAS_HEIGHT)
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
