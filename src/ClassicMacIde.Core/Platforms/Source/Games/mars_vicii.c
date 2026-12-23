/* VIC-II multicolour characters for the terrain, hi-res characters for the HUD,
 * and a hardware cursor. Each map repaint needs one screen and one colour byte. */
#include <conio.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"
#include "mars_edition.h"
#include "mars_art_count.h"
#include "mars_vic_art.h"
#include "retro_hgr_font.h"

#define REG(a) (*(volatile unsigned char *)(a))
#if defined(MARS_EDITION_ULTIMATE)
#define SCREEN ((unsigned char *)0xC400)
#define CHARS ((unsigned char *)0xC800)
#define CURSOR ((unsigned char *)0xC000)
#define VIC_ADDR 0x12
#define VIC_BANK 0
#define CURSOR_PTR 0
#elif defined(__C128__)
/* The cc65 C128 stack occupies $B800-$BFFF, so the screen, sprite and character set stay below it. */
#define SCREEN ((unsigned char *)0xAC00)
#define CHARS ((unsigned char *)0xB000)
#define CURSOR ((unsigned char *)0xA800)
#define VIC_ADDR 0xBC
#define VIC_BANK 1
#define CURSOR_PTR 160
#else
#define SCREEN ((unsigned char *)0x8C00)
#define CHARS ((unsigned char *)0xA000)
#define CURSOR ((unsigned char *)0x8800)
#define VIC_ADDR 0x38
#define VIC_BANK 1
#define CURSOR_PTR 32
#endif
#define COLOR ((unsigned char *)0xD800)
#define TILE_BASE 128

extern unsigned char _BSS_RUN__, _BSS_SIZE__;
static unsigned int rows[25];
static unsigned char bank, ctrl1, ctrl2, addr, colors[4];
#ifdef __C128__
/* The kernal IRQ rewrites the VIC text registers (screen editor, cursor, keyboard scan). The battle replaces it with a
   handler that only acknowledges the CIA and VIC and returns through the kernal's own exit; the game scans the keys itself. */
static unsigned int saved_irq;
static void mars_irq(void)
{
    __asm__("lda $dc0d");
    __asm__("lda $d019");
    __asm__("sta $d019");
    __asm__("jmp $ff33");
}
#endif
static unsigned char mono_ink(unsigned char color)
{
    static const unsigned char palette[16] = {0,1,2,3,4,5,6,7,2,2,2,6,1,5,3,1};
    return palette[color & 15];
}

int retro_gfx_open(const char *title)
{
    unsigned char i, row, code, pixels, reverse;
    (void)title;
    if ((unsigned int)&_BSS_RUN__ + (unsigned int)&_BSS_SIZE__ >= (unsigned int)CURSOR) return -1;
#ifdef __C128__
    /* The native screen editor restores its VIC text registers in the IRQ.
       During the battle the game owns the display and scans the keyboard itself. */
    __asm__("sei");
    saved_irq = *(volatile unsigned int *)0x0314;
    *(volatile unsigned int *)0x0314 = (unsigned int)&mars_irq;
#endif
    bank = REG(0xDD00); ctrl1 = REG(0xD011); ctrl2 = REG(0xD016); addr = REG(0xD018);
    for (i = 0; i < 4; ++i) colors[i] = REG(0xD020u + i);
    for (i = 0; i < 25; ++i) rows[i] = (unsigned int)i * 40;
    for (code = 0; code < 64; ++code)
        for (row = 0; row < 8; ++row) {
            pixels = font[(unsigned int)(code ^ 32) * 8 + row];
            reverse = 0;
            for (i = 0; i < 8; ++i) { reverse = (reverse << 1) | (pixels & 1); pixels >>= 1; }
            CHARS[(unsigned int)code * 8 + row] = reverse;
        }
    memset(CURSOR, 0, 64);
    CURSOR[0] = CURSOR[21] = 255;
    for (i = 1; i < 7; ++i) CURSOR[i * 3] = 129;
    memset(CHARS + 512, 0, 512);
    memcpy(CHARS + 1024, mars_vic_glyphs, sizeof(mars_vic_glyphs));
    memset(CHARS + 127 * 8, 255, 8);
    REG(0xDD00) = (bank & 252) | VIC_BANK;
    REG(0xD018) = VIC_ADDR;
    REG(0xD011) = 0x1B;
    REG(0xD016) = 0x18;
    REG(0xD015) = REG(0xD01C) = REG(0xD017) = REG(0xD01D) = 0;
    REG(0xD020) = 0; REG(0xD021) = 0;
    REG(0xD022) = 9; REG(0xD023) = 8;
    SCREEN[1016] = CURSOR_PTR;
    REG(0xD027) = 1;
    retro_gfx_clear(0);
    return 0;
}
void retro_gfx_close(void)
{
    unsigned char i;
    REG(0xD015) = REG(0xD404) = REG(0xD40B) = REG(0xD418) = 0;
    REG(0xDD00) = bank; REG(0xD018) = addr; REG(0xD011) = ctrl1; REG(0xD016) = ctrl2;
    for (i = 0; i < 4; ++i) REG(0xD020u + i) = colors[i];
#ifdef __C128__
    *(volatile unsigned int *)0x0314 = saved_irq;
    __asm__("cli");
#endif
    clrscr();
}
void retro_gfx_clear(unsigned char color)
{
    memset(SCREEN, color ? 127 : 32, 1000);
    memset(COLOR, mono_ink(color), 1000);
}
void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id)
{
    unsigned int at = rows[row] + col + 4;
    if (id == 0) { SCREEN[at] = 32; COLOR[at] = 0; return; }
    SCREEN[at] = TILE_BASE + id;
    COLOR[at] = mars_vic_colors[id];
}
void retro_gfx_text(unsigned char col, unsigned char row, unsigned char color, const char *text)
{
    unsigned char c;
    unsigned int at = rows[row] + col + 4;
    color = mono_ink(color);
    while (*text && col++ < 32) {
        c = (unsigned char)*text++;
        SCREEN[at] = c & 63;
        COLOR[at++] = color;
    }
}
/* The operations display uses up to 64 programmable character cells for its radar. */
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color)
{
    unsigned char cx, cy, dx, dy, code, bit, end, gx, gy;
    unsigned int at;
    unsigned char *glyph;
    if (x >= 184 && y < 64 && w <= 3 && h <= 3) {
        cx = (unsigned char)x >> 3; cy = (unsigned char)y >> 3;
        at = rows[cy] + cx + 4;
        code = 64 + (cx - 23) + (cy * 8);
        if (code >= 127) return;
        SCREEN[at] = code;
        COLOR[at] = 5;
        glyph = CHARS + (unsigned int)code * 8;
        end = (unsigned char)((x & 7) + w);
        if (end > 8) end = 8;
        bit = 0;
        for (dx = x & 7; dx < end; ++dx) bit |= 128u >> dx;
        for (dy = y & 7; dy < 8 && dy < (y & 7) + h; ++dy)
            glyph[dy] = color ? glyph[dy] | bit : glyph[dy] & ~bit;
        return;
    }
    for (gy = (unsigned char)y >> 3; gy < 24 && gy <= (y + h - 1) / 8; ++gy)
        for (gx = (unsigned char)x >> 3; gx < 32 && gx <= (x + w - 1) / 8; ++gx) {
            at = rows[gy] + gx + 4;
            SCREEN[at] = color ? 127 : 32;
            COLOR[at] = mono_ink(color);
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
    if (id == 255) { REG(0xD015) = 0; return; }
    x += 56;
    REG(0xD000) = (unsigned char)x; REG(0xD001) = (unsigned char)(y + 50);
    REG(0xD010) = x > 255;
    REG(0xD015) = 1;
}
#ifdef __C128__
void retro_mars_vic_lock(void)
{
    __asm__("sei");
    REG(0xDD00) = (bank & 252) | VIC_BANK;
    REG(0xD018) = VIC_ADDR;
    REG(0xD016) = 0x18;
}
#endif
void retro_gfx_present(void)
{
    while (REG(0xD011) & 128) {}
    while (!(REG(0xD011) & 128)) {}
#ifdef __C128__
    retro_mars_vic_lock();
#endif
}
int retro_gfx_input_key(void)
{
    unsigned char key;
#ifdef __C128__
    __asm__("jsr $FF9F");
#endif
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
