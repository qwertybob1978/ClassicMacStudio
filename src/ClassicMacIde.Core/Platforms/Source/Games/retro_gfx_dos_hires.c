/* DOS (Open Watcom, 16-bit, large model) backend of retro_gfx.h for VGA mode 12h: 640 x 480, 16 colours.
 *
 * The 256 x 192 logical frame of the games is shown at 512 x 384 in the middle of the screen (square pixels). Every
 * 8 x 8 cell is 16 x 16 screen pixels, drawn from the game's native art (retro_gfx_native_picture); a tile without
 * native art shows its 8 x 8 picture doubled. Lines, text and sprite positions are drawn at the screen's own pixels.
 *
 * The frame is built in four plane buffers in far memory (24 KB each) and only the changed cells are copied to the
 * card. Keyboard, mouse (INT 33h) and PC speaker sound are those of the mode 13h backend (retro_gfx_dos.c). */
#include <bios.h>
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <malloc.h>
#include <stdio.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "retro_gfx_fps.h"
#include "dos_mouse.h"
#include "retro_gfx_dirty.h"

#ifdef RETRO_FPS
static unsigned long fps_ticks(void)
{
    unsigned long ticks;
    _bios_timeofday(_TIME_GETCLOCK, &ticks);
    return ticks;
}
#endif

/*@FONT*/

#define HI_W 512
#define HI_H 384
#define HI_STRIDE 64                 /* bytes of one plane row of the frame */
#define HI_LEFT 64                   /* where the frame sits on the 640 x 480 screen */
#define HI_TOP 48
#define HI_TILE 160                  /* 16 rows of 4 planes x 2 bytes plus a 2 byte mask */
#define HI_SAVE 2304                 /* a 4 x 4 tile sprite: 9 bytes x 64 rows x 4 planes */

static unsigned char __far *hi_plane[4];
static unsigned char __far *hi_tiles;
static unsigned char __far *hi_under;
static unsigned char hi_native[RETRO_GFX_MAX_TILES];
static unsigned short hi_font[95][16];

typedef struct HiSprite
{
    short x, y;
    unsigned char id, w, h;
    short bx, by, bw, bh;            /* saved byte rectangle, bw = 0 when none */
} HiSprite;

static HiSprite hi_sprites[RETRO_GFX_MAX_SPRITES];

/* ---- tiles --------------------------------------------------------------- */

static void hi_tile_pixel(unsigned char __far *row, unsigned char x, unsigned char colour)
{
    unsigned char bit = (unsigned char)(0x80 >> (x & 7)), at = (unsigned char)(x >> 3), p;
    if (colour == RETRO_TRANSPARENT) return;
    row[8 + at] |= bit;
    for (p = 0; p < 4; ++p)
        if (colour & (1 << p)) row[p * 2 + at] |= bit;
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    unsigned char __far *tile;
    unsigned char x, y;
    if (!hi_tiles || hi_native[id]) return;
    tile = hi_tiles + (unsigned)id * HI_TILE;
    _fmemset(tile, 0, HI_TILE);
    for (y = 0; y < 16; ++y)
        for (x = 0; x < 16; ++x)
            hi_tile_pixel(tile + y * 10, x, pixels[(y >> 1) * 8 + (x >> 1)]);
}

void retro_gfx_native_picture(unsigned char id, const unsigned char *pixels, unsigned char cells_wide, unsigned char cells_high)
{
    unsigned char cx, cy, x, y;
    unsigned stride = 16u * cells_wide;
    if (!hi_tiles) return;
    for (cy = 0; cy < cells_high; ++cy)
        for (cx = 0; cx < cells_wide; ++cx) {
            unsigned char cell = (unsigned char)(id + cy * cells_wide + cx);
            unsigned char __far *tile = hi_tiles + (unsigned)cell * HI_TILE;
            const unsigned char *src = pixels + (unsigned)cy * 16u * stride + cx * 16u;
            _fmemset(tile, 0, HI_TILE);
            for (y = 0; y < 16; ++y, src += stride)
                for (x = 0; x < 16; ++x) hi_tile_pixel(tile + y * 10, x, src[x]);
            hi_native[cell] = 1;
        }
}

