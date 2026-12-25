/* Atari ST / STE backend of retro_gfx.h: low resolution (320 x 200, 16 colours; 4 bits per gun on an STE).
 *
 * - The logical 256 x 192 screen sits centred at (32, 4), scale 1.
 * - One off-screen scene in the ST's word-interleaved plane order (16 pixels = 4 words). All drawing goes there.
 *   present draws the software sprites into the scene (after saving what they cover), waits for the vertical blank,
 *   copies the changed cells to the screen and restores the scene.
 * - Text uses the ROM 8 x 8 font, opaque on black.
 * - Keys: cursor keys and w a s d, space, e, Return; the joystick in port 1; Esc leaves.
 * - Sound: the YM2149 (channel = voice). On an STE, noise effects also play a sample through DMA sound.
 * The monochrome profiles (-DRETRO_ST_MONO=1) use the whole 640 x 400 high resolution screen instead: the native 1-bit
 * canvas of retro_mono_canvas.h with the game's own 16 x 14 art (mono_art.h), 512 x 336 in the middle. The colour
 * profiles fail to open on a monochrome monitor, and the monochrome ones on a colour monitor. */
#include <mint/osbind.h>
#include <string.h>
#include "retro_gfx.h"
#include "retro_gfx_fps.h"
#include "retro_gfx_dirty.h"
#include "st_system.h"
#include "st_sound.h"
#ifdef RETRO_MARS_PALETTE
#include "mars_palette.h"
#endif

#ifndef RETRO_REDRAW
#define RETRO_REDRAW 256
#endif
#ifndef RETRO_QUIT
#define RETRO_QUIT 257
#endif

#ifdef RETRO_ST_MONO

/* ---- the high-resolution monochrome screen ---------------------------------------------------------------------- */

#define NAT_W 640
#define NAT_H 400
#define NAT_CW 16
#define NAT_FAR
#define NAT_GLYPH(code, row, x) (st_font8[(code) + (row) * st_font8_width] & (0x80u >> (x)))
#include "retro_mono_canvas.h"

static unsigned char mono_background[NAT_SIZE], mono_frame[NAT_SIZE];
static unsigned char *screen_base;
static unsigned char opened;
static short old_colour0;

int retro_gfx_open(const char *title)
{
    (void)title;
    if (opened) return 0;
    if (!st_monochrome()) return 1;
    st_find_font();
    screen_base = st_screen_start(2);
    old_colour0 = (short)Setcolor(0, -1);
    Setcolor(0, 0);                        /* bit 0 clear: 0 is black and 1 is lit */
    memset(screen_base, 0, NAT_SIZE);
    st_input_start(0, 0, 0);
    st_is_ste();
    nat_start(mono_background, mono_frame);
    opened = 1;
    retro_gfx_present();
    return 0;
}

void retro_gfx_close(void)
{
    if (!opened) return;
    st_sound_off();
    st_dma_stop();
    st_input_stop();
    memset(screen_base, 0, NAT_SIZE);
    Setcolor(0, old_colour0);
    st_screen_stop();
    nat_screen = 0;
    opened = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 512;
    info->native_height = 336;
    info->colors = 2;
    info->scale = 2;
    info->hardware_sprites = 0;
    info->dithered = 0;
    info->pixel_aspect_x100 = 100;
}

/* The colour tiles are not used: every cell shows the native picture registered for its id. */
void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64]) { (void)id; (void)pixels; }
int retro_gfx_mono_active(void) { return 1; }
void retro_gfx_mono_begin(void) {}

void retro_gfx_mono_picture(unsigned char id, const unsigned char *bits, const unsigned char *mask,
                            unsigned char row_bytes, unsigned char cells_wide, unsigned char cells_high)
{
    nat_register(id, bits, mask, row_bytes, cells_wide, cells_high);
}

void retro_gfx_clear(unsigned char color) { if (opened) nat_clear(color); }
void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id) { if (opened) nat_tile(col, row, id); }
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color) { if (opened && w > 0 && h > 0) nat_fill(x, y, w, h, color); }
void retro_gfx_frame(short x, short y, short w, short h, unsigned char color) { if (opened && w > 0 && h > 0) nat_frame(x, y, w, h, color); }
void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color) { if (opened) nat_line(x1, y1, x2, y2, color); }
void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text) { if (opened) nat_text(col, row, color, text); }

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id, unsigned char w_tiles, unsigned char h_tiles)
{
    if (opened) nat_sprite(slot, x, y, id, w_tiles, h_tiles);
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id) { retro_gfx_sprite_ex(slot, x, y, id, 1, 1); }

