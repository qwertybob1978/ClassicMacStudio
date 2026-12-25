/*
 * The word processor as a desktop application: a window with menus, a scroll bar, mouse selection, real bold, italic
 * and underline where the desktop draws them, find and replace and file names asked the desktop's way. It runs on GEM
 * (Atari ST) and on the RISC OS Wimp through desk.h; the text itself is wp_core.
 */
#include <string.h>
#include <stdio.h>
#include "desk.h"
#include "wp_core.h"
#include "wp_config.h"

enum { M_NEW = 1, M_OPEN, M_SAVE, M_SAVEAS, M_QUIT, M_CUT, M_COPY, M_PASTE, M_ALL, M_FIND, M_NEXT, M_REPLACE,
       M_BOLD, M_ITALIC, M_UNDER, M_LEFT, M_CENTER, M_RIGHT, M_COUNT };

static const desk_item file_items[] = {
    { "New       ^N", M_NEW }, { "Open...   ^O", M_OPEN }, { "Save      ^S", M_SAVE }, { "Save as...", M_SAVEAS },
    { "-", 0 }, { "Quit      ^Q", M_QUIT }, { 0, 0 }
};
static const desk_item edit_items[] = {
    { "Cut       ^X", M_CUT }, { "Copy      ^C", M_COPY }, { "Paste     ^V", M_PASTE }, { "Select all ^A", M_ALL },
    { "-", 0 }, { "Find...   ^F", M_FIND }, { "Find next ^G", M_NEXT }, { "Replace all...", M_REPLACE }, { 0, 0 }
};
static const desk_item style_items[] = {
    { "Bold      ^B", M_BOLD }, { "Italic    ^T", M_ITALIC }, { "Underline ^U", M_UNDER }, { "-", 0 },
    { "Align left", M_LEFT }, { "Centre", M_CENTER }, { "Align right", M_RIGHT }, { "-", 0 },
    { "Count words", M_COUNT }, { 0, 0 }
};
static const desk_menu menus[] = { { "File", file_items }, { "Edit", edit_items }, { "Style", style_items }, { 0, 0 } };

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static char clip[4096];
static char file_name[128];
static char find_text[32], with_text[32];
static char message[64];
static unsigned int top_row;
static int cw, ch, columns, rows, window_w, window_h;

static int status_height(void) { return ch + 4; }

static void layout(void)
{
    desk_size(&window_w, &window_h);
    columns = (window_w - 2 * cw) / cw;
    if (columns < 8) columns = 8;
    if (columns > 90) columns = 90;
    rows = (window_h - status_height()) / ch;
    if (rows < 1) rows = 1;
}

/* The indent of a visual line for the paragraph alignment (one alignment for the document). */
static int indent(unsigned int start, unsigned int end)
{
    int length = (int)(end - start);
    while (length > 0 && (doc.text[start + length - 1] == ' ' || doc.text[start + length - 1] == '\n')) --length;
    if (doc.align == WP_CENTER) return (columns - length) / 2;
    if (doc.align == WP_RIGHT) return columns - length;
    return 0;
}

static void draw_line(int screen_row)
{
    int y = status_height() + screen_row * ch, x;
    unsigned int start = wp_row_start(&doc, (unsigned int)columns, top_row + screen_row), end, next, i, from, to;
    unsigned int cursor_col, cursor_row;
    desk_fill(0, y, window_w, ch, DESK_WHITE);
    if (start == WP_NONE) return;
    next = wp_next_line(&doc, start, (unsigned int)columns);
    end = next == WP_NONE ? doc.len : next;
    x = cw + indent(start, end) * cw;
    from = wp_sel_start(&doc);
    to = wp_sel_end(&doc);
    for (i = start; i < end && doc.text[i] != '\n'; ) {
        unsigned char style = wp_style_at(&doc, i);
        int selected = i >= from && i < to;
        unsigned int j = i + 1;
        while (j < end && doc.text[j] != '\n' && wp_style_at(&doc, j) == style && (j >= from && j < to) == selected) ++j;
        if (selected) desk_fill(x + (int)(i - start) * cw, y, (int)(j - i) * cw, ch, DESK_BLACK);
        desk_text(x + (int)(i - start) * cw, y, doc.text + i, (int)(j - i), selected ? DESK_WHITE : DESK_BLACK,
                  (style & WP_BOLD ? DESK_BOLD : 0) | (style & WP_ITALIC ? DESK_ITALIC : 0) |
                  (style & WP_UNDERLINE ? DESK_UNDERLINE : 0));
        i = j;
    }
    cursor_row = wp_row_of(&doc, (unsigned int)columns, doc.cursor, &cursor_col);
    if (cursor_row == top_row + screen_row)
        desk_fill(x + (int)cursor_col * cw, y, 2, ch, DESK_BLACK);
}

