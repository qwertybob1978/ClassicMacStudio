/*
 * LVGL v8.3 on the classic Macintosh (Retro68, 68k, QuickDraw).
 *
 * A document window holds the LVGL screen. LVGL renders into a small partial buffer; the flush callback converts the
 * dirty area into a full-frame off-screen image (1 bit per pixel on a Mac Plus/SE, 8-bit RGB332 with a matching colour
 * table on colour Macs) and CopyBits() blits that area into the window. The mouse comes from GetMouse()/Button(), the
 * keyboard from keyDown events (arrows, Return, Delete, Tab). The tick comes from TickCount() (1/60 s).
 * File > Quit (Command-Q) or the close box leaves the program. Built with CS_GUI_FULLSCREEN the form covers the whole
 * screen, menu bar included (Command-Q or Esc leaves). The functions are those of platforms/lvgl/cs_gui.h; main() is
 * in cs_gui_main.c and the user's form in form_create() (src/form.c). 1-bit Macs get the shared mono theme.
 */
#include "cs_gui.h"

#include <Dialogs.h>
#include <Events.h>
#include <Fonts.h>
#include <MacMemory.h>
#include <Menus.h>
#include <Quickdraw.h>
#include <TextEdit.h>
#include <ToolUtils.h>
#include <Windows.h>
#if LV_COLOR_DEPTH != 1
#endif
#include <stdlib.h>
#include <string.h>

#define MENU_FILE 128
#define ITEM_QUIT 1
#define STACK_RESERVE 49152L
#define DRAW_LINES 24

static WindowPtr window;
static int gui_w, gui_h;
static uint8_t *fbuf;       /* off-screen image of the whole LVGL screen */
static long frame_row;       /* bytes per row of fbuf */
static lv_disp_draw_buf_t draw_buf;
static lv_disp_drv_t disp_drv;
static lv_indev_drv_t mouse_drv, key_drv;
static lv_color_t *draw_pixels;
static lv_group_t *group;
static int key_code, key_pending;
static int quit;
static lv_disp_t *display;
static unsigned long last_tick;
#ifdef CS_GUI_FULLSCREEN
static short saved_menu_height;
static RgnHandle saved_gray;
#endif
#if LV_COLOR_DEPTH != 1
static CTabHandle color_table;
#endif

static void blit(const Rect *src)
{
    BitMap bits;
    Rect dst = *src;
    GrafPtr saved;
    GetPort(&saved);
    SetPort(window);
    bits.baseAddr = (Ptr)fbuf;
    bits.rowBytes = (short)frame_row;
    SetRect(&bits.bounds, 0, 0, gui_w, gui_h);
#if LV_COLOR_DEPTH == 1
    CopyBits(&bits, &window->portBits, src, &dst, srcCopy, NULL);
#else
    {
        PixMap pm;
        memset(&pm, 0, sizeof pm);
        pm.baseAddr = (Ptr)fbuf;
        pm.rowBytes = (short)(frame_row | 0x8000);
        pm.bounds = bits.bounds;
        pm.pmVersion = 0;
        pm.packType = 0;
        pm.hRes = pm.vRes = 0x00480000L;
        pm.pixelType = 0;
        pm.pixelSize = 8;
        pm.cmpCount = 1;
        pm.cmpSize = 8;
        pm.pmTable = color_table;
        CopyBits((BitMap *)&pm, (BitMap *)*((CGrafPtr)window)->portPixMap, src, &dst, srcCopy, NULL);
    }
#endif
    SetPort(saved);
}

static void flush_cb(lv_disp_drv_t *drv, const lv_area_t *area, lv_color_t *colors)
{
    int x, y;
    int w = area->x2 - area->x1 + 1;
    Rect r;
    for (y = area->y1; y <= area->y2; y++) {
        const lv_color_t *src = colors + (long)(y - area->y1) * w;
#if LV_COLOR_DEPTH == 1
        uint8_t *row = fbuf + (long)y * frame_row;
        for (x = area->x1; x <= area->x2; x++, src++) {
            uint8_t mask = (uint8_t)(0x80 >> (x & 7));
            /* LVGL colour 1 is white, QuickDraw bit 1 is black */
            if (src->full) row[x >> 3] &= (uint8_t)~mask; else row[x >> 3] |= mask;
        }
#else
        uint8_t *row = fbuf + (long)y * frame_row + area->x1;
        for (x = 0; x < w; x++) row[x] = src[x].full;
#endif
    }
    SetRect(&r, area->x1, area->y1, area->x2 + 1, area->y2 + 1);
    blit(&r);
    lv_disp_flush_ready(drv);
}

