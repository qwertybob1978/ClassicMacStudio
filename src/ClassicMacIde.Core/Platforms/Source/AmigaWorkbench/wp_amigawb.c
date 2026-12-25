/*
 * Word processor as a Workbench application (retro_wb.h): a sizable window on the Workbench screen with menus,
 * file requesters and an unsaved-changes prompt. The document and the editing live in wp_core.c. It uses the
 * Workbench's own pens and font size Topaz 8, so it works with 4 colours on an A500 and on any AGA or RTG screen.
 *
 * Mouse: click to set the cursor, drag to select. Keys: cursors (with Shift they select; with Alt by words and to the
 * ends of the line), Backspace, Del. Everything else is in the menus, with the right-Amiga shortcuts shown there.
 * WP_SELFTEST (wp_config.h) saves a styled text, loads it back and shows PASS or FAIL in the status line.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <intuition/intuition.h>
#include <proto/graphics.h>
#include "retro_wb.h"
#include "wp_config.h"
#include "wp_core.h"
#ifdef WP_SELFTEST
#include "wp_selftest.h"
#endif

enum
{
    M_NEW = 1, M_OPEN, M_SAVE, M_SAVEAS, M_ABOUT, M_QUIT, M_CUT, M_COPY, M_PASTE, M_ALL, M_DELETE,
    M_FIND, M_NEXT, M_REPLACE, M_COUNT, M_PLAIN, M_BOLD, M_ITALIC, M_UNDERLINE, M_LEFT, M_CENTRE, M_RIGHT
};

static const RwbMenuItem menu[] = {
    RWB_MENU("Project"),
    RWB_ITEM("New", 'N', M_NEW), RWB_ITEM("Open...", 'O', M_OPEN), RWB_ITEM("Save", 'S', M_SAVE),
    RWB_ITEM("Save as...", 'W', M_SAVEAS), RWB_SEPARATOR, RWB_ITEM("About...", 'H', M_ABOUT), RWB_ITEM("Quit", 'Q', M_QUIT),
    RWB_MENU("Edit"),
    RWB_ITEM("Cut", 'X', M_CUT), RWB_ITEM("Copy", 'C', M_COPY), RWB_ITEM("Paste", 'V', M_PASTE),
    RWB_ITEM("Select all", 'A', M_ALL), RWB_ITEM("Delete", 0, M_DELETE),
    RWB_MENU("Search"),
    RWB_ITEM("Find...", 'F', M_FIND), RWB_ITEM("Find next", 'G', M_NEXT), RWB_ITEM("Replace all...", 'R', M_REPLACE),
    RWB_ITEM("Word count", 'K', M_COUNT),
    RWB_MENU("Style"),
    RWB_ITEM("Plain", 'P', M_PLAIN), RWB_ITEM("Bold", 'B', M_BOLD), RWB_ITEM("Italic", 'I', M_ITALIC),
    RWB_ITEM("Underline", 'U', M_UNDERLINE),
    RWB_MENU("Format"),
    RWB_ITEM("Align left", 'L', M_LEFT), RWB_ITEM("Centre", 'E', M_CENTRE), RWB_ITEM("Align right", 'T', M_RIGHT),
    RWB_END
};

#define STATUS_H 12
#define MARGIN 4

static RwbWindow *win;
static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static char clipboard[4096];
static char file_name[128] = "welcome.wps";
static char find_text[40], with_text[40], message[96];
static unsigned int top_row;
static int quit_flag, dragging;

static unsigned int columns(void)
{
    int n = (win->width - 2 * MARGIN) / 8;
    return n < 8 ? 8 : (unsigned int)n;
}

static unsigned int rows(void)
{
    int n = (win->height - STATUS_H - 2) / 10;
    return n < 1 ? 1 : (unsigned int)n;
}

static void say(const char *text)
{
    strncpy(message, text, sizeof message - 1);
    message[sizeof message - 1] = 0;
}

/* Keeps the cursor row inside the window. */
static void follow(void)
{
    unsigned int column, row = wp_row_of(&doc, columns(), doc.cursor, &column);
    if (row < top_row) top_row = row;
    if (row >= top_row + rows()) top_row = row - rows() + 1;
}

