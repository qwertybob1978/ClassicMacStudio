/* retro_wb - Workbench windows, menus, events, pens and requesters. See retro_wb.h. Intuition and graphics V33. */
#include <devices/inputevent.h>
#include <devices/conunit.h>
#include <dos/dos.h>
#include <exec/io.h>
#include <exec/memory.h>
#include <graphics/gfxbase.h>
#include <graphics/text.h>
#include <proto/console.h>
#include <proto/dos.h>
#include <proto/exec.h>
#include <proto/graphics.h>
#include <proto/intuition.h>
#include <string.h>
#include "retro_wb.h"

struct IntuitionBase *IntuitionBase;
struct GfxBase *GfxBase;
struct Device *ConsoleDevice;

static struct IOStdReq console_io;
static unsigned char console_open;
static unsigned char users;
static struct TextAttr topaz = { (STRPTR)"topaz.font", 8, 0, FPF_ROMFONT };

#define MAX_MENUS 8
#define MAX_ITEMS 48
typedef struct MenuStrip
{
    struct Menu menu[MAX_MENUS];
    struct MenuItem item[MAX_ITEMS];
    struct IntuiText text[MAX_ITEMS];
    int id[MAX_ITEMS];
    int menu_first[MAX_MENUS];
    int menus;
} MenuStrip;

#ifdef RWB_HIRES_SCREEN
static struct Screen *own_screen;    /* see open_own_screen() */
#else
#define own_screen ((struct Screen *)0)
#endif

static int open_libraries(void)
{
    if (!IntuitionBase) IntuitionBase = (struct IntuitionBase *)OpenLibrary((CONST_STRPTR)"intuition.library", 33);
    if (!GfxBase) GfxBase = (struct GfxBase *)OpenLibrary((CONST_STRPTR)"graphics.library", 33);
    if (!console_open && OpenDevice((CONST_STRPTR)"console.device", -1, (struct IORequest *)&console_io, 0) == 0) {
        ConsoleDevice = console_io.io_Device;
        console_open = 1;
    }
    return IntuitionBase && GfxBase;
}

static void close_libraries(void)
{
    if (users) return;
#ifdef RWB_HIRES_SCREEN
    if (own_screen) { CloseScreen(own_screen); own_screen = 0; }
#endif
    if (console_open) { CloseDevice((struct IORequest *)&console_io); console_open = 0; }
    if (GfxBase) { CloseLibrary((struct Library *)GfxBase); GfxBase = 0; }
    if (IntuitionBase) { CloseLibrary((struct Library *)IntuitionBase); IntuitionBase = 0; }
}

#ifdef RWB_HIRES_SCREEN
/* The high-resolution editions need 640 x 512 (PAL hires interlaced). When the Workbench is lower, the program opens its
 * own public screen of that size (with the Workbench's look) and its windows go there. Kickstart 2.0 or newer. */
static void open_own_screen(void)
{
    static UWORD pens[] = { (UWORD)~0 };
    struct Screen info;
    if (own_screen || IntuitionBase->LibNode.lib_Version < 36) return;
    if (GetScreenData((APTR)&info, sizeof info, WBENCHSCREEN, 0) && info.Width >= 640 && info.Height >= 400) return;
    own_screen = OpenScreenTags(0, SA_Width, 640, SA_Height, 512, SA_Depth, GfxBase->ChipRevBits0 & GFXF_AA_ALICE ? 5 : 4,
                                SA_DisplayID, 0x00029004UL /* PAL | HIRESLACE */, SA_Title, (ULONG)"ClassicStudio high resolution",
                                SA_Pens, (ULONG)pens, SA_SharePens, TRUE, TAG_DONE);
}
#endif

