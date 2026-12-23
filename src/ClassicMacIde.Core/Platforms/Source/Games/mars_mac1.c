/* Mars Conquest on the compact Macintosh (Plus, SE, Classic): a full-screen 512 x 342 window, QuickDraw CopyBits,
 * no scaling, no dithering, no portable canvas. (Retro68, 68k, System 6/7.)
 *
 * The game (mars_mono.h) draws into a 512 x 342 one-bit BitMap, 64 bytes per row, MSB first, 1 = black. The window has
 * no title bar and covers the whole screen including the menu bar (the menu bar height is set to 0 while the game runs
 * and restored on exit); retro_gfx_present() copies the rows that changed from the BitMap into the window with
 * CopyBits and waits for the next tick.
 *
 * The mouse is read straight from the window (the window starts at the screen corner, so local and global coordinates
 * are the same): the button is the left button, a click with Option or Shift held is the right button.
 * The keyboard arrives through WaitNextEvent (arrows are w a s d, Command-Q quits).
 */
#include <Devices.h>
#include <Dialogs.h>
#include <Events.h>
#include <Fonts.h>
#include <Gestalt.h>
#include <Memory.h>
#include <Menus.h>
#include <OSUtils.h>
#include <Quickdraw.h>
#include <Regions.h>
#include <Sound.h>
#include <TextEdit.h>
#include <Windows.h>
#include <string.h>
#include "retro_game.h"
#include "retro_gfx.h"

#define MAC_W 512
#define MAC_H 342
#define MAC_STRIDE 64

static WindowPtr mac_window;
static BitMap mac_bitmap;
static unsigned char *mac_base;
static unsigned long mac_last_tick;
static short mac_dirty_top = MAC_H, mac_dirty_bottom = -1;
static short mac_saved_menu_height;
static RgnHandle mac_saved_gray;
static unsigned char mac_right_click;
static int mac_toolbox_ready;

unsigned char *mars_mono_screen(void) { return mac_base; }

void mars_mono_dirty(short top, short bottom)
{
    if (top < mac_dirty_top) mac_dirty_top = top;
    if (bottom > mac_dirty_bottom) mac_dirty_bottom = bottom;
}

unsigned char mars_mono_pointer(short *x, short *y)
{
    Point mouse;
    if (!mac_window || mac_window != FrontWindow()) return 0;
    SetPort(mac_window);
    GetMouse(&mouse);
    *x = mouse.h;
    *y = mouse.v;
    return Button() ? (mac_right_click ? 2 : 1) : 0;
}

static void mac_copy_rows(short top, short bottom)
{
    Rect area;
    SetRect(&area, 0, top, MAC_W, bottom + 1);
    SetPort(mac_window);
    CopyBits(&mac_bitmap, &((GrafPtr)mac_window)->portBits, &area, &area, srcCopy, 0);
}

void retro_gfx_present(void)
{
    unsigned long now;
    do { now = TickCount(); } while (now == mac_last_tick);
    mac_last_tick = now;
    if (mac_dirty_bottom >= mac_dirty_top) {
        mac_copy_rows(mac_dirty_top, mac_dirty_bottom < MAC_H ? mac_dirty_bottom : (short)(MAC_H - 1));
        mac_dirty_top = MAC_H;
        mac_dirty_bottom = -1;
    }
}

int retro_gfx_open(const char *title)
{
    Rect bounds;
    unsigned char name[256];
    unsigned short length = 0;
    (void)title;
    if (!mac_toolbox_ready) {
        InitGraf(&qd.thePort);
        InitFonts();
        InitWindows();
        InitMenus();
        TEInit();
        InitDialogs(0);
        InitCursor();
        mac_toolbox_ready = 1;
    }
    mac_base = (unsigned char *)NewPtrClear((long)MAC_STRIDE * MAC_H);
    if (!mac_base) return -1;
    mac_bitmap.baseAddr = (Ptr)mac_base;
    mac_bitmap.rowBytes = MAC_STRIDE;
    SetRect(&mac_bitmap.bounds, 0, 0, MAC_W, MAC_H);

    /* Cover the menu bar: no menu bar height, and the desktop region is the whole screen. */
    mac_saved_menu_height = *(short *)0x0BAA;
    *(short *)0x0BAA = 0;
    mac_saved_gray = NewRgn();
    CopyRgn(GetGrayRgn(), mac_saved_gray);
    RectRgn(GetGrayRgn(), &qd.screenBits.bounds);

    SetRect(&bounds, 0, 0, MAC_W, MAC_H);
    {
        const char *text = "Mars Conquest";
        while (length < 255 && text[length]) { name[length + 1] = (unsigned char)text[length]; ++length; }
        name[0] = (unsigned char)length;
    }
    mac_window = NewWindow(0, &bounds, name, true, plainDBox, (WindowPtr)-1, false, 0);
    if (!mac_window) return -1;
    SetPort(mac_window);
    mac_last_tick = TickCount();
    mars_mono_dirty(0, MAC_H - 1);
    retro_gfx_present();
    return 0;
}