/* Draws a tile at screen pixel (x, y) of the frame, clipped to it; transparent pixels leave the frame. */
static void hi_blit(short x, short y, unsigned char id)
{
    const unsigned char __far *row = hi_tiles + (unsigned)id * HI_TILE;
    short bx = x >> 3, line;
    unsigned char shift = (unsigned char)(x & 7), p, b;
    if (x <= -16 || x >= HI_W || y <= -16 || y >= HI_H) return;
    for (line = 0; line < 16; ++line, row += 10) {
        short yy = y + line;
        unsigned offset;
        unsigned long mask;
        if (yy < 0 || yy >= HI_H) continue;
        if (!row[8] && !row[9]) continue;
        offset = (unsigned)yy * HI_STRIDE;
        if (!shift && bx >= 0 && bx <= HI_STRIDE - 2) {
            unsigned char m0 = row[8], m1 = row[9];
            offset += (unsigned)bx;
            for (p = 0; p < 4; ++p) {
                unsigned char __far *out = hi_plane[p] + offset;
                out[0] = (unsigned char)((out[0] & ~m0) | row[p * 2]);
                out[1] = (unsigned char)((out[1] & ~m1) | row[p * 2 + 1]);
            }
            continue;
        }
        mask = (((unsigned long)row[8] << 16) | ((unsigned long)row[9] << 8)) >> shift;
        for (p = 0; p < 4; ++p) {
            unsigned long bits = (((unsigned long)row[p * 2] << 16) | ((unsigned long)row[p * 2 + 1] << 8)) >> shift;
            for (b = 0; b < 3; ++b) {
                short at = bx + b;
                unsigned char m = (unsigned char)(mask >> (16 - 8 * b));
                unsigned char __far *out;
                if (!m || at < 0 || at >= HI_STRIDE) continue;
                out = hi_plane[p] + offset + at;
                *out = (unsigned char)((*out & ~m) | (unsigned char)(bits >> (16 - 8 * b)));
            }
        }
    }
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS || !hi_tiles) return;
    hi_blit((short)col * 16, (short)row * 16, id);
    dirty_cell(col, row);
}

/* ---- fills, lines, text -------------------------------------------------- */

/* Screen pixels x0..x1-1, y0..y1-1 of the frame (already clipped) in one colour. */
static void hi_fill(short x0, short y0, short x1, short y1, unsigned char colour)
{
    short first = x0 >> 3, last = (x1 - 1) >> 3, y;
    unsigned char left = (unsigned char)(0xFF >> (x0 & 7)), right = (unsigned char)(0xFF << (7 - ((x1 - 1) & 7))), p;
    if (first == last) left &= right;
    for (p = 0; p < 4; ++p) {
        unsigned char value = (colour >> p & 1) ? 0xFF : 0;
        unsigned char __far *row = hi_plane[p] + (unsigned)y0 * HI_STRIDE;
        for (y = y0; y < y1; ++y, row += HI_STRIDE) {
            row[first] = (unsigned char)((row[first] & ~left) | (value & left));
            if (first == last) continue;
            if (last > first + 1) _fmemset(row + first + 1, value, last - first - 1);
            row[last] = (unsigned char)((row[last] & ~right) | (value & right));
        }
    }
}

void retro_gfx_clear(unsigned char color)
{
    unsigned char p;
    if (!hi_tiles) return;
    for (p = 0; p < 4; ++p) _fmemset(hi_plane[p], (color >> p & 1) ? 0xFF : 0, HI_STRIDE * HI_H);
    memset(gfx_dirty, 255, sizeof gfx_dirty);
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x1 = x + w, y1 = y + h;
    if (w <= 0 || h <= 0 || !hi_tiles) return;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
    if (x >= x1 || y >= y1) return;
    hi_fill(x * 2, y * 2, x1 * 2, y1 * 2, color & 15);
    dirty_rect(x, y, x1 - 1, y1 - 1);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill(x + w - 1, y, 1, h, color);
}