static void draw_row(unsigned int screen_row, unsigned int start, unsigned int next)
{
    unsigned int width = columns(), i, end, length, shift = 0, cursor_column = 0;
    short y = (short)(screen_row * 10 + 1), x;
    unsigned int from = wp_sel_start(&doc), to = wp_sel_end(&doc);
    int has_cursor = 0;

    rwb_fill(win, 0, (short)(y - 1), win->width, 10, win->pens.paper);
    if (start == WP_NONE) return;
    end = next == WP_NONE ? doc.len : next;
    length = end - start;
    while (length && (doc.text[start + length - 1] == '\n' || doc.text[start + length - 1] == ' ')) --length;
    if (length > width) length = width;
    if (doc.align == WP_CENTER) shift = (width - length) / 2;
    else if (doc.align == WP_RIGHT) shift = width - length;
    if (doc.cursor >= start && (doc.cursor < end || next == WP_NONE)) { has_cursor = 1; cursor_column = doc.cursor - start; }
    if (cursor_column >= width) cursor_column = width - 1;

    for (i = 0; i <= length; ++i) {
        unsigned int at = start + i;
        unsigned char style;
        int selected = at >= from && at < to, cursor = has_cursor && i == cursor_column && from == to;
        char c;
        if (i == length && !cursor && !(has_cursor && cursor_column > length)) break;
        x = (short)(MARGIN + (shift + i) * 8);
        c = i < length ? doc.text[at] : ' ';
        style = i < length ? wp_style_at(&doc, at) : 0;
        SetSoftStyle(win->rp, ((style & WP_BOLD) ? FSF_BOLD : 0) | ((style & WP_ITALIC) ? FSF_ITALIC : 0) |
                              ((style & WP_UNDERLINE) ? FSF_UNDERLINED : 0), FSF_BOLD | FSF_ITALIC | FSF_UNDERLINED);
        if (x + 8 > win->width) break;
        /* Background first, then the glyph alone: a bold glyph drawn with its background would blank itself. */
        rwb_fill(win, x, y, 8, 8, selected ? win->pens.accent : cursor ? win->pens.ink : win->pens.paper);
        SetAPen(win->rp, selected || cursor ? win->pens.paper : win->pens.ink);
        Move(win->rp, win->left + x, win->top + y + 6);
        Text(win->rp, (STRPTR)&c, 1);
    }
    SetSoftStyle(win->rp, 0, FSF_BOLD | FSF_ITALIC | FSF_UNDERLINED);
    if (has_cursor && from == to && cursor_column > length) {
        x = (short)(MARGIN + (shift + cursor_column) * 8);
        rwb_fill(win, x, y, 2, 8, win->pens.ink);
    }
}

static void draw_status(void)
{
    char line[160];
    unsigned int column, row = wp_row_of(&doc, columns(), doc.cursor, &column);
    unsigned char style = wp_current_style(&doc);
    short y = (short)(win->height - STATUS_H);
    {
        char *end = rwb_append(line, file_name, 30);
        end = rwb_append(end, doc.dirty ? "*  Ln " : "  Ln ", 8);
        end = rwb_append_number(end, row + 1);
        end = rwb_append(end, " Col ", 8);
        end = rwb_append_number(end, column + 1);
        end = rwb_append(end, "  ", 2);
        if (style & WP_BOLD) end = rwb_append(end, "B", 1);
        if (style & WP_ITALIC) end = rwb_append(end, "I", 1);
        if (style & WP_UNDERLINE) end = rwb_append(end, "U", 1);
        if (style) end = rwb_append(end, " ", 1);
        rwb_append(end, message, 60);
    }
    rwb_fill(win, 0, y, win->width, STATUS_H, win->pens.background);
    rwb_fill(win, 0, y, win->width, 1, win->pens.shadow);
    rwb_text(win, 4, (short)(y + 3), line, (int)strlen(line), win->pens.text, win->pens.background);
}

static void draw(void)
{
    unsigned int r, start = wp_row_start(&doc, columns(), top_row);
    for (r = 0; r < rows(); ++r) {
        unsigned int next = start == WP_NONE ? WP_NONE : wp_next_line(&doc, start, columns());
        draw_row(r, start, next);
        start = next;
    }
    rwb_fill(win, 0, (short)(rows() * 10), win->width, (short)(win->height - STATUS_H - rows() * 10), win->pens.paper);
    draw_status();
}

/* 1 when the document may be thrown away. */
static int discard(void)
{
    int choice;
    if (!doc.dirty) return 1;
    choice = rwb_message(win, "Word Processor", "The document has changes that are not saved.", "Save|Discard|Cancel");
    if (choice == 1) return 1;
    if (choice != 0) return 0;
    if (!wp_save(&doc, file_name)) { say("Cannot save."); return 0; }
    return 1;
}

static void save(int ask)
{
    if (ask && !rwb_file_request(win, "Save as", file_name, sizeof file_name)) return;
    say(wp_save(&doc, file_name) ? "Saved." : "Cannot save.");
}

static void open_file(void)
{
    char name[128];
    if (!discard()) return;
    strcpy(name, file_name);
    if (!rwb_file_request(win, "Open", name, sizeof name)) return;
    if (!wp_load(&doc, name)) { say("Cannot open the file."); return; }
    strcpy(file_name, name);
    top_row = 0;
    say("Loaded.");
}

static void copy(void)
{
    unsigned int from = wp_sel_start(&doc), n = wp_sel_end(&doc) - from;
    if (!n) { say("Nothing selected."); return; }
    if (n >= sizeof clipboard) { n = sizeof clipboard - 1; say("The clipboard holds 4 KB."); }
    memcpy(clipboard, doc.text + from, n);
    clipboard[n] = 0;
}

static void find(int ask)
{
    unsigned int at;
    if (ask && !rwb_ask(win, "Find", "Text to find:", find_text, sizeof find_text)) return;
    if (!find_text[0]) return;
    at = wp_find(&doc, find_text, wp_sel_end(&doc), 1);
    if (at == WP_NONE) at = wp_find(&doc, find_text, 0, 1);
    if (at == WP_NONE) { say("Not found."); return; }
    wp_select(&doc, at, at + (unsigned int)strlen(find_text));
}

static void command(int id)
{
    char text[96];
    message[0] = 0;
    switch (id) {
    case M_NEW: if (discard()) { wp_clear(&doc); doc.dirty = 0; strcpy(file_name, "untitled.wps"); top_row = 0; } break;
    case M_OPEN: open_file(); break;
    case M_SAVE: save(0); break;
    case M_SAVEAS: save(1); break;
    case M_ABOUT: rwb_message(win, "About", "Word Processor\nA ClassicStudio Workbench example.", "OK"); break;
    case M_QUIT: quit_flag = discard(); break;
    case M_CUT: copy(); if (wp_has_selection(&doc)) wp_delete(&doc); break;
    case M_COPY: copy(); break;
    case M_PASTE: if (clipboard[0] && !wp_insert_text(&doc, clipboard)) say("The document is full."); break;
    case M_ALL: wp_select_all(&doc); break;
    case M_DELETE: if (wp_has_selection(&doc)) wp_delete(&doc); break;
    case M_FIND: find(1); break;
    case M_NEXT: find(0); break;
    case M_REPLACE:
        if (rwb_ask(win, "Replace all", "Text to find:", find_text, sizeof find_text) && find_text[0] &&
            rwb_ask(win, "Replace all", "Replace with:", with_text, sizeof with_text)) {
            rwb_append(rwb_append_number(text, wp_replace_all(&doc, find_text, with_text, 1)), " replaced.", 16);
            say(text);
        }
        break;
    case M_COUNT:
        rwb_append(rwb_append_number(rwb_append(rwb_append_number(rwb_append(rwb_append_number(text, wp_word_count(&doc)),
            " words, ", 16), wp_paragraph_count(&doc)), " paragraphs, ", 16), doc.len), " characters.", 16);
        rwb_message(win, "Word count", text, "OK");
        break;
    case M_PLAIN:
        if (wp_has_selection(&doc)) wp_style_range(&doc, wp_sel_start(&doc), wp_sel_end(&doc), WP_BOLD | WP_ITALIC | WP_UNDERLINE, 0);
        else doc.cur_style = 0;
        break;
    case M_BOLD: wp_toggle_style(&doc, WP_BOLD); break;
    case M_ITALIC: wp_toggle_style(&doc, WP_ITALIC); break;
    case M_UNDERLINE: wp_toggle_style(&doc, WP_UNDERLINE); break;
    case M_LEFT: wp_set_align(&doc, WP_LEFT); break;
    case M_CENTRE: wp_set_align(&doc, WP_CENTER); break;
    case M_RIGHT: wp_set_align(&doc, WP_RIGHT); break;
    default: break;
    }
}

