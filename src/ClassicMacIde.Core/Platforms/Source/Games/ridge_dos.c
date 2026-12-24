/*
 * main.c (ridge_dos.c) - Ridgefall on MS-DOS, 386 or better: VGA mode 13h (160 x 200 columns doubled to 320),
 * or with -dGFX_HERC the 720 x 348 Hercules page and with -dGFX_CGA2 CGA 640 x 200, both in 1-bit ordered dither.
 * Real mode, large model. The maps are MAP1.DAT .. MAP4.DAT beside the program.
 *
 * Keys: W/S or up/down move, A/D or left/right turn, Q/E step aside, R/F look up and down, space fire, 1 2 3
 * weapons, Tab map, Esc quit.   RIDGE [/M:mission] [/T:seconds]   (/T plays by itself and writes RIDGE.LOG)
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <conio.h>
#include <dos.h>
#include <i86.h>
#define RIDGE_TICK_RATE 18
#include "ridge_data.h"
#include "ridge_engine.h"

#if defined(GFX_HERC)
#define VIEW_W 180
#define VIEW_H 82
#define BLOCK_H 4
#define SCREEN_BYTES 90
#elif defined(GFX_CGA2)
#define VIEW_W 160
#define VIEW_H 92
#define BLOCK_H 2
#define SCREEN_BYTES 80
#else
#define VIEW_W 160
#define VIEW_H 200
#endif

static unsigned char __far frame[VIEW_W * VIEW_H];
static unsigned char rgb[768];
static rg_game game;
static rt_map map;

static volatile unsigned long __far* const bios_clock = (volatile unsigned long __far*)MK_FP(0x40, 0x6C);

/* ---------------------------------------------------------------- keyboard: which keys are held */
static unsigned char held[128], pressed_once[128];
static void (__interrupt __far* old_keyboard)(void);

static void __interrupt __far keyboard_irq(void)
{
    static unsigned char extended;
    unsigned char code = (unsigned char)inp(0x60), control = (unsigned char)inp(0x61);
    outp(0x61, control | 0x80);
    outp(0x61, control);
    if (code == 0xE0) extended = 1;
    else {
        held[code & 127] = !(code & 0x80);
        if (!(code & 0x80)) pressed_once[code & 127] = 1;
        extended = 0;
    }
    outp(0x20, 0x20);
}

static int key(int scan)
{
    int down = held[scan] || pressed_once[scan];
    pressed_once[scan] = 0;
    return down;
}

static int read_keys(int* quit)
{
    int k = 0;
    static int map_on;
    if (key(0x11) | key(0x48)) k |= RG_FORWARD;
    if (key(0x1F) | key(0x50)) k |= RG_BACK;
    if (key(0x1E) | key(0x4B)) k |= RG_LEFT;
    if (key(0x20) | key(0x4D)) k |= RG_RIGHT;
    if (key(0x10)) k |= RG_STRAFE_LEFT;
    if (key(0x12)) k |= RG_STRAFE_RIGHT;
    if (key(0x13)) k |= RG_LOOK_UP;
    if (key(0x21)) k |= RG_LOOK_DOWN;
    if (key(0x39)) k |= RG_FIRE;
    if (key(0x02)) k |= RG_WEAPON1;
    if (key(0x03)) k |= RG_WEAPON2;
    if (key(0x04)) k |= RG_WEAPON3;
    if (pressed_once[0x0F]) { map_on = !map_on; pressed_once[0x0F] = 0; }
    if (map_on) k |= RG_MAP;
    if (key(0x01)) *quit = 1;
    return k;
}

/* ---------------------------------------------------------------- maps */
static unsigned char __far* big_block(void)
{
    unsigned int segment;
    if (_dos_allocmem(4096u, &segment)) return 0;
    return (unsigned char __far*)MK_FP(segment, 0);
}

static int load_map(int number)
{
    static unsigned char __far* heights;
    static unsigned char __far* surfaces;
    char name[16];
    unsigned char header[8];
    int file;
    unsigned int got;
    unsigned long bytes;
    if (!heights) { heights = big_block(); surfaces = big_block(); }
    if (!heights || !surfaces) return 0;
    sprintf(name, "MAP%d.DAT", number + 1);
    if (_dos_open(name, 0, &file)) return 0;
    if (_dos_read(file, header, 8, &got) || got != 8 || header[0] != 'R') { _dos_close(file); return 0; }
    map.size = header[4] ? header[4] : 256;
    map.water = header[5];
    map.wade = header[6];
    bytes = (unsigned long)map.size * map.size;
    /* 65536 bytes are read in two halves */
    {
        unsigned char __far* to[2];
        int i;
        to[0] = heights;
        to[1] = surfaces;
        for (i = 0; i < 2; ++i) {
            unsigned long done = 0;
            while (done < bytes) {
                unsigned int want = bytes - done > 0x8000UL ? 0x8000u : (unsigned int)(bytes - done);
                if (_dos_read(file, to[i] + (unsigned int)done, want, &got) || got != want) { _dos_close(file); return 0; }
                done += want;
            }
        }
    }
    _dos_close(file);
    map.height = heights;
    map.surface = surfaces;
    return 1;
}

