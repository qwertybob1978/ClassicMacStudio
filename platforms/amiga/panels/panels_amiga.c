/*
 * Panels on the Amiga: what platforms/dos/desktop leaves to the machine. A custom screen (640 x 256 PAL or 640 x 200
 * NTSC; "video=lace" in DWM.CFG doubles the lines) with 16 colours on OCS and ECS and 256 on AGA, the keyboard and
 * mouse through Intuition, memory, sound through audio.device, and the clock. Runs on Kickstart 1.3 and later.
 */
#include <exec/types.h>
#include <exec/memory.h>
#include <exec/execbase.h>
#include <intuition/intuition.h>
#include <utility/tagitem.h>
#include <intuition/screens.h>
#include <graphics/gfxbase.h>
#include <graphics/view.h>
#include <devices/audio.h>
#include <dos/dos.h>
#include <proto/exec.h>
#include <proto/intuition.h>
#include <proto/graphics.h>
#include <proto/dos.h>
#include <stdlib.h>
#include <string.h>

#include "gui.h"
#include "dwm_internal.h"
#include "dwm_video.h"
#include "c2p.h"
#include "bios.h"

unsigned long __stack = 16384UL;        /* the tasks have stacks of their own */

struct IntuitionBase *IntuitionBase;
struct GfxBase *GfxBase;

unsigned short dwm_video_width = 640, dwm_video_height = 256;
static int depth = 4, interlace, aga;
static const char *title = "Amiga";
static struct Screen *screen;
static struct Window *window;
static UWORD *blank_pointer;
static lv_color_t *chunky;
static uint8_t lut[256];
static const uint8_t *lut_in_use;

static lv_disp_draw_buf_t draw_buffer;
static lv_disp_drv_t display_driver;
static lv_indev_drv_t mouse_driver;
static GuiMouseState mouse, injected;
static int injecting;
static unsigned keys[32];
static unsigned key_head, key_count;

/* ---- display ------------------------------------------------------------------------------------------------ */

int dwm_video_select(const char *name)
{
    struct Library *gfx = OpenLibrary("graphics.library", 0);
    if (gfx == NULL) return 0;
    GfxBase = (struct GfxBase *)gfx;
    dwm_video_height = (GfxBase->DisplayFlags & PAL) ? 256 : 200;
    interlace = name != NULL && strcmp(name, "lace") == 0;
    if (interlace) dwm_video_height *= 2;
    aga = gfx->lib_Version >= 39 && (GfxBase->ChipRevBits0 & GFXF_AA_ALICE) != 0;
    depth = aga ? 8 : 4;
    title = aga ? (interlace ? "AGA 640, interlaced" : "AGA 640, 256 colours")
                : (interlace ? "Amiga 640, interlaced" : "Amiga 640, 16 colours");
    return 1;
}

const char *dwm_video_name(void) { return interlace ? "lace" : "hires"; }
const char *dwm_video_title(void) { return title; }
int dwm_video_depth(void) { return depth; }

/* 16-colour screens show each palette entry as the nearest of entries 0..15. */
void dwm_video_palette(void)
{
    struct ViewPort *viewport = &screen->ViewPort;
    int i, j;
    if (depth == 8) {
        static ULONG table[2 + 256 * 3];
        table[0] = 256UL << 16;
        for (i = 0; i < 256 * 3; ++i) table[1 + i] = (ULONG)(dwm_palette[i] & 63) * 0x04104104UL;
        table[1 + 256 * 3] = 0;
        LoadRGB32(viewport, table);
        return;
    }
    for (i = 0; i < 16; ++i)
        SetRGB4(viewport, i, dwm_palette[i * 3] >> 2, dwm_palette[i * 3 + 1] >> 2, dwm_palette[i * 3 + 2] >> 2);
    for (i = 0; i < 256; ++i) {
        long best = 1000000L;
        for (j = 0; j < 16; ++j) {
            long r = dwm_palette[i * 3] - dwm_palette[j * 3];
            long g = dwm_palette[i * 3 + 1] - dwm_palette[j * 3 + 1];
            long b = dwm_palette[i * 3 + 2] - dwm_palette[j * 3 + 2];
            long distance = 3 * r * r + 4 * g * g + 2 * b * b;
            if (distance < best) {
                best = distance;
                lut[i] = (uint8_t)j;
            }
        }
    }
    lut[255] = 15;                                     /* white, whatever entry 7 or 15 holds */
    lut_in_use = lut;
}