static void hi_plot(short x, short y, unsigned char colour)
{
    unsigned offset;
    unsigned char bit, p;
    if (x < 0 || y < 0 || x >= HI_W || y >= HI_H) return;
    offset = (unsigned)y * HI_STRIDE + (unsigned)(x >> 3);
    bit = (unsigned char)(0x80 >> (x & 7));
    for (p = 0; p < 4; ++p) {
        if (colour >> p & 1) hi_plane[p][offset] |= bit;
        else hi_plane[p][offset] &= (unsigned char)~bit;
    }
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    short ax = x1 * 2, ay = y1 * 2, bx = x2 * 2, by = y2 * 2;
    short dx = bx > ax ? bx - ax : ax - bx, dy = by > ay ? by - ay : ay - by;
    short stepx = ax < bx ? 1 : -1, stepy = ay < by ? 1 : -1;
    long err = (long)dx - dy, e2;
    if (!hi_tiles) return;
    dirty_rect(x1 < x2 ? x1 : x2, y1 < y2 ? y1 : y2, x1 < x2 ? x2 : x1, y1 < y2 ? y2 : y1);
    for (;;) {
        hi_plot(ax, ay, color & 15);
        hi_plot(ax, ay + 1, color & 15);
        if (ax == bx && ay == by) break;
        e2 = 2 * err;
        if (e2 > -(long)dy) { err -= dy; ax += stepx; }
        if (e2 < (long)dx) { err += dx; ay += stepy; }
    }
}

/* The 16 x 16 glyphs: the 8 x 8 font enlarged with the Scale2x rule, which keeps diagonals and corners smooth. */
static void hi_smooth_font(void)
{
    int c, x, y;
    for (c = 0; c < 95; ++c)
        for (y = 0; y < 8; ++y) {
            unsigned short top = 0, bottom = 0;
            for (x = 0; x < 8; ++x) {
#define PIXEL(px, py) ((px) < 0 || (px) > 7 || (py) < 0 || (py) > 7 ? 0 : (gfx_font[c][py] >> (px)) & 1)
                int e = PIXEL(x, y), b = PIXEL(x, y - 1), d = PIXEL(x - 1, y), f = PIXEL(x + 1, y), h = PIXEL(x, y + 1);
                int e0 = e, e1 = e, e2 = e, e3 = e;
#undef PIXEL
                if (b != h && d != f) {
                    e0 = d == b ? d : e;
                    e1 = b == f ? f : e;
                    e2 = d == h ? d : e;
                    e3 = h == f ? f : e;
                }
                top = (unsigned short)(top << 2 | e0 << 1 | e1);
                bottom = (unsigned short)(bottom << 2 | e2 << 1 | e3);
            }
            hi_font[c][2 * y] = top;
            hi_font[c][2 * y + 1] = bottom;
        }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned char first = col, code, y, p;
    if (row >= RETRO_GFX_ROWS || !hi_tiles) return;
    while (*text && col < RETRO_GFX_COLS) {
        unsigned offset = (unsigned)row * 16u * HI_STRIDE + col * 2u;
        code = (unsigned char)*text++;
        if (code < 32 || code > 126) code = '?';
        for (p = 0; p < 4; ++p) {
            unsigned char on = (color >> p & 1) ? 0xFF : 0;
            unsigned char __far *out = hi_plane[p] + offset;
            for (y = 0; y < 16; ++y, out += HI_STRIDE) {
                unsigned short bits = hi_font[code - 32][y];
                out[0] = (unsigned char)((bits >> 8) & on);
                out[1] = (unsigned char)(bits & on);
            }
        }
        ++col;
    }
    if (col > first) dirty_rect(first * 8, row * 8, col * 8 - 1, row * 8 + 7);
}

/* ---- sprites ------------------------------------------------------------- */

void retro_gfx_sprite_ex(unsigned char slot, short x, short y, unsigned char id,
                         unsigned char w_tiles, unsigned char h_tiles)
{
    if (slot >= RETRO_GFX_MAX_SPRITES) return;
    hi_sprites[slot].x = x;
    hi_sprites[slot].y = y;
    hi_sprites[slot].id = id;
    hi_sprites[slot].w = w_tiles < 1 ? 1 : w_tiles > 4 ? 4 : w_tiles;
    hi_sprites[slot].h = h_tiles < 1 ? 1 : h_tiles > 4 ? 4 : h_tiles;
}

