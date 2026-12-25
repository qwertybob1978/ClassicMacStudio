/*
 * LVGL v8.3 on the Amiga (OCS / ECS / AGA).
 *
 * A custom Intuition screen is opened (320x256 lores, 8 bitplanes on AGA, 5 on OCS/ECS) with a borderless backdrop
 * window for IDCMP input. LVGL renders 8-bit RGB332 into a full-frame chunky buffer (direct mode); the flush
 * callback converts the dirty rows to bitplanes (chunky-to-planar, c2p.c) straight into the screen bitmap.
 *   AGA:      palette = RGB332 itself (256 entries via LoadRGB32), so the colours are exact.
 *   OCS/ECS:  palette = 32 fixed colours, every RGB332 value is mapped to the nearest one through a lookup table.
 * Mouse and keyboard come from IDCMP, the tick comes from DateStamp (1/50 s). The functions are the common ones of
 * platforms/lvgl/cs_gui.h (main() is in cs_gui_main.c); the user's form lives in form_create() (src/form.c).
 */
#include <exec/types.h>
#include <exec/memory.h>
#include <intuition/intuition.h>
#include <intuition/screens.h>
#include <graphics/gfxbase.h>
#include <graphics/view.h>
#include <graphics/videocontrol.h>
#include <libraries/dos.h>
#include <dos/dos.h>
#include <proto/exec.h>
#include <proto/intuition.h>
#include <proto/graphics.h>
#include <proto/dos.h>
#include <string.h>

#include "cs_gui.h"
#include "c2p.h"
#include "lvgl_host.h"

/* A project can ask for another screen with src/gui_config.h: GUI_WIDTH, GUI_HEIGHT and GUI_INTERLACE (640 x 512 hires interlaced). */
#if defined(__has_include)
#if __has_include("gui_config.h")
#include "gui_config.h"
#endif
#endif
#ifndef GUI_WIDTH
#define GUI_WIDTH  320
#endif
#ifndef GUI_HEIGHT
#define GUI_HEIGHT 256
#endif
#if GUI_WIDTH >= 640
#ifdef GUI_INTERLACE
#define GUI_DISPLAY_ID 0x00029004UL   /* PAL_MONITOR_ID | HIRESLACE_KEY */
#else
#define GUI_DISPLAY_ID 0x00029000UL   /* PAL_MONITOR_ID | HIRES_KEY */
#endif
#else
#define GUI_DISPLAY_ID 0x00021000UL   /* PAL_MONITOR_ID | LORES_KEY */
#endif

/* libnix start-up code gives the program this much stack (the Amiga default of 4 KB is far too little for LVGL) */
unsigned long __stack = 131072UL;

struct IntuitionBase *IntuitionBase;
struct GfxBase *GfxBase;

static struct Screen *screen;
static struct Window *window;
static int depth;
static uint8_t lut[256];
static const uint8_t *lut_in_use;
static lv_disp_draw_buf_t draw_buf;
static lv_disp_drv_t disp_drv;
static lv_indev_drv_t mouse_drv, key_drv;
static lv_color_t *chunky;
static lv_group_t *group;
static int mouse_x, mouse_y, mouse_down;
static int key_code, key_pending;
static int quit;
static lv_disp_t *lv_display;
static uint32_t last_ms;

#ifdef GUI_DEBUG
void gui_dbg(const char *text)
{
    BPTR f = Open((STRPTR)"lvgl.log", MODE_READWRITE);
    if (f) { Seek(f, 0, OFFSET_END); Write(f, (APTR)text, strlen(text)); Close(f); }
}
#define dbg gui_dbg
#else
#define dbg(t) ((void)0)
void gui_dbg(const char *t) { (void)t; }
#endif

static void flush_cb(lv_disp_drv_t *drv, const lv_area_t *area, lv_color_t *colors)
{
    struct BitMap *bm = screen->RastPort.BitMap;
    int y;
    int x1 = area->x1 & ~7;
    int x2 = (area->x2 | 7);
    int pixels;
    (void)colors;
    if (x2 >= GUI_WIDTH) x2 = GUI_WIDTH - 1;
    pixels = x2 - x1 + 1;
    for (y = area->y1; y <= area->y2 && y < GUI_HEIGHT; y++) {
        uint8_t *plane[8];
        int p;
        for (p = 0; p < depth; p++) {
            plane[p] = (uint8_t *)bm->Planes[p] + (ULONG)y * bm->BytesPerRow + (x1 >> 3);
        }
        c2p_row((const uint8_t *)chunky + (ULONG)y * GUI_WIDTH + x1, plane, pixels, depth, lut_in_use);
    }
    lv_disp_flush_ready(drv);
}

static void mouse_cb(lv_indev_drv_t *drv, lv_indev_data_t *data)
{
    (void)drv;
    data->point.x = (lv_coord_t)mouse_x;
    data->point.y = (lv_coord_t)mouse_y;
    data->state = mouse_down ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
}