void retro_gfx_present(void)
{
    if (!opened) return;
#ifdef RETRO_FPS
    fps_draw(st_ticks(), 200);
#endif
    nat_compose();
    Vsync();
    if (nat_show_bottom > nat_show_top)
        memcpy(screen_base + (long)nat_show_top * NAT_STRIDE_BYTES, mono_frame + (long)nat_show_top * NAT_STRIDE_BYTES,
               (size_t)(nat_show_bottom - nat_show_top) * NAT_STRIDE_BYTES);
}

#else

#define SCENE_WORDS 64                     /* words per scene line: 16 groups of 4 planes */
#define SCREEN_WORDS 80
#define OFFSET_X 32
#define OFFSET_Y 4

static unsigned short scene[RETRO_GFX_HEIGHT][SCENE_WORDS];
static unsigned short *screen_base;
static unsigned char opened;

static unsigned char tile_planes[RETRO_GFX_MAX_TILES][4][8];
static unsigned char tile_mask[RETRO_GFX_MAX_TILES][8];    /* 1 = opaque pixel */

typedef struct
{
    short x, y;
    unsigned char id, w, h;
} SpriteSlot;
static SpriteSlot sprites[RETRO_GFX_MAX_SPRITES];

/* The 16 logical colours (the C64 colours, as every backend uses them), 8 bits per gun. */
static const unsigned char rgb[16][3] = {
    {0, 0, 0}, {255, 255, 255}, {136, 57, 50}, {103, 182, 189}, {139, 63, 150}, {85, 160, 73}, {64, 49, 141},
    {191, 206, 114}, {139, 84, 41}, {87, 66, 0}, {184, 105, 98}, {80, 80, 80}, {120, 120, 120}, {148, 224, 137},
    {120, 105, 196}, {159, 159, 159}
};

int retro_gfx_open(const char *title)
{
    short i;
    (void)title;
    if (opened) return 0;
    if (st_monochrome()) return 1;
    st_find_font();
    screen_base = (unsigned short *)st_screen_start(0);
#ifdef RETRO_MARS_PALETTE
    for (i = 0; i < 16; ++i) Setcolor(i, (short)st_color(mars_rgb[i][0], mars_rgb[i][1], mars_rgb[i][2]));
#else
    for (i = 0; i < 16; ++i) Setcolor(i, (short)st_color(rgb[i][0], rgb[i][1], rgb[i][2]));
#endif
    memset(screen_base, 0, 32000);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
#ifdef RETRO_MARS_POINTER
    st_input_start(1, OFFSET_X + 128, OFFSET_Y + 96);
#else
    st_input_start(0, 0, 0);
#endif
    st_is_ste();
    opened = 1;
    retro_gfx_clear(RETRO_BLACK);
    retro_gfx_present();
    return 0;
}

void retro_gfx_close(void)
{
    if (!opened) return;
    st_sound_off();
    st_dma_stop();
    st_input_stop();
    st_screen_stop();
    opened = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 320;
    info->native_height = 200;
    info->colors = 16;
    info->scale = 1;
    info->hardware_sprites = 0;
    info->dithered = 0;
    info->pixel_aspect_x100 = 100;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    int row, col, p;
    for (row = 0; row < 8; ++row) {
        unsigned char planes[4] = {0, 0, 0, 0};
        unsigned char mask = 0;
        for (col = 0; col < 8; ++col) {
            unsigned char c = pixels[row * 8 + col];
            unsigned char bit = (unsigned char)(0x80 >> col);
            if (c == RETRO_TRANSPARENT) continue;
            c &= 15;
            mask |= bit;
            for (p = 0; p < 4; ++p) if (c & (1 << p)) planes[p] |= bit;
        }
        for (p = 0; p < 4; ++p) tile_planes[id][p][row] = planes[p];
        tile_mask[id][row] = mask;
    }
}

/* Sets the pixels of mask (one 16-pixel group of one line) to a colour. */
static void paint_group(unsigned short *words, unsigned short mask, unsigned char color)
{
    words[0] = (unsigned short)((color & 1) ? words[0] | mask : words[0] & ~mask);
    words[1] = (unsigned short)((color & 2) ? words[1] | mask : words[1] & ~mask);
    words[2] = (unsigned short)((color & 4) ? words[2] | mask : words[2] & ~mask);
    words[3] = (unsigned short)((color & 8) ? words[3] | mask : words[3] & ~mask);
}

