/* Amiga backend of retro_gfx.h: Intuition custom screen 320 x 256 (PAL), 4 bitplanes (16 colours; 5 with -DRETRO_GFX_AMIGA_DEPTH=5).
 *
 * - The logical 256 x 192 screen sits centred at (32, 32), scale 1.
 * - One off-screen bitmap ("scene", 256 x 192 x 4 planes, chip RAM): all drawing goes there. present saves the
 *   background under every sprite, draws the software sprites into the scene, waits for the vertical blank,
 *   blits the scene to the screen and then restores the saved background. Works on Kickstart 1.3 (OCS) up to
 *   3.x (AGA); no V36+ calls are used.
 * - Tiles are converted to planar bytes (plus a transparency mask) once in retro_gfx_define_tile.
 * - Text uses the ROM font Topaz 8 (8 x 8, ASCII 32..126), transparent background.
 * - Keys: raw keyboard (cursor keys and w/a/s/d, space, e), joystick in port 2 and the left mouse button.
 */
#include <devices/audio.h>
#include <exec/memory.h>
#include <graphics/gfx.h>
#include <graphics/rastport.h>
#include <graphics/text.h>
#include <intuition/intuition.h>
#include <intuition/screens.h>
#include <proto/exec.h>
#include <proto/graphics.h>
#include <proto/intuition.h>
#include "retro_gfx.h"
#include "retro_gfx_fps.h"
#ifdef RETRO_FPS
#include <dos/dos.h>
#include <proto/dos.h>
static unsigned long fps_ticks(void)
{
    struct DateStamp stamp;
    DateStamp(&stamp);
    return (unsigned long)stamp.ds_Minute * 3000UL + stamp.ds_Tick;
}
#endif
#include "retro_gfx_dirty.h"

#ifndef RETRO_REDRAW
#define RETRO_REDRAW 256
#endif
#ifndef RETRO_QUIT
#define RETRO_QUIT 257
#endif

/* 16 logical colours need 4 bitplanes; fewer planes mean less blitter work and less DMA contention, so 4 is the
 * default. Build with -DRETRO_GFX_AMIGA_DEPTH=5 for a 32-colour screen (pens 16..31 repeat the palette). */
#ifndef RETRO_GFX_AMIGA_DEPTH
#define RETRO_GFX_AMIGA_DEPTH 4
#endif
#define GFX_DEPTH RETRO_GFX_AMIGA_DEPTH
#define SCREEN_W 320
#define SCREEN_H 256
#define OFFSET_X 32
#define OFFSET_Y 32
#define ROW_BYTES (RETRO_GFX_WIDTH / 8)

struct IntuitionBase *IntuitionBase;
struct GfxBase *GfxBase;

static struct Screen *screen;
static struct Window *window;
static struct BitMap scene_map;
static struct RastPort scene_rp;
static PLANEPTR scene_planes[GFX_DEPTH];
static struct TextFont *font;
static unsigned char opened;
static unsigned char joy_state;      /* last reported joystick/mouse bits */

static unsigned char tile_planes[RETRO_GFX_MAX_TILES][GFX_DEPTH][8];
static unsigned char tile_mask[RETRO_GFX_MAX_TILES][8];   /* 1 = opaque pixel */

typedef struct
{
    short x, y;
    unsigned char id, w, h;
} SpriteSlot;
static SpriteSlot sprites[RETRO_GFX_MAX_SPRITES];

/* Pepto C64 palette quantised to 4 bits per gun (order of the RETRO_* enum). */
static const UWORD palette[16] = {
    0x000, 0xFFF, 0x633, 0x7AB, 0x738, 0x584, 0x328, 0xBC7,
    0x752, 0x430, 0x966, 0x444, 0x666, 0x9D8, 0x66B, 0x999
};
#ifdef RETRO_HCM
#include "hcm_palette.h"
#endif

#ifdef RETRO_ASM_AMIGA_BLIT
#include <graphics/gfxbase.h>
/* DMA needs chip memory and 16-bit source rows even for an eight-pixel tile. */
#define BLIT_TILE_BYTES (16 * GFX_DEPTH)
static struct BitMap blit_tile_map;
static unsigned char *blit_tile_chip;

