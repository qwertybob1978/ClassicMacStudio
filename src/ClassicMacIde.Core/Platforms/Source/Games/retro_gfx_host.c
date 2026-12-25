/* Host backend of retro_gfx.h: renders into memory with portable C, so the graphical engines build with a plain
 * gcc and can be run in tests and for documentation screenshots without an emulator.
 *
 * Input is scripted. The script is a string of key characters taken from RETRO_HOST_KEYS or retro_gfx_host_script().
 * '.' is one idle frame (no key), '#' saves a numbered screenshot, any other character is a key press. When the
 * script ends the next poll returns RETRO_QUIT, so every engine terminates by itself.
 *
 *   RETRO_HOST_OUT    path of the PNG written by retro_gfx_close() (and the stem for '#' screenshots)
 *   RETRO_HOST_SCALE  integer scale of the written PNG, default 1
 *
 * Frames are 16 logical colours (the order of retro_gfx.h); PNGs are 4-bit indexed with the Pepto C64 palette.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_gfx_host.h"

typedef struct {
    short x, y;
    unsigned char id, w, h;
} HostSprite;

static unsigned char frame[RETRO_GFX_HEIGHT][RETRO_GFX_WIDTH];
static unsigned char shown[RETRO_GFX_HEIGHT][RETRO_GFX_WIDTH];
static unsigned char tiles[RETRO_GFX_MAX_TILES][64];
static HostSprite sprites[RETRO_GFX_MAX_SPRITES];
static const char *script;
static unsigned long script_at, frames_presented;
static int shots, opened;
static char out_path[260];
static char text_grid[RETRO_GFX_ROWS][RETRO_GFX_COLS + 1];

#ifdef RETRO_MARS_PALETTE
#include "mars_palette.h"
#define palette mars_rgb
#else
static const unsigned char palette[16][3] = {
    {0x00, 0x00, 0x00}, {0xff, 0xff, 0xff}, {0x68, 0x37, 0x2b}, {0x70, 0xa4, 0xb2},
    {0x6f, 0x3d, 0x86}, {0x58, 0x8d, 0x43}, {0x35, 0x28, 0x79}, {0xb8, 0xc7, 0x6f},
    {0x6f, 0x4f, 0x25}, {0x43, 0x39, 0x00}, {0x9a, 0x67, 0x59}, {0x44, 0x44, 0x44},
    {0x6c, 0x6c, 0x6c}, {0x9a, 0xd2, 0x84}, {0x6c, 0x5e, 0xb5}, {0x95, 0x95, 0x95}
};
#endif

/* Unscii 8 (public domain), ASCII 32..126, one byte per row, MSB first. */
static const unsigned char font[95][8] = {
    {0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00}, /*   */
    {0x18, 0x18, 0x18, 0x18, 0x18, 0x00, 0x18, 0x00}, /* ! */
    {0x66, 0x66, 0x66, 0x00, 0x00, 0x00, 0x00, 0x00}, /* " */
    {0x6c, 0x6c, 0xfe, 0x6c, 0xfe, 0x6c, 0x6c, 0x00}, /* # */
    {0x18, 0x3e, 0x60, 0x3c, 0x06, 0x7c, 0x18, 0x00}, /* $ */
    {0x00, 0xc6, 0xcc, 0x18, 0x30, 0x66, 0xc6, 0x00}, /* % */
    {0x38, 0x6c, 0x38, 0x76, 0xdc, 0xcc, 0x76, 0x00}, /* & */
    {0x18, 0x18, 0x30, 0x00, 0x00, 0x00, 0x00, 0x00}, /* ' */
    {0x0c, 0x18, 0x30, 0x30, 0x30, 0x18, 0x0c, 0x00}, /* ( */
    {0x30, 0x18, 0x0c, 0x0c, 0x0c, 0x18, 0x30, 0x00}, /* ) */
    {0x00, 0x66, 0x3c, 0xff, 0x3c, 0x66, 0x00, 0x00}, /* * */
    {0x00, 0x18, 0x18, 0x7e, 0x18, 0x18, 0x00, 0x00}, /* + */
    {0x00, 0x00, 0x00, 0x00, 0x00, 0x18, 0x18, 0x30}, /* , */
    {0x00, 0x00, 0x00, 0x7e, 0x00, 0x00, 0x00, 0x00}, /* - */
    {0x00, 0x00, 0x00, 0x00, 0x00, 0x18, 0x18, 0x00}, /* . */
    {0x03, 0x06, 0x0c, 0x18, 0x30, 0x60, 0xc0, 0x00}, /* / */
    {0x3c, 0x66, 0x6e, 0x76, 0x66, 0x66, 0x3c, 0x00}, /* 0 */
    {0x18, 0x38, 0x18, 0x18, 0x18, 0x18, 0x7e, 0x00}, /* 1 */
    {0x3c, 0x66, 0x0c, 0x18, 0x30, 0x60, 0x7e, 0x00}, /* 2 */
    {0x3c, 0x66, 0x06, 0x1c, 0x06, 0x66, 0x3c, 0x00}, /* 3 */
    {0x1c, 0x3c, 0x6c, 0xcc, 0xfe, 0x0c, 0x0c, 0x00}, /* 4 */
    {0x7e, 0x60, 0x7c, 0x06, 0x06, 0x66, 0x3c, 0x00}, /* 5 */
    {0x1c, 0x30, 0x60, 0x7c, 0x66, 0x66, 0x3c, 0x00}, /* 6 */
    {0x7e, 0x06, 0x06, 0x0c, 0x18, 0x18, 0x18, 0x00}, /* 7 */
    {0x3c, 0x66, 0x66, 0x3c, 0x66, 0x66, 0x3c, 0x00}, /* 8 */
    {0x3c, 0x66, 0x66, 0x3e, 0x06, 0x0c, 0x38, 0x00}, /* 9 */
    {0x00, 0x18, 0x18, 0x00, 0x00, 0x18, 0x18, 0x00}, /* : */
    {0x00, 0x18, 0x18, 0x00, 0x00, 0x18, 0x18, 0x30}, /* ; */
    {0x0c, 0x18, 0x30, 0x60, 0x30, 0x18, 0x0c, 0x00}, /* < */
    {0x00, 0x00, 0x7e, 0x00, 0x7e, 0x00, 0x00, 0x00}, /* = */
    {0x60, 0x30, 0x18, 0x0c, 0x18, 0x30, 0x60, 0x00}, /* > */
    {0x3c, 0x66, 0x06, 0x0c, 0x18, 0x00, 0x18, 0x00}, /* ? */
    {0x7c, 0xc6, 0xde, 0xde, 0xde, 0xc0, 0x7c, 0x00}, /* @ */
    {0x18, 0x3c, 0x66, 0x66, 0x7e, 0x66, 0x66, 0x00}, /* A */
    {0x7c, 0x66, 0x66, 0x7c, 0x66, 0x66, 0x7c, 0x00}, /* B */
    {0x3c, 0x66, 0x60, 0x60, 0x60, 0x66, 0x3c, 0x00}, /* C */
    {0x78, 0x6c, 0x66, 0x66, 0x66, 0x6c, 0x78, 0x00}, /* D */
    {0x7e, 0x60, 0x60, 0x7c, 0x60, 0x60, 0x7e, 0x00}, /* E */
    {0x7e, 0x60, 0x60, 0x7c, 0x60, 0x60, 0x60, 0x00}, /* F */
    {0x3c, 0x66, 0x60, 0x6e, 0x66, 0x66, 0x3e, 0x00}, /* G */
    {0x66, 0x66, 0x66, 0x7e, 0x66, 0x66, 0x66, 0x00}, /* H */
    {0x7e, 0x18, 0x18, 0x18, 0x18, 0x18, 0x7e, 0x00}, /* I */
    {0x06, 0x06, 0x06, 0x06, 0x06, 0x66, 0x3c, 0x00}, /* J */
    {0xc6, 0xcc, 0xd8, 0xf0, 0xd8, 0xcc, 0xc6, 0x00}, /* K */
    {0x60, 0x60, 0x60, 0x60, 0x60, 0x60, 0x7e, 0x00}, /* L */
    {0xc6, 0xee, 0xfe, 0xd6, 0xc6, 0xc6, 0xc6, 0x00}, /* M */
    {0xc6, 0xe6, 0xf6, 0xde, 0xce, 0xc6, 0xc6, 0x00}, /* N */
    {0x3c, 0x66, 0x66, 0x66, 0x66, 0x66, 0x3c, 0x00}, /* O */
    {0x7c, 0x66, 0x66, 0x7c, 0x60, 0x60, 0x60, 0x00}, /* P */
    {0x3c, 0x66, 0x66, 0x66, 0x66, 0x6c, 0x36, 0x00}, /* Q */
    {0x7c, 0x66, 0x66, 0x7c, 0x6c, 0x66, 0x66, 0x00}, /* R */
    {0x3c, 0x66, 0x60, 0x3c, 0x06, 0x66, 0x3c, 0x00}, /* S */
    {0x7e, 0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x00}, /* T */
    {0x66, 0x66, 0x66, 0x66, 0x66, 0x66, 0x3c, 0x00}, /* U */
    {0x66, 0x66, 0x66, 0x66, 0x66, 0x3c, 0x18, 0x00}, /* V */
    {0xc6, 0xc6, 0xc6, 0xd6, 0xfe, 0xee, 0xc6, 0x00}, /* W */
    {0xc3, 0x66, 0x3c, 0x18, 0x3c, 0x66, 0xc3, 0x00}, /* X */
    {0xc3, 0x66, 0x3c, 0x18, 0x18, 0x18, 0x18, 0x00}, /* Y */
    {0x7e, 0x06, 0x0c, 0x18, 0x30, 0x60, 0x7e, 0x00}, /* Z */
    {0x3c, 0x30, 0x30, 0x30, 0x30, 0x30, 0x3c, 0x00}, /* [ */
    {0xc0, 0x60, 0x30, 0x18, 0x0c, 0x06, 0x03, 0x00}, /* backslash */
    {0x3c, 0x0c, 0x0c, 0x0c, 0x0c, 0x0c, 0x3c, 0x00}, /* ] */
    {0x10, 0x38, 0x6c, 0xc6, 0x00, 0x00, 0x00, 0x00}, /* ^ */
    {0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff}, /* _ */
    {0x18, 0x0c, 0x06, 0x00, 0x00, 0x00, 0x00, 0x00}, /* ` */
    {0x00, 0x00, 0x3c, 0x06, 0x3e, 0x66, 0x3e, 0x00}, /* a */
    {0x60, 0x60, 0x7c, 0x66, 0x66, 0x66, 0x7c, 0x00}, /* b */
    {0x00, 0x00, 0x3c, 0x60, 0x60, 0x60, 0x3c, 0x00}, /* c */
    {0x06, 0x06, 0x3e, 0x66, 0x66, 0x66, 0x3e, 0x00}, /* d */
    {0x00, 0x00, 0x3c, 0x66, 0x7e, 0x60, 0x3c, 0x00}, /* e */
    {0x1c, 0x30, 0x7c, 0x30, 0x30, 0x30, 0x30, 0x00}, /* f */
    {0x00, 0x00, 0x3e, 0x66, 0x66, 0x3e, 0x06, 0x7c}, /* g */
    {0x60, 0x60, 0x7c, 0x66, 0x66, 0x66, 0x66, 0x00}, /* h */
    {0x18, 0x00, 0x38, 0x18, 0x18, 0x18, 0x1e, 0x00}, /* i */
    {0x0c, 0x00, 0x0c, 0x0c, 0x0c, 0x0c, 0x0c, 0x78}, /* j */
    {0x60, 0x60, 0x66, 0x6c, 0x78, 0x6c, 0x66, 0x00}, /* k */
    {0x38, 0x18, 0x18, 0x18, 0x18, 0x18, 0x1e, 0x00}, /* l */
    {0x00, 0x00, 0xcc, 0xfe, 0xd6, 0xd6, 0xc6, 0x00}, /* m */
    {0x00, 0x00, 0x7c, 0x66, 0x66, 0x66, 0x66, 0x00}, /* n */
    {0x00, 0x00, 0x3c, 0x66, 0x66, 0x66, 0x3c, 0x00}, /* o */
    {0x00, 0x00, 0x7c, 0x66, 0x66, 0x7c, 0x60, 0x60}, /* p */
    {0x00, 0x00, 0x3e, 0x66, 0x66, 0x3e, 0x06, 0x06}, /* q */
    {0x00, 0x00, 0x7c, 0x66, 0x60, 0x60, 0x60, 0x00}, /* r */
    {0x00, 0x00, 0x3e, 0x60, 0x3c, 0x06, 0x7c, 0x00}, /* s */
    {0x30, 0x30, 0x7e, 0x30, 0x30, 0x30, 0x1e, 0x00}, /* t */
    {0x00, 0x00, 0x66, 0x66, 0x66, 0x66, 0x3e, 0x00}, /* u */
    {0x00, 0x00, 0x66, 0x66, 0x66, 0x3c, 0x18, 0x00}, /* v */
    {0x00, 0x00, 0xc6, 0xc6, 0xd6, 0x7c, 0x6c, 0x00}, /* w */
    {0x00, 0x00, 0xc6, 0x6c, 0x38, 0x6c, 0xc6, 0x00}, /* x */
    {0x00, 0x00, 0x66, 0x66, 0x66, 0x3e, 0x06, 0x3c}, /* y */
    {0x00, 0x00, 0x7e, 0x0c, 0x18, 0x30, 0x7e, 0x00}, /* z */
    {0x0e, 0x18, 0x18, 0x70, 0x18, 0x18, 0x0e, 0x00}, /* { */
    {0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x18, 0x00}, /* | */
    {0x70, 0x18, 0x18, 0x0e, 0x18, 0x18, 0x70, 0x00}, /* } */
    {0x76, 0xdc, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00}, /* ~ */
};