int rwb_screen_info(short *width, short *height, short *depth, short *title_height, short *border_x, short *border_bottom)
{
    struct Screen info;
    if (!open_libraries()) return 0;
#ifdef RWB_HIRES_SCREEN
    open_own_screen();
#endif
    if (!GetScreenData((APTR)&info, sizeof info, own_screen ? CUSTOMSCREEN : WBENCHSCREEN, own_screen)) return 0;
    if (width) *width = info.Width;
    if (height) *height = info.Height;
    if (depth) *depth = info.BitMap.Depth;
    if (title_height) *title_height = (short)(info.WBorTop + (info.Font ? info.Font->ta_YSize : 8) + 1);
    if (border_x) *border_x = info.WBorLeft;
    if (border_bottom) *border_bottom = info.WBorBottom;
    return 1;
}

void rwb_pen_rgb(const RwbWindow *w, int pen, unsigned char *r, unsigned char *g, unsigned char *b)
{
    ULONG rgb = GetRGB4(w->screen->ViewPort.ColorMap, pen);
    *r = (unsigned char)(((rgb >> 8) & 15) * 17);
    *g = (unsigned char)(((rgb >> 4) & 15) * 17);
    *b = (unsigned char)((rgb & 15) * 17);
}

int rwb_match_pen(const RwbWindow *w, int r, int g, int b)
{
    int i, best = 0, count = w->colors > 32 ? 32 : w->colors;
    long distance = 0x7FFFFFFF;
    for (i = 0; i < count; ++i) {
        unsigned char pr, pg, pb;
        long d, dr, dg, db;
        rwb_pen_rgb(w, i, &pr, &pg, &pb);
        dr = pr - r; dg = pg - g; db = pb - b;
        d = 3 * dr * dr + 6 * dg * dg + db * db;
        if (d < distance) { distance = d; best = i; }
    }
    return best;
}

static void read_pens(RwbWindow *w)
{
    RwbPens *p = &w->pens;
    p->background = 0; p->text = 1; p->shine = 1; p->shadow = 2; p->fill = 3; p->filltext = 1;
#ifndef __KICK13__             /* the 1.3 build uses the 1.3 headers, which have no DrawInfo calls */
    if (IntuitionBase->LibNode.lib_Version >= 36) {
        struct DrawInfo *info = GetScreenDrawInfo(w->screen);
        if (info) {
            p->background = info->dri_Pens[BACKGROUNDPEN];
            p->text = info->dri_Pens[TEXTPEN];
            p->shine = info->dri_Pens[SHINEPEN];
            p->shadow = info->dri_Pens[SHADOWPEN];
            p->fill = info->dri_Pens[FILLPEN];
            p->filltext = info->dri_Pens[FILLTEXTPEN];
            FreeScreenDrawInfo(w->screen, info);
        }
    }
#endif
    p->paper = (unsigned char)rwb_match_pen(w, 255, 255, 255);
    p->ink = (unsigned char)rwb_match_pen(w, 0, 0, 0);
    p->accent = (unsigned char)rwb_match_pen(w, 60, 110, 220);
    if (p->accent == p->paper || p->accent == p->ink) p->accent = p->fill;
    p->error = (unsigned char)rwb_match_pen(w, 230, 110, 20);
    if (p->error == p->paper) p->error = p->ink;
}

/* ---- menus ------------------------------------------------------------- */