static void make_blit_tile(void)
{
    int plane;
    /* Use the existing CPU path on older graphics.library versions. */
    if (GfxBase->LibNode.lib_Version < 36) return;
    blit_tile_chip = (unsigned char *)AllocMem(BLIT_TILE_BYTES, MEMF_CHIP | MEMF_CLEAR);
    if (!blit_tile_chip) return;
    InitBitMap(&blit_tile_map, GFX_DEPTH, 16, 8);
    for (plane = 0; plane < GFX_DEPTH; ++plane)
        blit_tile_map.Planes[plane] = blit_tile_chip + plane * 16;
}

static int blit_chip_tile(short x, short y, unsigned char id)
{
    int plane, row;
    if (!blit_tile_chip) return 0;
    WaitBlit(); /* The same DMA source is reused next call, and CPU save-under reads the scene. */
    for (plane = 0; plane < GFX_DEPTH; ++plane)
        for (row = 0; row < 8; ++row)
            blit_tile_map.Planes[plane][row * 2] = tile_planes[id][plane][row];
    BltBitMap(&blit_tile_map, 0, 0, &scene_map, x, y, 8, 8, 0xC0, 0xFF, 0);
    WaitBlit();
    return 1;
}
#endif

static void free_bitmaps(void)
{
    int p;
#ifdef RETRO_ASM_AMIGA_BLIT
    if (blit_tile_chip) {
        WaitBlit();
        FreeMem(blit_tile_chip, BLIT_TILE_BYTES);
        blit_tile_chip = 0;
    }
#endif
    for (p = 0; p < GFX_DEPTH; ++p) {
        if (scene_planes[p]) FreeRaster(scene_planes[p], RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT);
        scene_planes[p] = 0;
    }
}

static int make_bitmaps(void)
{
    int p;
    InitBitMap(&scene_map, GFX_DEPTH, RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT);
    for (p = 0; p < GFX_DEPTH; ++p) {
        scene_planes[p] = AllocRaster(RETRO_GFX_WIDTH, RETRO_GFX_HEIGHT);
        if (!scene_planes[p]) return 0;
        scene_map.Planes[p] = scene_planes[p];
    }
    InitRastPort(&scene_rp);
    scene_rp.BitMap = &scene_map;
#ifdef RETRO_ASM_AMIGA_BLIT
    make_blit_tile();
#endif
    return 1;
}

int retro_gfx_open(const char *title)
{
    struct NewScreen ns = {0};
    struct NewWindow nw = {0};
    TEXT fontName[] = "topaz.font";
    struct TextAttr attr = {0};
    int i;

    if (opened) return 0;
    IntuitionBase = (struct IntuitionBase *)OpenLibrary((CONST_STRPTR)"intuition.library", 33);
    GfxBase = (struct GfxBase *)OpenLibrary((CONST_STRPTR)"graphics.library", 33);
    if (!IntuitionBase || !GfxBase) goto fail;

    ns.LeftEdge = 0;
    ns.TopEdge = 0;
    ns.Width = SCREEN_W;
    ns.Height = SCREEN_H;
    ns.Depth = GFX_DEPTH;
    ns.DetailPen = 0;
    ns.BlockPen = 1;
    ns.ViewModes = 0;                       /* lores, non-interlaced */
    ns.Type = CUSTOMSCREEN | SCREENQUIET;
    ns.DefaultTitle = (UBYTE *)title;
    screen = OpenScreen(&ns);
    if (!screen) goto fail;

    nw.LeftEdge = 0;
    nw.TopEdge = 0;
    nw.Width = SCREEN_W;
    nw.Height = SCREEN_H;
    nw.DetailPen = 0;
    nw.BlockPen = 1;
    nw.IDCMPFlags = IDCMP_RAWKEY;
    nw.Flags = WFLG_BORDERLESS | WFLG_BACKDROP | WFLG_ACTIVATE | WFLG_RMBTRAP | WFLG_SIMPLE_REFRESH;
    nw.Screen = screen;
    nw.Type = CUSTOMSCREEN;
    window = OpenWindow(&nw);
    if (!window) goto fail;

    if (!make_bitmaps()) goto fail;
    attr.ta_Name = (STRPTR)fontName;
    attr.ta_YSize = 8;
    attr.ta_Style = FS_NORMAL;
    attr.ta_Flags = FPF_ROMFONT;
    font = OpenFont(&attr);
    if (font) {
        SetFont(&scene_rp, font);
    }
    SetDrMd(&scene_rp, JAM1);

#ifdef RETRO_HCM
    for (i = 0; i < 32; ++i)
        SetRGB4(&screen->ViewPort, i, hcm_rgb4[i * 2], hcm_rgb4[i * 2 + 1] >> 4, hcm_rgb4[i * 2 + 1] & 15);
#elif defined(RETRO_MARS_PALETTE)
#include "mars_palette.h"
    for (i = 0; i < (1 << RETRO_GFX_AMIGA_DEPTH); ++i)
        SetRGB4(&screen->ViewPort, i, mars_rgb[i & 15][0] >> 4, mars_rgb[i & 15][1] >> 4, mars_rgb[i & 15][2] >> 4);
#else
    LoadRGB4(&screen->ViewPort, (UWORD *)palette, 16);
    /* colours 16..31 repeat the palette so a pen never shows a stray colour */
#if RETRO_GFX_AMIGA_DEPTH == 5
    for (i = 16; i < 32; ++i) SetRGB4(&screen->ViewPort, i, (palette[i - 16] >> 8) & 15, (palette[i - 16] >> 4) & 15, palette[i - 16] & 15);
#endif
#endif

    for (i = 0; i < RETRO_GFX_MAX_SPRITES; ++i) sprites[i].id = 255;
    SetRast(&screen->RastPort, 0);
    retro_gfx_clear(RETRO_BLACK);
#ifdef RETRO_FPS
    fps_reset(fps_ticks());
#endif
    retro_gfx_present();
    opened = 1;
    return 0;
fail:
    retro_gfx_close();
    return 1;
}

