/*
 * Word processor for the classic Macintosh (Retro68, System 6 and 7). A document window with a menu bar, a toolbar of
 * icon buttons (open, save, bold, italic, underline, alignment, font size, find), a scroll bar and a status line.
 * Text is edited by styled TextEdit (proportional fonts, sizes and faces); documents are saved and opened through
 * the Standard File dialogs as TEXT files; find, replace, word count and the file format come from the portable
 * core in wp_core.c, which sees a copy of the text (CR becomes LF) and the faces of every character.
 */
#include <Dialogs.h>
#include <Events.h>
#include <Files.h>
#include <Fonts.h>
#include <Memory.h>
#include <Menus.h>
#include <OSUtils.h>
#include <Quickdraw.h>
#include <Resources.h>
#include <StandardFile.h>
#include <TextEdit.h>
#include <ToolUtils.h>
#include <Windows.h>
#include <string.h>
#include "wp_config.h"
#include "wp_core.h"

#define TOOLBAR_HEIGHT 26
#define STATUS_HEIGHT 14
#define SCROLL_WIDTH 16
#define BUTTON_WIDTH 26

enum { MENU_APPLE = 128, MENU_FILE, MENU_EDIT, MENU_FONT, MENU_SIZE, MENU_STYLE, MENU_FORMAT, MENU_TOOLS };
enum { FILE_NEW = 1, FILE_OPEN, FILE_CLOSE_UNUSED, FILE_SAVE, FILE_SAVEAS, FILE_SEP, FILE_QUIT };
enum { EDIT_UNDO = 1, EDIT_SEP1, EDIT_CUT, EDIT_COPY, EDIT_PASTE, EDIT_CLEAR, EDIT_SEP2, EDIT_ALL, EDIT_FIND, EDIT_AGAIN };

enum { B_OPEN, B_SAVE, B_BOLD, B_ITALIC, B_UNDER, B_LEFT, B_CENTER, B_RIGHT, B_SMALLER, B_BIGGER, B_FIND, B_COUNT };

static const short sizes[] = { 9, 10, 12, 14, 18, 24 };

static WindowPtr window;
static TEHandle te;
static ControlHandle scroll;
static MenuHandle apple_menu, file_menu, edit_menu, font_menu, size_menu, style_menu, format_menu, tools_menu;
static unsigned char dirty;
static unsigned char running = 1;
static Str255 doc_name = "\pUntitled";
static short doc_vref;
static unsigned char have_file;
static unsigned long last_count_tick;
static char status_text[80];
static char find_text[64];
static char with_text[64];
static unsigned char ignore_case = 1;

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];

/* ---- small helpers ---- */

static void pstr_to_c(const unsigned char *p, char *c, unsigned short max)
{
    unsigned short n = p[0];
    if (n > max - 1) n = max - 1;
    memcpy(c, p + 1, n);
    c[n] = 0;
}

static void c_to_pstr(const char *c, unsigned char *p, unsigned short max)
{
    unsigned short n = (unsigned short)strlen(c);
    if (n > max) n = max;
    p[0] = (unsigned char)n;
    memcpy(p + 1, c, n);
}

static void num_to_str(unsigned long n, char *out)
{
    char t[12];
    short i = 0;
    short k = 0;
    if (n == 0) t[i++] = '0';
    while (n > 0) {
        t[i++] = (char)('0' + n % 10);
        n /= 10;
    }
    while (i > 0) out[k++] = t[--i];
    out[k] = 0;
}

static void set_title(void)
{
    SetWTitle(window, doc_name);
}

/* ---- layout ---- */

static void view_rect(Rect *r)
{
    SetRect(r, 4, TOOLBAR_HEIGHT + 4, window->portRect.right - SCROLL_WIDTH - 2, window->portRect.bottom - STATUS_HEIGHT - 2);
}

