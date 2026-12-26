/*
 * Word processor for the Commodore 64 and 128 (cc65, petwin). The form (menu bar, toolbar buttons and status line)
 * is designed in the IDE and generated into petwin_form.c; this file is the application: the editor loop runs from
 * user_app_poll(), which petwin calls while it waits for a key. The editing core is wp_core.c.
 * On the C128 with the 80-column VDC (profile "c128-native-80") the form is wider and the status line shows more.
 *
 *   F1 menu bar     F3 toolbar (cursors, Return, F3 again to leave)     F5 find again     F7 save
 *   F2 start / stop marking a block (cursors then extend it)   HOME line start   CLR/HOME top   DEL erase
 *   C= + B bold   C= + I italic   C= + U underline   C= + F find   C= + R replace   C= + S save   C= + O open
 *   C= + N new    C= + W word count   C= + A select all   C= + Q quit   C= + 1 2 3 align left / centre / right
 * Styles show as colours (white bold, green italic, cyan underline); the selection is yellow.
 */
#include <conio.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "petwin_form.h"
#include "user_events.h"
#include "wp_config.h"
#include "wp_core.h"
#ifdef WP_SELFTEST
#include "wp_selftest.h"
#endif

#define TEXT_TOP 3
#define TEXT_ROWS 21

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static unsigned int top_row;
static unsigned char width;
static char file_name[17];
static char find_text[17];
static char with_text[17];
static char message[24];
static unsigned char mark;
static unsigned char toolbar_mode;

static unsigned char read_key(void)
{
    while (!kbhit()) {
    }
    return (unsigned char)cgetc();
}

static unsigned char to_ascii(unsigned char k)
{
    if (k >= 0x41 && k <= 0x5A) return (unsigned char)(k + 0x20);
    if (k >= 0xC1 && k <= 0xDA) return (unsigned char)(k - 0x80);
    return k;
}

/* The document holds ASCII (cc65 translates character literals to PETSCII, so only numbers are used here). */
static unsigned char to_screen(char c)
{
    unsigned char u = (unsigned char)c;
    if (u >= 0x61 && u <= 0x7A) return (unsigned char)(u - 0x60);
    if (u >= 0x41 && u <= 0x5A) return u;
    if (u >= 0x20 && u <= 0x3F) return u;
    if (u == 0x40) return 0;
    if (u >= 0x5B && u <= 0x5E) return (unsigned char)(u - 0x40);
    if (u == 0x5F) return 0x64;
    return 0x20;
}

static unsigned char role_for(unsigned char style, unsigned char selected)
{
    if (selected) return PW_R_FOCUS;
    if (style & WP_BOLD) return PW_R_TITLE;
    if (style & WP_ITALIC) return PW_R_SELECT;
    if (style & WP_UNDERLINE) return PW_R_BUTTON;
    return PW_R_WINDOW;
}

static void say(const char *m)
{
    strncpy(message, m, sizeof message - 1);
    message[sizeof message - 1] = 0;
}

static unsigned int content_end(unsigned int s, unsigned int n)
{
    unsigned int e = (n == WP_NONE) ? doc.len : n;
    if (e > s && doc.text[e - 1] == '\n') --e;
    return e;
}

static unsigned int row_pad(unsigned int s, unsigned int e)
{
    unsigned int len = e - s;
    while (len > 0 && doc.text[s + len - 1] == ' ') --len;
    if (len >= width) return 0;
    if (doc.align == WP_CENTER) return (width - len) / 2;
    if (doc.align == WP_RIGHT) return width - len;
    return 0;
}

/* ---- drawing ---- */

static void draw_status(void)
{
    static char line[81];
    unsigned int col;
    unsigned int row = wp_row_of(&doc, width, doc.cursor, &col);
    unsigned char st = wp_current_style(&doc);
    if (pw_cols >= 80) {
        sprintf(line, "Ln %u Col %u  Words %u  Paras %u  Free %u  %c%c%c %s%s  %s",
                row + 1, col + 1, wp_word_count(&doc), wp_paragraph_count(&doc), doc.cap - doc.len,
                (st & WP_BOLD) ? 'B' : '-', (st & WP_ITALIC) ? 'I' : '-', (st & WP_UNDERLINE) ? 'U' : '-',
                file_name[0] ? file_name : "Untitled", doc.dirty ? "*" : "", message);
    } else {
        sprintf(line, "%u:%u W%u %c%c%c%s %s", row + 1, col + 1, wp_word_count(&doc),
                (st & WP_BOLD) ? 'B' : '-', (st & WP_ITALIC) ? 'I' : '-', (st & WP_UNDERLINE) ? 'U' : '-',
                doc.dirty ? "*" : "", message);
    }
    message[0] = 0;
    pw_set_text(&pwf_Status, line);
}

