/*
 * The DOS part of retro_gfx_dos.c when a graphics game runs in a window of the DOS desktop (-DRETRO_DWM). The portable
 * drawing core above it is unchanged; only the screen, keys, mouse and sound go through the window manager.
 *
 * Hercules: a game with its own 1-bit art (retro_gfx_mono_picture) fills a 704 x 336 window below the menu bar. Other
 * games are dithered into a 512 x 288 window (2 x horizontally, 3:2 vertically). CGA 640x200: 512 x 188, the 200 lines
 * less the menu bar; every 48th logical row (the empty bottom line of a text cell) is left out.
 */
#include "dwm.h"

#if defined(GFX_HERC)
#define WIN_W 512
#define WIN_H 288
#else
#define WIN_W 512
#define WIN_H (200 - 12)
#endif
#define WIN_STRIDE (WIN_W / 8)

static DwmWindow *gfx_window;
static unsigned char __far *gfx_surface;
static char gfx_window_title[28];
static unsigned char gfx_mouse_pending, gfx_mouse_inside;
static short gfx_mouse_lx, gfx_mouse_ly;
static const RetroGfxHotspot *gfx_hotspots;
static unsigned char gfx_hotspot_count;

static void gfx_window_need(void)
{
    if (gfx_window != NULL) return;
#if defined(GFX_HERC)
    if (nat_screen) {
        /* The native page is 720 x 348 with the 704 x 336 game area at (8, 6): that area is the window. */
        gfx_window = dwm_open(gfx_window_title, 32 * NAT_CW, 24 * NAT_CH);
        if (gfx_window != NULL)
            (void)dwm_surface(gfx_window, nat_out + NAT_OY * NAT_STRIDE_BYTES + NAT_OX / 8, 32 * NAT_CW, 24 * NAT_CH, NAT_STRIDE_BYTES);
        return;
    }
#endif
    gfx_window = dwm_open(gfx_window_title, WIN_W, WIN_H);
    if (gfx_window != NULL) gfx_surface = dwm_surface(gfx_window, NULL, WIN_W, WIN_H, WIN_STRIDE);
    memset(gfx_dirty, 255, sizeof gfx_dirty);
}

#if defined(GFX_HERC)
static void nat_present(void)
{
    nat_compose();
    dwm_present(gfx_window, nat_show_top - NAT_OY, nat_show_bottom - NAT_OY);
}

static void gfx_native_pointer(void) { nat_pointer_x = -1; }
#endif

#define GFX_PACKED_ROW(y) (gfx_fb + (unsigned)(y) * GFX_STRIDE)

static unsigned char gfx_pack_pen(short x, short y, unsigned char color)
{
    return gfx_luma[color] > gfx_bayer[y & 3][x & 3] ? 3 : 0;
}

/* Each logical pixel is two lit or dark screen pixels: a packed byte of four is a byte of the surface. */
static void gfx_flush_cells(short left, short top, short right, short bottom)
{
    short y, r, from, to, first = 0x7FFF, last = 0;
    if (gfx_surface == NULL) return;
    for (y = top * 8; y < bottom * 8; ++y) {
#if defined(GFX_HERC)
        from = (short)(((long)y * 3) / 2);
        to = (short)(((long)(y + 1) * 3) / 2);
#else
        if (y % 48 == 47) continue;
        from = (short)(y - y / 48);
        to = (short)(from + 1);
#endif
        for (r = from; r < to; ++r)
            _fmemcpy(gfx_surface + (unsigned)r * WIN_STRIDE + left * 2u, GFX_PACKED_ROW(y) + left * 2, (right - left) * 2u);
        if (from < first) first = from;
        if (to > last) last = to;
    }
    if (last > first) dwm_present(gfx_window, first, last);
}

static void gfx_wait_tick(void)
{
    gfx_window_need();
    dwm_sleep(25);
}

int retro_gfx_open(const char *title)
{
    strncpy(gfx_window_title, title != NULL ? title : "Game", sizeof gfx_window_title - 1);
    gfx_window = NULL;
    gfx_surface = NULL;
#if defined(GFX_HERC)
    nat_screen = 0;
    nat_out = 0;
#endif
    gfx_fb = (unsigned char *)dwm_alloc((unsigned)GFX_STRIDE * RETRO_GFX_HEIGHT);
    gfx_tiles = (unsigned char *)dwm_alloc(256u * 64u);
    gfx_under = (unsigned char *)dwm_alloc((unsigned)RETRO_GFX_MAX_SPRITES * 1024u);
    if (gfx_fb == NULL || gfx_tiles == NULL || gfx_under == NULL) return -1;
    memset(gfx_fb, 0, (unsigned)GFX_STRIDE * RETRO_GFX_HEIGHT);
    gfx_core_init();
    gfx_mouse_pending = 0;
    return 0;
}