#ifdef RETRO_HOST_MONO
#if RETRO_HOST_MONO == 2
#define NAT_W 720
#define NAT_H 348
#else
#define NAT_W 512
#define NAT_H 342
#endif
#define NAT_CW RETRO_MONO_CW
#define NAT_FAR
#define NAT_GLYPH(code, row, x) (font[(code) - 32][row] & (0x80 >> (x)))
#include "retro_mono_canvas.h"

int retro_gfx_mono_active(void)
{
    return nat_screen != 0;
}

void retro_gfx_mono_begin(void)
{
    static unsigned char screen[NAT_SIZE], out[NAT_SIZE];
    if (!nat_screen) nat_start(screen, out);
}

void retro_gfx_mono_picture(unsigned char id, const unsigned char *bits, const unsigned char *mask,
                            unsigned char row_bytes, unsigned char cells_wide, unsigned char cells_high)
{
    retro_gfx_mono_begin();
    nat_register(id, bits, mask, row_bytes, cells_wide, cells_high);
}

unsigned long retro_gfx_host_mono_missing(void) { return nat_missing; }
#define NAT_DRAW(call) if (nat_screen) { call; return; }
#else
#define NAT_DRAW(call)
#endif

static void plot(short x, short y, unsigned char color)
{
    if (x >= 0 && y >= 0 && x < RETRO_GFX_WIDTH && y < RETRO_GFX_HEIGHT) frame[y][x] = color & 15;
}