static void update_scroll(void)
{
    Rect v;
    long height;
    long visible;
    long top;
    long max;
    view_rect(&v);
    height = TEGetHeight((*te)->nLines, 0, te);
    visible = v.bottom - v.top;
    top = (*te)->viewRect.top - (*te)->destRect.top;
    max = height - visible;
    if (max < 0) max = 0;
    if (top > max) top = max;
    SetControlMaximum(scroll, (short)(max > 32000 ? 32000 : max));
    SetControlValue(scroll, (short)top);
}

static void layout(void)
{
    Rect v;
    Rect d;
    view_rect(&v);
    d = v;
    InsetRect(&d, 2, 2);
    d.top = (*te)->destRect.top;
    d.bottom = 32000;
    (*te)->viewRect = v;
    (*te)->destRect.left = d.left;
    (*te)->destRect.right = d.right;
    TECalText(te);
    MoveControl(scroll, window->portRect.right - SCROLL_WIDTH, TOOLBAR_HEIGHT);
    SizeControl(scroll, SCROLL_WIDTH + 1, window->portRect.bottom - TOOLBAR_HEIGHT - 14);
    update_scroll();
}

static void scroll_to(short value)
{
    short current = (*te)->viewRect.top - (*te)->destRect.top;
    if (value != current) {
        TEScroll(0, (short)(current - value), te);
    }
}

static pascal void scroll_action(ControlHandle control, short part)
{
    short value = GetControlValue(control);
    short page = (short)((*te)->viewRect.bottom - (*te)->viewRect.top - 12);
    switch (part) {
    case inUpButton: value -= 12; break;
    case inDownButton: value += 12; break;
    case inPageUp: value -= page; break;
    case inPageDown: value += page; break;
    default: return;
    }
    if (value < GetControlMinimum(control)) value = GetControlMinimum(control);
    if (value > GetControlMaximum(control)) value = GetControlMaximum(control);
    SetControlValue(control, value);
    scroll_to(value);
}

/* ---- the core sees a copy of the text ---- */

static void te_to_core(unsigned char with_styles)
{
    long length = (*te)->teLength;
    long i;
    CharsHandle chars = TEGetText(te);
    TextStyle ts;
    short line_height;
    short ascent;
    wp_clear(&doc);
    if (length > WP_CAPACITY) length = WP_CAPACITY;
    HLock((Handle)chars);
    for (i = 0; i < length; ++i) {
        char c = (*chars)[i];
        doc.text[i] = c == '\r' ? '\n' : c;
    }
    HUnlock((Handle)chars);
    doc.len = (unsigned int)length;
    if (with_styles) {
        for (i = 0; i < length; ++i) {
            TEGetStyle(i, &ts, &line_height, &ascent, te);
            doc.style[i] = (unsigned char)(ts.tsFace & 7);
        }
    }
    doc.align = (*te)->just == teJustCenter ? WP_CENTER : (*te)->just == teJustRight ? WP_RIGHT : WP_LEFT;
}

static void core_to_te(void)
{
    char *copy = (char *)NewPtr(doc.len + 1);
    unsigned int i;
    unsigned int start;
    TextStyle ts;
    if (!copy) return;
    for (i = 0; i < doc.len; ++i) copy[i] = doc.text[i] == '\n' ? '\r' : doc.text[i];
    TESetText(copy, doc.len, te);
    DisposePtr(copy);
    TESetAlignment(doc.align == WP_CENTER ? teJustCenter : doc.align == WP_RIGHT ? teJustRight : teJustLeft, te);
    i = 0;
    while (i < doc.len) {
        start = i;
        while (i < doc.len && doc.style[i] == doc.style[start]) ++i;
        if (doc.style[start]) {
            TESetSelect(start, i, te);
            ts.tsFace = doc.style[start];
            TESetStyle(doFace, &ts, false, te);
        }
    }
    TESetSelect(0, 0, te);
    TEScroll(0, (short)((*te)->viewRect.top - (*te)->destRect.top), te);
    layout();
    InvalRect(&window->portRect);
}

/* ---- toolbar and status ---- */