/* LVGL draws into a strip of this many lines: a whole frame of bytes would not fit a 1 MB Amiga. */
#define STRIP 32

static void convert(const uint8_t *row, int x1, int x2, int y)
{
    struct BitMap *bitmap = screen->RastPort.BitMap;
    uint8_t *plane[8];
    int p;
    for (p = 0; p < depth; ++p)
        plane[p] = (uint8_t *)bitmap->Planes[p] + (ULONG)y * bitmap->BytesPerRow + (x1 >> 3);
    c2p_row(row, plane, x2 - x1 + 1, depth, lut_in_use);
}

static void flush(lv_disp_drv_t *driver, const lv_area_t *area, lv_color_t *colours)
{
    int y, width = area->x2 - area->x1 + 1;
    for (y = area->y1; y <= area->y2; ++y, colours += width) convert((const uint8_t *)colours, area->x1, area->x2, y);
    lv_disp_flush_ready(driver);
}

/* Chunky-to-planar works on whole bytes. */
static void round_area(lv_disp_drv_t *driver, lv_area_t *area)
{
    (void)driver;
    area->x1 &= ~7;
    area->x2 |= 7;
}

/* A program's 1-bit rows, white on black. */
void dwm_video_copy_row(unsigned short y, unsigned short first_byte, const unsigned char *source, unsigned bytes)
{
    struct BitMap *bitmap = screen->RastPort.BitMap;
    int p;
    if (y >= dwm_video_height || first_byte + bytes > dwm_video_width / 8u) return;
    for (p = 0; p < depth; ++p)
        memcpy((uint8_t *)bitmap->Planes[p] + (ULONG)y * bitmap->BytesPerRow + first_byte, source, bytes);
}

/* For screen dumps of test scripts: the palette indices of a line. */
void dwm_video_read_indices(unsigned short y, unsigned short page, unsigned char *line)
{
    struct BitMap *bitmap = screen->RastPort.BitMap;
    uint8_t *plane[8];
    int p;
    (void)page;
    for (p = 0; p < depth; ++p) plane[p] = (uint8_t *)bitmap->Planes[p] + (ULONG)y * bitmap->BytesPerRow;
    p2c_row(plane, line, dwm_video_width, depth);
}

void dwm_video_shutdown(void) { }

/* ---- gui.h --------------------------------------------------------------------------------------------------- */

static void mouse_read(lv_indev_drv_t *driver, lv_indev_data_t *data)
{
    const GuiMouseState *now = injecting ? &injected : &mouse;
    (void)driver;
    data->point.x = (lv_coord_t)now->x;
    data->point.y = (lv_coord_t)now->y;
    data->state = (now->buttons & GUI_MOUSE_LEFT) ? LV_INDEV_STATE_PRESSED : LV_INDEV_STATE_RELEASED;
}

