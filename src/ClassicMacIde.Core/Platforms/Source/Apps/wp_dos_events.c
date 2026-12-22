/*
 * Word processor for MS-DOS (FreeRTOS + LVGL, Open Watcom, 16-bit). The toolbar buttons, the page and the status bar
 * are the LVGL form designed in the IDE (gui_task.c); this file is the application. The page is an LVGL label that
 * shows the visible rows of the document; keys are read from the runtime (gui_read_key) and edit the document with the
 * portable core in wp_core.c. Mouse clicks on the toolbar call the OnXxxClick handlers.
 *
 * Keys: cursors, Home, End, PgUp, PgDn move; Backspace and Delete erase; Ctrl+B bold, Ctrl+I italic is Tab so italic is
 * Ctrl+T, Ctrl+U underline, Ctrl+N start / stop marking a block (cursors then extend it, brackets show it),
 * Ctrl+S save, Ctrl+O open, Ctrl+F find, Ctrl+G find again, Ctrl+R replace, Ctrl+W word count. Esc leaves.
 * The 1-bit Hercules and CGA screens have one font, so the styles are stored in the file and named in the status bar.
 */
#include <stdio.h>
#include <string.h>
#include "lvgl.h"
#include "gui.h"
#include "user_events.h"
#include "wp_config.h"
#include "wp_core.h"
#ifdef WP_SELFTEST
#include "wp_selftest.h"
#endif

#define MAX_COLS 78
#define MAX_ROWS 20

enum { P_NONE, P_SAVE, P_OPEN, P_FIND, P_REPL_FIND, P_REPL_WITH };

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static lv_obj_t *page;
static lv_obj_t *status;
static unsigned int top_row;
static unsigned int cols = 70;
static unsigned int rows = 14;
static char file_name[24] = "DOC.WPS";
static char find_text[24];
static char with_text[24];
static char note[32];
static char prompt_label[16];
static char prompt_text[24];
static unsigned char prompt_kind;
static unsigned char mark;
static unsigned char dirty_view = 1;
static char view[(MAX_COLS + 2) * MAX_ROWS + 8];

static void say(const char *m)
{
    strncpy(note, m, sizeof note - 1);
    note[sizeof note - 1] = 0;
    dirty_view = 1;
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
    if (len >= cols) return 0;
    if (doc.align == WP_CENTER) return (cols - len) / 2;
    if (doc.align == WP_RIGHT) return cols - len;
    return 0;
}

static void render(void)
{
    unsigned int r;
    unsigned int s;
    unsigned int n;
    unsigned int e;
    unsigned int i;
    unsigned int pad;
    unsigned int out = 0;
    unsigned int b0 = wp_sel_start(&doc);
    unsigned int b1 = wp_sel_end(&doc);
    char line[80];
    unsigned int col;
    unsigned int row = wp_row_of(&doc, cols, doc.cursor, &col);
    unsigned char st = wp_current_style(&doc);
    if (row < top_row) top_row = row;
    if (row >= top_row + rows) top_row = row - rows + 1;
    s = wp_row_start(&doc, cols, top_row);
    for (r = 0; r < rows && s != WP_NONE; ++r) {
        n = wp_next_line(&doc, s, cols);
        e = content_end(s, n);
        pad = row_pad(s, e);
        while (pad-- > 0) view[out++] = ' ';
        for (i = s; i <= e; ++i) {
            if (wp_has_selection(&doc) && i == b0) view[out++] = '[';
            if (i == doc.cursor && !prompt_kind) view[out++] = '|';
            if (wp_has_selection(&doc) && i == b1 && i != b0) view[out++] = ']';
            if (i < e) view[out++] = doc.text[i] < 32 ? '?' : doc.text[i];
        }
        view[out++] = '\n';
        s = n;
    }
    view[out] = 0;
    lv_label_set_text(page, view);
    if (prompt_kind) {
        sprintf(line, "%s%s_", prompt_label, prompt_text);
    } else {
        sprintf(line, "%s%s  Ln %u Col %u  Words %u  %c%c%c %s%s", file_name, doc.dirty ? "*" : "", row + 1, col + 1,
                wp_word_count(&doc), (st & WP_BOLD) ? 'B' : '-', (st & WP_ITALIC) ? 'I' : '-', (st & WP_UNDERLINE) ? 'U' : '-',
                mark ? "MARK " : "", note);
        note[0] = 0;
    }
    lv_label_set_text(status, line);
    dirty_view = 0;
}