static void draw(void)
{
    char status[128];
    unsigned int row, col;
    int i;
    layout();
    row = wp_row_of(&doc, (unsigned int)columns, doc.cursor, &col);
    if (message[0]) strcpy(status, message);
    else sprintf(status, "Line %u Col %u  %s%s%s %s", row + 1, col + 1,
                 wp_current_style(&doc) & WP_BOLD ? "B" : "-", wp_current_style(&doc) & WP_ITALIC ? "I" : "-",
                 wp_current_style(&doc) & WP_UNDERLINE ? "U" : "-", doc.dirty ? "(changed)" : "");
    desk_fill(0, 0, window_w, status_height() - 1, DESK_WHITE);
    desk_text(cw, 2, status, -1, DESK_BLACK, 0);
    desk_fill(0, status_height() - 1, window_w, 1, DESK_BLACK);
    for (i = 0; i < rows; ++i) draw_line(i);
    desk_fill(0, status_height() + rows * ch, window_w, window_h - status_height() - rows * ch, DESK_WHITE);
}

static void show_title(void)
{
    char title[160];
    const char *name = file_name;
    const char *p;
    for (p = file_name; *p; ++p) if (*p == '\\' || (*p == '.' && p[1] != 'w')) name = p + 1;
    sprintf(title, "Word Processor - %s%s", name[0] ? name : "Untitled", doc.dirty ? " *" : "");
    desk_title(title);
}

/* Keeps the cursor visible and repaints; full: every line, else from the cursor's paragraph down. */
static void update(int full)
{
    unsigned int row, col, old = top_row, total;
    layout();
    row = wp_row_of(&doc, (unsigned int)columns, doc.cursor, &col);
    if (row < top_row) top_row = row;
    if (row >= top_row + rows) top_row = row - rows + 1;
    total = wp_row_count(&doc, (unsigned int)columns);
    desk_scroll_range((int)total, rows, (int)top_row);
    if (full || old != top_row) {
        desk_refresh(0, 0, window_w, window_h);
    } else {
        int first = (int)(row - top_row) - 1;
        if (first < 0) first = 0;
        desk_refresh(0, 0, window_w, status_height());
        desk_refresh(0, status_height() + first * ch, window_w, window_h - status_height() - first * ch);
    }
}

static void copy_selection(void)
{
    unsigned int from = wp_sel_start(&doc), to = wp_sel_end(&doc);
    if (to - from >= sizeof clip) to = from + sizeof clip - 1;
    if (to > from) {
        memcpy(clip, doc.text + from, to - from);
        clip[to - from] = 0;
    }
}

static int may_discard(void)
{
    return !doc.dirty || desk_alert("The document has changes that are not saved. Discard them?", "Discard|Cancel") == 0;
}

static void save(int ask)
{
    char path[128];
    strcpy(path, file_name[0] ? file_name : "letter.wps");
    if (ask || !file_name[0]) {
        if (!desk_ask_file("Save document as", path, sizeof path, 1)) return;
    }
    if (wp_save(&doc, path)) {
        strcpy(file_name, path);
        strcpy(message, "Saved.");
    } else {
        desk_alert("The document could not be saved.", "OK");
    }
    show_title();
}

static void open_file(const char *path)
{
    if (wp_load(&doc, path)) {
        strncpy(file_name, path, sizeof file_name - 1);
        top_row = 0;
        strcpy(message, "Loaded.");
    } else {
        desk_alert("That file could not be read.", "OK");
    }
    show_title();
}

static void find(int ask_first)
{
    unsigned int at;
    if (ask_first && !desk_ask_text("Find:", find_text, sizeof find_text)) return;
    if (!find_text[0]) return;
    at = wp_find(&doc, find_text, wp_sel_end(&doc), 1);
    if (at == WP_NONE) at = wp_find(&doc, find_text, 0, 1);
    if (at == WP_NONE) strcpy(message, "Not found.");
    else wp_select(&doc, at, at + (unsigned int)strlen(find_text));
}

static int command(int id)
{
    switch (id) {
    case M_NEW:
        if (may_discard()) { wp_clear(&doc); file_name[0] = 0; top_row = 0; show_title(); }
        break;
    case M_OPEN: {
        char path[128];
        strcpy(path, file_name[0] ? file_name : "letter.wps");
        if (may_discard() && desk_ask_file("Open document", path, sizeof path, 0)) open_file(path);
        break;
    }
    case M_SAVE: save(0); break;
    case M_SAVEAS: save(1); break;
    case M_QUIT: return may_discard();
    case M_CUT: copy_selection(); if (wp_has_selection(&doc)) wp_delete(&doc); break;
    case M_COPY: copy_selection(); break;
    case M_PASTE: wp_insert_text(&doc, clip); break;
    case M_ALL: wp_select_all(&doc); break;
    case M_FIND: find(1); break;
    case M_NEXT: find(0); break;
    case M_REPLACE:
        if (desk_ask_text("Replace all of:", find_text, sizeof find_text) && find_text[0] &&
            desk_ask_text("With:", with_text, sizeof with_text))
            sprintf(message, "%u replaced.", wp_replace_all(&doc, find_text, with_text, 1));
        break;
    case M_BOLD: wp_toggle_style(&doc, WP_BOLD); break;
    case M_ITALIC: wp_toggle_style(&doc, WP_ITALIC); break;
    case M_UNDER: wp_toggle_style(&doc, WP_UNDERLINE); break;
    case M_LEFT: wp_set_align(&doc, WP_LEFT); break;
    case M_CENTER: wp_set_align(&doc, WP_CENTER); break;
    case M_RIGHT: wp_set_align(&doc, WP_RIGHT); break;
    case M_COUNT:
        sprintf(message, "%u words, %u paragraphs, %u characters.", wp_word_count(&doc), wp_paragraph_count(&doc), doc.len);
        break;
    }
    return 0;
}