/* ---------------------------------------------------------------- the screen */
static void set_mode(int mode)
{
    union REGS r;
    r.w.ax = mode;
    int86(0x10, &r, &r);
}

#if defined(GFX_HERC) || defined(GFX_CGA2)

/* ---- 1 bit: every view pixel is a 4 pixel wide cell of an ordered dither */
static unsigned char __far* screen;
static unsigned char tone[256];                 /* brightness 0..16 of a colour code */
static const unsigned char bayer[4][4] = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
static unsigned char pattern[4][17];            /* four pixels of a tone on a line */

static unsigned int line_offset(int y)
{
#ifdef GFX_HERC
    return (y & 3) * 0x2000u + (y >> 2) * SCREEN_BYTES;
#else
    return (y & 1) * 0x2000u + (y >> 1) * SCREEN_BYTES;
#endif
}

static void screen_open(void)
{
    int line, t, x;
#ifdef GFX_HERC
    static const unsigned char crtc[12] = { 0x35, 0x2D, 0x2E, 0x07, 0x5B, 0x02, 0x57, 0x57, 0x02, 0x03, 0x00, 0x00 };
    int i;
    outp(0x3BF, 1);
    outp(0x3B8, 0x02);
    for (i = 0; i < 12; ++i) { outp(0x3B4, i); outp(0x3B5, crtc[i]); }
    screen = (unsigned char __far*)MK_FP(0xB000, 0);
    _fmemset(screen, 0, 0x8000u);
    outp(0x3B8, 0x0A);
#else
    set_mode(6);
    screen = (unsigned char __far*)MK_FP(0xB800, 0);
#endif
    for (line = 0; line < 4; ++line)
        for (t = 0; t <= 16; ++t) {
            unsigned char bits = 0;
            for (x = 0; x < 4; ++x) if (bayer[line][x] < t) bits |= (unsigned char)(8 >> x);
            pattern[line][t] = bits;
        }
}

static void screen_close(void)
{
#ifdef GFX_HERC
    static const unsigned char crtc[12] = { 0x61, 0x50, 0x52, 0x0F, 0x19, 0x06, 0x19, 0x19, 0x02, 0x0D, 0x0B, 0x0C };
    int i;
    outp(0x3B8, 0x20);
    for (i = 0; i < 12; ++i) { outp(0x3B4, i); outp(0x3B5, crtc[i]); }
    outp(0x3B8, 0x28);
    outp(0x3BF, 0);
    set_mode(7);
#else
    set_mode(3);
#endif
}

static void screen_palette(void)
{
    int i;
    for (i = 0; i < 256; ++i) {
        int v = (rgb[i * 3] * 3 + rgb[i * 3 + 1] * 5 + rgb[i * 3 + 2]) / 9;
        v = (v - 16) * 17 / 190;                /* stretch the contrast */
        tone[i] = (unsigned char)(v < 0 ? 0 : v > 16 ? 16 : v);
    }
}

static void present(void)
{
    static unsigned char line[SCREEN_BYTES];
    int y, k, x;
    const unsigned char __far* from = frame;
    for (y = 0; y < VIEW_H; ++y, from += VIEW_W)
        for (k = 0; k < BLOCK_H; ++k) {
            const unsigned char* dots = pattern[(y * BLOCK_H + k) & 3];
            for (x = 0; x < VIEW_W / 2; ++x) line[x] = (unsigned char)((dots[tone[from[x * 2]]] << 4) | dots[tone[from[x * 2 + 1]]]);
            _fmemcpy(screen + line_offset(y * BLOCK_H + k), line, VIEW_W / 2);
        }
}

/* The head-up display is drawn in the screen's own pixels, not in the dithered view. */
static void screen_text(int column, int y, const char* s)
{
    for (; *s && column < SCREEN_BYTES; ++s, ++column) {
        int row;
        for (row = 0; row < 8; ++row) screen[line_offset(y + row) + column] = ridge_font[(*s & 127) * 8 + row];
    }
}

static void hud(void)
{
    char line[SCREEN_BYTES + 1];
    int y = VIEW_H * BLOCK_H + 3, n;
    n = sprintf(line, " HEALTH %-4d %-8s %-4d TURRETS %-3d TIME %-5ld %s", game.health,
        game.weapon == 0 ? "RIFLE" : game.weapon == 1 ? "GRENADE" : "MINE", game.ammo[game.weapon], game.targets,
        (game.limit - game.ticks) / RIDGE_TICK_RATE, game.message_time && game.message ? game.message : "");
    while (n < SCREEN_BYTES) line[n++] = ' ';
    line[SCREEN_BYTES] = 0;
    screen_text(0, y, line);
}

#else

static unsigned char __far* const vga = (unsigned char __far*)0xA0000000L;

static void screen_open(void) { set_mode(0x13); }
static void screen_close(void) { set_mode(3); }