static void button_rect(short index, Rect *r)
{
    short x = 4 + index * (BUTTON_WIDTH + 2);
    if (index >= B_BOLD) x += 8;
    if (index >= B_LEFT) x += 8;
    if (index >= B_SMALLER) x += 8;
    if (index >= B_FIND) x += 8;
    SetRect(r, x, 3, x + BUTTON_WIDTH, 3 + 20);
}

static unsigned char face_active(short face)
{
    short mode = doFace;
    TextStyle ts;
    if (TEContinuousStyle(&mode, &ts, te) && (mode & doFace)) {
        return (unsigned char)((ts.tsFace & face) != 0);
    }
    return 0;
}

static void draw_button(short index)
{
    Rect r;
    short h;
    short v;
    unsigned char on = 0;
    button_rect(index, &r);
    EraseRect(&r);
    FrameRect(&r);
    h = r.left;
    v = r.top;
    TextFont(0);
    TextSize(12);
    TextFace(0);
    switch (index) {
    case B_OPEN:
        MoveTo(h + 5, v + 15); LineTo(h + 5, v + 6); LineTo(h + 11, v + 6); LineTo(h + 13, v + 8); LineTo(h + 20, v + 8);
        LineTo(h + 20, v + 15); LineTo(h + 5, v + 15);
        break;
    case B_SAVE:
        MoveTo(h + 6, v + 5); LineTo(h + 19, v + 5); LineTo(h + 19, v + 16); LineTo(h + 6, v + 16); LineTo(h + 6, v + 5);
        MoveTo(h + 9, v + 5); LineTo(h + 9, v + 9); LineTo(h + 16, v + 9); LineTo(h + 16, v + 5);
        MoveTo(h + 9, v + 16); LineTo(h + 9, v + 12); LineTo(h + 16, v + 12); LineTo(h + 16, v + 16);
        break;
    case B_BOLD: TextFace(bold); MoveTo(h + 9, v + 15); DrawChar('B'); on = face_active(bold); break;
    case B_ITALIC: TextFace(italic); MoveTo(h + 10, v + 15); DrawChar('I'); on = face_active(italic); break;
    case B_UNDER: TextFace(underline); MoveTo(h + 9, v + 15); DrawChar('U'); on = face_active(underline); break;
    case B_LEFT:
    case B_CENTER:
    case B_RIGHT:
    {
        short i;
        short just = (*te)->just;
        static const short widths[4] = { 14, 9, 14, 9 };
        for (i = 0; i < 4; ++i) {
            short w = widths[i];
            short x0 = index == B_LEFT ? h + 5 : index == B_CENTER ? h + 5 + (14 - w) / 2 : h + 5 + (14 - w);
            MoveTo(x0, v + 5 + i * 3);
            Line(w, 0);
        }
        on = (unsigned char)((index == B_LEFT && just == teJustLeft) || (index == B_CENTER && just == teJustCenter) ||
                             (index == B_RIGHT && just == teJustRight));
        break;
    }
    case B_SMALLER: TextSize(9); MoveTo(h + 4, v + 15); DrawString("\pA-"); break;
    case B_BIGGER: TextSize(14); MoveTo(h + 3, v + 16); DrawString("\pA+"); break;
    case B_FIND:
    {
        Rect o;
        SetRect(&o, h + 5, v + 4, h + 15, v + 14);
        FrameOval(&o);
        MoveTo(h + 14, v + 13); LineTo(h + 20, v + 18);
        break;
    }
    case B_COUNT: MoveTo(h + 5, v + 15); DrawString("\p#"); break;
    default: break;
    }
    TextFace(0);
    if (on) InvertRect(&r);
}

static void draw_toolbar(void)
{
    short i;
    Rect bar;
    SetRect(&bar, 0, 0, window->portRect.right, TOOLBAR_HEIGHT);
    MoveTo(0, TOOLBAR_HEIGHT - 1);
    LineTo(window->portRect.right, TOOLBAR_HEIGHT - 1);
    for (i = 0; i < B_COUNT - 1; ++i) draw_button(i);
}