static void begin_prompt(unsigned char kind, const char *label, const char *initial)
{
    prompt_kind = kind;
    strcpy(prompt_label, label);
    strncpy(prompt_text, initial, sizeof prompt_text - 1);
    prompt_text[sizeof prompt_text - 1] = 0;
    gui_set_escape_exits(0U);
    dirty_view = 1;
}

static void end_prompt(unsigned char accepted)
{
    unsigned char kind = prompt_kind;
    unsigned int pos;
    char value[24];
    strcpy(value, prompt_text);
    prompt_kind = P_NONE;
    gui_set_escape_exits(1U);
    dirty_view = 1;
    if (!accepted) return;
    switch (kind) {
    case P_SAVE:
        if (value[0]) {
            strcpy(file_name, value);
            say(wp_save(&doc, file_name) ? "Saved" : "Save failed");
        }
        break;
    case P_OPEN:
        if (value[0]) {
            if (wp_load(&doc, value)) {
                strcpy(file_name, value);
                top_row = 0;
                say("Opened");
            } else {
                say("Not found");
            }
        }
        break;
    case P_FIND:
        strcpy(find_text, value);
        pos = wp_find(&doc, find_text, 0, 1);
        if (pos == WP_NONE) say("Not found");
        else wp_select(&doc, pos, pos + (unsigned int)strlen(find_text));
        break;
    case P_REPL_FIND:
        strcpy(find_text, value);
        begin_prompt(P_REPL_WITH, "With: ", with_text);
        break;
    case P_REPL_WITH:
        strcpy(with_text, value);
        pos = wp_replace_all(&doc, find_text, with_text, 1);
        say(pos ? "Replaced all" : "Not found");
        break;
    default:
        break;
    }
}

static void find_again(void)
{
    unsigned int pos;
    if (!find_text[0]) {
        begin_prompt(P_FIND, "Find: ", find_text);
        return;
    }
    pos = wp_find(&doc, find_text, wp_has_selection(&doc) ? wp_sel_end(&doc) : doc.cursor, 1);
    if (pos == WP_NONE) pos = wp_find(&doc, find_text, 0, 1);
    if (pos == WP_NONE) say("Not found");
    else wp_select(&doc, pos, pos + (unsigned int)strlen(find_text));
}

/* ---- the form's toolbar handlers ---- */

void OnOpenClick(void) { begin_prompt(P_OPEN, "Open: ", file_name); }
void OnSaveClick(void) { begin_prompt(P_SAVE, "Save as: ", file_name); }
void OnBoldClick(void) { wp_toggle_style(&doc, WP_BOLD); dirty_view = 1; }
void OnItalicClick(void) { wp_toggle_style(&doc, WP_ITALIC); dirty_view = 1; }
void OnUnderClick(void) { wp_toggle_style(&doc, WP_UNDERLINE); dirty_view = 1; }
void OnLeftClick(void) { wp_set_align(&doc, WP_LEFT); dirty_view = 1; }
void OnCenterClick(void) { wp_set_align(&doc, WP_CENTER); dirty_view = 1; }
void OnRightClick(void) { wp_set_align(&doc, WP_RIGHT); dirty_view = 1; }
void OnFindClick(void) { begin_prompt(P_FIND, "Find: ", find_text); }
void OnReplClick(void) { begin_prompt(P_REPL_FIND, "Find: ", find_text); }