static void amiga_sound_close(void);

void retro_gfx_close(void)
{
    amiga_sound_close();
    if (font) { CloseFont(font); font = 0; }
    if (window) { CloseWindow(window); window = 0; }
    if (screen) { CloseScreen(screen); screen = 0; }
    free_bitmaps();
    if (GfxBase) { CloseLibrary((struct Library *)GfxBase); GfxBase = 0; }
    if (IntuitionBase) { CloseLibrary((struct Library *)IntuitionBase); IntuitionBase = 0; }
    opened = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = SCREEN_W;
    info->native_height = SCREEN_H;
    info->colors = 1 << GFX_DEPTH;
    info->scale = 1;
    info->hardware_sprites = 0;   /* sprites are software masked blits */
    info->dithered = 0;
    info->pixel_aspect_x100 = 100; /* lores pixels on a PAL monitor are close to square (about 1:1.1 wide) */
}

void retro_gfx_define_tile(unsigned char id, const unsigned char pixels[64])
{
    int row, col, p;
    for (row = 0; row < 8; ++row) {
        unsigned char planes[5] = {0, 0, 0, 0, 0};
        unsigned char mask = 0;
        for (col = 0; col < 8; ++col) {
            unsigned char c = pixels[row * 8 + col];
            unsigned char bit = (unsigned char)(0x80 >> col);
            if (c == RETRO_TRANSPARENT) continue;
            c &= 31;
            mask |= bit;
            for (p = 0; p < GFX_DEPTH; ++p) if (c & (1 << p)) planes[p] |= bit;
        }
        for (p = 0; p < GFX_DEPTH; ++p) tile_planes[id][p][row] = planes[p];
        tile_mask[id][row] = mask;
    }
}

void retro_gfx_clear(unsigned char color)
{
    SetAPen(&scene_rp, color & 15);
    RectFill(&scene_rp, 0, 0, RETRO_GFX_WIDTH - 1, RETRO_GFX_HEIGHT - 1);
    memset(gfx_dirty, 255, sizeof gfx_dirty);
}

void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    int p, y;
    if (col >= RETRO_GFX_COLS || row >= RETRO_GFX_ROWS) return;
    dirty_cell(col, row);
#ifdef RETRO_ASM_AMIGA_BLIT
    if (blit_chip_tile(col * 8, row * 8, id)) return;