void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    retro_gfx_sprite_ex(slot, x, y, id, 1, 1);
}

/* Clips a screen pixel rectangle to the frame's bytes; returns 0 when nothing is left. */
static int hi_byte_rect(short x, short y, short w, short h, short *bx, short *by, short *bw, short *bh)
{
    short x0 = x < 0 ? 0 : x, y0 = y < 0 ? 0 : y;
    short x1 = x + w > HI_W ? HI_W : x + w, y1 = y + h > HI_H ? HI_H : y + h;
    if (x0 >= x1 || y0 >= y1) return 0;
    *bx = x0 >> 3;
    *by = y0;
    *bw = ((x1 - 1) >> 3) - *bx + 1;
    *bh = y1 - y0;
    return 1;
}

static void hi_copy_rect(unsigned char __far *save, short bx, short by, short bw, short bh, int restore)
{
    unsigned char p;
    short y;
    for (p = 0; p < 4; ++p) {
        unsigned char __far *frame = hi_plane[p] + (unsigned)by * HI_STRIDE + bx;
        for (y = 0; y < bh; ++y, frame += HI_STRIDE, save += bw) {
            if (restore) _fmemcpy(frame, save, bw);
            else _fmemcpy(save, frame, bw);
        }
    }
}

static void hi_sprites_draw(void)
{
    unsigned char slot, tx, ty;
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot) {
        HiSprite *s = &hi_sprites[slot];
        s->bw = 0;
        if (s->id == RETRO_TRANSPARENT || s->w == 0) continue;
        if (s->x <= -32 || s->x >= RETRO_GFX_WIDTH || s->y <= -32 || s->y >= RETRO_GFX_HEIGHT) continue;
        if (!hi_byte_rect(s->x * 2, s->y * 2, s->w * 16, s->h * 16, &s->bx, &s->by, &s->bw, &s->bh)) continue;
        hi_copy_rect(hi_under + (unsigned)slot * HI_SAVE, s->bx, s->by, s->bw, s->bh, 0);
        for (ty = 0; ty < s->h; ++ty)
            for (tx = 0; tx < s->w; ++tx) {
                unsigned tile = (unsigned)s->id + (unsigned)ty * s->w + tx;
                if (tile <= 255u) hi_blit((s->x + tx * 8) * 2, (s->y + ty * 8) * 2, (unsigned char)tile);
            }
    }
}

static void hi_sprites_remove(void)
{
    unsigned char slot;
    for (slot = RETRO_GFX_MAX_SPRITES; slot-- > 0;) {
        HiSprite *s = &hi_sprites[slot];
        if (s->bw > 0) hi_copy_rect(hi_under + (unsigned)slot * HI_SAVE, s->bx, s->by, s->bw, s->bh, 1);
    }
}

static void hi_dirty_bytes(short bx, short by, short bw, short bh)
{
    dirty_rect(bx * 4, by / 2, (bx + bw) * 4 - 1, (by + bh - 1) / 2);
}

/* ---- mouse --------------------------------------------------------------- */

static DosMouse gfx_mouse;
static unsigned char gfx_mouse_pending;   /* button edges not yet handed out by retro_gfx_poll_key()/retro_gfx_mouse() */
static short gfx_mouse_px, gfx_mouse_py;  /* pointer in screen pixels */
static short gfx_mouse_lx, gfx_mouse_ly;  /* pointer in logical 256 x 192 pixels, clamped into the frame */
static unsigned char gfx_mouse_inside;
static unsigned char gfx_mouse_visible = 1;
static const RetroGfxHotspot *gfx_hotspots;
static unsigned char gfx_hotspot_count;
static unsigned char hi_pointer_save[3 * 16 * 4];
static short hi_pointer_bx, hi_pointer_by, hi_pointer_bw, hi_pointer_bh;