static MenuStrip *build_menus(const RwbMenuItem *table, struct Screen *screen)
{
    MenuStrip *s = (MenuStrip *)AllocMem(sizeof(MenuStrip), MEMF_PUBLIC | MEMF_CLEAR);
    int i, n = 0, m = -1, x = 2, row = 0, start = 0, widest = 0;
    if (!s) return 0;
    for (i = 0; ; ++i) {
        const RwbMenuItem *e = &table[i];
        if (!e->label || e->id == -1) {
            /* give the finished menu one common item width */
            int k;
            for (k = start; k < n; ++k) s->item[k].Width = (WORD)widest;
            if (!e->label || m + 1 >= MAX_MENUS) break;
            ++m;
            s->menu[m].LeftEdge = (WORD)x;
            s->menu[m].Width = (WORD)(strlen(e->label) * 8 + 16);
            s->menu[m].Height = 10;
            s->menu[m].Flags = MENUENABLED;
            s->menu[m].MenuName = (BYTE *)e->label;
            if (m) s->menu[m - 1].NextMenu = &s->menu[m];
            x += s->menu[m].Width;
            start = n; row = 0; widest = 0;
            continue;
        }
        if (m < 0 || n >= MAX_ITEMS) continue;
        s->text[n].FrontPen = screen->DetailPen;
        s->text[n].BackPen = screen->BlockPen;
        s->text[n].DrawMode = JAM1;
        s->text[n].LeftEdge = 2;
        s->text[n].TopEdge = 1;
        s->text[n].ITextFont = &topaz;
        s->text[n].IText = (UBYTE *)e->label;
        s->item[n].TopEdge = (WORD)(row * 10);
        s->item[n].Height = 10;
        s->item[n].Flags = ITEMTEXT | HIGHCOMP | (e->id > 0 ? ITEMENABLED : 0) | (e->key ? COMMSEQ : 0);
        s->item[n].ItemFill = (APTR)&s->text[n];
        s->item[n].Command = e->key;
        s->id[n] = e->id;
        if (row) s->item[n - 1].NextItem = &s->item[n];
        else s->menu[m].FirstItem = &s->item[n];
        {
            int width = (int)strlen(e->label) * 8 + 8 + (e->key ? 40 : 0);
            if (width > widest) widest = width;
        }
        ++row; ++n;
    }
    s->menus = m + 1;
    return s;
}

static int menu_id(RwbWindow *w, UWORD code)
{
    MenuStrip *s = (MenuStrip *)w->menus;
    struct MenuItem *item = ItemAddress(&s->menu[0], code);
    w->pending_menu = item ? item->NextSelect : MENUNULL;
    return item ? s->id[item - s->item] : 0;
}

/* ---- window ------------------------------------------------------------ */

static void update_size(RwbWindow *w)
{
    w->left = w->window->BorderLeft;
    w->top = w->window->BorderTop;
    w->width = (short)(w->window->Width - w->window->BorderLeft - w->window->BorderRight);
    w->height = (short)(w->window->Height - w->window->BorderTop - w->window->BorderBottom);
}

RwbWindow *rwb_open(const RwbSpec *spec)
{
    RwbWindow *w;
    struct NewWindow nw;
    short sw, sh, depth, th, bx, bb, width, height;

    if (!rwb_screen_info(&sw, &sh, &depth, &th, &bx, &bb)) { close_libraries(); return 0; }
    w = (RwbWindow *)AllocMem(sizeof(RwbWindow), MEMF_PUBLIC | MEMF_CLEAR);
    if (!w) { close_libraries(); return 0; }
    ++users;

    width = (short)(spec->width ? spec->width + 2 * bx : sw);
    height = (short)(spec->height ? spec->height + th + bb : sh - th);
    if (spec->flags & RWB_SIZABLE) width = width > sw ? sw : width;
    if (width > sw) width = sw;
    if (height > sh) height = sh;

    memset(&nw, 0, sizeof nw);
    nw.LeftEdge = (WORD)((sw - width) / 2);
    nw.TopEdge = (WORD)(sh - height >= th ? th : sh - height);
    nw.Width = width;
    nw.Height = height;
    nw.DetailPen = (UBYTE)-1;
    nw.BlockPen = (UBYTE)-1;
    nw.Title = (UBYTE *)spec->title;
    nw.IDCMPFlags = IDCMP_CLOSEWINDOW | IDCMP_RAWKEY | IDCMP_MOUSEBUTTONS | IDCMP_MENUPICK | IDCMP_REFRESHWINDOW |
                    IDCMP_ACTIVEWINDOW | IDCMP_INACTIVEWINDOW | IDCMP_NEWSIZE;
    nw.Flags = WFLG_DRAGBAR | WFLG_DEPTHGADGET | WFLG_CLOSEGADGET | WFLG_ACTIVATE | WFLG_SIMPLE_REFRESH;
    if (spec->flags & RWB_MOUSEMOVE) { nw.IDCMPFlags |= IDCMP_MOUSEMOVE; nw.Flags |= WFLG_REPORTMOUSE; }
    if (spec->flags & RWB_SIZABLE) {
        nw.Flags |= WFLG_SIZEGADGET | WFLG_SIZEBBOTTOM;
        nw.MinWidth = (WORD)(spec->min_width ? spec->min_width + 2 * bx : width);
        nw.MinHeight = (WORD)(spec->min_height ? spec->min_height + th + 10 : height);
        if (nw.MinWidth > width) nw.MinWidth = width;
        if (nw.MinHeight > height) nw.MinHeight = height;
        nw.MaxWidth = (UWORD)sw;
        nw.MaxHeight = (UWORD)sh;
    }
    nw.Type = WBENCHSCREEN;
    if (own_screen) {
        nw.Type = CUSTOMSCREEN;
        nw.Screen = own_screen;
    }
    w->window = OpenWindow(&nw);
    if (!w->window) { rwb_close(w); return 0; }
    w->screen = w->window->WScreen;
    w->rp = w->window->RPort;
    w->colors = (short)(depth >= 8 ? 256 : 1 << depth);
    w->pending_menu = MENUNULL;
    w->active = 1;
    w->font = OpenFont(&topaz);
    if (w->font) SetFont(w->rp, w->font);
    SetDrMd(w->rp, JAM1);      /* a window starts in JAM2; Text() calls of the program draw glyphs only */
    update_size(w);
    read_pens(w);
    if (spec->menu) {
        w->menus = (struct Menu *)build_menus(spec->menu, w->screen);
        if (w->menus) SetMenuStrip(w->window, &((MenuStrip *)w->menus)->menu[0]);
    }
    return w;
}

void rwb_close(RwbWindow *w)
{
    if (!w) return;
    if (w->window) {
        if (w->menus) ClearMenuStrip(w->window);
        CloseWindow(w->window);
    }
    if (w->menus) FreeMem(w->menus, sizeof(MenuStrip));
    if (w->font) CloseFont(w->font);
    FreeMem(w, sizeof(RwbWindow));
    --users;
    close_libraries();
}

void rwb_set_title(RwbWindow *w, const char *title)
{
    SetWindowTitles(w->window, (UBYTE *)title, (UBYTE *)-1);
}

void rwb_wait(RwbWindow *w)
{
    if (w->pending_menu == MENUNULL) WaitPort(w->window->UserPort);
}

/* The character of a raw key with the user's keymap, 0 when it has none. */
static unsigned char key_char(UWORD code, UWORD qualifier, APTR address)
{
    struct InputEvent event;
    char buffer[8];
    if (!console_open) return 0;
    memset(&event, 0, sizeof event);
    event.ie_Class = IECLASS_RAWKEY;
    event.ie_Code = code;
    event.ie_Qualifier = qualifier;
    if (address) event.ie_position.ie_addr = *(APTR *)address;   /* dead key state */
    return RawKeyConvert(&event, (STRPTR)buffer, sizeof buffer, 0) == 1 ? (unsigned char)buffer[0] : 0;
}