static void key_cb(lv_indev_drv_t *drv, lv_indev_data_t *data)
{
    (void)drv;
    if (key_pending) {
        data->key = (uint32_t)key_code;
        data->state = LV_INDEV_STATE_PRESSED;
        key_pending = 0;
        data->continue_reading = 0;
    } else {
        data->state = LV_INDEV_STATE_RELEASED;
    }
}

static void poll_input(void)
{
    struct IntuiMessage *msg;
    while ((msg = (struct IntuiMessage *)GetMsg(window->UserPort)) != NULL) {
        ULONG cls = msg->Class;
        UWORD code = msg->Code;
        WORD mx = msg->MouseX, my = msg->MouseY;
        ReplyMsg((struct Message *)msg);
        switch (cls) {
        case IDCMP_MOUSEMOVE:
            mouse_x = mx; mouse_y = my;
            break;
        case IDCMP_MOUSEBUTTONS:
            mouse_x = mx; mouse_y = my;
            if (code == SELECTDOWN) mouse_down = 1;
            else if (code == SELECTUP) mouse_down = 0;
            break;
        case IDCMP_VANILLAKEY:
            if (code == 27) { quit = 1; break; }
            switch (code) {
            case 8: key_code = LV_KEY_BACKSPACE; break;
            case 13: key_code = LV_KEY_ENTER; break;
            case 9: key_code = LV_KEY_NEXT; break;
            default: key_code = code; break;
            }
            key_pending = 1;
            break;
        case IDCMP_RAWKEY:
            /* cursor keys: 0x4C up, 0x4D down, 0x4E right, 0x4F left (key-up has bit 7 set) */
            if (!(code & 0x80)) {
                int mapped = 0;
                if (code == 0x4C) mapped = LV_KEY_UP;
                else if (code == 0x4D) mapped = LV_KEY_DOWN;
                else if (code == 0x4E) mapped = LV_KEY_RIGHT;
                else if (code == 0x4F) mapped = LV_KEY_LEFT;
                if (mapped) { key_code = mapped; key_pending = 1; }
            }
            break;
        default:
            break;
        }
    }
}

static uint32_t now_ms(void)
{
    struct DateStamp ds;
    DateStamp(&ds);
    /* only differences matter; minutes wrap daily and fit a 32 bit millisecond counter */
    return (uint32_t)(ds.ds_Minute * 60000UL + ds.ds_Tick * 20UL);
}

static void set_palette(void)
{
    struct ViewPort *vp = &screen->ViewPort;
    if (depth == 8) {
        ULONG table[2 + 256 * 3];
        int i;
        table[0] = (256UL << 16) | 0;
        for (i = 0; i < 256; i++) {
            uint8_t r, g, b;
            c2p_rgb332((uint8_t)i, &r, &g, &b);
            table[1 + i * 3] = (ULONG)r * 0x01010101UL;
            table[2 + i * 3] = (ULONG)g * 0x01010101UL;
            table[3 + i * 3] = (ULONG)b * 0x01010101UL;
        }
        table[1 + 256 * 3] = 0;
        LoadRGB32(vp, table);
    } else {
        uint8_t pal[32 * 3];
        int i;
        c2p_ocs_palette(pal);
        for (i = 0; i < 32; i++) {
            if (GfxBase->LibNode.lib_Version >= 39) {
                SetRGB32(vp, i, (ULONG)pal[i * 3] * 0x01010101UL, (ULONG)pal[i * 3 + 1] * 0x01010101UL, (ULONG)pal[i * 3 + 2] * 0x01010101UL);
            } else {
                SetRGB4(vp, i, pal[i * 3] >> 4, pal[i * 3 + 1] >> 4, pal[i * 3 + 2] >> 4);
            }
        }
        c2p_build_lut(pal, 32, lut);
        lut_in_use = lut;
    }
}