int retro_gfx_open(const char *title)
{
    const char *keys = getenv("RETRO_HOST_KEYS");
    const char *out = getenv("RETRO_HOST_OUT");
    (void)title;
    if (keys && !script) script = keys;
    if (out) { strncpy(out_path, out, sizeof out_path - 1); out_path[sizeof out_path - 1] = 0; }
    memset(frame, 0, sizeof frame);
    memset(text_grid, ' ', sizeof text_grid);
    memset(sprites, 0, sizeof sprites);
    { int i; for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255; }
    opened = 1;
    return 0;
}

void retro_gfx_close(void)
{
    if (opened && out_path[0]) retro_gfx_host_save_png(out_path, 0);
    opened = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = RETRO_GFX_WIDTH;
    info->native_height = RETRO_GFX_HEIGHT;
    info->colors = 16;
    info->scale = 1;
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
    memset(text_grid, ' ', sizeof text_grid);
    NAT_DRAW(nat_clear(color))
    memset(frame, color & 15, sizeof frame);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    short x, y;
    NAT_DRAW(nat_tile(col, row, id))
    for (y = 0; y < 8; ++y)
        for (x = 0; x < 8; ++x)
            if (tiles[id][y * 8 + x] != RETRO_TRANSPARENT) plot(col * 8 + x, row * 8 + y, tiles[id][y * 8 + x]);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short i, j;
    NAT_DRAW(nat_fill(x, y, w, h, color))
    for (j = 0; j < h; ++j)
        for (i = 0; i < w; ++i) plot(x + i, y + j, color);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    NAT_DRAW(nat_frame(x, y, w, h, color))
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
    NAT_DRAW(nat_line(x1, y1, x2, y2, color))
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
#ifdef RETRO_HOST_MONO
    if (nat_screen) {
        unsigned char at = col;
        const char *from = text;
        while (*from && at < RETRO_GFX_COLS && row < RETRO_GFX_ROWS) text_grid[row][at++] = *from++;
        nat_text(col, row, color, text);
        return;
    }
#endif
    /* A text cell replaces the whole 8 x 8 cell: glyph pixels in the colour, the rest black. */
    while (*text && col < RETRO_GFX_COLS) {
        glyph = (unsigned char)*text++;
        if (glyph < 32 || glyph > 126) glyph = '?';
        if (row < RETRO_GFX_ROWS) text_grid[row][col] = (char)glyph;
        for (y = 0; y < 8; ++y)
            for (x = 0; x < 8; ++x)
                plot(col * 8 + x, row * 8 + y, (font[glyph - 32][y] & (0x80 >> x)) ? color : RETRO_BLACK);
        ++col;
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    NAT_DRAW(nat_sprite(slot, x, y, id, w, h))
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
#ifdef RETRO_HOST_MONO
    if (nat_screen) { nat_compose(); ++frames_presented; return; }
#endif
    compose();
    ++frames_presented;
}

void retro_gfx_beep(void)
{
}

static unsigned long tone_starts;
static unsigned char tone_last[24];

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    (void)noise;
    voice &= 0x7F;
    if (voice > 23) voice = 23;
    tone_last[voice] = note;
    if (note) ++tone_starts;
}