int rwb_next_event(RwbWindow *w, RwbEvent *event)
{
    struct IntuiMessage *message;
    memset(event, 0, sizeof *event);
    for (;;) {
        ULONG kind;
        UWORD code, qualifier;
        APTR address;
        if (w->pending_menu != MENUNULL) {
            event->id = menu_id(w, w->pending_menu);
            if (event->id > 0) { event->type = RWB_EV_MENU; return 1; }
            continue;
        }
        message = (struct IntuiMessage *)GetMsg(w->window->UserPort);
        if (!message) return 0;
        kind = message->Class;
        code = message->Code;
        qualifier = message->Qualifier;
        address = message->IAddress;
        event->x = (short)(message->MouseX - w->left);
        event->y = (short)(message->MouseY - w->top);
        event->qualifier = qualifier;
        if (kind == IDCMP_RAWKEY && !(code & IECODE_UP_PREFIX)) event->ascii = key_char(code, qualifier, address);
        ReplyMsg((struct Message *)message);
        switch (kind) {
        case IDCMP_CLOSEWINDOW: event->type = RWB_EV_CLOSE; return 1;
        case IDCMP_RAWKEY:
            if (code & IECODE_UP_PREFIX || code >= 0x60) break;   /* releases and qualifier keys */
            event->type = RWB_EV_KEY;
            event->raw = (unsigned char)code;
            if (code == RWB_KEY_DEL || (code >= RWB_KEY_UP && code <= 0x59) || code == RWB_KEY_HELP) event->ascii = 0;
            return 1;
        case IDCMP_MOUSEBUTTONS:
            event->type = (code & IECODE_UP_PREFIX) ? RWB_EV_MOUSEUP : RWB_EV_MOUSEDOWN;
            event->button = (code & ~IECODE_UP_PREFIX) == IECODE_RBUTTON ? 2 : 1;
            return 1;
        case IDCMP_MOUSEMOVE: event->type = RWB_EV_MOVE; return 1;
        case IDCMP_MENUPICK: w->pending_menu = code; break;
        case IDCMP_REFRESHWINDOW:
            /* The caller redraws everything, so the damage list only has to be cleared. */
            BeginRefresh(w->window);
            EndRefresh(w->window, TRUE);
            event->type = RWB_EV_REFRESH;
            return 1;
        case IDCMP_NEWSIZE: update_size(w); event->type = RWB_EV_RESIZE; return 1;
        case IDCMP_ACTIVEWINDOW: w->active = 1; event->type = RWB_EV_ACTIVE; return 1;
        case IDCMP_INACTIVEWINDOW: w->active = 0; event->type = RWB_EV_INACTIVE; return 1;
        default: break;
        }
    }
}

/* ---- drawing ----------------------------------------------------------- */

void rwb_fill(RwbWindow *w, short x, short y, short width, short height, int pen)
{
    short x2 = (short)(x + width), y2 = (short)(y + height);
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x2 > w->width) x2 = w->width;
    if (y2 > w->height) y2 = w->height;
    if (x2 <= x || y2 <= y) return;
    SetAPen(w->rp, pen);
    RectFill(w->rp, w->left + x, w->top + y, w->left + x2 - 1, w->top + y2 - 1);
}

void rwb_text(RwbWindow *w, short x, short y, const char *text, int length, int pen, int paper)
{
    if (x < 0 || y < 0 || y + 8 > w->height) return;
    if (length > (w->width - x) / 8) length = (w->width - x) / 8;
    if (length <= 0) return;
    SetAPen(w->rp, pen);
    SetBPen(w->rp, paper);
    SetDrMd(w->rp, JAM2);
    Move(w->rp, w->left + x, w->top + y + 6);
    Text(w->rp, (STRPTR)text, length);
    SetDrMd(w->rp, JAM1);
}

void rwb_box(RwbWindow *w, short x, short y, short width, short height, int raised)
{
    int light = raised ? w->pens.shine : w->pens.shadow;
    int dark = raised ? w->pens.shadow : w->pens.shine;
    rwb_fill(w, x, y, width, 1, light);
    rwb_fill(w, x, y, 1, height, light);
    rwb_fill(w, x, (short)(y + height - 1), width, 1, dark);
    rwb_fill(w, (short)(x + width - 1), y, 1, height, dark);
}

char *rwb_append(char *end, const char *text, int limit)
{
    while (*text && limit-- > 0) *end++ = *text++;
    *end = 0;
    return end;
}

char *rwb_append_number(char *end, unsigned long value)
{
    char digits[12];
    int n = 0;
    do { digits[n++] = (char)('0' + value % 10); value /= 10; } while (value);
    while (n) *end++ = digits[--n];
    *end = 0;
    return end;
}

/* ---- requesters -------------------------------------------------------- */

#define BUTTON_MAX 4
typedef struct Buttons
{
    const char *label[BUTTON_MAX];
    short length[BUTTON_MAX], x[BUTTON_MAX], width[BUTTON_MAX];
    short y, count;
} Buttons;

static void buttons_layout(Buttons *b, const char *list, short width, short y)
{
    short total = 0, i, x, gap;
    b->count = 0;
    b->y = y;
    while (*list && b->count < BUTTON_MAX) {
        const char *end = strchr(list, '|');
        short n = (short)(end ? end - list : (long)strlen(list));
        b->label[b->count] = list;
        b->length[b->count] = n;
        b->width[b->count] = (short)(n * 8 + 16);
        total = (short)(total + b->width[b->count]);
        ++b->count;
        list += n + (end ? 1 : 0);
    }
    gap = (short)((width - total) / (b->count + 1));
    x = gap;
    for (i = 0; i < b->count; ++i) { b->x[i] = x; x = (short)(x + b->width[i] + gap); }
}

static void buttons_draw(RwbWindow *w, const Buttons *b)
{
    short i;
    for (i = 0; i < b->count; ++i) {
        rwb_fill(w, b->x[i], b->y, b->width[i], 14, w->pens.background);
        rwb_box(w, b->x[i], b->y, b->width[i], 14, 1);
        rwb_text(w, (short)(b->x[i] + 8), (short)(b->y + 3), b->label[i], b->length[i], w->pens.text, w->pens.background);
    }
}

static int buttons_hit(const Buttons *b, short x, short y)
{
    short i;
    if (y < b->y || y >= b->y + 14) return -1;
    for (i = 0; i < b->count; ++i) if (x >= b->x[i] && x < b->x[i] + b->width[i]) return i;
    return -1;
}

static RwbWindow *requester_open(RwbWindow *parent, const char *title, short width, short height)
{
    RwbSpec spec;
    memset(&spec, 0, sizeof spec);
    spec.title = title;
    spec.width = width;
    spec.height = height;
    if (parent && parent->menus) ClearMenuStrip(parent->window);
    return rwb_open(&spec);
}

static void requester_close(RwbWindow *parent, RwbWindow *r)
{
    rwb_close(r);
    if (parent && parent->menus) SetMenuStrip(parent->window, &((MenuStrip *)parent->menus)->menu[0]);
    if (parent) ActivateWindow(parent->window);
}

static void message_draw(RwbWindow *r, const char *text, const Buttons *buttons)
{
    short y = 8;
    rwb_fill(r, 0, 0, r->width, r->height, r->pens.background);
    while (*text) {
        const char *end = strchr(text, '\n');
        short n = (short)(end ? end - text : (long)strlen(text));
        rwb_text(r, 8, y, text, n, r->pens.text, r->pens.background);
        y = (short)(y + 10);
        text += n + (end ? 1 : 0);
    }
    buttons_draw(r, buttons);
}

int rwb_message(RwbWindow *w, const char *title, const char *text, const char *list)
{
    RwbWindow *r;
    Buttons buttons;
    RwbEvent ev;
    const char *t = text;
    short lines = 0, widest = 0, width, height;
    int chosen = -2;
    while (*t) {
        const char *end = strchr(t, '\n');
        short n = (short)(end ? end - t : (long)strlen(t));
        if (n > widest) widest = n;
        ++lines;
        t += n + (end ? 1 : 0);
    }
    width = (short)(widest * 8 + 16);
    if (width < 272) width = 272;
    height = (short)(lines * 10 + 36);
    r = requester_open(w, title, width, height);
    if (!r) { if (w && w->menus) SetMenuStrip(w->window, &((MenuStrip *)w->menus)->menu[0]); return -1; }
    buttons_layout(&buttons, list, r->width, (short)(r->height - 20));
    message_draw(r, text, &buttons);
    while (chosen == -2) {
        rwb_wait(r);
        while (chosen == -2 && rwb_next_event(r, &ev)) {
            if (ev.type == RWB_EV_CLOSE) chosen = -1;
            else if (ev.type == RWB_EV_REFRESH) message_draw(r, text, &buttons);
            else if (ev.type == RWB_EV_KEY && ev.raw == RWB_KEY_ESC) chosen = -1;
            else if (ev.type == RWB_EV_KEY && ev.ascii == '\r') chosen = 0;
            else if (ev.type == RWB_EV_MOUSEDOWN && ev.button == 1) {
                int hit = buttons_hit(&buttons, ev.x, ev.y);
                if (hit >= 0) chosen = hit;
            }
        }
    }
    requester_close(w, r);
    return chosen;
}