static void draw_text(void)
{
    unsigned char y;
    unsigned char x;
    unsigned int s = wp_row_start(&doc, width, top_row);
    unsigned int n;
    unsigned int e;
    unsigned int i;
    unsigned int pad;
    unsigned int b0 = wp_sel_start(&doc);
    unsigned int b1 = wp_sel_end(&doc);
    unsigned char sel;
    for (y = 0; y < TEXT_ROWS; ++y) {
        pw_fill(0, (unsigned char)(TEXT_TOP + y), pw_cols, 1, 0x20, PW_R_WINDOW);
        if (s == WP_NONE) continue;
        n = wp_next_line(&doc, s, width);
        e = content_end(s, n);
        pad = row_pad(s, e);
        x = (unsigned char)(1 + pad);
        for (i = s; i < e; ++i) {
            sel = (unsigned char)(i >= b0 && i < b1);
            pw_put(x++, (unsigned char)(TEXT_TOP + y), to_screen(doc.text[i]), role_for(wp_style_at(&doc, i), sel));
        }
        s = n;
    }
}

static void draw_cursor(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, width, doc.cursor, &col);
    unsigned int s = wp_row_start(&doc, width, row);
    unsigned int e = content_end(s, wp_next_line(&doc, s, width));
    unsigned char x = (unsigned char)(1 + row_pad(s, e) + col);
    unsigned char y = (unsigned char)(TEXT_TOP + row - top_row);
    unsigned char ch = doc.cursor < doc.len && doc.text[doc.cursor] != '\n' ? to_screen(doc.text[doc.cursor]) : 0x20;
    pw_put(x, y, ch, PW_R_MENUSEL);
}

static void redraw(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, width, doc.cursor, &col);
    if (row < top_row) top_row = row;
    if (row >= top_row + TEXT_ROWS) top_row = row - TEXT_ROWS + 1;
    draw_text();
    draw_status();
    draw_cursor();
}

/* ---- prompts ---- */

static unsigned char ask(const char *label, char *out, unsigned char max)
{
    unsigned char n = (unsigned char)strlen(out);
    unsigned char k;
    for (;;) {
        pw_fill(0, 24, pw_cols, 1, 0x20, PW_R_STATUS);
        pw_text(0, 24, label, pw_cols, PW_R_STATUS);
        pw_text((unsigned char)strlen(label), 24, out, pw_cols, PW_R_STATUS);
        k = read_key();
        if (k == PW_KEY_RETURN) return 1;
        if (k == PW_KEY_STOP || k == PW_KEY_F1) return 0;
        if (k == PW_KEY_DEL && n > 0) out[--n] = 0;
        else if (n < max) {
            k = to_ascii(k);
            if (k >= 32 && k < 127) {
                out[n++] = (char)k;
                out[n] = 0;
            }
        }
    }
}

/* ---- file names: sequential files on the current drive ---- */

/* cc65's open() adds the drive, the sequential type and the access mode itself, and replaces an existing file when
   writing. A "@0:" prefix in the name would become part of the file name. */
static void build_path(char *out, const char *name)
{
    strcpy(out, name);
}

static void do_save(unsigned char as)
{
    char path[32];
    if (as || !file_name[0]) {
        if (!ask("Save as: ", file_name, 14)) return;
    }
    build_path(path, file_name);
    say(wp_save(&doc, path) ? "Saved" : "Save failed");
}

static void do_open(void)
{
    char name[17];
    char path[32];
    name[0] = 0;
    if (doc.dirty && !pw_confirm("Open", "Discard changes?")) return;
    if (!ask("Open: ", name, 14)) return;
    build_path(path, name);
    if (wp_load(&doc, path)) {
        strcpy(file_name, name);
        top_row = 0;
        say("Opened");
    } else {
        say("Not found");
    }
}