unsigned long retro_gfx_host_tones(void)
{
    return tone_starts;
}

unsigned char retro_gfx_host_tone(unsigned char voice)
{
    return tone_last[voice < 24 ? voice : 23];
}

int retro_gfx_poll_key(void)
{
    char key;
    if (!script || !script[script_at]) return RETRO_QUIT;
    for (;;) {
        key = script[script_at++];
        if (key == '#') {
            char path[300];
            if (out_path[0]) {
                char *dot = strrchr(out_path, '.');
                size_t stem = dot ? (size_t)(dot - out_path) : strlen(out_path);
                sprintf(path, "%.*s_%d.png", (int)stem, out_path, ++shots);
                retro_gfx_host_save_png(path, 0);
            }
            if (!script[script_at]) return RETRO_QUIT;
            continue;
        }
        return key == '.' ? 0 : (unsigned char)key;
    }
}

int retro_gfx_input_key(void)
{
    return retro_gfx_poll_key();
}

const char *retro_gfx_host_text(unsigned char row)
{
    unsigned char end;
    static char line[RETRO_GFX_COLS + 1];
    if (row >= RETRO_GFX_ROWS) return "";
    memcpy(line, text_grid[row], RETRO_GFX_COLS);
    for (end = RETRO_GFX_COLS; end > 0 && line[end - 1] == ' '; --end) {}
    line[end] = 0;
    return line;
}