void retro_gfx_close(void)
{
#if defined(GFX_HERC)
    nat_screen = 0;                    /* the program's memory is released with it */
#endif
    dwm_tone(0, 0, 0);
    dwm_tone(1, 0, 0);
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = WIN_W;
    info->native_height = WIN_H;
    info->colors = 2;
    info->scale = 2;
    info->dithered = 1;
    info->pixel_aspect_x100 = 86;
    info->hardware_sprites = 0;
}

void retro_gfx_beep(void) { dwm_beep(); }

#ifndef RETRO_NO_SOUND
void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    dwm_tone(voice & 1, note, noise);
}
#endif

static void gfx_click(int x, int y, int button)
{
    short lx, ly;
#if defined(GFX_HERC)
    if (nat_screen) {
        lx = (short)((long)x * 8 / NAT_CW);
        ly = (short)((long)y * 8 / NAT_CH);
    } else {
        lx = (short)(x / 2);
        ly = (short)((long)y * 2 / 3);
    }
#else
    lx = (short)(x / 2);
    ly = (short)(y + y / 47);
#endif
    gfx_mouse_inside = (unsigned char)(lx >= 0 && ly >= 0 && lx < RETRO_GFX_WIDTH && ly < RETRO_GFX_HEIGHT);
    gfx_mouse_lx = lx;
    gfx_mouse_ly = ly;
    gfx_mouse_pending |= (unsigned char)(button == 2 ? DOSMOUSE_RIGHT : DOSMOUSE_LEFT);
}

static int poll_key(int physical)
{
    DwmEvent event;
    int key;
    gfx_window_need();
    switch (dwm_wait(gfx_window, &event, 0)) {
    case DWM_EV_CLOSE:
        dwm_sleep(14);
        return RETRO_QUIT;
    case DWM_EV_CLICK:
        gfx_click(event.x, event.y, event.code);
        break;
    case DWM_EV_KEY:
        key = event.code;
        if (key >= 0x100) {
            key &= 0xFF;
            if (physical && key >= 0x3B && key <= 0x44) return 276 + key - 0x3B;
            switch (key) {
            case 0x48: return physical ? 272 : 'w';
            case 0x50: return physical ? 273 : 's';
            case 0x4B: return physical ? 274 : 'a';
            case 0x4D: return physical ? 275 : 'd';
            }
            return 0;
        }
        return !physical && key == 27 ? RETRO_QUIT : key;
    default:
        break;
    }
    if (!physical) {
        if (gfx_mouse_pending & DOSMOUSE_LEFT) {
            gfx_mouse_pending &= (unsigned char)~DOSMOUSE_LEFT;
            if (!gfx_mouse_inside) return 0;
            key = dosmouse_find_hotspot((const DosMouseHotspot *)gfx_hotspots, gfx_hotspot_count, gfx_mouse_lx / 8,
                                        gfx_mouse_ly / 8);
            return key ? key : ' ';
        }
        if (gfx_mouse_pending & DOSMOUSE_RIGHT) {
            gfx_mouse_pending &= (unsigned char)~DOSMOUSE_RIGHT;
            return 'e';
        }
    }
    return 0;
}

int retro_gfx_poll_key(void) { return poll_key(0); }
int retro_gfx_input_key(void) { return poll_key(1); }

static void gfx_cursor_draw(void) { }
static void gfx_cursor_remove(void) { }
void retro_gfx_mouse_show(int visible) { (void)visible; }

void retro_gfx_mouse_hotspots(const RetroGfxHotspot *list, unsigned char count)
{
    gfx_hotspots = list;
    gfx_hotspot_count = list ? count : 0;
}

int retro_gfx_mouse(RetroGfxMouse *mouse)
{
    int x = 0, y = 0, buttons;
    buttons = gfx_window != NULL ? dwm_pointer(gfx_window, &x, &y) : -1;
    if (buttons >= 0) {
        unsigned char pending = gfx_mouse_pending;
        gfx_click(x, y, 1);
        gfx_mouse_pending = pending;
    } else {
        gfx_mouse_inside = 0;
    }
    mouse->present = 1;
    mouse->inside = gfx_mouse_inside;
    mouse->x = gfx_mouse_lx;
    mouse->y = gfx_mouse_ly;
    mouse->buttons = (unsigned char)(buttons > 0 ? buttons : 0);
    mouse->pressed = gfx_mouse_pending;
    gfx_mouse_pending = 0;
    return 1;
}

#if defined(GFX_HERC)
int retro_gfx_mouse_calibrate(void) { return 0; }
#endif