unsigned short gui_initialize(void)
{
    ULONG pixels;
    lv_obj_t *pointer;
    lv_indev_t *indev;

    IntuitionBase = (struct IntuitionBase *)OpenLibrary("intuition.library", 0);
    if (IntuitionBase == NULL) return GUI_ERROR;
    if (GfxBase->LibNode.lib_Version >= 39) SetChipRev(SETCHIPREV_BEST);
    if (IntuitionBase->LibNode.lib_Version >= 39) {
        ULONG error = 0;
        screen = OpenScreenTags(NULL, SA_Width, dwm_video_width, SA_Height, dwm_video_height, SA_Depth, depth,
                                SA_DisplayID, interlace ? 0x8004UL : 0x8000UL, SA_Type, CUSTOMSCREEN, SA_Quiet, TRUE,
                                SA_ShowTitle, FALSE, SA_ErrorCode, (ULONG)&error, TAG_DONE);
    } else {
        struct NewScreen wanted;
        memset(&wanted, 0, sizeof wanted);
        wanted.Width = (WORD)dwm_video_width;
        wanted.Height = (WORD)dwm_video_height;
        wanted.Depth = (WORD)depth;
        wanted.BlockPen = 1;
        wanted.ViewModes = (UWORD)(HIRES | (interlace ? LACE : 0));
        wanted.Type = CUSTOMSCREEN | SCREENQUIET;
        screen = OpenScreen(&wanted);
    }
    if (screen == NULL) return GUI_ERROR;
    ShowTitle(screen, FALSE);
    {
        struct NewWindow wanted;
        memset(&wanted, 0, sizeof wanted);
        wanted.Width = (WORD)dwm_video_width;
        wanted.Height = (WORD)dwm_video_height;
        wanted.IDCMPFlags = IDCMP_MOUSEMOVE | IDCMP_MOUSEBUTTONS | IDCMP_VANILLAKEY | IDCMP_RAWKEY;
        wanted.Flags = WFLG_BORDERLESS | WFLG_BACKDROP | WFLG_ACTIVATE | WFLG_REPORTMOUSE | WFLG_RMBTRAP;
        wanted.Screen = screen;
        wanted.Type = CUSTOMSCREEN;
        window = OpenWindow(&wanted);
    }
    if (window == NULL) return GUI_ERROR;
    blank_pointer = AllocMem(12, MEMF_CHIP | MEMF_CLEAR);      /* Panels draws its own pointer */
    if (blank_pointer != NULL) SetPointer(window, blank_pointer, 1, 16, 0, 0);

    pixels = (ULONG)dwm_video_width * STRIP;
    chunky = AllocMem(pixels, MEMF_FAST | MEMF_CLEAR);
    if (chunky == NULL) chunky = AllocMem(pixels, MEMF_ANY | MEMF_CLEAR);
    if (chunky == NULL) return GUI_ERROR;

    lv_init();
    lv_disp_draw_buf_init(&draw_buffer, chunky, NULL, pixels);
    lv_disp_drv_init(&display_driver);
    display_driver.hor_res = (lv_coord_t)dwm_video_width;
    display_driver.ver_res = (lv_coord_t)dwm_video_height;
    display_driver.draw_buf = &draw_buffer;
    display_driver.flush_cb = flush;
    display_driver.rounder_cb = round_area;
    lv_disp_drv_register(&display_driver);

    lv_indev_drv_init(&mouse_driver);
    mouse_driver.type = LV_INDEV_TYPE_POINTER;
    mouse_driver.read_cb = mouse_read;
    indev = lv_indev_drv_register(&mouse_driver);
    pointer = lv_obj_create(lv_layer_sys());                     /* dwm_cursor.c gives it its shapes */
    lv_indev_set_cursor(indev, pointer);
    return GUI_OK;
}

void gui_shutdown(void)
{
    if (window != NULL) {
        ClearPointer(window);
        CloseWindow(window);
        window = NULL;
    }
    if (screen != NULL) CloseScreen(screen);
    screen = NULL;
    if (chunky != NULL) FreeMem(chunky, (ULONG)dwm_video_width * STRIP);
    chunky = NULL;
    if (blank_pointer != NULL) FreeMem(blank_pointer, 12);
    blank_pointer = NULL;
}

static void push_key(unsigned scan, unsigned character)
{
    if (key_count < 32) keys[(key_head + key_count++) % 32] = (scan << 8) | character;
}

/* Amiga raw keys as the PC's scan codes: cursor keys, F1..F10, Delete, Help (as F1), Alt+F4. */
static void raw_key(UWORD code, UWORD qualifier)
{
    if (code & 0x80) return;
    if (code == 0x4C) push_key(0x48, 0);
    else if (code == 0x4D) push_key(0x50, 0);
    else if (code == 0x4F) push_key(0x4B, 0);
    else if (code == 0x4E) push_key(0x4D, 0);
    else if (code >= 0x50 && code <= 0x59) {
        if (code == 0x53 && (qualifier & (IEQUALIFIER_LALT | IEQUALIFIER_RALT))) push_key(0x6B, 0);
        else push_key(0x3B + (code - 0x50), 0);
    } else if (code == 0x5F) push_key(0x3B, 0);
}

static void poll_input(void)
{
    struct IntuiMessage *message;
    if (window == NULL) return;
    while ((message = (struct IntuiMessage *)GetMsg(window->UserPort)) != NULL) {
        ULONG kind = message->Class;
        UWORD code = message->Code, qualifier = message->Qualifier;
        WORD x = message->MouseX, y = message->MouseY;
        ReplyMsg((struct Message *)message);
        if (kind == IDCMP_MOUSEMOVE || kind == IDCMP_MOUSEBUTTONS) {
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            mouse.x = (unsigned short)(x < dwm_video_width ? x : dwm_video_width - 1);
            mouse.y = (unsigned short)(y < dwm_video_height ? y : dwm_video_height - 1);
            if (code == SELECTDOWN) mouse.buttons |= GUI_MOUSE_LEFT;
            else if (code == SELECTUP) mouse.buttons &= ~GUI_MOUSE_LEFT;
            else if (code == MENUDOWN) mouse.buttons |= GUI_MOUSE_RIGHT;
            else if (code == MENUUP) mouse.buttons &= ~GUI_MOUSE_RIGHT;
        } else if (kind == IDCMP_VANILLAKEY) {
            if (code == 127) push_key(0x53, 0);
            else push_key(0, code & 0xFF);
        } else if (kind == IDCMP_RAWKEY) {
            raw_key(code, qualifier);
        }
    }
}