void retro_gfx_clear(unsigned char color)
{
    retro_gfx_fill(0, 0, RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, color);
    memset(gfx_dirty, 255, sizeof gfx_dirty);
}

/* One 8 x 8 cell is one byte of each plane: the high byte of a group word for an even column, the low byte for odd. */
static void put_cell(unsigned char col, unsigned char row, const unsigned char *planes0, const unsigned char *planes1,
                     const unsigned char *planes2, const unsigned char *planes3, int stride)
{
    unsigned char *at = (unsigned char *)&scene[row * 8][(col >> 1) * 4] + (col & 1);
    int y;
    for (y = 0; y < 8; ++y) {
        at[0] = planes0[y * stride];
        at[2] = planes1[y * stride];
        at[4] = planes2[y * stride];
        at[6] = planes3[y * stride];
        at += SCENE_WORDS * 2;
    }
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS) return;
    dirty_cell(col, row);
    put_cell(col, row, tile_planes[id][0], tile_planes[id][1], tile_planes[id][2], tile_planes[id][3], 1);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x2 = x + w - 1, y2 = y + h - 1, group, first, last, row;
    if (w <= 0 || h <= 0) return;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x2 >= RETRO_GFX_WIDTH) x2 = RETRO_GFX_WIDTH - 1;
    if (y2 >= RETRO_GFX_HEIGHT) y2 = RETRO_GFX_HEIGHT - 1;
    if (x > x2 || y > y2) return;
    dirty_rect(x, y, x2, y2);
    first = x >> 4;
    last = x2 >> 4;
    for (group = first; group <= last; ++group) {
        unsigned short mask = 0xFFFF;
        if (group == first) mask &= (unsigned short)(0xFFFFu >> (x & 15));
        if (group == last) mask &= (unsigned short)(0xFFFF0000UL >> ((x2 & 15) + 1));
        for (row = y; row <= y2; ++row) paint_group(&scene[row][group * 4], mask, color);
    }
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, (short)(y + h - 1), w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill((short)(x + w - 1), y, 1, h, color);
}