#endif
    WaitBlit();
    for (p = 0; p < GFX_DEPTH; ++p) {
        unsigned char *dst = (unsigned char *)scene_planes[p] + row * 8 * ROW_BYTES + col;
        for (y = 0; y < 8; ++y) dst[y * ROW_BYTES] = tile_planes[id][p][y];
    }
}

void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    short x2 = x + w - 1, y2 = y + h - 1;
    if (w <= 0 || h <= 0) return;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x2 >= RETRO_GFX_WIDTH) x2 = RETRO_GFX_WIDTH - 1;
    if (y2 >= RETRO_GFX_HEIGHT) y2 = RETRO_GFX_HEIGHT - 1;
    if (x > x2 || y > y2) return;
    SetAPen(&scene_rp, color & 15);
    RectFill(&scene_rp, x, y, x2, y2);
    dirty_rect(x, y, x2, y2);
}

void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    if (w <= 0 || h <= 0) return;
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
    retro_gfx_fill(x, y, 1, h, color);
    retro_gfx_fill(x + w - 1, y, 1, h, color);
}

static void plot(short x, short y)
{
    if (x >= 0 && y >= 0 && x < RETRO_GFX_WIDTH && y < RETRO_GFX_HEIGHT) {
        WritePixel(&scene_rp, x, y);
        dirty_cell((unsigned char)(x >> 3), (unsigned char)(y >> 3));
    }
}

void retro_gfx_line(short x1, short y1, short x2, short y2, unsigned char color)
{
    int dx = x2 > x1 ? x2 - x1 : x1 - x2;
    int dy = y2 > y1 ? y2 - y1 : y1 - y2;
    int sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1;
    int err = dx - dy;
    SetAPen(&scene_rp, color & 15);
    if (x1 >= 0 && x2 >= 0 && y1 >= 0 && y2 >= 0 && x1 < RETRO_GFX_WIDTH && x2 < RETRO_GFX_WIDTH &&
        y1 < RETRO_GFX_HEIGHT && y2 < RETRO_GFX_HEIGHT) {
        dirty_rect(x1 < x2 ? x1 : x2, y1 < y2 ? y1 : y2,
                   x1 > x2 ? x1 : x2, y1 > y2 ? y1 : y2);
        Move(&scene_rp, x1, y1);          /* fully inside: let graphics.library draw it */
        Draw(&scene_rp, x2, y2);
        WritePixel(&scene_rp, x2, y2);    /* Draw may leave the last pixel out on some versions */
        return;
    }
    for (;;) {
        int e2;
        plot(x1, y1);
        if (x1 == x2 && y1 == y2) break;
        e2 = 2 * err;
        if (e2 > -dy) { err -= dy; x1 += sx; }
        if (e2 < dx) { err += dx; y1 += sy; }
    }
}

void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned short length = 0;
    if (row >= RETRO_GFX_ROWS || col >= RETRO_GFX_COLS) return;
    while (length < (unsigned short)(RETRO_GFX_COLS - col) && text[length]) ++length;
    if (!length) return;
    dirty_rect(col * 8, row * 8, (col + length) * 8 - 1, row * 8 + 7);
    /* Opaque cells: the glyph in the colour on black, replacing whatever was drawn there. */
    SetAPen(&scene_rp, color & 15);
    SetBPen(&scene_rp, 0);
    SetDrMd(&scene_rp, JAM2);
    Move(&scene_rp, col * 8, row * 8 + 6);   /* Topaz 8 baseline is 6 */
    Text(&scene_rp, (STRPTR)text, length);
    SetDrMd(&scene_rp, JAM1);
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