static void gfx_mouse_update(void)
{
    static const DosMouseMap map = { HI_LEFT, HI_TOP, 2, 1, 2, 1 };
    if (!gfx_mouse.present) return;
    dosmouse_poll(&gfx_mouse);
    gfx_mouse_pending |= gfx_mouse.pressed;
    gfx_mouse_px = (short)dosmouse_native_x(gfx_mouse.x, 640);
    gfx_mouse_py = (short)gfx_mouse.y;
    gfx_mouse_inside = (unsigned char)dosmouse_logical(&map, (unsigned short)gfx_mouse_px, (unsigned short)gfx_mouse_py,
                                                       RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT, &gfx_mouse_lx, &gfx_mouse_ly);
}

/* An arrow drawn for the screen's own pixels: one bit per pixel, outline (black) and body (white). */
static const unsigned short hi_arrow_edge[16] = {
    0xC000, 0xA000, 0x9000, 0x8800, 0x8400, 0x8200, 0x8100, 0x8080, 0x8040, 0x83E0, 0x9200, 0xA900, 0xC900, 0x0480, 0x0480, 0x0300 };
static const unsigned short hi_arrow_body[16] = {
    0x0000, 0x4000, 0x6000, 0x7000, 0x7800, 0x7C00, 0x7E00, 0x7F00, 0x7F80, 0x7C00, 0x6C00, 0x4600, 0x0600, 0x0300, 0x0300, 0x0000 };

static void hi_pointer_draw(void)
{
    short x, y, px, py;
    hi_pointer_bw = 0;
    if (!gfx_mouse.present || !gfx_mouse_visible) return;
    gfx_mouse_update();
    px = gfx_mouse_px - HI_LEFT;
    py = gfx_mouse_py - HI_TOP;
    if (!hi_byte_rect(px, py, 16, 16, &hi_pointer_bx, &hi_pointer_by, &hi_pointer_bw, &hi_pointer_bh)) return;
    hi_copy_rect(hi_pointer_save, hi_pointer_bx, hi_pointer_by, hi_pointer_bw, hi_pointer_bh, 0);
    for (y = 0; y < 16; ++y)
        for (x = 0; x < 16; ++x) {
            unsigned short bit = (unsigned short)(0x8000u >> x);
            if (hi_arrow_edge[y] & bit) hi_plot(px + x, py + y, RETRO_BLACK);
            else if (hi_arrow_body[y] & bit) hi_plot(px + x, py + y, RETRO_WHITE);
        }
    hi_dirty_bytes(hi_pointer_bx, hi_pointer_by, hi_pointer_bw, hi_pointer_bh);
}

static void hi_pointer_remove(void)
{
    if (hi_pointer_bw <= 0) return;
    hi_copy_rect(hi_pointer_save, hi_pointer_bx, hi_pointer_by, hi_pointer_bw, hi_pointer_bh, 1);
    hi_dirty_bytes(hi_pointer_bx, hi_pointer_by, hi_pointer_bw, hi_pointer_bh);
}

void retro_gfx_mouse_show(int visible)
{
    gfx_mouse_visible = (unsigned char)(visible != 0);
}

void retro_gfx_mouse_hotspots(const RetroGfxHotspot *list, unsigned char count)
{
    gfx_hotspots = list;
    gfx_hotspot_count = list ? count : 0;
}

int retro_gfx_mouse(RetroGfxMouse *mouse)
{
    gfx_mouse_update();
    mouse->present = gfx_mouse.present;
    mouse->inside = gfx_mouse_inside;
    mouse->x = gfx_mouse_lx;
    mouse->y = gfx_mouse_ly;
    mouse->buttons = gfx_mouse.state;
    mouse->pressed = gfx_mouse_pending;
    gfx_mouse_pending = 0;
    return gfx_mouse.present;
}

/* ---- screen -------------------------------------------------------------- */

static void hi_flush_cells(short left, short top, short right, short bottom)
{
    unsigned char p;
    short y;
    for (p = 0; p < 4; ++p) {
        outp(0x3C4, 2);
        outp(0x3C5, 1 << p);
        for (y = top * 16; y < bottom * 16; ++y)
            _fmemcpy(MK_FP(0xA000, (unsigned)(y + HI_TOP) * 80u + HI_LEFT / 8 + (unsigned)left * 2u),
                     hi_plane[p] + (unsigned)y * HI_STRIDE + (unsigned)left * 2u, (unsigned)(right - left) * 2u);
    }
}