static void screen_palette(void)
{
    int i;
    while (inp(0x3DA) & 8) { }
    while (!(inp(0x3DA) & 8)) { }
    outp(0x3C8, 0);
    for (i = 0; i < 768; ++i) outp(0x3C9, rgb[i] >> 2);
}

/* each column twice across */
static void present(void)
{
    const unsigned char __far* from = frame;
    unsigned short __far* to = (unsigned short __far*)vga;
    unsigned int n;
    for (n = 0; n < VIEW_W * VIEW_H; ++n) to[n] = (unsigned short)(from[n] * 0x101u);
}

#endif

/* Text in the middle of an empty screen, for the briefing and the ending. */
static void card(const char* first, const char* second)
{
    rt_view view;
    view.pixels = frame;
    view.width = VIEW_W;
    view.height = VIEW_H;
    _fmemset(frame, 0, sizeof(frame));
    rg_text(&view, (VIEW_W - 8 * (int)strlen(first)) / 2, VIEW_H / 2 - 10, first, RG_WHITE);
    rg_text(&view, (VIEW_W - 8 * (int)strlen(second)) / 2, VIEW_H / 2 + 4, second, 7);
    present();
}

int main(int argc, char** argv)
{
    static const char* const endings[] = { "playing", "win", "dead", "timeup", "quit" };
    rt_view view;
    int i, mission = 0, seconds = 0, quit = 0, phase = 0;
    unsigned long started, last, frames = 0, ran;
    for (i = 1; i < argc; ++i) {
        if ((argv[i][0] == '/' || argv[i][0] == '-') && argv[i][2] == ':') {
            if ((argv[i][1] | 32) == 'm') mission = atoi(argv[i] + 3) - 1;
            if ((argv[i][1] | 32) == 't') seconds = atoi(argv[i] + 3);
        }
    }
    if (mission < 0 || mission >= RIDGE_MISSIONS) mission = 0;
    if (!load_map(mission)) { printf("MAP%d.DAT is missing or there is not enough memory.\n", mission + 1); return 1; }
    view.pixels = frame;
    view.width = VIEW_W;
    view.height = VIEW_H;
    view.distance = 112;
    view.scale = VIEW_H * 3 / 20;
    rt_setup(&view);
    old_keyboard = _dos_getvect(9);
    _dos_setvect(9, keyboard_irq);
    screen_open();
    rg_palette(rgb, mission, 0);
    screen_palette();
    rg_start(&game, &map, mission);
    started = last = *bios_clock;
    while (!quit) {
        unsigned long now = *bios_clock;
        int ticks = (int)(now - last), keys = read_keys(&quit);
        if (ticks < 0 || ticks > 4) ticks = 4;
        last = now;
        if (seconds) {                          /* the self running measurement: walk and look around */
            keys = RG_FORWARD | ((now - started) / 36 & 1 ? RG_LEFT : 0);
            if (now - started >= (unsigned long)seconds * 182 / 10) quit = 1;
        }
        while (ticks--) rg_tick(&game, &map, keys);
        rg_draw(&game, &map, &view);
#if defined(GFX_HERC) || defined(GFX_CGA2)
        rg_box(&view, 0, VIEW_H - 10, VIEW_W, 10, RG_BLACK);
        present();
        hud();
#else
        present();
#endif
        ++frames;
        if (!(frames & 3)) {                    /* the water moves */
            rg_palette(rgb, mission, ++phase);
#if !defined(GFX_HERC) && !defined(GFX_CGA2)
            screen_palette();
#endif
        }
        if (game.ending != RG_PLAYING && !seconds) {
            static const char* const titles[] = { "", "MISSION COMPLETE", "YOU ARE DOWN", "OUT OF TIME", "" };
            unsigned long until = *bios_clock + 36;
            card(titles[game.ending], game.ending == RG_WIN && mission + 1 < RIDGE_MISSIONS - 1 ? "SPACE: NEXT MISSION" : "SPACE: AGAIN   ESC: QUIT");
            while (*bios_clock < until) { }
            memset(pressed_once, 0, sizeof(pressed_once));
            while (!pressed_once[0x39] && !pressed_once[0x01]) { }
            if (pressed_once[0x01]) break;
            if (game.ending == RG_WIN && mission + 1 < RIDGE_MISSIONS - 1) ++mission;
            memset(pressed_once, 0, sizeof(pressed_once));
            if (!load_map(mission)) break;
            rg_palette(rgb, mission, 0);
            screen_palette();
            rg_start(&game, &map, mission);
            last = *bios_clock;
        }
    }
    ran = *bios_clock - started;
    screen_close();
    _dos_setvect(9, old_keyboard);
    if (seconds) {
        FILE* log = fopen("RIDGE.LOG", "w");
        if (log) {
            fprintf(log, "mission=%d\nframes=%lu\nbios_ticks=%lu\nfps_x10=%lu\nending=%s\nticks=%ld\nx=%u\ny=%u\n", mission + 1, frames,
                ran, ran ? frames * 182 / ran : 0, endings[game.ending], game.ticks, game.x >> 8, game.y >> 8);
            fclose(log);
        }
    }
    return 0;
}