static SndChannelPtr mac_snd_channel;
static unsigned char mac_snd_state;   /* 0 = not tried, 1 = open, 2 = unavailable */

void retro_gfx_close(void)
{
    if (mac_snd_state == 1) SndDisposeChannel(mac_snd_channel, true);
    mac_snd_state = 0;
    if (mac_window) DisposeWindow(mac_window);
    mac_window = 0;
    if (mac_saved_gray) {
        CopyRgn(mac_saved_gray, GetGrayRgn());
        DisposeRgn(mac_saved_gray);
        mac_saved_gray = 0;
        *(short *)0x0BAA = mac_saved_menu_height;
        DrawMenuBar();
    }
    if (mac_base) DisposePtr((Ptr)mac_base);
    mac_base = 0;
}

void retro_gfx_get_info(RetroGfxInfo *info)
{
    info->native_width = MAC_W; info->native_height = MAC_H; info->colors = 2; info->scale = 1;
    info->hardware_sprites = 0; info->dithered = 0; info->pixel_aspect_x100 = 100;
}

void retro_gfx_beep(void) { SysBeep(5); }

/* Background tones: one Sound Manager channel with the note synthesiser, played by freqCmd (MIDI note numbers). */
static void mac_snd_open(void)
{
    long attributes;
    mac_snd_state = 2;
    if (Gestalt(gestaltSoundAttr, &attributes) != noErr) return;
    if (SndNewChannel(&mac_snd_channel, noteSynth, 0x0080L, 0) == noErr) mac_snd_state = 1;
}

void retro_gfx_tone(unsigned char voice, unsigned char note, unsigned char noise)
{
    SndCommand command;
    (void)voice;
    (void)noise;
    if (!mac_snd_state) mac_snd_open();
    if (mac_snd_state != 1) return;
    command.cmd = quietCmd;
    command.param1 = 0;
    command.param2 = 0;
    SndDoImmediate(mac_snd_channel, &command);
    if (!note) return;
    command.cmd = freqCmd;
    command.param1 = 0;
    command.param2 = note;
    SndDoImmediate(mac_snd_channel, &command);
}

static int mac_key(int physical)
{
    EventRecord event;
    WindowPtr clicked;
    short part;
    int key, raw;
    if (!WaitNextEvent(everyEvent, &event, 0, 0)) return 0;
    switch (event.what) {
    case keyDown:
    case autoKey:
        key = (int)(event.message & charCodeMask);
        if (event.modifiers & cmdKey) return (key == 'q' || key == 'Q' || key == 'w' || key == 'W') ? RETRO_QUIT : 0;
        if (physical) {
            static const unsigned char function_keys[] = { 122, 120, 99, 118, 96, 97, 98, 100, 101, 109 };
            raw = (int)((event.message >> 8) & 255);
            for (part = 0; part < 10; ++part) if (raw == function_keys[part]) return 276 + part;
            if (key == 0x1E) return 272;
            if (key == 0x1F) return 273;
            if (key == 0x1C) return 274;
            if (key == 0x1D) return 275;
            return key;
        }
        switch (key) {
        case 0x1C: return 'a';
        case 0x1D: return 'd';
        case 0x1E: return 'w';
        case 0x1F: return 's';
        }
        return key;
    case updateEvt:
        if ((WindowPtr)event.message != mac_window) return 0;
        SetPort(mac_window);
        BeginUpdate(mac_window);
        mac_copy_rows(0, MAC_H - 1);
        EndUpdate(mac_window);
        return RETRO_REDRAW;
    case mouseDown:
        part = FindWindow(event.where, &clicked);
        if (part == inContent && clicked == mac_window) {
            mac_right_click = (event.modifiers & (shiftKey | optionKey)) != 0;
            if (mac_window != FrontWindow()) SelectWindow(mac_window);
        }
        break;
    }
    return 0;
}

int retro_gfx_poll_key(void) { return mac_key(0); }
int retro_gfx_input_key(void) { return mac_key(1); }
