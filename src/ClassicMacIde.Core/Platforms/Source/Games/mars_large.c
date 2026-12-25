/* Mars Conquest, enhanced C64 Ultimate edition: a multicolour bitmap with 16 x 16 pixel map tiles.
 *
 * The art comes from assets/sprites/mars_large.cmsprites (mars_large_art.inc): 40 bytes per tile, the four 8 x 8 cells as
 * bitmap, screen and colour bytes. The cartridge loader copies the tiles into the REU (bank 3) before the program starts,
 * and drawing a tile is six DMA copies into the bitmap, the screen and colour RAM, so a full repaint is quick even without
 * turbo. The REU and the cartridge image are required.
 *
 * Memory: VIC bank 3, screen $CC00, sprites $C800, bitmap $E000 (RAM under the KERNAL ROM: it is only written). The
 * program, its data and the C stack end below $C800 (the build moves __HIMEM__ there). */
#include <conio.h>
#include <mouse.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "mars_edition.h"
#include "u64_reu.h"

#define REG(a) (*(volatile unsigned char *)(a))
#define SCREEN ((unsigned char *)0xCC00)
#define CURSOR ((unsigned char *)0xC800)
#define BITMAP ((unsigned char *)0xE000)
#define COLOR ((unsigned char *)0xD800)
#define LIMIT 0xC800u
#define CURSOR_PTR 32
#define TILE_REU 0x030010UL       /* after the 16 byte "MLT1" header */
#define TILE_BYTES 40

extern unsigned char _BSS_RUN__, _BSS_SIZE__;
static unsigned int rows[25];
static void mouse_noop(void) {}
static void __fastcall__ mouse_noop_move(int v) { (void)v; }
static const struct mouse_callbacks mouse_none = {mouse_noop, mouse_noop, mouse_noop, mouse_noop, mouse_noop_move, mouse_noop_move};
static const struct mouse_box mouse_box = {0, 0, 255, 191};
static const unsigned char mouse_arrow[12] = {0x80, 0xC0, 0xE0, 0xF0, 0xF8, 0xFC, 0xFE, 0xF0, 0xD8, 0x98, 0x0C, 0x0C};
static unsigned char mouse_on;
static unsigned char bank, ctrl1, ctrl2, addr, colors[4];

static unsigned char mono_ink(unsigned char color)
{
    static const unsigned char palette[16] = {0,1,2,3,4,5,6,7,2,2,2,6,1,5,3,1};
    return palette[color & 15];
}

int retro_gfx_open(const char *title)
{
    unsigned char i;
    static unsigned char magic[4];
    (void)title;
    if ((unsigned int)&_BSS_RUN__ + (unsigned int)&_BSS_SIZE__ >= LIMIT) return -1;
    if (!reu_present()) {
        clrscr();
        cputs("this edition needs a ram expansion\r\n(reu). enable a 16 mb reu in the\r\nultimate menu and start again.\r\n\r\npress a key.");
        cgetc();
        return -1;
    }
    reu_fetch(magic, TILE_REU - 16, 4);
    if (magic[0] != 0x4D || magic[1] != 0x4C || magic[2] != 0x54 || magic[3] != 0x31) {   /* "MLT1": numbers, cc65 would translate letters */
        clrscr();
        cputs("start the cartridge image (.crt):\r\nit brings the large tiles.\r\n\r\npress a key.");
        cgetc();
        return -1;
    }
    bank = REG(0xDD00); ctrl1 = REG(0xD011); ctrl2 = REG(0xD016); addr = REG(0xD018);
    for (i = 0; i < 4; ++i) colors[i] = REG(0xD020u + i);
    for (i = 0; i < 25; ++i) rows[i] = (unsigned int)i * 40;
    REG(0xD011) = 0x0B; /* blank while the screen is set up */
    memset(BITMAP, 0, 8000);
    memset(SCREEN, 0, 1000);
    memset(COLOR, 0, 1000);
    memset(CURSOR, 0, 128);
    /* The selection frame is a 16 x 16 pixel corner outline. */
    for (i = 0; i < 16; ++i) {
        if (i == 0 || i == 15) { CURSOR[i * 3] = 0xF0; CURSOR[i * 3 + 1] = 0x0F; }
        else if (i < 4 || i > 11) { CURSOR[i * 3] = 0x80; CURSOR[i * 3 + 1] = 0x01; }
    }
    for (i = 0; i < 12; ++i) CURSOR[64 + i * 3] = mouse_arrow[i];
    REG(0xDD00) = bank & 252;          /* VIC bank 3: $C000-$FFFF */
    REG(0xD018) = 0x38;                /* screen $CC00, bitmap $E000 */
    REG(0xD016) = 0xD8;                /* multicolour, 40 columns */
    REG(0xD015) = REG(0xD01C) = REG(0xD017) = REG(0xD01D) = 0;
    REG(0xD020) = 0; REG(0xD021) = 0;
    SCREEN[1016] = CURSOR_PTR;
    SCREEN[1017] = CURSOR_PTR + 1;
    REG(0xD027) = 1;
    REG(0xD028) = 1;
    REG(0xD011) = 0x3B;                /* bitmap on */
    mouse_on = mouse_install(&mouse_none, mouse_static_stddrv) == MOUSE_ERR_OK;
    if (mouse_on) {
        mouse_setbox(&mouse_box);
        mouse_move(128, 96);
    }
    return 0;
}

void retro_gfx_close(void)
{
    unsigned char i;
    if (mouse_on) { mouse_uninstall(); mouse_on = 0; }
    REG(0xD015) = REG(0xD404) = REG(0xD40B) = REG(0xD418) = 0;
    REG(0xDD00) = bank; REG(0xD018) = addr; REG(0xD011) = ctrl1; REG(0xD016) = ctrl2;
    for (i = 0; i < 4; ++i) REG(0xD020u + i) = colors[i];
    clrscr();
}

void retro_gfx_clear(unsigned char color)
{
    memset(BITMAP, color ? 0xFF : 0, 8000);
    memset(SCREEN, 0, 1000);
    memset(COLOR, color ? mono_ink(color) : 0, 1000);
}

/* A 16 x 16 tile with its upper left corner at a character cell of the 32 x 24 canvas. */
void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    unsigned int at = rows[row] + col + 4;
    unsigned long from = TILE_REU + (unsigned long)id * TILE_BYTES;
    reu_fetch(BITMAP + (at << 3), from, 16);
    reu_fetch(BITMAP + ((at + 40) << 3), from + 16, 16);
    reu_fetch(SCREEN + at, from + 32, 2);
    reu_fetch(SCREEN + at + 40, from + 34, 2);
    reu_fetch(COLOR + at, from + 36, 2);
    reu_fetch(COLOR + at + 40, from + 38, 2);
}