/* One line edited in place; returns 1 when the key was used. */
static int edit_key(const RwbEvent *ev, char *buffer, int size)
{
    int n = (int)strlen(buffer);
    if (ev->ascii == 8) { if (n) buffer[n - 1] = 0; return 1; }
    if (ev->raw == RWB_KEY_DEL) { buffer[0] = 0; return 1; }
    if (ev->ascii >= ' ' && ev->ascii != 127 && n + 1 < size) { buffer[n] = (char)ev->ascii; buffer[n + 1] = 0; return 1; }
    return 0;
}

static void field_draw(RwbWindow *r, short y, const char *value)
{
    short columns = (short)((r->width - 24) / 8), n = (short)strlen(value);
    const char *shown = n >= columns ? value + n - columns + 1 : value;
    rwb_fill(r, 8, (short)(y - 3), (short)(r->width - 16), 14, r->pens.paper);
    rwb_box(r, 8, (short)(y - 3), (short)(r->width - 16), 14, 0);
    rwb_text(r, 12, y, shown, (int)strlen(shown), r->pens.ink, r->pens.paper);
    rwb_fill(r, (short)(12 + strlen(shown) * 8), y, 2, 8, r->pens.ink);
}

int rwb_ask(RwbWindow *w, const char *title, const char *prompt, char *buffer, int size)
{
    RwbWindow *r = requester_open(w, title, 336, 62);
    Buttons buttons;
    RwbEvent ev;
    int result = -1;
    if (!r) return 0;
    buttons_layout(&buttons, "OK|Cancel", r->width, (short)(r->height - 18));
    while (result < 0) {
        rwb_fill(r, 0, 0, r->width, r->height, r->pens.background);
        rwb_text(r, 8, 6, prompt, (int)strlen(prompt), r->pens.text, r->pens.background);
        field_draw(r, 22, buffer);
        buttons_draw(r, &buttons);
        rwb_wait(r);
        while (result < 0 && rwb_next_event(r, &ev)) {
            if (ev.type == RWB_EV_CLOSE) result = 0;
            else if (ev.type == RWB_EV_KEY) {
                if (ev.raw == RWB_KEY_ESC) result = 0;
                else if (ev.ascii == '\r') result = 1;
                else edit_key(&ev, buffer, size);
            } else if (ev.type == RWB_EV_MOUSEDOWN && ev.button == 1) {
                int hit = buttons_hit(&buttons, ev.x, ev.y);
                if (hit >= 0) result = hit == 0;
            }
        }
    }
    requester_close(w, r);
    return result;
}

#define LIST_MAX 64
#define LIST_ROWS 8
typedef struct FileList
{
    char name[LIST_MAX][32];   /* a drawer ends in '/' */
    short count, first;
} FileList;

static void list_read(FileList *list, const char *drawer)
{
    BPTR lock;
    struct FileInfoBlock *info;
    list->count = list->first = 0;
    info = (struct FileInfoBlock *)AllocMem(sizeof *info, MEMF_PUBLIC | MEMF_CLEAR);
    if (!info) return;
    lock = Lock((CONST_STRPTR)drawer, ACCESS_READ);
    if (lock) {
        if (Examine(lock, info)) {
            while (list->count < LIST_MAX && ExNext(lock, info)) {
                int n = (int)strlen((char *)info->fib_FileName);
                if (n > 30 || (n > 5 && strcmp((char *)info->fib_FileName + n - 5, ".info") == 0)) continue;
                strcpy(list->name[list->count], (char *)info->fib_FileName);
                if (info->fib_DirEntryType > 0) strcat(list->name[list->count], "/");
                ++list->count;
            }
        }
        UnLock(lock);
    }
    FreeMem(info, sizeof *info);
}

/* The drawer part of a path ("" for the current directory), including its final ':' or '/'. */
static void split_path(const char *path, char *drawer, char *file, int size)
{
    const char *cut = path + strlen(path);
    while (cut > path && cut[-1] != '/' && cut[-1] != ':') --cut;
    strncpy(drawer, path, size - 1);
    drawer[cut - path < size - 1 ? cut - path : size - 1] = 0;
    strncpy(file, cut, size - 1);
    file[size - 1] = 0;
}

