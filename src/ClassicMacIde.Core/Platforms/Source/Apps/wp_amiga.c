/*
 * Word processor for the Amiga (LVGL runtime, amiga-gcc). The form (toolbar buttons, styled page and status line) is
 * designed in the IDE and generated into form.c; this file is the application. It finds the page and the status
 * label in form_ready(), draws the document into a span group (two sizes, colours and underline show the styles)
 * and edits it with the portable core in wp_core.c. Prompts are small LVGL dialogs (Save as, Open, Find, Replace).
 *
 * Keys: cursors move, Backspace deletes. Ctrl+B bold, Ctrl+E italic, Ctrl+U underline, Ctrl+N start / stop marking a
 * block (then the cursors extend it), Ctrl+F find, Ctrl+G find again, Ctrl+K replace, Ctrl+O open, Ctrl+P save,
 * Ctrl+W word count, Ctrl+A line start, Ctrl+D line end. Esc leaves the program.
 * Bold = the larger font, italic = blue, underline = underline, selection = orange.
 *
 * Two variants, chosen when the project is created (wp_config.h): the compact 320 x 256 page (Montserrat 12 and 14) and,
 * with WP_HIRES, the 640 x 512 interlaced page (Montserrat 16 and 18, 64 columns by 17 rows, single-row toolbar).
 * Files go through dos.library (libnix stdio): type any path in Save as / Open (RAM:Letter.wps, DH0:Docs/Note.wps ...).
 * WP_SELFTEST (wp_config.h) types a styled text, saves it, clears the document, loads it back and shows PASS or FAIL.
 */
#include <stdio.h>
#include <string.h>
/* libnix printf pulls in the floating point library (mathieeedoubbas), so LVGL's own formatter is used. */
#include "lvgl.h"
#include "wp_config.h"
#include "wp_core.h"

#ifdef WP_HIRES
#define COLS 64
#define ROWS 17
#define FONT_NORMAL (&lv_font_montserrat_16)
#define FONT_BOLD (&lv_font_montserrat_18)
#else
#define COLS 40
#define ROWS 10
#define FONT_NORMAL (&lv_font_montserrat_12)
#define FONT_BOLD (&lv_font_montserrat_14)
#endif

enum { P_NONE, P_SAVE, P_OPEN, P_FIND, P_REPL_FIND, P_REPL_WITH };

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static lv_obj_t *page;
static lv_obj_t *status;
static lv_obj_t *dialog;
static lv_obj_t *dialog_input;
static unsigned int top_row;
static char file_name[48] = "welcome.wps";
static char find_text[32];
static char with_text[32];
static char note[40];
static unsigned char mark;
static unsigned char prompt_kind;
static char selftest_note[96];

void OnOpenClick(void);
void OnSaveClick(void);
void OnFindClick(void);
void OnReplClick(void);
void OnCountClick(void);

static void redraw(void);

static void say(const char *m)
{
    strncpy(note, m, sizeof note - 1);
    note[sizeof note - 1] = 0;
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
    if (len >= COLS) return 0;
    if (doc.align == WP_CENTER) return (COLS - len) / 2;
    if (doc.align == WP_RIGHT) return COLS - len;
    return 0;
}

/* ---- the page ---- */

/* A span group breaks a line only at a newline that is followed by more text in the same span, so the newline that
   starts a row is put at the front of the row's first span. */
static unsigned char pending_newline;

static void clear_spans(void)
{
    while (lv_spangroup_get_child_cnt(page) > 0) {
        lv_spangroup_del_span(page, lv_spangroup_get_child(page, 0));
    }
}

static void add_span(const char *s, unsigned char style, unsigned char selected, unsigned char cursor)
{
    char joined[COLS + 8];
    lv_span_t *span = lv_spangroup_new_span(page);
    if (pending_newline) {
        joined[0] = '\n';
        strncpy(joined + 1, s, sizeof joined - 2);
        joined[sizeof joined - 1] = 0;
        s = joined;
        pending_newline = 0;
    }
    lv_span_set_text(span, s);
    lv_style_set_text_font(&span->style, (style & WP_BOLD) ? FONT_BOLD : FONT_NORMAL);
    if (cursor) lv_style_set_text_color(&span->style, lv_color_make(220, 0, 0));
    else if (selected) lv_style_set_text_color(&span->style, lv_color_make(210, 100, 0));
    else if (style & WP_ITALIC) lv_style_set_text_color(&span->style, lv_color_make(30, 60, 200));
    else lv_style_set_text_color(&span->style, lv_color_make(16, 16, 16));
    if ((style & WP_UNDERLINE) || selected) lv_style_set_text_decor(&span->style, LV_TEXT_DECOR_UNDERLINE);
}

static void draw_page(void)
{
    char run[COLS + 3];
    unsigned int rows = 0;
    unsigned int s = wp_row_start(&doc, COLS, top_row);
    unsigned int n;
    unsigned int e;
    unsigned int i;
    unsigned int len;
    unsigned int pad;
    unsigned int b0 = wp_sel_start(&doc);
    unsigned int b1 = wp_sel_end(&doc);
    unsigned char style;
    unsigned char sel;
    unsigned char st2;
    unsigned char sel2;
    clear_spans();
    while (rows < ROWS) {
        if (s == WP_NONE) break;
        pending_newline = (unsigned char)(rows > 0);
        n = wp_next_line(&doc, s, COLS);
        e = content_end(s, n);
        pad = row_pad(s, e);
        len = 0;
        while (len < pad) run[len++] = ' ';
        style = 0;
        sel = 0;
        for (i = s; i <= e; ++i) {
            unsigned char at_cursor = (unsigned char)(i == doc.cursor);
            if (i < e) {
                st2 = (unsigned char)(wp_style_at(&doc, i) & 7);
                sel2 = (unsigned char)(i >= b0 && i < b1);
            } else {
                st2 = style;
                sel2 = sel;
            }
            if (len > 0 && (st2 != style || sel2 != sel || at_cursor || i == e)) {
                run[len] = 0;
                add_span(run, style, sel, 0);
                len = 0;
            }
            style = st2;
            sel = sel2;
            if (at_cursor) {
                add_span("|", style, 0, 1);
            }
            if (i < e && len < sizeof run - 3) {
                run[len++] = doc.text[i] < 32 ? '?' : doc.text[i];
            }
        }
        if (len > 0) {
            run[len] = 0;
            add_span(run, style, sel, 0);
        }
        if (pending_newline) add_span(" ", 0, 0, 0);   /* an empty row */
        s = n;
        ++rows;
    }
    lv_spangroup_refr_mode(page);
}

static void draw_status(void)
{
    char line[96];
    unsigned int col;
    unsigned int row = wp_row_of(&doc, COLS, doc.cursor, &col);
    unsigned char st = wp_current_style(&doc);
    lv_snprintf(line, sizeof line, "%s%s  Ln %u Col %u  Words %u  %c%c%c %s%s%s", file_name, doc.dirty ? "*" : "", row + 1, col + 1,
            wp_word_count(&doc), (st & WP_BOLD) ? 'B' : '-', (st & WP_ITALIC) ? 'I' : '-', (st & WP_UNDERLINE) ? 'U' : '-',
            mark ? "MARK " : "", note, selftest_note);
    note[0] = 0;
    lv_label_set_text(status, line);
}

static void redraw(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, COLS, doc.cursor, &col);
    if (row < top_row) top_row = row;
    if (row >= top_row + ROWS) top_row = row - ROWS + 1;
    draw_page();
    draw_status();
}

/* ---- prompts ---- */

static void close_dialog(void)
{
    if (dialog) {
        lv_obj_del(dialog);
        dialog = 0;
        dialog_input = 0;
    }
    prompt_kind = P_NONE;
    lv_group_focus_obj(page);
}

static void open_dialog(unsigned char kind, const char *title, const char *initial);

static void accept(void)
{
    char value[40];
    unsigned char kind = prompt_kind;
    unsigned int pos;
    strncpy(value, lv_textarea_get_text(dialog_input), sizeof value - 1);
    value[sizeof value - 1] = 0;
    close_dialog();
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
        open_dialog(P_REPL_WITH, "Replace with", with_text);
        return;
    case P_REPL_WITH:
        strcpy(with_text, value);
        pos = wp_replace_all(&doc, find_text, with_text, 1);
        say(pos ? "Replaced all" : "Not found");
        break;
    default:
        break;
    }
    redraw();
}

static void dialog_event(lv_event_t *e)
{
    lv_event_code_t code = lv_event_get_code(e);
    if (code == LV_EVENT_READY) {
        accept();
    }
}

static void ok_event(lv_event_t *e)
{
    (void)e;
    accept();
}

static void cancel_event(lv_event_t *e)
{
    (void)e;
    close_dialog();
    redraw();
}

static void open_dialog(unsigned char kind, const char *title, const char *initial)
{
    lv_obj_t *label;
    lv_obj_t *button;
    if (dialog) return;
    prompt_kind = kind;
    dialog = lv_obj_create(lv_scr_act());
    lv_obj_set_size(dialog, 230, 96);
    lv_obj_center(dialog);
    label = lv_label_create(dialog);
    lv_label_set_text(label, title);
    lv_obj_align(label, LV_ALIGN_TOP_LEFT, 0, 0);
    dialog_input = lv_textarea_create(dialog);
    lv_textarea_set_one_line(dialog_input, true);
    lv_textarea_set_max_length(dialog_input, 38);
    lv_textarea_set_text(dialog_input, initial);
    lv_obj_set_size(dialog_input, 200, 28);
    lv_obj_align(dialog_input, LV_ALIGN_TOP_LEFT, 0, 20);
    lv_obj_add_event_cb(dialog_input, dialog_event, LV_EVENT_READY, 0);
    button = lv_btn_create(dialog);
    lv_obj_set_size(button, 60, 22);
    lv_obj_align(button, LV_ALIGN_BOTTOM_LEFT, 0, 0);
    label = lv_label_create(button);
    lv_label_set_text(label, "OK");
    lv_obj_center(label);
    lv_obj_add_event_cb(button, ok_event, LV_EVENT_CLICKED, 0);
    button = lv_btn_create(dialog);
    lv_obj_set_size(button, 60, 22);
    lv_obj_align(button, LV_ALIGN_BOTTOM_RIGHT, 0, 0);
    label = lv_label_create(button);
    lv_label_set_text(label, "Cancel");
    lv_obj_center(label);
    lv_obj_add_event_cb(button, cancel_event, LV_EVENT_CLICKED, 0);
    lv_group_focus_obj(dialog_input);
}

/* ---- commands: toolbar buttons and keys ---- */

static void after_toolbar(void)
{
    if (!dialog) lv_group_focus_obj(page);
    redraw();
}

void OnOpenClick(void) { open_dialog(P_OPEN, "Open file", file_name); }
void OnSaveClick(void) { open_dialog(P_SAVE, "Save as", file_name); }
void OnBoldClick(void) { wp_toggle_style(&doc, WP_BOLD); after_toolbar(); }
void OnItalicClick(void) { wp_toggle_style(&doc, WP_ITALIC); after_toolbar(); }
void OnUnderClick(void) { wp_toggle_style(&doc, WP_UNDERLINE); after_toolbar(); }
void OnLeftClick(void) { wp_set_align(&doc, WP_LEFT); after_toolbar(); }
void OnCenterClick(void) { wp_set_align(&doc, WP_CENTER); after_toolbar(); }
void OnRightClick(void) { wp_set_align(&doc, WP_RIGHT); after_toolbar(); }
void OnFindClick(void) { open_dialog(P_FIND, "Find", find_text); }
void OnReplClick(void) { open_dialog(P_REPL_FIND, "Replace: find", find_text); }

void OnCountClick(void)
{
    char t[40];
    lv_snprintf(t, sizeof t, "%u words, %u paragraphs", wp_word_count(&doc), wp_paragraph_count(&doc));
    say(t);
    after_toolbar();
}

static void find_again(void)
{
    unsigned int pos;
    if (!find_text[0]) {
        open_dialog(P_FIND, "Find", find_text);
        return;
    }
    pos = wp_find(&doc, find_text, wp_has_selection(&doc) ? wp_sel_end(&doc) : doc.cursor, 1);
    if (pos == WP_NONE) pos = wp_find(&doc, find_text, 0, 1);
    if (pos == WP_NONE) say("Not found");
    else wp_select(&doc, pos, pos + (unsigned int)strlen(find_text));
}

static void page_key(lv_event_t *e)
{
    uint32_t key = lv_event_get_key(e);
    if (dialog) return;
    switch (key) {
    case LV_KEY_LEFT: wp_left(&doc, mark); break;
    case LV_KEY_RIGHT: wp_right(&doc, mark); break;
    case LV_KEY_UP: wp_up(&doc, COLS, mark); break;
    case LV_KEY_DOWN: wp_down(&doc, COLS, mark); break;
    case LV_KEY_BACKSPACE: wp_backspace(&doc); break;
    case 127: wp_delete(&doc); break;
    case LV_KEY_ENTER: wp_insert(&doc, '\n'); break;
    case 1: wp_home(&doc, COLS, mark); break;                      /* ^A */
    case 4: wp_end(&doc, COLS, mark); break;                       /* ^D */
    case 2: wp_toggle_style(&doc, WP_BOLD); break;                 /* ^B */
    case 5: wp_toggle_style(&doc, WP_ITALIC); break;               /* ^E */
    case 21: wp_toggle_style(&doc, WP_UNDERLINE); break;           /* ^U */
    case 14:                                                       /* ^N */
        mark = (unsigned char)!mark;
        if (mark) doc.anchor = doc.cursor;
        break;
    case 6: OnFindClick(); return;                                 /* ^F */
    case 7: find_again(); break;                                   /* ^G */
    case 11: OnReplClick(); return;                                /* ^K */
    case 15: OnOpenClick(); return;                                /* ^O */
    case 16: OnSaveClick(); return;                                /* ^P */
    case 23: OnCountClick(); return;                               /* ^W */
    default:
        if (key >= 32 && key < 127) {
            if (!wp_insert(&doc, (char)key)) say("Document full");
        }
        break;
    }
    if (!mark && wp_has_selection(&doc) && (key == LV_KEY_LEFT || key == LV_KEY_RIGHT || key == LV_KEY_UP || key == LV_KEY_DOWN)) {
        doc.anchor = doc.cursor;
    }
    redraw();
}