static void draw_status(void)
{
    Rect r;
    char words[12];
    char chars[12];
    SetRect(&r, 0, window->portRect.bottom - STATUS_HEIGHT, window->portRect.right - SCROLL_WIDTH, window->portRect.bottom);
    EraseRect(&r);
    MoveTo(0, r.top);
    LineTo(r.right, r.top);
    te_to_core(0);
    num_to_str(wp_word_count(&doc), words);
    num_to_str(doc.len, chars);
    strcpy(status_text, "Words: ");
    strcat(status_text, words);
    strcat(status_text, "   Characters: ");
    strcat(status_text, chars);
    strcat(status_text, dirty ? "   (edited)" : "");
    TextFont(1);
    TextSize(9);
    MoveTo(6, r.bottom - 3);
    DrawText(status_text, 0, (short)strlen(status_text));
}

static void redraw_all(void)
{
    Rect v;
    SetPort(window);
    EraseRect(&window->portRect);
    draw_toolbar();
    draw_status();
    view_rect(&v);
    InsetRect(&v, -1, -1);
    FrameRect(&v);
    TEUpdate(&window->portRect, te);
    DrawControls(window);
    DrawGrowIcon(window);
}

/* ---- styles ---- */

static void set_face(short face, unsigned char toggle)
{
    TextStyle ts;
    ts.tsFace = (Style)face;
    TESetStyle((short)(toggle ? (doFace | doToggle) : doFace), &ts, true, te);
    dirty = 1;
}

static void set_size_delta(short direction)
{
    short mode = doSize;
    TextStyle ts;
    short i;
    short current = 12;
    short next;
    if (TEContinuousStyle(&mode, &ts, te) && (mode & doSize)) current = ts.tsSize;
    next = current;
    if (direction > 0) {
        for (i = 0; i < 6; ++i) if (sizes[i] > current) { next = sizes[i]; break; }
    } else {
        for (i = 5; i >= 0; --i) if (sizes[i] < current) { next = sizes[i]; break; }
    }
    ts.tsSize = next;
    TESetStyle(doSize, &ts, true, te);
    dirty = 1;
}

static void set_size(short size)
{
    TextStyle ts;
    ts.tsSize = size;
    TESetStyle(doSize, &ts, true, te);
    dirty = 1;
}

static void set_font(Str255 name)
{
    TextStyle ts;
    short number;
    GetFNum(name, &number);
    ts.tsFont = number;
    TESetStyle(doFont, &ts, true, te);
    dirty = 1;
}

static void set_align(short just)
{
    TESetAlignment(just, te);
    InvalRect(&window->portRect);
    dirty = 1;
}

/* ---- files ---- */

static void to_lf(char *buffer, long *length)
{
    long in;
    long out = 0;
    for (in = 0; in < *length; ++in) {
        char c = buffer[in];
        if (c == '\r') {
            buffer[out++] = '\n';
            if (in + 1 < *length && buffer[in + 1] == '\n') ++in;
        } else {
            buffer[out++] = c;
        }
    }
    *length = out;
}

static unsigned char read_file(const unsigned char *name, short vref)
{
    short ref;
    long size;
    char *buffer;
    OSErr err = FSOpen(name, vref, &ref);
    if (err != noErr) return 0;
    GetEOF(ref, &size);
    buffer = (char *)NewPtr(size + 1);
    if (!buffer) {
        FSClose(ref);
        return 0;
    }
    FSRead(ref, &size, buffer);
    FSClose(ref);
    to_lf(buffer, &size);
    wp_deserialize(&doc, buffer, (unsigned int)size);
    DisposePtr(buffer);
    return 1;
}

static unsigned char write_file(const unsigned char *name, short vref)
{
    short ref;
    long count;
    long i;
    char *buffer;
    OSErr err;
    te_to_core(1);
    buffer = (char *)NewPtr((long)doc.len * 3 + 16);
    if (!buffer) return 0;
    count = (long)wp_serialize(&doc, buffer, (unsigned int)(doc.len * 3 + 16));
    for (i = 0; i < count; ++i) if (buffer[i] == '\n') buffer[i] = '\r';
    err = Create(name, vref, 'MWPR', 'TEXT');
    if (err != noErr && err != dupFNErr) {
        DisposePtr(buffer);
        return 0;
    }
    err = FSOpen(name, vref, &ref);
    if (err == noErr) {
        SetEOF(ref, 0);
        err = FSWrite(ref, &count, buffer);
        FSClose(ref);
        FlushVol(0, vref);
    }
    DisposePtr(buffer);
    return (unsigned char)(err == noErr);
}

static unsigned char save_as(void)
{
    SFReply reply;
    Point where;
    where.h = 80;
    where.v = 80;
    SFPutFile(where, "\pSave document as:", doc_name, 0, &reply);
    if (!reply.good) return 0;
    if (!write_file(reply.fName, reply.vRefNum)) {
        SysBeep(1);
        return 0;
    }
    memcpy(doc_name, reply.fName, reply.fName[0] + 1);
    doc_vref = reply.vRefNum;
    have_file = 1;
    dirty = 0;
    set_title();
    return 1;
}

static unsigned char save(void)
{
    if (!have_file) return save_as();
    if (!write_file(doc_name, doc_vref)) {
        SysBeep(1);
        return 0;
    }
    dirty = 0;
    return 1;
}

/* Returns 1 when it is fine to discard the document. */
static unsigned char confirm_discard(void)
{
    short item;
    if (!dirty) return 1;
    SetCursor(&qd.arrow);
    item = CautionAlert(130, 0);
    if (item == 1) return save();
    return (unsigned char)(item == 3);
}

static void new_document(void)
{
    if (!confirm_discard()) return;
    TESetText("", 0, te);
    TESetSelect(0, 0, te);
    memcpy(doc_name, "\pUntitled", 9);
    have_file = 0;
    dirty = 0;
    set_title();
    layout();
    InvalRect(&window->portRect);
}

static void open_document(void)
{
    SFReply reply;
    SFTypeList types;
    Point where;
    if (!confirm_discard()) return;
    where.h = 80;
    where.v = 80;
    types[0] = 'TEXT';
    SFGetFile(where, "\p", 0, 1, types, 0, &reply);
    if (!reply.good) return;
    if (!read_file(reply.fName, reply.vRefNum)) {
        SysBeep(1);
        return;
    }
    memcpy(doc_name, reply.fName, reply.fName[0] + 1);
    doc_vref = reply.vRefNum;
    have_file = 1;
    dirty = 0;
    core_to_te();
    set_title();
}

/* ---- find and replace ---- */

static void show_selection(void)
{
    TESelView(te);
    update_scroll();
}

static unsigned char find_next(unsigned char from_start)
{
    unsigned int pos;
    unsigned int n = (unsigned int)strlen(find_text);
    if (n == 0) return 0;
    te_to_core(0);
    pos = wp_find(&doc, find_text, from_start ? 0 : (unsigned int)(*te)->selEnd, ignore_case);
    if (pos == WP_NONE && !from_start) pos = wp_find(&doc, find_text, 0, ignore_case);
    if (pos == WP_NONE) {
        SysBeep(1);
        return 0;
    }
    TESetSelect(pos, pos + n, te);
    show_selection();
    return 1;
}

static void replace_selection(void)
{
    unsigned int n = (unsigned int)strlen(find_text);
    if ((*te)->selEnd - (*te)->selStart == (short)n) {
        TEDelete(te);
        TEInsert(with_text, (long)strlen(with_text), te);
        dirty = 1;
    }
}

static void replace_all(void)
{
    unsigned int n = (unsigned int)strlen(find_text);
    unsigned int pos = 0;
    unsigned int w = (unsigned int)strlen(with_text);
    unsigned int count = 0;
    if (n == 0) return;
    for (;;) {
        te_to_core(0);
        pos = wp_find(&doc, find_text, pos, ignore_case);
        if (pos == WP_NONE) break;
        TESetSelect(pos, pos + n, te);
        TEDelete(te);
        TEInsert(with_text, (long)w, te);
        pos += w;
        ++count;
    }
    if (count) dirty = 1;
    else SysBeep(1);
}

static void find_dialog(void)
{
    DialogPtr d = GetNewDialog(128, 0, (WindowPtr)-1);
    short item = 0;
    short type;
    Handle h;
    Rect r;
    Str255 p;
    if (!d) return;
    GetDialogItem(d, 6, &type, &h, &r);
    c_to_pstr(find_text, p, 63);
    SetDialogItemText(h, p);
    GetDialogItem(d, 8, &type, &h, &r);
    c_to_pstr(with_text, p, 63);
    SetDialogItemText(h, p);
    GetDialogItem(d, 9, &type, &h, &r);
    SetControlValue((ControlHandle)h, ignore_case);
    SelectDialogItemText(d, 6, 0, 255);
    ShowWindow(d);
    do {
        ModalDialog(0, &item);
        if (item == 9) {
            GetDialogItem(d, 9, &type, &h, &r);
            ignore_case = (unsigned char)!ignore_case;
            SetControlValue((ControlHandle)h, ignore_case);
        }
    } while (item < 1 || item > 4);
    GetDialogItem(d, 6, &type, &h, &r);
    GetDialogItemText(h, p);
    pstr_to_c(p, find_text, sizeof find_text);
    GetDialogItem(d, 8, &type, &h, &r);
    GetDialogItemText(h, p);
    pstr_to_c(p, with_text, sizeof with_text);
    DisposeDialog(d);
    SetPort(window);
    if (item == 1) find_next(0);
    else if (item == 2) {
        replace_selection();
        find_next(0);
    } else if (item == 3) replace_all();
    layout();
    InvalRect(&window->portRect);
}

/* ---- menus ---- */

static void do_about(void)
{
    NoteAlert(129, 0);
}

static void do_word_count(void)
{
    InvalRect(&window->portRect);
}

static void do_apple(short item)
{
    Str255 name;
    if (item == 1) {
        do_about();
    } else {
        GetMenuItemText(apple_menu, item, name);
        OpenDeskAcc(name);
    }
}

static void do_file(short item)
{
    switch (item) {
    case FILE_NEW: new_document(); break;
    case FILE_OPEN: open_document(); break;
    case FILE_SAVE: save(); break;
    case FILE_SAVEAS: save_as(); break;
    case FILE_QUIT: if (confirm_discard()) running = 0; break;
    default: break;
    }
}

static void do_edit(short item)
{
    if (SystemEdit(item - 1)) return;
    switch (item) {
    case EDIT_CUT: TECut(te); dirty = 1; break;
    case EDIT_COPY: TECopy(te); break;
    case EDIT_PASTE: TEPaste(te); dirty = 1; break;
    case EDIT_CLEAR: TEDelete(te); dirty = 1; break;
    case EDIT_ALL: TESetSelect(0, 32000, te); break;
    case EDIT_FIND: find_dialog(); break;
    case EDIT_AGAIN: find_next(0); break;
    default: break;
    }
    show_selection();
}

static void do_menu(long result)
{
    short menu = (short)(result >> 16);
    short item = (short)(result & 0xFFFF);
    Str255 name;
    switch (menu) {
    case MENU_APPLE: do_apple(item); break;
    case MENU_FILE: do_file(item); break;
    case MENU_EDIT: do_edit(item); break;
    case MENU_FONT:
        GetMenuItemText(font_menu, item, name);
        set_font(name);
        break;
    case MENU_SIZE: set_size(sizes[item - 1]); break;
    case MENU_STYLE:
        if (item == 1) set_face(0, 0);
        else if (item == 2) set_face(bold, 1);
        else if (item == 3) set_face(italic, 1);
        else if (item == 4) set_face(underline, 1);
        break;
    case MENU_FORMAT:
        set_align(item == 1 ? teJustLeft : item == 2 ? teJustCenter : teJustRight);
        break;
    case MENU_TOOLS: if (item == 1) do_word_count(); break;
    default: break;
    }
    HiliteMenu(0);
    update_scroll();
    SetPort(window);
    InvalRect(&window->portRect);
}