static void plot(short x, short y, unsigned char color)
{
    if (x >= 0 && y >= 0 && x < RETRO_GFX_WIDTH && y < RETRO_GFX_HEIGHT) {
        paint_group(&scene[y][(x >> 4) * 4], (unsigned short)(0x8000u >> (x & 15)), color);
        dirty_cell((unsigned char)(x >> 3), (unsigned char)(y >> 3));
    }
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short dx = x2 > x1 ? x2 - x1 : x1 - x2;
    short dy = y2 > y1 ? y2 - y1 : y1 - y2;
    short sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
    short err = dx - dy;
    for (;;) {
        short e2;
        plot(x1, y1, color);
        if (x1 == x2 && y1 == y2) break;
        e2 = 2 * err;
        if (e2 > -dy) { err -= dy; x1 += sx; }
        if (e2 < dx) { err += dx; y1 += sy; }
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    static unsigned char blank[8];
    unsigned char length = 0;
    if (row >= RETRO_GFX_ROWS || col >= RETRO_GFX_COLS) return;
    while (length < (unsigned char)(RETRO_GFX_COLS - col) && text[length]) ++length;
    if (!length) return;
    dirty_rect(col * 8, row * 8, (col + length) * 8 - 1, row * 8 + 7);
    while (length--) {
        const unsigned char *glyph = st_font8 + (unsigned char)*text++;
        unsigned char *at = (unsigned char *)&scene[row * 8][(col >> 1) * 4] + (col & 1);
        unsigned char *plane_at;
        int y, p;
        for (p = 0; p < 4; ++p) {
            plane_at = at + p * 2;
            for (y = 0; y < 8; ++y) {
                *plane_at = (color & (1 << p)) ? glyph[y * st_font8_width] : blank[y];
                plane_at += SCENE_WORDS * 2;
            }
        }
        ++col;
    }
}

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id,
                         unsigned char w_tiles, unsigned char h_tiles)
{
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    sprites[slot].x = x;
    sprites[slot].y = y;
    sprites[slot].id = id;
    sprites[slot].w = w_tiles ? w_tiles : 1;
    sprites[slot].h = h_tiles ? h_tiles : 1;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

/* Masked draw of one 8 x 8 tile at any pixel position into the scene. */
static void draw_tile_masked(short x, short y, unsigned char id)
{
    short row, p, shift, group;
    if (x <= -8 || x >= RETRO_GFX_WIDTH || y <= -8 || y >= RETRO_GFX_HEIGHT) return;
    shift = x & 15;
    group = x >> 4;                        /* arithmetic shift: floor for negative x */
    for (row = 0; row < 8; ++row) {
        short yy = y + row;
        unsigned long mask;
        if (yy < 0 || yy >= RETRO_GFX_HEIGHT) continue;
        mask = ((unsigned long)tile_mask[id][row] << 24) >> shift;
        if (!mask) continue;
        for (p = 0; p < 4; ++p) {
            unsigned long data = ((unsigned long)tile_planes[id][p][row] << 24) >> shift;
            if (group >= 0 && group < 16) {
                unsigned short *word = &scene[yy][group * 4 + p];
                *word = (unsigned short)((*word & ~(mask >> 16)) | ((data >> 16) & (mask >> 16)));
            }
            if ((mask & 0xFFFF) && group + 1 >= 0 && group + 1 < 16) {
                unsigned short *word = &scene[yy][(group + 1) * 4 + p];
                *word = (unsigned short)((*word & ~mask) | (data & mask));
            }
        }
    }
}

/* Save-under: per slot the 16-pixel groups (at most 3) of the rows its sprite covers. */
#define SAVE_WORDS (3 * 4 * 32)
static unsigned short save_data[RETRO_GFX_MAX_SPRITES][SAVE_WORDS];
static short save_g0[RETRO_GFX_MAX_SPRITES], save_y0[RETRO_GFX_MAX_SPRITES];
static short save_groups[RETRO_GFX_MAX_SPRITES], save_rows[RETRO_GFX_MAX_SPRITES];

static void save_under(int s)
{
    short g0 = sprites[s].x >> 4, g1 = (sprites[s].x + sprites[s].w * 8 - 1) >> 4;
    short y0 = sprites[s].y, y1 = sprites[s].y + sprites[s].h * 8 - 1;
    short r;
    unsigned short *out = save_data[s];
    if (g0 < 0) g0 = 0;
    if (g1 > 15) g1 = 15;
    if (y0 < 0) y0 = 0;
    if (y1 >= RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT - 1;
    save_groups[s] = save_rows[s] = 0;
    if (g1 < g0 || y1 < y0) return;
    save_g0[s] = g0;
    save_y0[s] = y0;
    save_groups[s] = g1 - g0 + 1;
    save_rows[s] = y1 - y0 + 1;
    dirty_rect(g0 * 16, y0, g1 * 16 + 15, y1);
    for (r = 0; r < save_rows[s]; ++r, out += save_groups[s] * 4)
        memcpy(out, &scene[y0 + r][g0 * 4], (size_t)save_groups[s] * 8);
}

static void restore_under(int s)
{
    short r;
    const unsigned short *in = save_data[s];
    for (r = 0; r < save_rows[s]; ++r, in += save_groups[s] * 4)
        memcpy(&scene[save_y0[s] + r][save_g0[s] * 4], in, (size_t)save_groups[s] * 8);
}

/* Copies whole 16-pixel groups: the neighbour cell in the scene is as current as the one that changed. */
static void flush_cells(short left, short top, short right, short bottom)
{
    short g0 = left >> 1, g1 = (right + 1) >> 1, y;
    for (y = top * 8; y < bottom * 8; ++y)
        memcpy(screen_base + (y + OFFSET_Y) * SCREEN_WORDS + (OFFSET_X / 16 + g0) * 4, &scene[y][g0 * 4],
               (size_t)(g1 - g0) * 8);
}

#ifdef RETRO_MARS_POINTER
/* The mouse pointer: an 8 x 8 arrow drawn into the scene for one frame, over everything else. */
static unsigned short pointer_under[8][SCENE_WORDS];
static short pointer_y = -1;

static void draw_pointer(void)
{
    static const unsigned char outline[8] = { 0xC0, 0xA0, 0x90, 0x88, 0x84, 0xB8, 0xC8, 0x04 };
    static const unsigned char inside[8] = { 0x00, 0x40, 0x60, 0x70, 0x78, 0x40, 0x00, 0x00 };
    short x = st_mouse_x - OFFSET_X, y = st_mouse_y - OFFSET_Y, row, col, p;
    pointer_y = -1;
    if (x < 0 || x > RETRO_GFX_WIDTH - 8 || y < 0 || y > RETRO_GFX_HEIGHT - 8) return;
    pointer_y = y;
    memcpy(pointer_under, scene[y], sizeof pointer_under);
    for (row = 0; row < 8; ++row)
        for (col = 0; col < 8; ++col) {
            unsigned short bit = (unsigned short)(0x8000 >> ((x + col) & 15));
            unsigned short *group = &scene[y + row][((x + col) >> 4) * 4];
            if (inside[row] & (0x80 >> col)) for (p = 0; p < 4; ++p) group[p] = (unsigned short)((group[p] & ~bit) | (p == 0 ? bit : 0));
            else if (outline[row] & (0x80 >> col)) for (p = 0; p < 4; ++p) group[p] &= (unsigned short)~bit;
        }
    dirty_rect(x, y, x + 7, y + 7);
}

static void erase_pointer(void)
{
    if (pointer_y < 0) return;
    memcpy(scene[pointer_y], pointer_under, sizeof pointer_under);
    dirty_rect(0, pointer_y, RETRO_GFX_WIDTH - 1, pointer_y + 7);
    pointer_y = -1;
}
#endif

void retro_gfx_present(void)
{
    int s, tx, ty;
#ifdef RETRO_FPS
    fps_draw(st_ticks(), 200);
#endif
    for (s = 0; s < RETRO_GFX_MAX_SPRITES; ++s) {
        save_groups[s] = save_rows[s] = 0;
        if (sprites[s].id == 255) continue;
        if (sprites[s].w > 4 || sprites[s].h > 4) continue;   /* the save buffer holds up to 4 x 4 tiles */
        save_under(s);
        for (ty = 0; ty < sprites[s].h; ++ty)
            for (tx = 0; tx < sprites[s].w; ++tx)
                draw_tile_masked((short)(sprites[s].x + tx * 8), (short)(sprites[s].y + ty * 8),
                                 (unsigned char)(sprites[s].id + ty * sprites[s].w + tx));
    }
#ifdef RETRO_MARS_POINTER
    draw_pointer();
#endif
    Vsync();
    dirty_flush(flush_cells);
#ifdef RETRO_MARS_POINTER
    erase_pointer();
#endif
    for (s = RETRO_GFX_MAX_SPRITES - 1; s >= 0; --s)
        if (save_rows[s]) {
            restore_under(s);
            dirty_rect(save_g0[s] * 16, save_y0[s], (save_g0[s] + save_groups[s]) * 16 - 1, save_y0[s] + save_rows[s] - 1);
        }
}

#endif /* RETRO_ST_MONO */

/* ---- sound ---- */

/* A short burst of noise, played by DMA on an STE for noise effects. */
static signed char burst[1024];

static void play_burst(void)
{
    static unsigned char made;
    unsigned short i, seed = 4321;
    if (!made) {
        for (i = 0; i < sizeof burst; ++i) {
            seed = (unsigned short)(seed * 25173u + 13849u);
            burst[i] = (signed char)(((signed char)(seed >> 8)) * (long)(sizeof burst - i) / (long)sizeof burst);
        }
        made = 1;
    }
    st_dma_play(burst, sizeof burst, 1);
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    unsigned char fx = voice & RETRO_GFX_VOICE_FX, channel = voice & 0x7F;
    st_tone(channel, note, noise, (unsigned char)(fx || channel ? 13 : 11));
    if (note && noise && st_is_ste()) play_burst();
}

void retro_gfx_beep(void)
{
    short i;
    st_tone(2, 72, 0, 13);
    for (i = 0; i < 8; ++i) Vsync();
    st_tone(2, 0, 0, 0);
}

/* ---- input ---- */

#ifdef RETRO_MARS_POINTER
unsigned char retro_mars_pointer(short *x, short *y)
{
    *x = st_mouse_x - OFFSET_X;
    *y = st_mouse_y - OFFSET_Y;
    return st_mouse_buttons;
}
#endif

unsigned char retro_st_joystick(void) { return st_joy_state; }

static int poll_key(int physical)
{
    unsigned short key = st_read_key();
    unsigned char scan = (unsigned char)(key >> 8), ascii = (unsigned char)key;
    if (!key) {
        /* The configurable input layer reads the joystick itself. */
        return physical ? 0 : st_joy_key();
    }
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

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }
