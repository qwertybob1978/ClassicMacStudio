/* VIC-II multicolour characters for the terrain, hi-res characters for the HUD,
 * and a hardware cursor. Each map repaint needs one screen and one colour byte. */
#include <conio.h>
#include <mouse.h>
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
#define CURSOR ((unsigned char *)0xC340)
#define LIMIT ((unsigned int)CURSOR)
#define VIC_ADDR 0x12
#define VIC_BANK 0
#define CURSOR_PTR 13
#elif defined(__C128__)
/* The cc65 C128 stack grows down from $C000 and this program uses well under 1 KB of it, so the screen sits at
 * $B800, above the character set, with the two sprites just below it: the program may grow up to the sprites. */
#define SCREEN ((unsigned char *)0xB800)
#define CHARS ((unsigned char *)0xB000)
#define CURSOR ((unsigned char *)0xAF80)
#define LIMIT ((unsigned int)CURSOR)
#define VIC_ADDR 0xEC
#define VIC_BANK 1
#define CURSOR_PTR 190
#else
#define CHARS ((unsigned char *)0xA000)
/* The sprites and the screen sit above the character set, in the RAM under the BASIC ROM, so the program may grow
 * up to the character set. */
#define CURSOR ((unsigned char *)0xA800)
#define SCREEN ((unsigned char *)0xAC00)
#define LIMIT ((unsigned int)CHARS)
#define VIC_ADDR 0xB8
#define VIC_BANK 1
#define CURSOR_PTR 160
#endif
#define COLOR ((unsigned char *)0xD800)
#define TILE_BASE 128

extern unsigned char _BSS_RUN__, _BSS_SIZE__;
static unsigned int rows[25];
static void mouse_noop(void) {}
static void __fastcall__ mouse_noop_move(int v) { (void)v; }
static const struct mouse_callbacks mouse_none = {mouse_noop, mouse_noop, mouse_noop, mouse_noop, mouse_noop_move, mouse_noop_move};
static const struct mouse_box mouse_box = {0, 0, 255, 191};
static const unsigned char mouse_arrow[12] = {0x80, 0xC0, 0xE0, 0xF0, 0xF8, 0xFC, 0xFE, 0xF0, 0xD8, 0x98, 0x0C, 0x0C};
static unsigned char mouse_on;
static unsigned char bank, ctrl1, ctrl2, addr, colors[4];
#ifdef __C128__
/* The kernal IRQ keeps running (it scans the keyboard) but copies its shadow of the VIC memory register ($0A2C, "VM1")
   to $D018 on every frame, so the battle puts its own screen and character set pointers in the shadow. */
#define KERNAL_VM1 (*(volatile unsigned char *)0x0A2C)
static unsigned char saved_vm1;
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
    if ((unsigned int)&_BSS_RUN__ + (unsigned int)&_BSS_SIZE__ >= LIMIT) return -1;
#ifdef __C128__
    /* The kernal IRQ (which also scans the keyboard) restores the VIC text pointers from its shadow register. */
    saved_vm1 = KERNAL_VM1;
    KERNAL_VM1 = VIC_ADDR;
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
    /* A 1351 mouse in port 1 drives a second hardware sprite (an arrow) over the battlefield. */
    memset(CURSOR + 64, 0, 64);
    for (i = 0; i < 12; ++i) CURSOR[64 + i * 3] = mouse_arrow[i];
    SCREEN[1017] = CURSOR_PTR + 1;
    REG(0xD028) = 1;
    mouse_on = mouse_install(&mouse_none, mouse_static_stddrv) == MOUSE_ERR_OK;
    if (mouse_on) {
        mouse_setbox(&mouse_box);
        mouse_move(128, 96);
    }
    REG(0xD027) = 1;
    retro_gfx_clear(0);
    return 0;
}
void retro_gfx_close(void)
{
    unsigned char i;
    if (mouse_on) { mouse_uninstall(); mouse_on = 0; }
    REG(0xD015) = REG(0xD404) = REG(0xD40B) = REG(0xD418) = 0;
    REG(0xDD00) = bank; REG(0xD018) = addr; REG(0xD011) = ctrl1; REG(0xD016) = ctrl2;
    for (i = 0; i < 4; ++i) REG(0xD020u + i) = colors[i];
#ifdef __C128__
    KERNAL_VM1 = saved_vm1;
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
#ifdef __C128__
void retro_mars_vic_lock(void)
{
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