/* An original 3 x 5 pixel font for the 64 screen codes, as multicolour bitmap rows (pixel pairs 01). */
static const unsigned char narrow_font[64 * 8] = {
    0x00, 0x54, 0x44, 0x44, 0x40, 0x54, 0x00, 0x00,
    0x00, 0x10, 0x44, 0x54, 0x44, 0x44, 0x00, 0x00,
    0x00, 0x50, 0x44, 0x50, 0x44, 0x50, 0x00, 0x00,
    0x00, 0x14, 0x40, 0x40, 0x40, 0x14, 0x00, 0x00,
    0x00, 0x50, 0x44, 0x44, 0x44, 0x50, 0x00, 0x00,
    0x00, 0x54, 0x40, 0x50, 0x40, 0x54, 0x00, 0x00,
    0x00, 0x54, 0x40, 0x50, 0x40, 0x40, 0x00, 0x00,
    0x00, 0x14, 0x40, 0x44, 0x44, 0x14, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x54, 0x44, 0x44, 0x00, 0x00,
    0x00, 0x54, 0x10, 0x10, 0x10, 0x54, 0x00, 0x00,
    0x00, 0x04, 0x04, 0x04, 0x44, 0x10, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x50, 0x44, 0x44, 0x00, 0x00,
    0x00, 0x40, 0x40, 0x40, 0x40, 0x54, 0x00, 0x00,
    0x00, 0x44, 0x54, 0x54, 0x44, 0x44, 0x00, 0x00,
    0x00, 0x50, 0x44, 0x44, 0x44, 0x44, 0x00, 0x00,
    0x00, 0x10, 0x44, 0x44, 0x44, 0x10, 0x00, 0x00,
    0x00, 0x50, 0x44, 0x50, 0x40, 0x40, 0x00, 0x00,
    0x00, 0x10, 0x44, 0x44, 0x54, 0x14, 0x00, 0x00,
    0x00, 0x50, 0x44, 0x50, 0x44, 0x44, 0x00, 0x00,
    0x00, 0x14, 0x40, 0x10, 0x04, 0x50, 0x00, 0x00,
    0x00, 0x54, 0x10, 0x10, 0x10, 0x10, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x44, 0x44, 0x54, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x44, 0x44, 0x10, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x54, 0x54, 0x44, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x10, 0x44, 0x44, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x10, 0x10, 0x10, 0x00, 0x00,
    0x00, 0x54, 0x04, 0x10, 0x40, 0x54, 0x00, 0x00,
    0x00, 0x50, 0x40, 0x40, 0x40, 0x50, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x14, 0x04, 0x04, 0x04, 0x14, 0x00, 0x00,
    0x00, 0x10, 0x44, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x54, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x10, 0x10, 0x10, 0x00, 0x10, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x44, 0x54, 0x44, 0x54, 0x44, 0x00, 0x00,
    0x00, 0x14, 0x50, 0x10, 0x14, 0x50, 0x00, 0x00,
    0x00, 0x44, 0x04, 0x10, 0x40, 0x44, 0x00, 0x00,
    0x00, 0x10, 0x44, 0x10, 0x44, 0x14, 0x00, 0x00,
    0x00, 0x10, 0x10, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x04, 0x10, 0x10, 0x10, 0x04, 0x00, 0x00,
    0x00, 0x40, 0x10, 0x10, 0x10, 0x40, 0x00, 0x00,
    0x00, 0x00, 0x44, 0x10, 0x44, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x10, 0x54, 0x10, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x10, 0x40, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x54, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x10, 0x00, 0x00,
    0x00, 0x04, 0x04, 0x10, 0x40, 0x40, 0x00, 0x00,
    0x00, 0x54, 0x44, 0x44, 0x44, 0x54, 0x00, 0x00,
    0x00, 0x10, 0x50, 0x10, 0x10, 0x54, 0x00, 0x00,
    0x00, 0x50, 0x04, 0x10, 0x40, 0x54, 0x00, 0x00,
    0x00, 0x50, 0x04, 0x10, 0x04, 0x50, 0x00, 0x00,
    0x00, 0x44, 0x44, 0x54, 0x04, 0x04, 0x00, 0x00,
    0x00, 0x54, 0x40, 0x50, 0x04, 0x50, 0x00, 0x00,
    0x00, 0x14, 0x40, 0x54, 0x44, 0x54, 0x00, 0x00,
    0x00, 0x54, 0x04, 0x10, 0x10, 0x10, 0x00, 0x00,
    0x00, 0x54, 0x44, 0x54, 0x44, 0x54, 0x00, 0x00,
    0x00, 0x54, 0x44, 0x54, 0x04, 0x50, 0x00, 0x00,
    0x00, 0x00, 0x10, 0x00, 0x10, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x10, 0x00, 0x10, 0x40, 0x00, 0x00,
    0x00, 0x04, 0x10, 0x40, 0x10, 0x04, 0x00, 0x00,
    0x00, 0x00, 0x54, 0x00, 0x54, 0x00, 0x00, 0x00,
    0x00, 0x40, 0x10, 0x04, 0x10, 0x40, 0x00, 0x00,
    0x00, 0x50, 0x04, 0x10, 0x00, 0x10, 0x00, 0x00,
};

/* Text in multicolour, one character a cell. */
void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned int at = rows[row] + col + 4;
    color = mono_ink(color);
    while (*text && col++ < 32) {
        memcpy(BITMAP + (at << 3), narrow_font + (unsigned int)((unsigned char)*text++ & 63) * 8, 8);
        SCREEN[at] = color << 4;
        COLOR[at++] = 0;
    }
}

/* Reads a bitmap byte: the RAM under the KERNAL ROM, which is switched out for the moment. */
static unsigned char bitmap_read(const unsigned char *at)
{
    unsigned char old, value;
    __asm__("sei");
    old = REG(1);
    REG(1) = old & 0xFD;
    value = *at;
    REG(1) = old;
    __asm__("cli");
    return value;
}

/* Small rectangles (the radar and the survey map) are drawn pixel by pixel in three colours: brown terrain, light green
 * own forces, red enemy. Larger ones fill whole cells. */
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    unsigned char gx, gy, pattern, mask, px, py;
    unsigned char *dst;
    unsigned int at;
    if (w <= 4 && h <= 4) {
        pattern = color == 3 ? 0xFF : color == 7 || color == 1 ? 0xAA : color == 0 ? 0 : 0x55;
        for (py = (unsigned char)y; py < (unsigned char)y + h && py < 192; ++py)
            for (px = (unsigned char)x; px < (unsigned char)x + w; ++px) {
                at = rows[py >> 3] + (px >> 3) + 4;
                dst = BITMAP + (at << 3) + (py & 7);
                mask = 0xC0 >> (px & 6);
                *dst = (bitmap_read(dst) & ~mask) | (pattern & mask);
                SCREEN[at] = 0x9D;          /* 01 brown, 10 light green */
                COLOR[at] = 2;              /* 11 red */
            }
        return;
    }
    pattern = color ? 0xFF : 0;
    for (gy = (unsigned char)y >> 3; gy < 24 && gy <= (y + h - 1) / 8; ++gy)
        for (gx = (unsigned char)x >> 3; gx < 32 && gx <= (x + w - 1) / 8; ++gx) {
            at = rows[gy] + gx + 4;
            memset(BITMAP + (at << 3), pattern, 8);
            SCREEN[at] = 0;
            COLOR[at] = color ? mono_ink(color) : 0;
        }
}
void retro_gfx_line(short x, short y, short end, short bottom, unsigned char color)
{
    retro_gfx_fill(x, y, end - x + 1, bottom - y + 1, color);
}
void retro_gfx_frame(short x, short y, short w, short h, unsigned char color)
{
    retro_gfx_fill(x, y, w, 1, color);
    retro_gfx_fill(x, y + h - 1, w, 1, color);
}
void retro_gfx_sprite(unsigned char slot, short x, short y, unsigned char id)
{
    if (slot != 0) return;
    if (id == 255) { REG(0xD015) &= 254; return; }
    x += 56;
    REG(0xD000) = (unsigned char)x; REG(0xD001) = (unsigned char)(y + 50);
    REG(0xD010) = (REG(0xD010) & 254) | (x > 255);
    REG(0xD015) |= 1;
}
unsigned char retro_mars_pointer(short *x, short *y)
{
    struct mouse_info info;
    unsigned char buttons, result = 0;
    short sx;
    if (!mouse_on) return 0;
    mouse_info(&info);
    buttons = info.buttons;
    sx = info.pos.x + 56;
    REG(0xD002) = (unsigned char)sx; REG(0xD003) = (unsigned char)(info.pos.y + 50);
    REG(0xD010) = (REG(0xD010) & 253) | (sx > 255 ? 2 : 0);
    REG(0xD015) |= 2;
    *x = info.pos.x; *y = info.pos.y;
    if (buttons & MOUSE_BTN_LEFT) result |= 1;
    if (buttons & MOUSE_BTN_RIGHT) result |= 2;
    return result;
}
void retro_gfx_present(void)
{
    while (REG(0xD011) & 128) {}
    while (!(REG(0xD011) & 128)) {}
}
int retro_gfx_input_key(void)
{
    unsigned char key;
    if (!kbhit()) return 0;
    key = cgetc();
    switch (key) {
    case 0x91: return 272;
    case 0x11: return 273;
    case 0x9d: return 274;
    case 0x1d: return 275;
    case 3: return RETRO_QUIT;
    default: return key;
    }
}
void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    static const unsigned int notes[] = {17820u,18880u,20003u,21192u,22452u,23787u,25202u,26700u,28288u,29970u,31752u,33640u};
    volatile unsigned char *sid = (volatile unsigned char *)(voice ? 0xD407u : 0xD400u);
    unsigned char octave = note / 12;
    unsigned int frequency;
    sid[4] = 0;
    if (!note) return;
    frequency = notes[note % 12] >> (octave >= 7 ? 0 : 7 - octave);
    sid[0] = (unsigned char)frequency; sid[1] = frequency >> 8;
    sid[2] = 0; sid[3] = 8; sid[5] = 4; sid[6] = voice ? 0x83 : 0x96;
    REG(0xD418) = 12;
    sid[4] = noise ? 0x81 : voice ? 0x41 : 0x21;
}