static void do_find(unsigned char again)
{
    unsigned int pos;
    if (!again && !ask("Find: ", find_text, 14)) return;
    if (!find_text[0]) return;
    pos = wp_find(&doc, find_text, wp_has_selection(&doc) ? wp_sel_end(&doc) : doc.cursor, 1);
    if (pos == WP_NONE) pos = wp_find(&doc, find_text, 0, 1);
    if (pos == WP_NONE) {
        say("Not found");
        return;
    }
    wp_select(&doc, pos, pos + (unsigned int)strlen(find_text));
}

static void do_replace(void)
{
    unsigned int n;
    if (!ask("Find: ", find_text, 14)) return;
    if (!ask("Replace: ", with_text, 14)) return;
    n = wp_replace_all(&doc, find_text, with_text, 1);
    say(n ? "Replaced" : "Not found");
}

static void do_count(void)
{
    static char t[48];
    sprintf(t, "%u words\n%u paragraphs\n%u characters", wp_word_count(&doc), wp_paragraph_count(&doc), doc.len);
    pw_msgbox("Word count", t);
}

static void do_new(void)
{
    if (doc.dirty && !pw_confirm("New", "Discard changes?")) return;
    wp_clear(&doc);
    file_name[0] = 0;
    top_row = 0;
}

static void do_quit(void)
{
    if (doc.dirty && !pw_confirm("Quit", "Abandon changes?")) return;
    pw_done();
    exit(0);
}

static void delete_line(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, width, doc.cursor, &col);
    unsigned int s = wp_row_start(&doc, width, row);
    unsigned int n = wp_next_line(&doc, s, width);
    wp_delete_range(&doc, s, n == WP_NONE ? doc.len : n);
}

static void do_help(void)
{
    pw_msgbox("Keys", "F1 menu  F3 toolbar\nF5 find again  F7 save\nF2 mark a block\nC= B I U  styles\nC= F R  find replace\nC= S O N W Q  file");
}

/* ---- the form's events (menu bar and toolbar buttons) ---- */

void OnMenuSelect(void)
{
    switch (pw_menu_index) {
    case 0:
        if (pw_item_index == 0) do_new();
        else if (pw_item_index == 1) do_open();
        else if (pw_item_index == 2) do_save(0);
        else if (pw_item_index == 3) do_save(1);
        else do_quit();
        break;
    case 1:
        if (pw_item_index == 0) wp_select_all(&doc);
        else if (pw_item_index == 1) do_find(0);
        else if (pw_item_index == 2) do_find(1);
        else if (pw_item_index == 3) do_replace();
        else delete_line();
        break;
    case 2:
        if (pw_item_index == 0) wp_toggle_style(&doc, WP_BOLD);
        else if (pw_item_index == 1) wp_toggle_style(&doc, WP_ITALIC);
        else if (pw_item_index == 2) wp_toggle_style(&doc, WP_UNDERLINE);
        else if (pw_item_index == 3) wp_set_align(&doc, WP_LEFT);
        else if (pw_item_index == 4) wp_set_align(&doc, WP_CENTER);
        else wp_set_align(&doc, WP_RIGHT);
        break;
    default:
        if (pw_item_index == 0) do_count();
        else do_help();
        break;
    }
    redraw();
}

void OnOpenClick(void) { do_open(); redraw(); }
void OnSaveClick(void) { do_save(0); redraw(); }
void OnBoldClick(void) { wp_toggle_style(&doc, WP_BOLD); redraw(); }
void OnItalicClick(void) { wp_toggle_style(&doc, WP_ITALIC); redraw(); }
void OnUnderClick(void) { wp_toggle_style(&doc, WP_UNDERLINE); redraw(); }
void OnLeftClick(void) { wp_set_align(&doc, WP_LEFT); redraw(); }
void OnCenterClick(void) { wp_set_align(&doc, WP_CENTER); redraw(); }
void OnRightClick(void) { wp_set_align(&doc, WP_RIGHT); redraw(); }
void OnFindClick(void) { do_find(0); redraw(); }
void OnReplClick(void) { do_replace(); redraw(); }
void OnCountClick(void) { do_count(); redraw(); }