static void setup_menus(void)
{
    short i;
    Str255 p;
    apple_menu = NewMenu(MENU_APPLE, "\p\024");
    AppendMenu(apple_menu, "\pAbout Word Processor...;(-");
    AppendResMenu(apple_menu, 'DRVR');
    file_menu = NewMenu(MENU_FILE, "\pFile");
    AppendMenu(file_menu, "\pNew/N;Open.../O;(-;Save/S;Save As...;(-;Quit/Q");
    edit_menu = NewMenu(MENU_EDIT, "\pEdit");
    AppendMenu(edit_menu, "\p(Undo/Z;(-;Cut/X;Copy/C;Paste/V;Clear;(-;Select All/A;Find.../F;Find Again/G");
    font_menu = NewMenu(MENU_FONT, "\pFont");
    AppendResMenu(font_menu, 'FONT');
    size_menu = NewMenu(MENU_SIZE, "\pSize");
    for (i = 0; i < 6; ++i) {
        char t[8];
        num_to_str((unsigned long)sizes[i], t);
        c_to_pstr(t, p, 7);
        AppendMenu(size_menu, "\pSize");
        SetMenuItemText(size_menu, i + 1, p);
    }
    style_menu = NewMenu(MENU_STYLE, "\pStyle");
    AppendMenu(style_menu, "\pPlain;Bold/B;Italic/I;Underline/U");
    format_menu = NewMenu(MENU_FORMAT, "\pFormat");
    AppendMenu(format_menu, "\pAlign Left/L;Center/E;Align Right/R");
    tools_menu = NewMenu(MENU_TOOLS, "\pTools");
    AppendMenu(tools_menu, "\pWord Count");
    InsertMenu(apple_menu, 0);
    InsertMenu(file_menu, 0);
    InsertMenu(edit_menu, 0);
    InsertMenu(font_menu, 0);
    InsertMenu(size_menu, 0);
    InsertMenu(style_menu, 0);
    InsertMenu(format_menu, 0);
    InsertMenu(tools_menu, 0);
    DrawMenuBar();
}

/* ---- events ---- */

static void do_toolbar_click(Point where)
{
    short i;
    Rect r;
    for (i = 0; i < B_COUNT - 1; ++i) {
        button_rect(i, &r);
        if (PtInRect(where, &r)) {
            switch (i) {
            case B_OPEN: open_document(); break;
            case B_SAVE: save(); break;
            case B_BOLD: set_face(bold, 1); break;
            case B_ITALIC: set_face(italic, 1); break;
            case B_UNDER: set_face(underline, 1); break;
            case B_LEFT: set_align(teJustLeft); break;
            case B_CENTER: set_align(teJustCenter); break;
            case B_RIGHT: set_align(teJustRight); break;
            case B_SMALLER: set_size_delta(-1); break;
            case B_BIGGER: set_size_delta(1); break;
            case B_FIND: find_dialog(); break;
            default: break;
            }
            SetPort(window);
            InvalRect(&window->portRect);
            return;
        }
    }
}

static void do_content_click(EventRecord *event)
{
    Point where = event->where;
    ControlHandle control;
    short part;
    Rect v;
    GlobalToLocal(&where);
    if (where.v < TOOLBAR_HEIGHT) {
        do_toolbar_click(where);
        return;
    }
    part = FindControl(where, window, &control);
    if (part == inThumb) {
        TrackControl(control, where, 0);
        scroll_to(GetControlValue(control));
    } else if (part) {
        TrackControl(control, where, scroll_action);
    } else {
        view_rect(&v);
        if (PtInRect(where, &v)) TEClick(where, (event->modifiers & shiftKey) != 0, te);
    }
}