#ifdef WP_SELFTEST
#ifndef WP_SELFTEST_FILE
#define WP_SELFTEST_FILE "wp_selftest.wps"
#endif
static char before_buf[WP_CAPACITY * 2 + 16];
static char after_buf[WP_CAPACITY * 2 + 16];

/* Types a styled, centred text, saves it, wipes the document, loads the file and compares the serialised forms. */
static void selftest(void)
{
    unsigned int a, b, len_before;
    unsigned char previous = 0;
    FILE *result;
    wp_clear(&doc);
    wp_insert_text(&doc, "Selftest: plain ");
    wp_toggle_style(&doc, WP_BOLD);
    wp_insert_text(&doc, "bold ");
    wp_toggle_style(&doc, WP_BOLD);
    wp_toggle_style(&doc, WP_ITALIC);
    wp_insert_text(&doc, "italic ");
    wp_toggle_style(&doc, WP_ITALIC);
    wp_toggle_style(&doc, WP_UNDERLINE);
    wp_insert_text(&doc, "underlined\nSecond paragraph, with punctuation: 1 + 2 = 3; \"quoted\".\n");
    wp_set_align(&doc, WP_CENTER);
    len_before = doc.len;
    a = wp_serialize(&doc, before_buf, sizeof before_buf);
    /* A file left by an earlier run of the program is loaded instead of written: that proves the data outlives the process. */
    {
        FILE *probe = fopen(WP_SELFTEST_FILE, "r");
        if (probe) { fclose(probe); previous = 1; }
    }
    if (!previous && (!a || !wp_save(&doc, WP_SELFTEST_FILE))) {
        strcpy(selftest_note, "SELFTEST FAIL: cannot save");
        return;
    }
    wp_clear(&doc);
    if (doc.len != 0) { strcpy(selftest_note, "SELFTEST FAIL: clear"); return; }
    if (!wp_load(&doc, WP_SELFTEST_FILE)) { strcpy(selftest_note, "SELFTEST FAIL: cannot load"); return; }
    b = wp_serialize(&doc, after_buf, sizeof after_buf);
    if (a == b && doc.len == len_before && memcmp(before_buf, after_buf, a) == 0) {
        lv_snprintf(selftest_note, sizeof selftest_note, previous ? "SELFTEST PASS %u chars from previous run" : "SELFTEST PASS %u chars reloaded", len_before);
    } else {
        lv_snprintf(selftest_note, sizeof selftest_note, "SELFTEST FAIL: reloaded %u bytes, expected %u", b, a);
    }
    result = fopen("wp_selftest.result", "w");
    if (result) { fputs(selftest_note, result); fputs("\n", result); fclose(result); }
}
#endif

/* Called by the generated form_create() once every control exists. */
void form_ready(void)
{
    lv_obj_t *screen = lv_scr_act();
    unsigned int i;
    unsigned int count = lv_obj_get_child_cnt(screen);
    for (i = 0; i < count; ++i) {
        lv_obj_t *child = lv_obj_get_child(screen, i);
        if (!page && lv_obj_check_type(child, &lv_spangroup_class)) page = child;
        else if (!status && lv_obj_check_type(child, &lv_label_class)) status = child;
    }
    if (!page || !status) return;
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    if (!wp_load(&doc, file_name)) wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
    lv_obj_set_style_bg_color(page, lv_color_white(), LV_PART_MAIN);
    lv_obj_set_style_bg_opa(page, LV_OPA_COVER, LV_PART_MAIN);
    lv_obj_set_style_border_width(page, 1, LV_PART_MAIN);
    lv_obj_set_style_pad_all(page, 3, LV_PART_MAIN);
    while (lv_spangroup_get_child_cnt(page) > 0) {
        lv_spangroup_del_span(page, lv_spangroup_get_child(page, 0));
    }
    lv_spangroup_set_mode(page, LV_SPAN_MODE_FIXED);
    lv_spangroup_set_overflow(page, LV_SPAN_OVERFLOW_CLIP);
    lv_obj_add_flag(page, LV_OBJ_FLAG_CLICKABLE);
    lv_obj_add_event_cb(page, page_key, LV_EVENT_KEY, 0);
    lv_group_add_obj(lv_group_get_default(), page);
    lv_group_focus_obj(page);
#ifdef WP_SELFTEST
    selftest();
#endif
    redraw();
}
