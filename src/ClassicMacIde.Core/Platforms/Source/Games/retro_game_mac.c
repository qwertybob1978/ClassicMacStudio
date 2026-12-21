#include <Dialogs.h>
#include <Events.h>
#include <Fonts.h>
#include <Menus.h>
#include <OSUtils.h>
#include <Quickdraw.h>
#include <Sound.h>
#include <TextEdit.h>
#include <Windows.h>
#include "retro_game.h"

static WindowPtr window;

int retro_open(const char *title)
{
    Rect bounds;
    short font = 0;
    unsigned char window_title[256];
    unsigned short length = 0;
    while (length < 255 && title[length]) {
        window_title[length + 1] = (unsigned char)title[length];
        ++length;
    }
    window_title[0] = (unsigned char)length;
    InitGraf(&qd.thePort);
    InitFonts();
    InitWindows();
    InitMenus();
    TEInit();
    InitDialogs(0);
    InitCursor();
    SetRect(&bounds, 32, 54, 352, 198);
    window = NewWindow(0, &bounds, window_title, true, noGrowDocProc,
                       (WindowPtr)-1, true, 0);
    if (!window) return 0;
    SetPort(window);
    GetFNum("\pMonaco", &font);
    TextFont(font);
    TextSize(9);
    TextMode(srcCopy);
    return 1;
}

void retro_close(void)
{
    DisposeWindow(window);
}

void retro_clear(void)
{
    Rect bounds;
    SetRect(&bounds, 0, 0, 320, 144);
    EraseRect(&bounds);
}

static void retro_pixel(unsigned short x, unsigned short y, int on)
{
    Rect pixel;
    SetRect(&pixel, x, y, x + 1, y + 1);
    if (on) PaintRect(&pixel);
    else EraseRect(&pixel);
}

#include "retro_bitmap.h"

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    if (x >= 40 || y >= 16) return;
    MoveTo(x * 8, y * 8 + 8);
    while (*text && x++ < 40) DrawChar(*text++);
}

void retro_wait_frame(void)
{
    unsigned long elapsed;
    Delay(1, &elapsed);
}

void retro_beep(void)
{
    SysBeep(5);
}

int retro_poll_key(void)
{
    EventRecord event;
    WindowPtr clicked;
    short part;
    if (!WaitNextEvent(everyEvent, &event, 0, 0)) return 0;
    switch (event.what) {
    case keyDown:
    case autoKey:
        return event.message & charCodeMask;
    case updateEvt:
        if ((WindowPtr)event.message != window) return 0;
        SetPort(window);
        BeginUpdate(window);
        EndUpdate(window);
        return RETRO_REDRAW;
    case mouseDown:
        part = FindWindow(event.where, &clicked);
        if (part == inGoAway && clicked == window && TrackGoAway(window, event.where))
            return RETRO_QUIT;
        if (part == inDrag && clicked == window)
            DragWindow(window, event.where, &qd.screenBits.bounds);
        break;
    }
    return 0;
}