static int shortcut(int key)
{
    switch (key) {
    case 14: return M_NEW;
    case 15: return M_OPEN;
    case 19: return M_SAVE;
    case 17: return M_QUIT;
    case 24: return M_CUT;
    case 3: return M_COPY;
    case 22: return M_PASTE;
    case 1: return M_ALL;
    case 6: return M_FIND;
    case 7: return M_NEXT;
    case 2: return M_BOLD;
    case 20: return M_ITALIC;
    case 21: return M_UNDER;
    default: return 0;
    }
}

/* The document position under a point of the window. */
static unsigned int position_at(int x, int y)
{
    int screen_row = (y - status_height()) / ch;
    unsigned int row, start, next, col;
    if (y < status_height()) screen_row = -1;
    if (screen_row < 0 && top_row == 0) screen_row = 0;
    row = top_row + screen_row;
    if (row >= wp_row_count(&doc, (unsigned int)columns)) row = wp_row_count(&doc, (unsigned int)columns) - 1;
    start = wp_row_start(&doc, (unsigned int)columns, row);
    next = wp_next_line(&doc, start, (unsigned int)columns);
    col = (unsigned int)((x - cw - indent(start, next == WP_NONE ? doc.len : next) * cw + cw / 2) / cw);
    if ((int)col < 0) col = 0;
    return wp_pos_at(&doc, (unsigned int)columns, row, col);
}

int main(void)
{
    desk_event e;
    int done = 0;
    unsigned int anchor = 0;
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
    doc.dirty = 0;
    desk_draw_handler(draw);
    if (desk_open("Word Processor", menus, 0, 0, 1)) return 1;
    cw = desk_char_width();
    ch = desk_char_height();
    show_title();
    update(1);
    while (!done) {
        unsigned char was_dirty = doc.dirty;
        int full = 0, extend;
        desk_wait(&e, -1);
        extend = e.shift != 0;
        if (e.type != DESK_NONE && e.type != DESK_SCROLL) message[0] = 0;
        switch (e.type) {
        case DESK_QUIT:
            done = may_discard();
            break;
        case DESK_MENU:
            done = command(e.id);
            full = 1;
            break;
        case DESK_RESIZE:
            full = 1;
            break;
        case DESK_DROP:
            if (may_discard()) open_file(e.path);
            full = 1;
            break;
        case DESK_SCROLL: {
            /* the cursor follows the view, so that the next key does not jump back */
            unsigned int col;
            unsigned int row = wp_row_of(&doc, (unsigned int)columns, doc.cursor, &col);
            top_row = (unsigned int)e.position;
            if (row < top_row) doc.cursor = doc.anchor = wp_pos_at(&doc, (unsigned int)columns, top_row, col);
            else if (row >= top_row + rows) doc.cursor = doc.anchor = wp_pos_at(&doc, (unsigned int)columns, top_row + rows - 1, col);
            full = 1;
            break;
        }
        case DESK_CLICK:
            anchor = position_at(e.x, e.y);
            full = wp_has_selection(&doc);
            doc.cursor = doc.anchor = anchor;
            full = 1;
            break;
        case DESK_DRAG:
            wp_select(&doc, anchor, position_at(e.x, e.y));
            full = 1;
            break;
        case DESK_KEY:
            full = wp_has_selection(&doc) || extend;
            if (shortcut(e.key)) {
                done = command(shortcut(e.key));
                full = 1;
            } else if (e.key == DESK_K_LEFT) wp_left(&doc, (unsigned char)extend), full = 1;
            else if (e.key == DESK_K_RIGHT) wp_right(&doc, (unsigned char)extend), full = 1;
            else if (e.key == DESK_K_UP) wp_up(&doc, (unsigned int)columns, (unsigned char)extend), full = 1;
            else if (e.key == DESK_K_DOWN) wp_down(&doc, (unsigned int)columns, (unsigned char)extend), full = 1;
            else if (e.key == DESK_K_HOME) wp_home(&doc, (unsigned int)columns, (unsigned char)extend), full = 1;
            else if (e.key == DESK_K_END) wp_end(&doc, (unsigned int)columns, (unsigned char)extend), full = 1;
            else if (e.key == DESK_K_BACKSPACE) wp_backspace(&doc);
            else if (e.key == DESK_K_DELETE) wp_delete(&doc);
            else if (e.key == DESK_K_ENTER) wp_insert(&doc, '\n');
            else if (e.key >= 32 && e.key < 127) wp_insert(&doc, (char)e.key);
            break;
        default:
            break;
        }
        if (!done) {
            if (doc.dirty != was_dirty) show_title();
            update(full);
        }
    }
    desk_close();
    return 0;
}