static void parent_drawer(char *drawer)
{
    int n = (int)strlen(drawer);
    if (!n || drawer[n - 1] == ':') return;
    --n;
    while (n > 0 && drawer[n - 1] != '/' && drawer[n - 1] != ':') --n;
    drawer[n] = 0;
}

int rwb_file_request(RwbWindow *w, const char *title, char *path, int size)
{
    RwbWindow *r;
    Buttons buttons;
    RwbEvent ev;
    FileList *list;
    char drawer[96], file[64];
    int result = -1, reread = 1;

    list = (FileList *)AllocMem(sizeof *list, MEMF_PUBLIC | MEMF_CLEAR);
    if (!list) return 0;
    r = requester_open(w, title, 336, LIST_ROWS * 10 + 58);
    if (!r) { FreeMem(list, sizeof *list); return 0; }
    split_path(path, drawer, file, sizeof file);
    if ((int)strlen(path) >= (int)sizeof drawer) drawer[0] = 0;
    buttons_layout(&buttons, "OK|Parent|More|Cancel", r->width, (short)(r->height - 18));
    while (result < 0) {
        short i, columns = (short)((r->width - 24) / 8);
        if (reread) { list_read(list, drawer); reread = 0; }
        rwb_fill(r, 0, 0, r->width, r->height, r->pens.background);
        rwb_text(r, 8, 4, drawer[0] ? drawer : "(current drawer)", drawer[0] ? (int)strlen(drawer) : 16, r->pens.text, r->pens.background);
        rwb_box(r, 8, 14, (short)(r->width - 16), LIST_ROWS * 10 + 4, 0);
        for (i = 0; i < LIST_ROWS && list->first + i < list->count; ++i) {
            const char *name = list->name[list->first + i];
            int n = (int)strlen(name);
            rwb_text(r, 12, (short)(17 + i * 10), name, n > columns ? columns : n, r->pens.text, r->pens.background);
        }
        field_draw(r, (short)(LIST_ROWS * 10 + 24), file);
        buttons_draw(r, &buttons);
        rwb_wait(r);
        while (result < 0 && !reread && rwb_next_event(r, &ev)) {
            if (ev.type == RWB_EV_CLOSE) result = 0;
            else if (ev.type == RWB_EV_KEY) {
                if (ev.raw == RWB_KEY_ESC) result = 0;
                else if (ev.ascii == '\r') result = 1;
                else if (ev.raw == RWB_KEY_UP && list->first > 0) --list->first;
                else if (ev.raw == RWB_KEY_DOWN && list->first + LIST_ROWS < list->count) ++list->first;
                else edit_key(&ev, file, sizeof file);
                break;
            } else if (ev.type == RWB_EV_MOUSEDOWN && ev.button == 1) {
                int hit = buttons_hit(&buttons, ev.x, ev.y);
                if (hit == 0) result = 1;
                else if (hit == 1) { parent_drawer(drawer); reread = 1; }
                else if (hit == 2) { list->first = (short)(list->first + LIST_ROWS < list->count ? list->first + LIST_ROWS : 0); break; }
                else if (hit == 3) result = 0;
                else if (ev.y >= 16 && ev.y < 16 + LIST_ROWS * 10) {
                    int row = list->first + (ev.y - 16) / 10;
                    if (row < list->count) {
                        const char *name = list->name[row];
                        if (name[strlen(name) - 1] == '/') {
                            if (strlen(drawer) + strlen(name) < sizeof drawer) { strcat(drawer, name); reread = 1; }
                        } else {
                            strcpy(file, name);
                            break;
                        }
                    }
                }
            }
        }
    }
    requester_close(w, r);
    FreeMem(list, sizeof *list);
    if (result == 1 && file[0] && (int)(strlen(drawer) + strlen(file)) < size) {
        strcpy(path, drawer);
        strcat(path, file);
        return 1;
    }
    return 0;
}