/* Masked draw of one 8 x 8 tile at any pixel position into the scene bitmap. */
static void draw_tile_masked(short x, short y, unsigned char id)
{
    int row, p, shift, byte;
    if (x <= -8 || x >= RETRO_GFX_WIDTH || y <= -8 || y >= RETRO_GFX_HEIGHT) return;
    shift = x & 7;
    byte = x >> 3;                           /* arithmetic shift: floor for negative x */
    for (row = 0; row < 8; ++row) {
        int yy = y + row;
        unsigned short m;
        unsigned char lo_m, hi_m;
        if (yy < 0 || yy >= RETRO_GFX_HEIGHT) continue;
        m = (unsigned short)(tile_mask[id][row] << 8) >> shift;
        hi_m = (unsigned char)(m >> 8);
        lo_m = (unsigned char)m;
        if (!(hi_m | lo_m)) continue;
        for (p = 0; p < GFX_DEPTH; ++p) {
            unsigned short d = (unsigned short)(tile_planes[id][p][row] << 8) >> shift;
            unsigned char *dst = (unsigned char *)scene_planes[p] + yy * ROW_BYTES;
            if (byte >= 0 && byte < ROW_BYTES)
                dst[byte] = (unsigned char)((dst[byte] & ~hi_m) | ((d >> 8) & hi_m));
            if (shift && byte + 1 >= 0 && byte + 1 < ROW_BYTES)
                dst[byte + 1] = (unsigned char)((dst[byte + 1] & ~lo_m) | (d & lo_m));
        }
    }
}

/* Save-under buffers: per slot the byte span (up to 5 bytes wide) of the rows its sprite covers. */
#define SAVE_BYTES_MAX (5 * 32 * GFX_DEPTH)
static unsigned char save_data[RETRO_GFX_MAX_SPRITES][SAVE_BYTES_MAX];
static short save_x0[RETRO_GFX_MAX_SPRITES], save_y0[RETRO_GFX_MAX_SPRITES];
static short save_bw[RETRO_GFX_MAX_SPRITES], save_rows[RETRO_GFX_MAX_SPRITES];

