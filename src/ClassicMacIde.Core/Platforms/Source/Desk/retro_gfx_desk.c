/* retro_gfx.h in a desktop window: the windowed editions of the graphics games (GEM and RISC OS), on desk.h.
 * The 256 x 192 picture is the window's canvas; only the 8 x 8 cells that changed are sent to the screen. */
#include <string.h>
#include "retro_gfx.h"
#include "desk.h"
#include "riscos_font.h"                         /* the 8 x 8 font, also used on the ST */
#ifdef RETRO_MARS_PALETTE
#include "mars_palette.h"
#endif

#ifndef RETRO_QUIT
#define RETRO_QUIT 257
#endif

#define CELLS_X (RETRO_GFX_WIDTH / 8)
#define CELLS_Y (RETRO_GFX_HEIGHT / 8)

static unsigned char frame[RETRO_GFX_HEIGHT][RETRO_GFX_WIDTH];   /* what the game drew */
static unsigned char shown[RETRO_GFX_HEIGHT][RETRO_GFX_WIDTH];   /* with the sprites on top */
static unsigned char tiles[RETRO_GFX_MAX_TILES][64];
static unsigned char dirty[CELLS_Y][CELLS_X];
static unsigned char covered[CELLS_Y][CELLS_X];                  /* cells the sprites are on */
typedef struct { short x, y; unsigned char id, w, h; } DeskSprite;
static DeskSprite sprites[RETRO_GFX_MAX_SPRITES];
static int opened, quitting;

static const unsigned char palette[16][3] = {
    {0, 0, 0}, {255, 255, 255}, {136, 57, 50}, {103, 182, 189}, {139, 63, 150}, {85, 160, 73}, {64, 49, 141},
    {191, 206, 114}, {139, 84, 41}, {87, 66, 0}, {184, 105, 98}, {80, 80, 80}, {120, 120, 120}, {148, 224, 137},
    {120, 105, 196}, {159, 159, 159}
};

/* The menus send the keys the games already use. */
static const desk_item game_items[] = {
    { "Action      Space", ' ' }, { "Use             E", 'e' }, { "Confirm    Return", 13 }, { "-", 0 },
    { "Quit", RETRO_QUIT }, { 0, 0 }
};
static const desk_menu menus[] = { { "Game", game_items }, { 0, 0 } };

static void mark(int x0, int y0, int x1, int y1)
{
    int col, row;
    if (x0 < 0) x0 = 0;
    if (y0 < 0) y0 = 0;
    if (x1 >= RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH - 1;
    if (y1 >= RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT - 1;
    for (row = y0 >> 3; y0 <= y1 && row <= y1 >> 3; ++row)
        for (col = x0 >> 3; x0 <= x1 && col <= x1 >> 3; ++col) dirty[row][col] = 1;
}

int retro_gfx_open(const char *title)
{
    int i;
    memset(frame, 0, sizeof frame);
    memset(shown, 0, sizeof shown);
    memset(covered, 0, sizeof covered);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
#ifdef RETRO_MARS_PALETTE
    desk_canvas(&shown[0][0], RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, mars_rgb);
#else
    desk_canvas(&shown[0][0], RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, palette);
#endif
    if (desk_open(title ? title : "Game", menus, 0, 0, 0)) return -1;
    opened = 1;
    quitting = 0;
    mark(0, 0, RETRO_GFX_WIDTH - 1, RETRO_GFX_HEIGHT - 1);
    retro_gfx_present();
    return 0;
}

void retro_gfx_close(void)
{
    if (!opened) return;
    desk_close();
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
    memset(frame, color & 15, sizeof frame);
    memset(dirty, 1, sizeof dirty);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    int y, x;
    if (col >= CELLS_X || row >= CELLS_Y) return;
    for (y = 0; y < 8; ++y) {
        const unsigned char *from = tiles[id] + y * 8;
        unsigned char *to = &frame[row * 8 + y][col * 8];
        for (x = 0; x < 8; ++x)
            if (from[x] != RETRO_TRANSPARENT) to[x] = from[x] & 15;
    }
    dirty[row][col] = 1;
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    int x0 = x, y0 = y, x1 = x + w, y1 = y + h, row;
    if (x0 < 0) x0 = 0;
    if (y0 < 0) y0 = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
    if (x0 >= x1 || y0 >= y1) return;
    for (row = y0; row < y1; ++row) memset(&frame[row][x0], color & 15, x1 - x0);
    mark(x0, y0, x1 - 1, y1 - 1);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, (short)(y + h - 1), w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill((short)(x + w - 1), y, 1, h, color);
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short dx = x2 > x1 ? x2 - x1 : x1 - x2, dy = y2 > y1 ? y1 - y2 : y2 - y1;
    short sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
    short error = dx + dy, doubled;
    for (;;) {
        if (x1 >= 0 && y1 >= 0 && x1 < RETRO_GFX_WIDTH && y1 < RETRO_GFX_HEIGHT) {
            frame[y1][x1] = color & 15;
            dirty[y1 >> 3][x1 >> 3] = 1;
        }
        if (x1 == x2 && y1 == y2) break;
        doubled = 2 * error;
        if (doubled >= dy) { error += dy; x1 += sx; }
        if (doubled <= dx) { error += dx; y1 += sy; }
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    const unsigned char *glyph;
    int x, y;
    if (row >= CELLS_Y) return;
    /* A text cell replaces the whole 8 x 8 cell: glyph pixels in the colour, the rest black. */
    while (*text && col < CELLS_X) {
        unsigned char c = (unsigned char)*text++;
        if (c < 32 || c > 126) c = '?';
        glyph = riscos_font[c - 32];
        for (y = 0; y < 8; ++y)
            for (x = 0; x < 8; ++x)
                frame[row * 8 + y][col * 8 + x] = (glyph[y] & (0x80 >> x)) ? (color & 15) : RETRO_BLACK;
        dirty[row][col] = 1;
        ++col;
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w, unsigned char h)
{
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    sprites[slot].x = x;
    sprites[slot].y = y;
    sprites[slot].id = id;
    sprites[slot].w = w ? w : 1;
    sprites[slot].h = h ? h : 1;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

void retro_gfx_present(void)
{
    int s, tx, ty, px, py, col, row, y;
    if (!opened) return;
#ifndef __riscos__
    desk_frame();
#endif
    /* the cells the sprites were on last time are repainted from the frame */
    for (row = 0; row < CELLS_Y; ++row)
        for (col = 0; col < CELLS_X; ++col) {
            if (covered[row][col]) { dirty[row][col] = 1; covered[row][col] = 0; }
            if (dirty[row][col])
                for (y = row * 8; y < row * 8 + 8; ++y) memcpy(&shown[y][col * 8], &frame[y][col * 8], 8);
        }
    for (s = 0; s < RETRO_GFX_MAX_SPRITES; ++s) {
        const DeskSprite *sp = &sprites[s];
        if (sp->id == 255) continue;
        for (ty = 0; ty < sp->h; ++ty)
            for (tx = 0; tx < sp->w; ++tx) {
                const unsigned char *tile = tiles[(sp->id + ty * sp->w + tx) & 255];
                for (py = 0; py < 8; ++py) {
                    int sy = sp->y + ty * 8 + py;
                    if (sy < 0 || sy >= RETRO_GFX_HEIGHT) continue;
                    for (px = 0; px < 8; ++px) {
                        int sx = sp->x + tx * 8 + px;
                        unsigned char c = tile[py * 8 + px];
                        if (c == RETRO_TRANSPARENT || sx < 0 || sx >= RETRO_GFX_WIDTH) continue;
                        shown[sy][sx] = c & 15;
                        covered[sy >> 3][sx >> 3] = 1;
                    }
                }
            }
    }
    for (row = 0; row < CELLS_Y; ++row)
        for (col = 0; col < CELLS_X; ++col)
            if (dirty[row][col] || covered[row][col]) {
                desk_canvas_dirty(col * 8, row * 8, 8, 8);
                dirty[row][col] = 0;
            }
    desk_canvas_present();
#ifdef __riscos__
    desk_frame();
#endif
}

void retro_gfx_beep(void)
{
    int i;
    desk_tone(1, 72, 0);
    for (i = 0; i < 6; ++i) desk_frame();
    desk_tone(1, 0, 0);
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
#ifndef RETRO_NO_SOUND
    desk_tone((voice & 0x7F) ? 1 : 0, note, noise);
#else
    (void)voice; (void)note; (void)noise;
#endif
}

/* physical: arrows are 272..275 and F1..F10 276..285; otherwise arrows are w a s d and Escape quits. */
static int poll_key(int physical)
{
    static const int logical[4] = { 'w', 's', 'a', 'd' };
    desk_event e;
    if (quitting) return RETRO_QUIT;
    switch (desk_wait(&e, 0)) {
    case DESK_KEY:
        if (e.key >= DESK_K_UP && e.key <= DESK_K_RIGHT)
            return physical ? 272 + e.key - DESK_K_UP : logical[e.key - DESK_K_UP];
        if (e.key >= DESK_K_F1 && e.key < DESK_K_F1 + 10) return physical ? 276 + e.key - DESK_K_F1 : 0;
        if (e.key == DESK_K_ESC) return physical ? 27 : (quitting = 1, RETRO_QUIT);
        if (e.key == DESK_K_DELETE) return 8;
        return e.key < 128 ? e.key : 0;
    case DESK_CLICK:
        return physical ? 0 : (e.shift ? 'e' : ' ');
    case DESK_MENU:
        if (e.id == RETRO_QUIT) quitting = 1;
        return e.id;
    case DESK_QUIT:
        quitting = 1;
        return RETRO_QUIT;
    default:
        return 0;
    }
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }

#ifdef __atarist__
unsigned char retro_st_joystick(void) { return 0; }          /* the desktop owns the mouse and joystick ports */
#endif

#ifdef RETRO_MARS_POINTER
unsigned char retro_mars_pointer(short *x, short *y)
{
    int px, py, buttons = desk_pointer(&px, &py);
    desk_canvas_pointer(&px, &py);
    *x = (short)px;
    *y = (short)py;
    return (unsigned char)buttons;
}
#endif
