#include <devices/audio.h>
#include <exec/memory.h>
#include <graphics/rastport.h>
#include <intuition/intuition.h>
#include <proto/exec.h>
#include <proto/graphics.h>
#include <proto/intuition.h>
#include "retro_game.h"

struct IntuitionBase *IntuitionBase;
struct GfxBase *GfxBase;
static struct Window *window;

int retro_open(const char *title)
{
    struct NewWindow settings = {0};
    IntuitionBase = (struct IntuitionBase *)OpenLibrary((CONST_STRPTR)"intuition.library", 33);
    GfxBase = (struct GfxBase *)OpenLibrary((CONST_STRPTR)"graphics.library", 33);
    if (IntuitionBase && GfxBase) {
        settings.LeftEdge = 12;
        settings.TopEdge = 20;
        settings.Width = 338;
        settings.Height = 154;
        settings.Title = (UBYTE *)title;
        settings.DetailPen = 0;
        settings.BlockPen = 1;
        settings.IDCMPFlags = IDCMP_VANILLAKEY | IDCMP_CLOSEWINDOW | IDCMP_REFRESHWINDOW;
        settings.Flags = WFLG_DRAGBAR | WFLG_DEPTHGADGET | WFLG_CLOSEGADGET |
                         WFLG_ACTIVATE | WFLG_SIMPLE_REFRESH;
        settings.Type = WBENCHSCREEN;
        window = OpenWindow(&settings);
    }
    if (window) return 1;
    retro_close();
    return 0;
}

void retro_close(void)
{
    if (window) CloseWindow(window);
    if (GfxBase) CloseLibrary((struct Library *)GfxBase);
    if (IntuitionBase) CloseLibrary((struct Library *)IntuitionBase);
}

void retro_clear(void)
{
    SetAPen(window->RPort, 0);
    RectFill(window->RPort, window->BorderLeft, window->BorderTop,
             window->Width - window->BorderRight - 1, window->Height - window->BorderBottom - 1);
}

static void retro_pixel(unsigned short x, unsigned short y, int on)
{
    SetAPen(window->RPort, on ? 1 : 0);
    WritePixel(window->RPort, x + window->BorderLeft, y + window->BorderTop);
}

#include "retro_bitmap.h"

void retro_text(unsigned char x, unsigned char y, const char *text)
{
    unsigned short length = 0;
    if (x >= 40 || y >= 16) return;
    while (length < 40 - x && text[length]) ++length;
    SetAPen(window->RPort, 1);
    SetBPen(window->RPort, 0);
    SetDrMd(window->RPort, JAM2);
    Move(window->RPort, window->BorderLeft + x * 8, window->BorderTop + y * 8 + 7);
    Text(window->RPort, (STRPTR)text, length);
}

void retro_wait_frame(void)
{
    WaitTOF();
}

void retro_beep(void)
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
            audio.ioa_Period = 428;
            audio.ioa_Volume = 32;
            audio.ioa_Cycles = 35;
            DoIO((struct IORequest *)&audio);
            CloseDevice((struct IORequest *)&audio);
        }
        FreeSignal(signal);
    }
    FreeMem(wave, 16);
}

int retro_poll_key(void)
{
    struct IntuiMessage *message;
    ULONG event;
    UWORD key;
    message = (struct IntuiMessage *)GetMsg(window->UserPort);
    if (!message) return 0;
    event = message->Class;
    key = message->Code;
    ReplyMsg((struct Message *)message);
    if (event == IDCMP_VANILLAKEY) return key;
    if (event == IDCMP_CLOSEWINDOW) return RETRO_QUIT;
    if (event == IDCMP_REFRESHWINDOW) {
        BeginRefresh(window);
        EndRefresh(window, TRUE);
        return RETRO_REDRAW;
    }
    return 0;
}