int cs_gui_open(void)
{
    ULONG err = 0;

    IntuitionBase = (struct IntuitionBase *)OpenLibrary("intuition.library", 36);
    GfxBase = (struct GfxBase *)OpenLibrary("graphics.library", 36);
    if (!IntuitionBase || !GfxBase) return 20;

    /* On an AGA machine graphics.library starts in ECS compatible mode: SetChipRev(BEST) enables the AA chip set, without it
       an 8 bitplane (or a 5 bitplane hires) screen is refused with OSERR_TOODEEP. */
    if (GfxBase->LibNode.lib_Version >= 39) SetChipRev(SETCHIPREV_BEST);
    /* AGA (Kickstart 3.0+ with the AA chip set) gets an 8 bitplane screen, everything else 5 bitplanes */
    depth = (GfxBase->LibNode.lib_Version >= 39 && (GfxBase->ChipRevBits0 & GFXF_AA_ALICE)) ? 8 : 5;
    for (;;) {
        screen = OpenScreenTags(NULL,
            SA_Width, GUI_WIDTH, SA_Height, GUI_HEIGHT, SA_Depth, depth,
            SA_Type, CUSTOMSCREEN, SA_Quiet, TRUE, SA_ShowTitle, FALSE,
            SA_DisplayID, GUI_DISPLAY_ID, SA_Overscan, OSCAN_STANDARD,
            SA_ErrorCode, (ULONG)&err, TAG_DONE);
        if (screen || depth <= 5) break;
        depth = 5;
    }
    if (depth < 5) depth = 5;
    if (!screen) return 21;   /* 21: no screen (the mode or the memory is not available) */
    window = OpenWindowTags(NULL,
        WA_CustomScreen, (ULONG)screen, WA_Left, 0, WA_Top, 0, WA_Width, GUI_WIDTH, WA_Height, GUI_HEIGHT,
        WA_Borderless, TRUE, WA_Backdrop, TRUE, WA_Activate, TRUE, WA_ReportMouse, TRUE, WA_RMBTrap, TRUE,
        WA_IDCMP, IDCMP_MOUSEMOVE | IDCMP_MOUSEBUTTONS | IDCMP_VANILLAKEY | IDCMP_RAWKEY,
        TAG_DONE);
    if (!window) {
        CloseScreen(screen);
        return 22;   /* no window */
    }
    set_palette();
    dbg(depth == 8 ? "depth8\n" : "depth5\n");

#ifdef GUI_PALETTE_TEST
    {   /* every palette entry as a vertical stripe (index = x / 10), bypassing LVGL */
        static uint8_t row[GUI_WIDTH];
        struct BitMap *bm = screen->RastPort.BitMap;
        int y, x, p;
        for (x = 0; x < GUI_WIDTH; x++) row[x] = (uint8_t)((x / 10) & 31);
        for (y = 0; y < GUI_HEIGHT; y++) {
            uint8_t *plane[8];
            for (p = 0; p < depth; p++) plane[p] = (uint8_t *)bm->Planes[p] + (ULONG)y * bm->BytesPerRow;
            c2p_row(row, plane, GUI_WIDTH, depth, NULL);
        }
        Delay(50 * 40);
    }
#endif
    chunky = (lv_color_t *)AllocMem((ULONG)GUI_WIDTH * GUI_HEIGHT, MEMF_FAST | MEMF_CLEAR);
    if (!chunky) chunky = (lv_color_t *)AllocMem((ULONG)GUI_WIDTH * GUI_HEIGHT, MEMF_ANY | MEMF_CLEAR);
    if (!chunky) { CloseWindow(window); CloseScreen(screen); return 23; }   /* no memory for the frame buffer */

    lv_init();
    lv_disp_draw_buf_init(&draw_buf, chunky, NULL, GUI_WIDTH * GUI_HEIGHT);
    lv_disp_drv_init(&disp_drv);
    disp_drv.hor_res = GUI_WIDTH;
    disp_drv.ver_res = GUI_HEIGHT;
    disp_drv.draw_buf = &draw_buf;
    disp_drv.flush_cb = flush_cb;
    disp_drv.direct_mode = 1;
    lv_display = lv_disp_drv_register(&disp_drv);

    lv_indev_drv_init(&mouse_drv);
    mouse_drv.type = LV_INDEV_TYPE_POINTER;
    mouse_drv.read_cb = mouse_cb;
    lv_indev_drv_register(&mouse_drv);

    group = lv_group_create();
    lv_group_set_default(group);
    lv_indev_drv_init(&key_drv);
    key_drv.type = LV_INDEV_TYPE_KEYPAD;
    key_drv.read_cb = key_cb;
    lv_indev_set_group(lv_indev_drv_register(&key_drv), group);

    last_ms = now_ms();
    return 0;
}

lv_obj_t *cs_gui_screen(void) { return lv_disp_get_scr_act(lv_display); }
void cs_gui_quit(void) { quit = 1; }
int cs_gui_is_mono(void) { return 0; }

int cs_gui_step(void)
{
    uint32_t t = now_ms();
    poll_input();
    if (t != last_ms) {
        lv_tick_inc(t - last_ms);
        last_ms = t;
    }
    lv_timer_handler();
    WaitTOF();
    return !quit;
}

void cs_gui_close(void)
{
    if (!screen) return;   /* safe to call twice: BASIC also registers it with atexit() */
    if (chunky) FreeMem(chunky, (ULONG)GUI_WIDTH * GUI_HEIGHT);
    if (window) CloseWindow(window);
    CloseScreen(screen);
    chunky = NULL;
    window = NULL;
    screen = NULL;
    CloseLibrary((struct Library *)GfxBase);
    CloseLibrary((struct Library *)IntuitionBase);
}

/* lvgl_host.h, for a program that runs its own loop inside form_create() (RetroBASIC windows). */
void lvgl_host_step(void) { (void)cs_gui_step(); }
void lvgl_host_quit(void) { quit = 1; }
void lvgl_host_shutdown(void) { cs_gui_close(); }

int lvgl_host_take_quit(void)
{
    int asked = quit;
    quit = 0;
    return asked;
}