void retro_gfx_present(void)
{
    unsigned char slot;
    unsigned long guard = 0;
#ifdef RETRO_FPS
    fps_draw(fps_ticks(), 18);
#endif
    if (!hi_tiles) return;
    hi_sprites_draw();
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot)
        if (hi_sprites[slot].bw > 0)
            hi_dirty_bytes(hi_sprites[slot].bx, hi_sprites[slot].by, hi_sprites[slot].bw, hi_sprites[slot].bh);
    hi_pointer_draw();
    while ((inp(0x3DA) & 8) && ++guard < 200000UL) { }
    guard = 0;
    while (!(inp(0x3DA) & 8) && ++guard < 200000UL) { }
    dirty_flush(hi_flush_cells);
    hi_pointer_remove();
    hi_sprites_remove();
    /* The screen still shows the sprites where the frame no longer has them: refresh those cells next time. */
    for (slot = 0; slot < RETRO_GFX_MAX_SPRITES; ++slot)
        if (hi_sprites[slot].bw > 0)
            hi_dirty_bytes(hi_sprites[slot].bx, hi_sprites[slot].by, hi_sprites[slot].bw, hi_sprites[slot].bh);
}

static void hi_video_mode(unsigned char mode)
{
    union REGS regs;
    regs.x.ax = mode;
    int86(0x10, &regs, &regs);
}

int retro_gfx_open(const char *title)
{
    union REGS regs;
    unsigned char p, i;
    (void)title;
    for (p = 0; p < 4; ++p) hi_plane[p] = (unsigned char __far *)_fmalloc(HI_STRIDE * HI_H);
    hi_tiles = (unsigned char __far *)_fmalloc(RETRO_GFX_MAX_TILES * HI_TILE);
    hi_under = (unsigned char __far *)_fmalloc(RETRO_GFX_MAX_SPRITES * HI_SAVE);
    if (!hi_plane[0] || !hi_plane[1] || !hi_plane[2] || !hi_plane[3] || !hi_tiles || !hi_under) {
        printf("Not enough memory for the 640 x 480 screen.\n");
        hi_tiles = 0;
        return 1;
    }
    _fmemset(hi_tiles, 0, RETRO_GFX_MAX_TILES * HI_TILE);
    memset(hi_native, 0, sizeof hi_native);
    memset(hi_sprites, 0, sizeof hi_sprites);
    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) hi_sprites[i].id = RETRO_TRANSPARENT;
    hi_smooth_font();
#ifdef RETRO_FPS
    fps_reset(fps_ticks());
#endif
    hi_video_mode(0x12);
    /* Attribute registers 0..15 to DAC entries 0..15, which get the logical colours. */
    for (i = 0; i < 16; ++i) {
        regs.x.ax = 0x1000;
        regs.h.bl = i;
        regs.h.bh = i;
        int86(0x10, &regs, &regs);
        outp(0x3C8, i);
        outp(0x3C9, gfx_rgb[i][0] >> 2);
        outp(0x3C9, gfx_rgb[i][1] >> 2);
        outp(0x3C9, gfx_rgb[i][2] >> 2);
    }
    gfx_mouse_pending = 0;
    if (dosmouse_reset(&gfx_mouse)) gfx_mouse_update();
    retro_gfx_clear(RETRO_BLACK);
    retro_gfx_present();
    return 0;
}

void retro_gfx_close(void)
{
    unsigned char p;
    nosound();
    hi_video_mode(0x03);
    if (!hi_tiles) return;
    for (p = 0; p < 4; ++p) _ffree(hi_plane[p]);
    _ffree(hi_tiles);
    _ffree(hi_under);
    hi_tiles = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = 640; info->native_height = 480; info->colors = 16; info->scale = 2;
    info->dithered = 0; info->pixel_aspect_x100 = 100; info->hardware_sprites = 0;
}

/*@TAIL*/