void OnCountClick(void)
{
    char t[32];
    sprintf(t, "%u words, %u paras", wp_word_count(&doc), wp_paragraph_count(&doc));
    say(t);
}

/* ---- keys ---- */

static void prompt_key(unsigned short key)
{
    unsigned int n = (unsigned int)strlen(prompt_text);
    if (key == 13) end_prompt(1);
    else if (key == 27) end_prompt(0);
    else if (key == 8 && n > 0) prompt_text[n - 1] = 0;
    else if (key >= 32 && key < 127 && n < sizeof prompt_text - 1) {
        prompt_text[n] = (char)key;
        prompt_text[n + 1] = 0;
    }
    dirty_view = 1;
}

static void edit_key(unsigned short key)
{
    unsigned int i;
    switch (key) {
    case 0x14B: wp_left(&doc, mark); break;
    case 0x14D: wp_right(&doc, mark); break;
    case 0x148: wp_up(&doc, cols, mark); break;
    case 0x150: wp_down(&doc, cols, mark); break;
    case 0x147: wp_home(&doc, cols, mark); break;
    case 0x14F: wp_end(&doc, cols, mark); break;
    case 0x149: for (i = 0; i + 1 < rows; ++i) wp_up(&doc, cols, mark); break;
    case 0x151: for (i = 0; i + 1 < rows; ++i) wp_down(&doc, cols, mark); break;
    case 0x153: wp_delete(&doc); break;
    case 8: wp_backspace(&doc); break;
    case 13: wp_insert(&doc, '\n'); break;
    case 9: wp_insert_text(&doc, "    "); break;
    case 2: wp_toggle_style(&doc, WP_BOLD); break;
    case 20: wp_toggle_style(&doc, WP_ITALIC); break;
    case 21: wp_toggle_style(&doc, WP_UNDERLINE); break;
    case 14:
        mark = (unsigned char)!mark;
        if (mark) doc.anchor = doc.cursor;
        break;
    case 19: OnSaveClick(); break;
    case 15: OnOpenClick(); break;
    case 6: OnFindClick(); break;
    case 7: find_again(); break;
    case 18: OnReplClick(); break;
    case 23: OnCountClick(); break;
    default:
        if (key >= 32 && key < 127) {
            if (!wp_insert(&doc, (char)key)) say("Document full");
        } else {
            return;
        }
        break;
    }
    if (!mark && wp_has_selection(&doc) && key >= 0x147 && key <= 0x151) doc.anchor = doc.cursor;
    dirty_view = 1;
}

/* ---- the runtime's hooks ---- */

void user_app_init(void)
{
    lv_obj_t *screen = lv_scr_act();
    unsigned int i;
    unsigned int count = lv_obj_get_child_cnt(screen);
    for (i = 0; i < count; ++i) {
        lv_obj_t *child = lv_obj_get_child(screen, i);
        if (lv_obj_check_type(child, &lv_label_class)) {
            if (!page) page = child;
            else if (!status) status = child;
        }
    }
    if (!page || !status) return;
    /* The designed geometry (position of the Page and Status labels) is known before the first layout pass. */
    cols = (unsigned int)((lv_disp_get_hor_res(NULL) - 2 * lv_obj_get_x(page) - 8) / 9);
    rows = (unsigned int)((lv_obj_get_y(status) - lv_obj_get_y(page)) / 17);
    lv_label_set_long_mode(page, LV_LABEL_LONG_CLIP);
    if (cols > MAX_COLS) cols = MAX_COLS;
    if (rows > MAX_ROWS) rows = MAX_ROWS;
    if (rows < 3) rows = 3;
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
#ifdef WP_SELFTEST
    say(wp_selftest(&doc, "WPTEST.WPS"));
#endif
    render();
}

void user_app_poll(void)
{
    unsigned short key;
    if (!page || !status) return;
    while ((key = gui_read_key()) != 0U) {
        if (prompt_kind) prompt_key(key);
        else edit_key(key);
    }
    if (dirty_view) render();
}

void user_app_shutdown(void)
{
}