/* ---- keys ---- */

static void move_done(void)
{
    if (!mark && wp_has_selection(&doc)) doc.anchor = doc.cursor;
}

static void handle_key(unsigned char k)
{
    switch (k) {
    case PW_KEY_F1: pw_dispatch_key(PW_KEY_F1); break;
    case PW_KEY_F3: toolbar_mode = 1; say("Toolbar"); break;
    case PW_KEY_F5: do_find(1); break;
    case PW_KEY_F7: do_save(0); break;
    case 137:                                                        /* F2 */
        mark = (unsigned char)!mark;
        if (mark) doc.anchor = doc.cursor;
        say(mark ? "Marking" : "Mark off");
        break;
    case PW_KEY_LEFT: wp_left(&doc, mark); break;
    case PW_KEY_RIGHT: wp_right(&doc, mark); break;
    case PW_KEY_UP: wp_up(&doc, width, mark); break;
    case PW_KEY_DOWN: wp_down(&doc, width, mark); break;
    case 19: wp_home(&doc, width, mark); break;                     /* HOME */
    case 147: wp_doc_start(&doc, mark); break;                      /* CLR */
    case PW_KEY_DEL: wp_backspace(&doc); break;
    case 148: wp_delete(&doc); break;                               /* INST */
    case PW_KEY_RETURN: wp_insert(&doc, '\n'); break;
    case 0xBF: wp_toggle_style(&doc, WP_BOLD); break;               /* C= B */
    case 0xA2: wp_toggle_style(&doc, WP_ITALIC); break;             /* C= I */
    case 0xB8: wp_toggle_style(&doc, WP_UNDERLINE); break;          /* C= U */
    case 0xBB: do_find(0); break;                                   /* C= F */
    case 0xB2: do_replace(); break;                                 /* C= R */
    case 0xAE: do_save(0); break;                                   /* C= S */
    case 0xB9: do_open(); break;                                    /* C= O */
    case 0xAA: do_new(); break;                                     /* C= N */
    case 0xB3: do_count(); break;                                   /* C= W */
    case 0xB0: wp_select_all(&doc); break;                          /* C= A */
    case 0xAB: do_quit(); break;                                    /* C= Q */
    case 0x81: wp_set_align(&doc, WP_LEFT); break;                  /* C= 1 */
    case 0x95: wp_set_align(&doc, WP_CENTER); break;                /* C= 2 */
    case 0x96: wp_set_align(&doc, WP_RIGHT); break;                 /* C= 3 */
    default:
        k = to_ascii(k);
        if (k >= 32 && k < 127) {
            if (!wp_insert(&doc, (char)k)) say("Full");
        }
        return;
    }
    if (k == PW_KEY_LEFT || k == PW_KEY_RIGHT || k == PW_KEY_UP || k == PW_KEY_DOWN || k == 19 || k == 147) move_done();
}

void user_app_init(void)
{
    pwf_desktop.shown = 0;                          /* the form already showed the desktop; show it again after the new init */
    pw_init(PETWIN_MODE, PW_CHARSET_LOWER);        /* the lower / upper case set: a word processor needs both */
    pw_win_show(&pwf_desktop);
    width = (unsigned char)(pw_cols - 2);
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
    {
        unsigned int i;
        for (i = 0; i < doc.len; ++i) doc.text[i] = (char)to_ascii((unsigned char)doc.text[i]);   /* the literal is PETSCII */
    }
#ifdef WP_SELFTEST
    say(wp_selftest(&doc, "WPTEST"));
#endif
    pw_fill(0, 2, pw_cols, 1, 0x40, PW_R_FRAME);
    redraw();
}

/* petwin calls this while it waits for a key; it never returns, so the editor owns the keyboard. */
void user_app_poll(void)
{
    unsigned char k;
    for (;;) {
        k = read_key();
        pw_idle = 0;                              /* petwin dialogs wait for keys with their own loop */
        if (toolbar_mode) {
            if (k == PW_KEY_F3 || k == PW_KEY_STOP) {
                toolbar_mode = 0;
            } else {
                pw_dispatch_key(k);
            }
        } else {
            handle_key(k);
        }
        pw_idle = user_app_poll;
        redraw();
    }
}

void user_app_shutdown(void)
{
}