static void mouse_cb(lv_indev_drv_t *drv, lv_indev_data_t *data)
{
    Point where;
    GrafPtr saved;
    (void)drv;
    GetPort(&saved);
    SetPort(window);
    GetMouse(&where);
    SetPort(saved);
    data->point.x = where.h;
    data->point.y = where.v;
    data->state = Button() ? LV_INDEV_STATE_PR : LV_INDEV_STATE_REL;
}

static void key_cb(lv_indev_drv_t *drv, lv_indev_data_t *data)
{
    (void)drv;
    data->key = (uint32_t)key_code;
    data->state = key_pending ? LV_INDEV_STATE_PR : LV_INDEV_STATE_REL;
    if (key_pending) key_pending = 0;   /* one press, then a release on the next read */
}

static uint32_t map_key(char ch)
{
    switch ((unsigned char)ch) {
    case 0x1C: return LV_KEY_LEFT;
    case 0x1D: return LV_KEY_RIGHT;
    case 0x1E: return LV_KEY_UP;
    case 0x1F: return LV_KEY_DOWN;
    case 0x0D: case 0x03: return LV_KEY_ENTER;
    case 0x08: return LV_KEY_BACKSPACE;
    case 0x7F: return LV_KEY_DEL;
    case 0x09: return LV_KEY_NEXT;
    default: return (unsigned char)ch;
    }
}

static void init_toolbox(void)
{
    InitGraf(&qd.thePort);
    InitFonts();
    InitWindows();
    InitMenus();
    TEInit();
    InitDialogs(NULL);
    InitCursor();
    FlushEvents(everyEvent, 0);
}

static int create_window(void)
{
    Rect bounds;
    int screen_w = qd.screenBits.bounds.right - qd.screenBits.bounds.left;
    int screen_h = qd.screenBits.bounds.bottom - qd.screenBits.bounds.top;
#ifdef CS_GUI_FULLSCREEN
    gui_w = screen_w & ~15;
    gui_h = screen_h;
    SetRect(&bounds, 0, 0, screen_w, screen_h);
    /* cover the menu bar: no menu bar height (MBarHeight), and the desktop region is the whole screen */
    saved_menu_height = *(short *)0x0BAA;
    *(short *)0x0BAA = 0;
    saved_gray = NewRgn();
    CopyRgn(GetGrayRgn(), saved_gray);
    RectRgn(GetGrayRgn(), &qd.screenBits.bounds);
#define WINDOW_KIND plainDBox
#define CLOSE_BOX false
#else
    gui_w = (screen_w - 8) & ~15;           /* leave room for the window frame; QuickDraw rows are 16-bit aligned */
    gui_h = screen_h - 20 - 22 - 6;         /* menu bar, title bar, bottom margin */
    SetRect(&bounds, (screen_w - gui_w) / 2, 20 + 22, (screen_w - gui_w) / 2 + gui_w, 20 + 22 + gui_h);
#define WINDOW_KIND documentProc
#define CLOSE_BOX true
#endif
#if LV_COLOR_DEPTH == 1
    window = NewWindow(NULL, &bounds, "\pLVGL form", true, WINDOW_KIND, (WindowPtr)-1, CLOSE_BOX, 0);
#else
    window = NewCWindow(NULL, &bounds, "\pLVGL form", true, WINDOW_KIND, (WindowPtr)-1, CLOSE_BOX, 0);
#endif
    if (!window) return 0;
#if LV_COLOR_DEPTH == 1
    frame_row = (gui_w + 15) / 16 * 2;
#else
    frame_row = (gui_w + 1) & ~1;
#endif
    fbuf = (uint8_t *)NewPtrClear(frame_row * gui_h);
    return fbuf != NULL;
}

#if LV_COLOR_DEPTH != 1
/* The colour table that makes a pixel value of an LVGL RGB332 frame show as the right colour */
static int create_color_table(void)
{
    int i;
    color_table = (CTabHandle)NewHandleClear(sizeof(ColorTable) + 255 * sizeof(ColorSpec));
    if (!color_table) return 0;
    (*color_table)->ctSeed = GetCTSeed();
    (*color_table)->ctFlags = 0;
    (*color_table)->ctSize = 255;
    for (i = 0; i < 256; i++) {
        lv_color8_t c;
        c.full = (uint8_t)i;
        (*color_table)->ctTable[i].value = (short)i;
        (*color_table)->ctTable[i].rgb.red = (unsigned short)(c.ch.red * 65535L / 7);
        (*color_table)->ctTable[i].rgb.green = (unsigned short)(c.ch.green * 65535L / 7);
        (*color_table)->ctTable[i].rgb.blue = (unsigned short)(c.ch.blue * 65535L / 3);
    }
    return 1;
}
#endif