void retro_gfx_host_script(const char *keys)
{
    script = keys;
    script_at = 0;
}

unsigned long retro_gfx_host_frames(void)
{
    return frames_presented;
}

const unsigned char *retro_gfx_host_pixels(void)
{
    compose();
    return &shown[0][0];
}

unsigned long retro_gfx_host_checksum(void)
{
    unsigned long hash = 2166136261ul;
    const unsigned char *p = retro_gfx_host_pixels();
    unsigned long i;
    for (i = 0; i < (unsigned long)RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT; ++i) hash = ((hash ^ p[i]) * 16777619ul) & 0xfffffffful;
    return hash;
}

int retro_gfx_host_colors(void)
{
    unsigned char seen[16];
    const unsigned char *p = retro_gfx_host_pixels();
    unsigned long i;
    int n = 0;
    memset(seen, 0, sizeof seen);
    for (i = 0; i < (unsigned long)RETRO_GFX_WIDTH * RETRO_GFX_HEIGHT; ++i) seen[p[i] & 15] = 1;
    for (i = 0; i < 16; ++i) n += seen[i];
    return n;
}

/* ---- PNG writer: 4-bit indexed, stored (uncompressed) deflate blocks ---- */

static unsigned long crc_table[256];

static unsigned long crc_update(unsigned long crc, const unsigned char *data, unsigned long length)
{
    unsigned long i;
    if (!crc_table[1]) {
        unsigned long n, k, c;
        for (n = 0; n < 256; ++n) {
            c = n;
            for (k = 0; k < 8; ++k) c = (c & 1) ? 0xedb88320ul ^ (c >> 1) : c >> 1;
            crc_table[n] = c;
        }
    }
    for (i = 0; i < length; ++i) crc = crc_table[(crc ^ data[i]) & 0xff] ^ (crc >> 8);
    return crc;
}