static void do_key(EventRecord *event)
{
    char c = (char)(event->message & charCodeMask);
    if (event->modifiers & cmdKey) {
        do_menu(MenuKey(c));
        return;
    }
    TEKey(c, te);
    dirty = 1;
    show_selection();
    if (TickCount() - last_count_tick > 60) {
        last_count_tick = TickCount();
        SetPort(window);
        InvalRect(&window->portRect);
    }
}

static void do_mouse_down(EventRecord *event)
{
    WindowPtr hit;
    short part = FindWindow(event->where, &hit);
    Rect limits;
    long size;
    switch (part) {
    case inMenuBar: do_menu(MenuSelect(event->where)); break;
    case inSysWindow: SystemClick(event, hit); break;
    case inDrag: DragWindow(hit, event->where, &qd.screenBits.bounds); break;
    case inGrow:
        SetRect(&limits, 260, 140, 32000, 32000);
        size = GrowWindow(hit, event->where, &limits);
        if (size) {
            SizeWindow(hit, (short)(size & 0xFFFF), (short)(size >> 16), true);
            layout();
            InvalRect(&window->portRect);
        }
        break;
    case inGoAway:
        if (TrackGoAway(hit, event->where) && confirm_discard()) running = 0;
        break;
    case inZoomIn:
    case inZoomOut:
        if (TrackBox(hit, event->where, part)) {
            ZoomWindow(hit, part, false);
            layout();
            InvalRect(&window->portRect);
        }
        break;
    case inContent:
        if (hit != FrontWindow()) SelectWindow(hit);
        else do_content_click(event);
        break;
    default: break;
    }
}

static void event_loop(void)
{
    EventRecord event;
    while (running) {
        SystemTask();
        if (FrontWindow() == window) TEIdle(te);
        if (GetNextEvent(everyEvent, &event)) {
            switch (event.what) {
            case mouseDown: do_mouse_down(&event); break;
            case keyDown:
            case autoKey: do_key(&event); break;
            case updateEvt:
                if ((WindowPtr)event.message == window) {
                    BeginUpdate(window);
                    SetPort(window);
                    redraw_all();
                    EndUpdate(window);
                }
                break;
            case activateEvt:
                if ((WindowPtr)event.message == window) {
                    if (event.modifiers & activeFlag) {
                        TEActivate(te);
                        HiliteControl(scroll, 0);
                    } else {
                        TEDeactivate(te);
                        HiliteControl(scroll, 255);
                    }
                }
                break;
            default: break;
            }
        }
    }
}

int main(void)
{
    Rect bounds;
    Rect v;
    Rect d;
    InitGraf(&qd.thePort);
    InitFonts();
    InitWindows();
    InitMenus();
    TEInit();
    InitDialogs(0);
    InitCursor();
    FlushEvents(everyEvent, 0);
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    setup_menus();
    SetRect(&bounds, 6, 44, qd.screenBits.bounds.right - 6, qd.screenBits.bounds.bottom - 6);
    window = NewWindow(0, &bounds, doc_name, true, documentProc, (WindowPtr)-1, true, 0);
    SetPort(window);
    SetRect(&v, 0, 0, 10, 10);
    scroll = NewControl(window, &v, "\p", true, 0, 0, 0, scrollBarProc, 0);
    view_rect(&v);
    d = v;
    InsetRect(&d, 2, 2);
    d.bottom = 32000;
    te = TEStyleNew(&d, &v);
    TEAutoView(true, te);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
    core_to_te();
    doc.dirty = 0;
    layout();
    TEActivate(te);
    InvalRect(&window->portRect);
    event_loop();
    TEDispose(te);
    DisposeWindow(window);
    return 0;
}