unsigned short gui_mouse_poll(GuiMouseState *state)
{
    poll_input();
    *state = injecting ? injected : mouse;
    return GUI_OK;
}

void gui_mouse_inject(const GuiMouseState *state)
{
    injecting = state != NULL;
    if (state != NULL) injected = *state;
}

unsigned short gui_visible_page(void) { return 0; }
void gui_set_escape_exits(unsigned short enabled) { (void)enabled; }

/* ---- bios.h --------------------------------------------------------------------------------------------------- */

unsigned _bios_keybrd(unsigned service)
{
    unsigned key;
    poll_input();
    if (key_count == 0) return 0;
    key = keys[key_head];
    if (service == _KEYBRD_READ) {
        key_head = (key_head + 1) % 32;
        --key_count;
    }
    return key != 0 ? key : 1;
}

int _bios_timeofday(int service, long *ticks)
{
    struct DateStamp stamp;
    unsigned long seconds;
    (void)service;
    DateStamp(&stamp);
    seconds = (unsigned long)stamp.ds_Minute * 60UL + (unsigned long)stamp.ds_Tick / 50UL;
    *ticks = (long)((seconds * 182UL + 9UL) / 10UL);
    return 0;
}

/* ---- memory ----------------------------------------------------------------------------------------------------- */

unsigned long dwm_free_memory(void) { return AvailMem(0); }
unsigned long dwm_run_time_counter(void) { return xTaskGetTickCount(); }

void dwm_memory_initialize(void) { }
void dwm_memory_shutdown(void) { }
void dwm_memory_map(const DwmSlot *slot) { (void)slot; }
int dwm_ems_present(void) { return 0; }
void dwm_ems_status(unsigned *total_pages, unsigned *free_pages, unsigned *frame) { *total_pages = *free_pages = *frame = 0; }

void dwm_memory_open(DwmSlot *slot)
{
    memset(slot->blocks, 0, sizeof slot->blocks);
    slot->heap_bytes = 0;
    slot->ems_used = 0;
    slot->ems_handle = -1;
}

void dwm_memory_close(DwmSlot *slot)
{
    int i;
    for (i = 0; i < DWM_SLOT_BLOCKS; ++i)
        if (slot->blocks[i] != NULL) {
            vPortFree(slot->blocks[i]);
            slot->blocks[i] = NULL;
        }
    slot->heap_bytes = 0;
}

void *dwm_memory_alloc(DwmSlot *slot, unsigned size)
{
    int i;
    for (i = 0; i < DWM_SLOT_BLOCKS; ++i)
        if (slot->blocks[i] == NULL) {
            slot->blocks[i] = pvPortMalloc(size);
            if (slot->blocks[i] != NULL) slot->heap_bytes += size;
            return slot->blocks[i];
        }
    return NULL;
}

/* ---- sound: two Paula channels through audio.device ------------------------------------------------------------- */

static struct MsgPort *audio_port;
static struct IOAudio *audio_open, *voices[2];
static int sounding[2];
static BYTE *wave;                              /* 32 samples of square wave, then 256 of noise */
static const unsigned short octave8_hz[12] = { 2093, 2217, 2349, 2489, 2637, 2794, 2960, 3136, 3322, 3520, 3729, 3951 };

/* The DOS desktop's music player is not part of the Amiga edition yet: nothing to halt, release or report. */
void (*dwm_music_halt)(void);
void (*dwm_music_released)(DwmSlot *slot);
void (*dwm_music_report)(void *file);

int dwm_sound_cards(void) { return 1; }
const char *dwm_sound_name(int card) { (void)card; return "Paula"; }
int dwm_sound_available(int card) { return card == 0; }
void dwm_sound_select(int card) { (void)card; dwm_settings.sound_card = 0; }