static void put32(unsigned char *p, unsigned long v)
{
    p[0] = (unsigned char)(v >> 24); p[1] = (unsigned char)(v >> 16); p[2] = (unsigned char)(v >> 8); p[3] = (unsigned char)v;
}

static void chunk(FILE *file, const char *type, const unsigned char *data, unsigned long length)
{
    unsigned char head[8], tail[4];
    unsigned long crc = 0xfffffffful;
    put32(head, length);
    memcpy(head + 4, type, 4);
    fwrite(head, 1, 8, file);
    if (length) fwrite(data, 1, length, file);
    crc = crc_update(crc, (const unsigned char *)type, 4);
    if (length) crc = crc_update(crc, data, length);
    put32(tail, crc ^ 0xfffffffful);
    fwrite(tail, 1, 4, file);
}

int retro_gfx_host_save_png(const char *path, int scale)
{
    static const unsigned char signature[8] = {0x89, 'P', 'N', 'G', 13, 10, 26, 10};
    unsigned char header[13], plte[48], *raw, *zlib;
    unsigned long width, height, stride, raw_size, zlib_size, position, offset, block, adler_a = 1, adler_b = 0, i;
    unsigned long x, y;
    const unsigned char *p;
    FILE *file;
    if (scale <= 0) { const char *text = getenv("RETRO_HOST_SCALE"); scale = text ? atoi(text) : 1; }
    if (scale < 1) scale = 1;
    p = retro_gfx_host_pixels();
    width = (unsigned long)RETRO_GFX_WIDTH * scale;
    height = (unsigned long)RETRO_GFX_HEIGHT * scale;
#ifdef RETRO_HOST_MONO
    if (nat_screen) { width = (unsigned long)NAT_W * scale; height = (unsigned long)NAT_H * scale; }
#endif
    stride = 1 + (width + 1) / 2;
    raw_size = stride * height;
    raw = (unsigned char *)calloc(1, raw_size);
    for (y = 0; y < height; ++y)
        for (x = 0; x < width; ++x) {
            unsigned char c;
#ifdef RETRO_HOST_MONO
            if (nat_screen) c = (unsigned char)((nat_out[(y / scale) * NAT_STRIDE_BYTES + (x / scale >> 3)] >> (7 - (x / scale & 7))) & 1);
            else
#endif
            c = p[(y / scale) * RETRO_GFX_WIDTH + x / scale];
            raw[y * stride + 1 + x / 2] |= (x & 1) ? c : (unsigned char)(c << 4);
        }
    zlib_size = 2 + raw_size + 5 * (raw_size / 65535 + 1) + 4;
    zlib = (unsigned char *)malloc(zlib_size);
    zlib[0] = 0x78; zlib[1] = 0x01;
    position = 2;
    for (offset = 0; offset < raw_size || offset == 0; offset += block) {
        block = raw_size - offset > 65535 ? 65535 : raw_size - offset;
        zlib[position++] = offset + block >= raw_size;
        zlib[position++] = (unsigned char)block; zlib[position++] = (unsigned char)(block >> 8);
        zlib[position++] = (unsigned char)~block; zlib[position++] = (unsigned char)(~block >> 8);
        memcpy(zlib + position, raw + offset, block);
        position += block;
        if (block == 0) break;
    }
    for (i = 0; i < raw_size; ++i) { adler_a = (adler_a + raw[i]) % 65521; adler_b = (adler_b + adler_a) % 65521; }
    put32(zlib + position, (adler_b << 16) | adler_a);
    position += 4;
    file = fopen(path, "wb");
    if (!file) { free(raw); free(zlib); return 0; }
    put32(header, width); put32(header + 4, height);
    header[8] = 4; header[9] = 3; header[10] = 0; header[11] = 0; header[12] = 0;
    for (i = 0; i < 16; ++i) { plte[i * 3] = palette[i][0]; plte[i * 3 + 1] = palette[i][1]; plte[i * 3 + 2] = palette[i][2]; }
    fwrite(signature, 1, 8, file);
    chunk(file, "IHDR", header, 13);
    chunk(file, "PLTE", plte, 48);
    chunk(file, "IDAT", zlib, position);
    chunk(file, "IEND", 0, 0);
    fclose(file);
    free(raw); free(zlib);
    return 1;
}