static void set_up_menu(void)
{
    MenuHandle file = NewMenu(MENU_FILE, "\pFile");
    AppendMenu(file, "\pQuit/Q");
    InsertMenu(file, 0);
    DrawMenuBar();
}

static void repaint(void)
{
    Rect r;
    SetRect(&r, 0, 0, gui_w, gui_h);
    blit(&r);
}

static void handle_event(EventRecord *event)
{
    WindowPtr hit;
    long menu;
    switch (event->what) {
    case mouseDown:
        switch (FindWindow(event->where, &hit)) {
        case inMenuBar:
            menu = MenuSelect(event->where);
            if (HiWord(menu) == MENU_FILE && LoWord(menu) == ITEM_QUIT) quit = 1;
            HiliteMenu(0);
            break;
        case inDrag:
            DragWindow(hit, event->where, &qd.screenBits.bounds);
            break;
        case inGoAway:
            if (TrackGoAway(hit, event->where)) quit = 1;
            break;
        case inContent:
            if (hit != FrontWindow()) SelectWindow(hit);
            break;
        }
        break;
    case keyDown:
    case autoKey: {
        char ch = (char)(event->message & charCodeMask);
        if (event->modifiers & cmdKey) {
            menu = MenuKey(ch);
            if (HiWord(menu) == MENU_FILE && LoWord(menu) == ITEM_QUIT) quit = 1;
            HiliteMenu(0);
        } else {
#ifdef CS_GUI_FULLSCREEN
            if (ch == 27) quit = 1;
#endif
            key_code = (int)map_key(ch);
            key_pending = 1;
        }
        break;
    }
    case updateEvt:
        BeginUpdate((WindowPtr)event->message);
        repaint();
        EndUpdate((WindowPtr)event->message);
        break;
    case activateEvt:
        break;
    }
}

int cs_gui_open(void)
{
    /* LVGL needs far more stack than the default: take it from the top of the application heap */
    SetApplLimit(*(Ptr *)0x0130 - STACK_RESERVE);   /* 0x130 is the ApplLimit low-memory global */
    MaxApplZone();
    init_toolbox();
    set_up_menu();
    if (!create_window()) return 1;
#if LV_COLOR_DEPTH != 1
    if (!create_color_table()) return 1;
#endif
    lv_init();
    draw_pixels = (lv_color_t *)NewPtr((long)gui_w * DRAW_LINES * sizeof(lv_color_t));
    if (!draw_pixels) return 1;
    lv_disp_draw_buf_init(&draw_buf, draw_pixels, NULL, (uint32_t)gui_w * DRAW_LINES);
    lv_disp_drv_init(&disp_drv);
    disp_drv.hor_res = (lv_coord_t)gui_w;
    disp_drv.ver_res = (lv_coord_t)gui_h;
    disp_drv.flush_cb = flush_cb;
    disp_drv.draw_buf = &draw_buf;
    display = lv_disp_drv_register(&disp_drv);
    if (LV_COLOR_DEPTH == 1) cs_gui_mono_theme(display);
    lv_indev_drv_init(&mouse_drv);
    mouse_drv.type = LV_INDEV_TYPE_POINTER;
    mouse_drv.read_cb = mouse_cb;
    lv_indev_drv_register(&mouse_drv);
    lv_indev_drv_init(&key_drv);
    key_drv.type = LV_INDEV_TYPE_KEYPAD;
    key_drv.read_cb = key_cb;
    lv_indev_t *keys = lv_indev_drv_register(&key_drv);
    group = lv_group_create();
    lv_group_set_default(group);
    lv_indev_set_group(keys, group);
    last_tick = TickCount();
    return 0;
}

lv_obj_t *cs_gui_screen(void) { return lv_disp_get_scr_act(display); }
void cs_gui_quit(void) { quit = 1; }
int cs_gui_is_mono(void) { return LV_COLOR_DEPTH == 1; }

int cs_gui_step(void)
{
    EventRecord event;
    unsigned long now;
    if (WaitNextEvent(everyEvent, &event, 1, NULL)) handle_event(&event);
    now = TickCount();
    lv_tick_inc((uint32_t)((now - last_tick) * 50UL / 3UL));   /* 1/60 s ticks to milliseconds */
    last_tick = now;
    lv_timer_handler();
    return !quit;
}

void cs_gui_close(void)
{
    if (window) DisposeWindow(window);
    window = 0;
#ifdef CS_GUI_FULLSCREEN
    CopyRgn(saved_gray, GetGrayRgn());
    DisposeRgn(saved_gray);
    *(short *)0x0BAA = saved_menu_height;
    DrawMenuBar();
#endif
}