static void key(const RwbEvent *ev)
{
    unsigned char shift = (ev->qualifier & (IEQUALIFIER_LSHIFT | IEQUALIFIER_RSHIFT)) != 0;
    unsigned char alt = (ev->qualifier & (IEQUALIFIER_LALT | IEQUALIFIER_RALT)) != 0;
    message[0] = 0;
    switch (ev->raw) {
    case RWB_KEY_LEFT: if (alt) wp_word_left(&doc, shift); else wp_left(&doc, shift); return;
    case RWB_KEY_RIGHT: if (alt) wp_word_right(&doc, shift); else wp_right(&doc, shift); return;
    case RWB_KEY_UP: if (alt) wp_home(&doc, columns(), shift); else wp_up(&doc, columns(), shift); return;
    case RWB_KEY_DOWN: if (alt) wp_end(&doc, columns(), shift); else wp_down(&doc, columns(), shift); return;
    case RWB_KEY_DEL: wp_delete(&doc); return;
    case RWB_KEY_HELP: command(M_ABOUT); return;
    default: break;
    }
    if (ev->ascii == 8) wp_backspace(&doc);
    else if (ev->ascii == '\r') wp_insert(&doc, '\n');
    else if (ev->ascii == '\t') wp_insert_text(&doc, "    ");
    else if (ev->ascii >= ' ' && ev->ascii < 127) { if (!wp_insert(&doc, (char)ev->ascii)) say("The document is full."); }
}

static unsigned int position_at(short x, short y)
{
    unsigned int row = top_row + (y > 0 ? (unsigned int)y / 10 : 0), width = columns();
    int column = (x - MARGIN + 4) / 8;
    unsigned int start = wp_row_start(&doc, width, row);
    if (start == WP_NONE) return doc.len;
    if (doc.align != WP_LEFT) {
        unsigned int next = wp_next_line(&doc, start, width), end = next == WP_NONE ? doc.len : next;
        unsigned int length = end - start;
        while (length && (doc.text[start + length - 1] == '\n' || doc.text[start + length - 1] == ' ')) --length;
        if (length < width) column -= (int)(doc.align == WP_CENTER ? (width - length) / 2 : width - length);
    }
    return wp_pos_at(&doc, width, row, column < 0 ? 0 : (unsigned int)column);
}

int main(void)
{
    RwbSpec spec;
    RwbEvent ev;

    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    if (!wp_load(&doc, file_name)) wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
    memset(&spec, 0, sizeof spec);
    spec.title = "Word Processor";
    spec.min_width = 260;
    spec.min_height = 80;
    spec.flags = RWB_SIZABLE | RWB_MOUSEMOVE;
    spec.menu = menu;
    win = rwb_open(&spec);
    if (!win) return 20;
#ifdef WP_SELFTEST
    say(wp_selftest(&doc, "wp_selftest.wps"));
    {
        FILE *result = fopen("wp_selftest.result", "w");
        if (result) { fputs(message, result); fputs("\n", result); fclose(result); }
    }
#endif
    draw();
    while (!quit_flag) {
        int changed = 0;
        rwb_wait(win);
        while (!quit_flag && rwb_next_event(win, &ev)) {
            switch (ev.type) {
            case RWB_EV_CLOSE: command(M_QUIT); changed = 1; break;
            case RWB_EV_KEY: key(&ev); follow(); changed = 1; break;
            case RWB_EV_MENU: command(ev.id); follow(); changed = 1; break;
            case RWB_EV_RESIZE: follow(); changed = 1; break;
            case RWB_EV_REFRESH: changed = 1; break;
            case RWB_EV_MOUSEDOWN:
                if (ev.button != 1 || ev.y < 0 || ev.y >= (short)(rows() * 10) || ev.x < 0) break;
                if (ev.qualifier & (IEQUALIFIER_LSHIFT | IEQUALIFIER_RSHIFT)) wp_select(&doc, doc.anchor, position_at(ev.x, ev.y));
                else { unsigned int at = position_at(ev.x, ev.y); wp_select(&doc, at, at); dragging = 1; }
                changed = 1;
                break;
            case RWB_EV_MOUSEUP: dragging = 0; break;
            case RWB_EV_MOVE:
                if (dragging) {
                    unsigned int at = position_at(ev.x, ev.y);
                    if (at != doc.cursor) { wp_select(&doc, doc.anchor, at); follow(); changed = 1; }
                }
                break;
            default: break;
            }
        }
        if (changed && !quit_flag) draw();
    }
    rwb_close(win);
    return 0;
}