void dwm_sound_initialize(void)
{
    static UBYTE channels[] = { 3, 5, 10, 12 };           /* one left and one right */
    int i;
    unsigned seed = 12345;
    dwm_settings.sound_card = 0;
    wave = AllocMem(288, MEMF_CHIP);
    audio_port = CreatePort(NULL, 0);
    if (wave == NULL || audio_port == NULL) return;
    for (i = 0; i < 32; ++i) wave[i] = (BYTE)(i < 16 ? 90 : -90);
    for (i = 32; i < 288; ++i) {
        seed = seed * 25173u + 13849u;
        wave[i] = (BYTE)((seed >> 8) & 0x7F) - 64;
    }
    audio_open = (struct IOAudio *)CreateExtIO(audio_port, sizeof *audio_open);
    if (audio_open == NULL) return;
    audio_open->ioa_Request.io_Message.mn_Node.ln_Pri = 0;
    audio_open->ioa_Data = channels;
    audio_open->ioa_Length = sizeof channels;
    if (OpenDevice("audio.device", 0, (struct IORequest *)audio_open, 0) != 0) {
        DeleteExtIO((struct IORequest *)audio_open);
        audio_open = NULL;
        return;
    }
    for (i = 0; i < 2; ++i) {
        ULONG unit = (ULONG)audio_open->ioa_Request.io_Unit & (i == 0 ? 9UL : 6UL);
        voices[i] = (struct IOAudio *)CreateExtIO(audio_port, sizeof *voices[i]);
        if (voices[i] != NULL) {
            *voices[i] = *audio_open;
            voices[i]->ioa_Request.io_Unit = (struct Unit *)unit;
        }
    }
}

static void note_off(int voice)
{
    if (!sounding[voice]) return;
    AbortIO((struct IORequest *)voices[voice]);
    WaitIO((struct IORequest *)voices[voice]);
    sounding[voice] = 0;
}

static void note_on(int voice, int note, int noise)
{
    struct IOAudio *request = voices[voice];
    unsigned long hz, period, clock = 3546895UL;
    int octave;
    if (request == NULL) return;
    note_off(voice);
    if (note <= 0) return;
    octave = note / 12;
    hz = octave8_hz[note % 12];
    hz = octave >= 8 ? hz << (octave - 8) : hz >> (8 - octave);
    if (hz < 40) hz = 40;
    if (hz > 2000) hz = 2000;
    period = clock / (hz * 32UL);
    if (period < 124) period = 124;
    request->ioa_Request.io_Command = CMD_WRITE;
    request->ioa_Request.io_Flags = ADIOF_PERVOL;
    request->ioa_Data = (UBYTE *)(noise ? wave + 32 : wave);
    request->ioa_Length = noise ? 256 : 32;
    request->ioa_Period = (UWORD)period;
    request->ioa_Volume = 40;
    request->ioa_Cycles = 0;                              /* until stopped */
    BeginIO((struct IORequest *)request);
    sounding[voice] = 1;
}

void dwm_sound_shutdown(void)
{
    int i;
    for (i = 0; i < 2; ++i) {
        if (voices[i] != NULL) {
            note_off(i);
            DeleteExtIO((struct IORequest *)voices[i]);
            voices[i] = NULL;
        }
    }
    if (audio_open != NULL) {
        CloseDevice((struct IORequest *)audio_open);
        DeleteExtIO((struct IORequest *)audio_open);
        audio_open = NULL;
    }
    if (audio_port != NULL) DeletePort(audio_port);
    audio_port = NULL;
    if (wave != NULL) FreeMem(wave, 288);
    wave = NULL;
}

void dwm_tone(int voice, int note, int noise)
{
    static int last_note[2];
    static DwmSlot *owner;
    DwmSlot *self = dwm_self();
    DwmWindow *top = dwm_top_window();

    /* The focused program only; a program that loses the focus is silenced by the next one. */
    if (self != NULL && (top == NULL || top->slot != self)) return;
    if (!dwm_settings.sound) note = 0;
    voice &= 1;
    if (self != owner) {
        last_note[0] = last_note[1] = -1;
        owner = self;
    }
    if (last_note[voice] == note && !noise) return;
    last_note[voice] = note;
    note_on(voice, note, noise);
}

void dwm_beep(void)
{
    if (!dwm_settings.sound) return;
    note_on(1, 81, 0);
    dwm_sleep(80);
    note_on(1, 0, 0);
}

void dwm_sound_test(void)
{
    static const int notes[3] = { 60, 64, 67 };
    int i;
    for (i = 0; i < 3; ++i) {
        note_on(0, notes[i], 0);
        dwm_sleep(160);
        note_on(0, 0, 0);
    }
}