static void save_under(int s)
{
    short x0 = sprites[s].x >> 3, x1 = (sprites[s].x + sprites[s].w * 8 - 1) >> 3;
    short y0 = sprites[s].y, y1 = sprites[s].y + sprites[s].h * 8 - 1;
    int p, r, b;
    unsigned char *out = save_data[s];
    if (x0 < 0) x0 = 0;
    if (x1 >= ROW_BYTES) x1 = ROW_BYTES - 1;
    if (y0 < 0) y0 = 0;
    if (y1 >= RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT - 1;
    save_bw[s] = save_rows[s] = 0;
    if (x1 < x0 || y1 < y0) return;
    save_x0[s] = x0;
    save_y0[s] = y0;
    save_bw[s] = x1 - x0 + 1;
    save_rows[s] = y1 - y0 + 1;
    dirty_rect(x0 * 8, y0, x1 * 8 + 7, y1);
    for (p = 0; p < GFX_DEPTH; ++p)
        for (r = 0; r < save_rows[s]; ++r) {
            unsigned char *src = (unsigned char *)scene_planes[p] + (y0 + r) * ROW_BYTES + x0;
            for (b = 0; b < save_bw[s]; ++b) *out++ = src[b];
        }
}

static void restore_under(int s)
{
    int p, r, b;
    unsigned char *in = save_data[s];
    for (p = 0; p < GFX_DEPTH; ++p)
        for (r = 0; r < save_rows[s]; ++r) {
            unsigned char *dst = (unsigned char *)scene_planes[p] + (save_y0[s] + r) * ROW_BYTES + save_x0[s];
            for (b = 0; b < save_bw[s]; ++b) dst[b] = *in++;
        }
}

static void flush_cells(short left, short top, short right, short bottom)
{
    BltBitMap(&scene_map, left * 8, top * 8, screen->RastPort.BitMap,
              OFFSET_X + left * 8, OFFSET_Y + top * 8,
              (right - left) * 8, (bottom - top) * 8, 0xC0, 0xFF, 0);
}

void retro_gfx_present(void)
{
    int s, tx, ty;
#ifdef RETRO_FPS
    fps_draw(fps_ticks(), 50);
#endif
    WaitBlit();
    for (s = 0; s < RETRO_GFX_MAX_SPRITES; ++s) {
        save_bw[s] = save_rows[s] = 0;
        if (sprites[s].id == 255) continue;
        if (sprites[s].w > 4 || sprites[s].h > 4) continue;   /* the save buffer holds up to 4 x 4 tiles */
        save_under(s);
        for (ty = 0; ty < sprites[s].h; ++ty)
            for (tx = 0; tx < sprites[s].w; ++tx)
                draw_tile_masked(sprites[s].x + tx * 8, sprites[s].y + ty * 8,
                                 (unsigned char)(sprites[s].id + ty * sprites[s].w + tx));
    }
    WaitTOF();
    dirty_flush(flush_cells);
    WaitBlit();
    for (s = RETRO_GFX_MAX_SPRITES - 1; s >= 0; --s)
        if (save_rows[s]) {
            restore_under(s);
            dirty_rect(save_x0[s] * 8, save_y0[s], (save_x0[s] + save_bw[s]) * 8 - 1,
                       save_y0[s] + save_rows[s] - 1);
        }
}

static void play_note(unsigned short period, unsigned short cycles)
{
    struct MsgPort port = {0};
    struct IOAudio audio = {0};
    BYTE signal;
    UBYTE channels[] = {1, 2, 4, 8};
    BYTE *wave;
    unsigned short i;

    wave = AllocMem(16, MEMF_CHIP);
    if (!wave) return;
    signal = AllocSignal(-1);
    if (signal >= 0) {
        for (i = 0; i < 16; ++i) wave[i] = i < 8 ? 64 : -64;
        port.mp_Node.ln_Type = NT_MSGPORT;
        port.mp_SigBit = signal;
        port.mp_SigTask = FindTask(0);
        port.mp_MsgList.lh_Head = (struct Node *)&port.mp_MsgList.lh_Tail;
        port.mp_MsgList.lh_TailPred = (struct Node *)&port.mp_MsgList.lh_Head;
        audio.ioa_Request.io_Message.mn_ReplyPort = &port;
        audio.ioa_Request.io_Message.mn_Length = sizeof audio;
        audio.ioa_Request.io_Command = ADCMD_ALLOCATE;
        audio.ioa_Request.io_Flags = ADIOF_NOWAIT;
        audio.ioa_Data = channels;
        audio.ioa_Length = sizeof channels;
        if (OpenDevice((CONST_STRPTR)"audio.device", 0, (struct IORequest *)&audio, 0) == 0) {
            audio.ioa_Request.io_Command = CMD_WRITE;
            audio.ioa_Request.io_Flags = ADIOF_PERVOL;
            audio.ioa_Data = (UBYTE *)wave;
            audio.ioa_Length = 16;
            audio.ioa_Period = period;
            audio.ioa_Volume = 32;
            audio.ioa_Cycles = cycles;
            DoIO((struct IORequest *)&audio);
            CloseDevice((struct IORequest *)&audio);
        }
        FreeSignal(signal);
    }
    FreeMem(wave, 16);
}

void retro_gfx_beep(void)
{
    play_note(428, 35);
}

/* Background tones (retro_sound.h): each voice keeps one audio.device channel and loops a tiny waveform in chip RAM
 * (8 bytes of square wave, 32 bytes of noise) until the next note stops it; the sound plays by DMA, so the program is
 * not held up. amiga_period holds the Paula period of the notes C..B of octave 7 in MIDI numbering (MIDI 84..95) for the
 * 8 byte wave; lower octaves double it. A voice that cannot be opened (no free channel) stays silent. */
typedef struct AmigaVoice
{
    struct MsgPort port;
    struct IOAudio audio;
    BYTE signal;
    unsigned char state;   /* 0 = not tried, 1 = open, 2 = failed */
    unsigned char busy;
} AmigaVoice;

#if defined(RETRO_SOUND_MULTI) && RETRO_GFX_VOICES >= 3
#define AMIGA_VOICES RETRO_GFX_VOICES
#else
#define AMIGA_VOICES 2
#endif
static AmigaVoice amiga_voice[AMIGA_VOICES];
static BYTE *amiga_wave;
static const unsigned short amiga_period[12] = { 424, 400, 377, 356, 336, 317, 300, 283, 267, 252, 238, 224 };

static void amiga_voice_open(AmigaVoice *v)
{
    static UBYTE channels[] = {1, 2, 4, 8};
    unsigned char i;
    v->state = 2;
    if (!amiga_wave) {
        unsigned short seed = 4321;
        amiga_wave = AllocMem(40, MEMF_CHIP);
        if (!amiga_wave) return;
        for (i = 0; i < 8; ++i) amiga_wave[i] = i < 4 ? 64 : -64;
        for (i = 0; i < 32; ++i) {
            seed = (unsigned short)(seed * 25173u + 13849u);
            amiga_wave[8 + i] = (BYTE)((seed >> 8) & 127) - 64;
        }
    }
    v->signal = AllocSignal(-1);
    if (v->signal < 0) return;
    v->port.mp_Node.ln_Type = NT_MSGPORT;
    v->port.mp_SigBit = v->signal;
    v->port.mp_SigTask = FindTask(0);
    v->port.mp_MsgList.lh_Head = (struct Node *)&v->port.mp_MsgList.lh_Tail;
    v->port.mp_MsgList.lh_TailPred = (struct Node *)&v->port.mp_MsgList.lh_Head;
    v->audio.ioa_Request.io_Message.mn_ReplyPort = &v->port;
    v->audio.ioa_Request.io_Message.mn_Length = sizeof v->audio;
    v->audio.ioa_Request.io_Command = ADCMD_ALLOCATE;
    v->audio.ioa_Request.io_Flags = ADIOF_NOWAIT;
    v->audio.ioa_Data = channels;
    v->audio.ioa_Length = sizeof channels;
    if (OpenDevice((CONST_STRPTR)"audio.device", 0, (struct IORequest *)&v->audio, 0) == 0) v->state = 1;
}

static void amiga_voice_stop(AmigaVoice *v)
{
    if (!v->busy) return;
    AbortIO((struct IORequest *)&v->audio);
    WaitIO((struct IORequest *)&v->audio);
    v->busy = 0;
}

static void amiga_sound_close(void)
{
    unsigned char i;
    for (i = 0; i < AMIGA_VOICES; ++i) {
        amiga_voice_stop(&amiga_voice[i]);
        if (amiga_voice[i].state == 1) CloseDevice((struct IORequest *)&amiga_voice[i].audio);
        if (amiga_voice[i].state && amiga_voice[i].signal >= 0) FreeSignal(amiga_voice[i].signal);
        amiga_voice[i].state = 0;
    }
    if (amiga_wave) { FreeMem(amiga_wave, 40); amiga_wave = 0; }
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
#if AMIGA_VOICES > 2
    unsigned char fx = voice & RETRO_GFX_VOICE_FX;
    AmigaVoice *v;
#else
    AmigaVoice *v = &amiga_voice[voice ? 1 : 0];
#endif
    unsigned long period;
    unsigned char octave;
#if AMIGA_VOICES > 2
    voice &= 0x7F;
    v = &amiga_voice[voice < AMIGA_VOICES ? voice : AMIGA_VOICES - 1];
#endif
    if (!v->state) amiga_voice_open(v);
    if (v->state != 1) return;
    amiga_voice_stop(v);
    if (!note) return;
    octave = (unsigned char)(note / 12);
    period = amiga_period[note % 12];
    period = octave <= 7 ? period << (7 - octave) : period >> (octave - 7);
    if (period < 124) period = 124;
    if (period > 65535UL) period = 65535UL;
    v->audio.ioa_Request.io_Command = CMD_WRITE;
    v->audio.ioa_Request.io_Flags = ADIOF_PERVOL;
    v->audio.ioa_Data = (UBYTE *)(noise ? amiga_wave + 8 : amiga_wave);
    v->audio.ioa_Length = noise ? 32 : 8;
    v->audio.ioa_Period = (UWORD)period;
#if AMIGA_VOICES > 2
    /* Volumes (of 64): lead 30, the other tune channels 24 and 20, effects 40, so the sum of the three tune channels and an effect stays inside Paula's range. */
    v->audio.ioa_Volume = fx ? 40 : voice == 0 ? 30 : voice == 1 ? 24 : 20;
#else
    v->audio.ioa_Volume = voice ? 40 : 28;
#endif
    v->audio.ioa_Cycles = 0;
    SendIO((struct IORequest *)&v->audio);
    v->busy = 1;
}

#ifdef RETRO_HCM
#ifdef RETRO_HCM
/* Loads the 32 colours of a picture (2 bytes per pen: red, then green and blue nybbles). The interface pens stay the same. */
void retro_gfx_amiga_palette(const unsigned char *rgb4)
{
    unsigned char i;
    for (i = 0; i < 32; ++i) SetRGB4(&screen->ViewPort, i, rgb4[i * 2], rgb4[i * 2 + 1] >> 4, rgb4[i * 2 + 1] & 15);
}
#endif
#endif

/* Raw key code (US layout) to ASCII for the keys games use. */
static int raw_to_char(UWORD code)
{
    static const char letters[] = {
        /* 0x10 .. 0x19 */ 'q', 'w', 'e', 'r', 't', 'y', 'u', 'i', 'o', 'p', 0, 0, 0, 0,
        /* 0x20 .. 0x28 */ 'a', 's', 'd', 'f', 'g', 'h', 'j', 'k', 'l'
    };
    if (code >= 0x01 && code <= 0x09) return '1' + (code - 1);
    if (code == 0x0A) return '0';
    if (code >= 0x10 && code <= 0x19) return letters[code - 0x10];
    if (code >= 0x20 && code <= 0x28) return letters[14 + code - 0x20];
    if (code == 0x31) return 'z';
    if (code == 0x32) return 'x';
    if (code == 0x33) return 'c';
    if (code == 0x34) return 'v';
    if (code == 0x35) return 'b';
    if (code == 0x36) return 'n';
    if (code == 0x37) return 'm';
    if (code == 0x40) return ' ';
    if (code == 0x44 || code == 0x43) return '\r';
    if (code == 0x4C) return 'w';   /* cursor up */
    if (code == 0x4D) return 's';   /* cursor down */
    if (code == 0x4E) return 'd';   /* cursor right */
    if (code == 0x4F) return 'a';   /* cursor left */
    return 0;
}

/* Joystick in port 2 (JOY1DAT, CIAA PRA bit 7 = fire) and the left mouse button of port 1 (CIAA PRA bit 6). */
static int poll_joystick(void)
{
    volatile unsigned short *joy1dat = (volatile unsigned short *)0xDFF00C;
    volatile unsigned char *ciaa_pra = (volatile unsigned char *)0xBFE001;
    unsigned short j = *joy1dat;
    unsigned char now = 0, newly;
    if (j & 0x0002) now |= 1;                       /* right */
    if (j & 0x0200) now |= 2;                       /* left */
    if (((j >> 1) ^ j) & 0x0001) now |= 4;          /* down: bit 1 xor bit 0 */
    if (((j >> 1) ^ j) & 0x0100) now |= 8;          /* up: bit 9 xor bit 8 */
    if (!(*ciaa_pra & 0x80)) now |= 16;             /* fire */
    if (!(*ciaa_pra & 0x40)) now |= 32;             /* mouse button */
    newly = now & ~joy_state;
    joy_state = now;
    if (newly & 1) return 'd';
    if (newly & 2) return 'a';
    if (newly & 4) return 's';
    if (newly & 8) return 'w';
    if (newly & 16) return ' ';
    if (newly & 32) return 'e';
    return 0;
}

#ifdef RETRO_MARS_POINTER
unsigned char retro_mars_pointer(short *x, short *y)
{
    volatile unsigned char *pra = (volatile unsigned char *)0xBFE001;
    volatile unsigned short *potgor = (volatile unsigned short *)0xDFF016;
    if (!window) return 0;
    *x = window->MouseX - OFFSET_X; *y = window->MouseY - OFFSET_Y;
    return (unsigned char)((!(*pra & 0x40) ? 1 : 0) | (!(*potgor & 0x0400) ? 2 : 0));
}
#endif

static int poll_key(int physical)
{
    struct IntuiMessage *message;
    ULONG event;
    UWORD code;
    int key;
    if (!window) return 0;
    while ((message = (struct IntuiMessage *)GetMsg(window->UserPort)) != 0) {
        event = message->Class;
        code = message->Code;
        ReplyMsg((struct Message *)message);
        if (event == IDCMP_RAWKEY && !(code & 0x80)) {
            if (physical) {
                if (code == 0x45) return 27;
                if (code >= 0x50 && code <= 0x59) return 276 + code - 0x50;
                if (code == 0x4C) return 272;
                if (code == 0x4D) return 273;
                if (code == 0x4F) return 274;
                if (code == 0x4E) return 275;
            }
            if (code == 0x45) return RETRO_QUIT;   /* Esc */
            key = raw_to_char(code);
            if (key) return key;
        }
    }
    return physical ? 0 : poll_joystick();
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }
