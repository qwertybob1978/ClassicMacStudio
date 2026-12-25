/*
 * Spreadsheet as a Workbench application (retro_wb.h): a sizable window on the Workbench screen with menus and file
 * requesters. The calculation and the file format are the portable engine in sheet.c; numbers are double precision,
 * fixed point on Kickstart 1.3. It uses the Workbench's own pens, so it works with 4 colours on an A500.
 *
 * Mouse: click a cell, drag to select a range. Keys: type to enter a number, text or =formula, Return stores it,
 * Tab and the cursor keys move (Shift extends the selection), F2 edits, Del clears. Everything else is in the menus.
 * SS_SELFTEST (ss_config.h) saves the example sheet, loads it back and shows PASS or FAIL in the status line.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <intuition/intuition.h>
#include "retro_wb.h"
#include "sheet.h"
#include "ss_config.h"

enum
{
    M_NEW = 1, M_OPEN, M_SAVE, M_SAVEAS, M_ABOUT, M_QUIT, M_EDIT, M_CUT, M_COPY, M_PASTE, M_CLEAR, M_DOWN, M_RIGHT,
    M_SUM, M_GOTO, M_LESS, M_MORE, M_GENERAL, M_NARROW, M_WIDE, M_CHART
};

static const RwbMenuItem menu[] = {
    RWB_MENU("Project"),
    RWB_ITEM("New", 'N', M_NEW), RWB_ITEM("Open...", 'O', M_OPEN), RWB_ITEM("Save", 'S', M_SAVE),
    RWB_ITEM("Save as...", 'W', M_SAVEAS), RWB_SEPARATOR, RWB_ITEM("About...", 'H', M_ABOUT), RWB_ITEM("Quit", 'Q', M_QUIT),
    RWB_MENU("Edit"),
    RWB_ITEM("Edit cell", 'E', M_EDIT), RWB_ITEM("Cut", 'X', M_CUT), RWB_ITEM("Copy", 'C', M_COPY),
    RWB_ITEM("Paste", 'V', M_PASTE), RWB_ITEM("Clear", 0, M_CLEAR), RWB_ITEM("Fill down", 'D', M_DOWN),
    RWB_ITEM("Fill right", 'R', M_RIGHT), RWB_ITEM("Sum above", 'U', M_SUM), RWB_ITEM("Go to...", 'G', M_GOTO),
    RWB_MENU("Format"),
    RWB_ITEM("Fewer decimals", ',', M_LESS), RWB_ITEM("More decimals", '.', M_MORE), RWB_ITEM("General", 'L', M_GENERAL),
    RWB_ITEM("Narrower column", '[', M_NARROW), RWB_ITEM("Wider column", ']', M_WIDE),
    RWB_MENU("View"),
    RWB_ITEM("Chart on/off", 'J', M_CHART),
    RWB_END
};

#define CELL_H 10
#define ROWHDR_W 32
#define FORMULA_Y 2
#define HEAD_Y 16
#define GRID_Y 27
#define STATUS_H 12
#define CHART_W 188

static RwbWindow *win;
static int cur_c, cur_r, anchor_c, anchor_r, top_r, left_c;
static int show_chart = 1, editing, quit_flag, changed_sheet, dragging;
static char edit_buf[SS_MAX_INPUT + 2];
static int edit_len;
static char file_name[128] = "Sheet.txt";
static char status[80];
static int clip_c0, clip_r0, clip_c1, clip_r1, clip_set, clip_cut;
static int pen_bar[6];

static int col_px(int c) { return ss_col_width(c) * 8; }
static int chart_x(void) { return show_chart && win->width >= 360 ? win->width - CHART_W : win->width; }
static int grid_rows(void) { int n = (win->height - GRID_Y - STATUS_H) / CELL_H; return n < 1 ? 1 : n; }

static int visible_cols(void)
{
    int x = ROWHDR_W, c = left_c, n = 0;
    while (c < SS_COLS && x + col_px(c) <= chart_x()) { x += col_px(c); c++; n++; }
    return n < 1 ? 1 : n;
}

static void sel_bounds(int *c0, int *r0, int *c1, int *r1)
{
    *c0 = anchor_c < cur_c ? anchor_c : cur_c;
    *c1 = anchor_c < cur_c ? cur_c : anchor_c;
    *r0 = anchor_r < cur_r ? anchor_r : cur_r;
    *r1 = anchor_r < cur_r ? cur_r : anchor_r;
}

static void scroll_to_cursor(void)
{
    if (cur_r < top_r) top_r = cur_r;
    if (cur_r >= top_r + grid_rows()) top_r = cur_r - grid_rows() + 1;
    if (cur_c < left_c) left_c = cur_c;
    while (cur_c >= left_c + visible_cols() && left_c < cur_c) left_c++;
}

static void say(const char *text)
{
    strncpy(status, text, sizeof status - 1);
    status[sizeof status - 1] = 0;
}

static int is_number(int c, int r)
{
    return ss_kind(c, r) == SS_NUMBER || (ss_kind(c, r) == SS_FORMULA && ss_error(c, r) == SS_OK);
}

static void text_at(int x, int y, const char *text, int pen, int paper)
{
    rwb_text(win, (short)x, (short)y, text, (int)strlen(text), pen, paper);
}

static void field(int x, int y, int w, const char *text, int pen, int paper, int right)
{
    int len = (int)strlen(text), max = w / 8;
    if (len > max) len = max;
    rwb_fill(win, (short)x, (short)y, (short)w, CELL_H - 1, paper);
    rwb_text(win, (short)(right ? x + w - len * 8 - 1 : x + 1), (short)y, text, len, pen, paper);
}

static void draw_formula_bar(void)
{
    char name[8], text[SS_MAX_INPUT + 8];
    int room = (win->width - 56) / 8, n;
    rwb_fill(win, 0, 0, win->width, HEAD_Y, win->pens.background);
    ss_cell_name(cur_c, cur_r, name);
    field(2, FORMULA_Y + 1, 40, name, win->pens.ink, win->pens.paper, 0);
    if (editing) { strcpy(text, edit_buf); strcat(text, "_"); }
    else ss_source(cur_c, cur_r, text, (int)sizeof text);
    n = (int)strlen(text);
    field(48, FORMULA_Y + 1, win->width - 52, editing && n > room ? text + n - room : text, win->pens.ink, win->pens.paper, 0);
}

static void draw_grid(void)
{
    int c, r, x, y, c0, r0, c1, r1, rows = grid_rows(), right = chart_x();
    char text[44], num[16], head[2];
    sel_bounds(&c0, &r0, &c1, &r1);
    rwb_fill(win, 0, HEAD_Y, ROWHDR_W, CELL_H + 1, win->pens.background);
    x = ROWHDR_W;
    head[1] = 0;
    for (c = left_c; c < SS_COLS && x + col_px(c) <= right; c++) {
        int selected = c >= c0 && c <= c1;
        int paper = selected ? win->pens.fill : win->pens.background;
        rwb_fill(win, (short)x, HEAD_Y, (short)col_px(c), CELL_H + 1, paper);
        rwb_box(win, (short)x, HEAD_Y, (short)col_px(c), CELL_H + 1, !selected);
        head[0] = (char)('A' + c);
        text_at(x + col_px(c) / 2 - 4, HEAD_Y + 2, head, selected ? win->pens.filltext : win->pens.text, paper);
        x += col_px(c);
    }
    rwb_fill(win, (short)x, HEAD_Y, (short)(right - x), CELL_H + 1, win->pens.background);
    for (r = top_r; r < top_r + rows; r++) {
        y = GRID_Y + (r - top_r) * CELL_H;
        if (r >= SS_ROWS) { rwb_fill(win, 0, (short)y, (short)right, CELL_H, win->pens.background); continue; }
        rwb_append_number(num, (unsigned long)(r + 1));
        field(0, y, ROWHDR_W - 1, num, r >= r0 && r <= r1 ? win->pens.filltext : win->pens.text,
              r >= r0 && r <= r1 ? win->pens.fill : win->pens.background, 1);
        x = ROWHDR_W;
        for (c = left_c; c < SS_COLS && x + col_px(c) <= right; c++) {
            int selected = c >= c0 && c <= c1 && r >= r0 && r <= r1, current = c == cur_c && r == cur_r;
            int align = ss_display(c, r, text, ss_col_width(c));
            int paper = current ? win->pens.ink : selected ? win->pens.accent : win->pens.paper;
            int ink = selected || current ? win->pens.paper : ss_error(c, r) != SS_OK ? win->pens.error : win->pens.ink;
            field(x, y, col_px(c) - 1, text, ink, paper, align);
            x += col_px(c);
        }
        rwb_fill(win, (short)x, (short)y, (short)(right - x), CELL_H, win->pens.background);
        rwb_fill(win, ROWHDR_W, (short)(y + CELL_H - 1), (short)(x - ROWHDR_W), 1, win->pens.shadow);
        for (c = left_c, x = ROWHDR_W; c < SS_COLS && x + col_px(c) <= right; c++) {
            x += col_px(c);
            rwb_fill(win, (short)(x - 1), (short)y, 1, CELL_H, win->pens.shadow);
        }
    }
    rwb_fill(win, 0, (short)(GRID_Y + rows * CELL_H), (short)right, (short)(win->height - STATUS_H - GRID_Y - rows * CELL_H), win->pens.background);
}

/* The bar chart of the selection, or of the numbers of the current column. */
static void draw_chart(void)
{
    int x0 = chart_x(), c0, r0, c1, r1, r, c, n = 0, count = 0, bottom, topy, slot, plot_h, height_all;
    ss_num top = 0;
    char title[24], label[12];
    if (x0 >= win->width) return;
    height_all = win->height - HEAD_Y - STATUS_H;
    rwb_fill(win, (short)x0, HEAD_Y, CHART_W, (short)height_all, win->pens.paper);
    rwb_box(win, (short)x0, HEAD_Y, CHART_W, (short)height_all, 0);
    sel_bounds(&c0, &r0, &c1, &r1);
    if (c0 == c1 && r0 == r1) {
        r0 = 0;
        for (;;) {
            r1 = SS_ROWS - 1;
            while (r1 > 0 && !is_number(c0, r1)) r1--;
            if (r1 > 0 || is_number(c0, 0) || c0 >= SS_COLS - 1) break;
            c0++;
        }
        if (r1 == 0 && !is_number(c0, 0)) c0 = cur_c;   /* an empty sheet: name the current column */
        c1 = c0;
    }
    strcpy(title, "Chart ");
    ss_cell_name(c0, r0, title + 6);
    strcat(title, ":");
    ss_cell_name(c1, r1, title + strlen(title));
    text_at(x0 + 6, HEAD_Y + 4, title, win->pens.ink, win->pens.paper);
    for (r = r0; r <= r1; r++) for (c = c0; c <= c1; c++)
        if (is_number(c, r)) { count++; if (ss_value(c, r) > top) top = ss_value(c, r); }
    if (count == 0) { text_at(x0 + 6, HEAD_Y + 24, "No numbers.", win->pens.ink, win->pens.paper); return; }
    topy = HEAD_Y + 18;
    bottom = win->height - STATUS_H - 14;
    plot_h = bottom - topy;
    if (plot_h < 8) return;
    rwb_fill(win, (short)(x0 + 8), (short)bottom, CHART_W - 16, 1, win->pens.ink);
    slot = (CHART_W - 20) / count;
    if (slot > 34) slot = 34;
    if (slot < 8) slot = 8;
    for (r = r0; r <= r1; r++) for (c = c0; c <= c1; c++) {
        int height, bx;
        ss_num v;
        if (!is_number(c, r)) continue;
        v = ss_value(c, r);
#ifdef SS_FIXED
        height = top > 0 && v > 0 ? (int)(((v >> 6) * plot_h) / ((top >> 6) > 0 ? (top >> 6) : 1)) : 0;
#else
        height = top > 0 && v > 0 ? (int)(v * plot_h / top) : 0;
#endif
        bx = x0 + 10 + n * slot;
        if (bx + slot > win->width - 4) break;
        rwb_fill(win, (short)bx, (short)(bottom - height), (short)(slot - 3), (short)height, pen_bar[n % 6]);
        if (c0 > 0 && ss_kind(c0 - 1, r) == SS_TEXT) ss_display(c0 - 1, r, label, slot / 8 > 6 ? 6 : slot / 8);
        else ss_cell_name(c, r, label);
        if ((int)strlen(label) > slot / 8) label[slot / 8] = 0;
        text_at(bx, bottom + 3, label, win->pens.ink, win->pens.paper);
        n++;
    }
}

static void draw_status(void)
{
    char line[160];
    int y = win->height - STATUS_H;
    rwb_append(rwb_append(rwb_append(line, file_name, 40), changed_sheet ? "*  " : "  ", 3), status, 90);
    rwb_fill(win, 0, (short)y, win->width, STATUS_H, win->pens.background);
    rwb_fill(win, 0, (short)y, win->width, 1, win->pens.shadow);
    text_at(4, y + 3, line, win->pens.text, win->pens.background);
}

static void draw_all(void)
{
    draw_formula_bar();
    draw_grid();
    draw_chart();
    draw_status();
}

static void commit_edit(void)
{
    if (!editing) return;
    if (ss_set(cur_c, cur_r, edit_buf) == -2) say("Out of room for text and formulas.");
    editing = 0;
    edit_len = 0;
    changed_sheet = 1;
    ss_recalc();
}

static void move_cursor(int dc, int dr, int extend)
{
    commit_edit();
    cur_c += dc;
    cur_r += dr;
    if (cur_c < 0) cur_c = 0;
    if (cur_c >= SS_COLS) cur_c = SS_COLS - 1;
    if (cur_r < 0) cur_r = 0;
    if (cur_r >= SS_ROWS) cur_r = SS_ROWS - 1;
    if (!extend) { anchor_c = cur_c; anchor_r = cur_r; }
    say("");
    scroll_to_cursor();
}

static void format_selection(int fmt)
{
    int c0, r0, c1, r1, r, c;
    sel_bounds(&c0, &r0, &c1, &r1);
    for (r = r0; r <= r1; r++) for (c = c0; c <= c1; c++) ss_set_format(c, r, fmt);
    changed_sheet = 1;
}

static void change_decimals(int delta)
{
    int fmt = ss_get_format(cur_c, cur_r);
    if (fmt == SS_FMT_GENERAL) fmt = delta > 0 ? 0 : 2; else fmt += delta;
    if (fmt < 0) fmt = 0;
    if (fmt > 6) fmt = 6;
    format_selection(fmt);
}

static void clear_range(int c0, int r0, int c1, int r1)
{
    int r, c;
    for (r = r0; r <= r1; r++) for (c = c0; c <= c1; c++) ss_clear(c, r);
    changed_sheet = 1;
}

static void fill_selection(int down)
{
    int c0, r0, c1, r1, r, c;
    sel_bounds(&c0, &r0, &c1, &r1);
    if (c0 == c1 && r0 == r1) {
        if (down && r0 + 1 < SS_ROWS) ss_copy(c0, r0, c0, r0 + 1);
        else if (!down && c0 + 1 < SS_COLS) ss_copy(c0, r0, c0 + 1, r0);
    } else if (down) {
        for (c = c0; c <= c1; c++) for (r = r0 + 1; r <= r1; r++) ss_copy(c, r0, c, r);
    } else {
        for (r = r0; r <= r1; r++) for (c = c0 + 1; c <= c1; c++) ss_copy(c0, r, c, r);
    }
    changed_sheet = 1;
    ss_recalc();
}

static void paste(void)
{
    int r, c;
    if (!clip_set) { say("Copy or cut cells first."); return; }
    for (r = clip_r0; r <= clip_r1; r++) for (c = clip_c0; c <= clip_c1; c++) {
        int dc = cur_c + c - clip_c0, dr = cur_r + r - clip_r0;
        if (dc >= SS_COLS || dr >= SS_ROWS) continue;
        ss_copy(c, r, dc, dr);
    }
    if (clip_cut) {
        for (r = clip_r0; r <= clip_r1; r++) for (c = clip_c0; c <= clip_c1; c++)
            if (c < cur_c || r < cur_r || c > cur_c + clip_c1 - clip_c0 || r > cur_r + clip_r1 - clip_r0) ss_clear(c, r);
        clip_set = 0;
    }
    changed_sheet = 1;
    ss_recalc();
}

static void auto_sum(void)
{
    char text[32], first[8], last[8];
    int r = cur_r - 1;
    while (r >= 0 && is_number(cur_c, r)) r--;
    r++;
    if (r >= cur_r) { say("No numbers above the cell."); return; }
    ss_cell_name(cur_c, r, first);
    ss_cell_name(cur_c, cur_r - 1, last);
    rwb_append(rwb_append(rwb_append(rwb_append(text, "=SUM(", 5), first, 7), ":", 1), last, 7);
    rwb_append(text + strlen(text), ")", 1);
    ss_set(cur_c, cur_r, text);
    changed_sheet = 1;
    ss_recalc();
}

static int save(int ask)
{
    ss_file file;
    int error;
    if (ask && !rwb_file_request(win, "Save as", file_name, sizeof file_name)) return 0;
    file = ss_fopen(file_name, 1);
    if (!ss_fvalid(file)) { say("Cannot create the file."); return 0; }
    error = ss_save(file);
    ss_fclose(file);
    if (error) { say("Write error."); return 0; }
    changed_sheet = 0;
    say("Saved.");
    return 1;
}

static int discard(void)
{
    int choice;
    if (!changed_sheet) return 1;
    choice = rwb_message(win, "Spreadsheet", "The sheet has changes that are not saved.", "Save|Discard|Cancel");
    if (choice == 1) return 1;
    return choice == 0 && save(0);
}

static void reset_view(void)
{
    cur_c = cur_r = anchor_c = anchor_r = 0;
    top_r = left_c = 0;
    changed_sheet = 0;
}

static void open_file(void)
{
    ss_file file;
    char name[128];
    int n;
    if (!discard()) return;
    strcpy(name, file_name);
    if (!rwb_file_request(win, "Open", name, sizeof name)) return;
    file = ss_fopen(name, 0);
    if (!ss_fvalid(file)) { say("File not found."); return; }
    n = ss_load(file);
    ss_fclose(file);
    if (n < 0) { say("Not a sheet file."); return; }
    strcpy(file_name, name);
    reset_view();
    say("Loaded.");
}

static void start_edit(void)
{
    if (editing) return;
    ss_source(cur_c, cur_r, edit_buf, (int)sizeof edit_buf);
    edit_len = (int)strlen(edit_buf);
    editing = 1;
}

static void command(int id)
{
    int c0, r0, c1, r1, c, r;
    char ref[12];
    say("");
    if (id != M_EDIT) commit_edit();
    sel_bounds(&c0, &r0, &c1, &r1);
    switch (id) {
    case M_NEW: if (discard()) { ss_clear_all(); ss_recalc(); reset_view(); strcpy(file_name, "Sheet.txt"); } break;
    case M_OPEN: open_file(); break;
    case M_SAVE: save(0); break;
    case M_SAVEAS: save(1); break;
    case M_ABOUT: rwb_message(win, "About", "Spreadsheet\nA ClassicStudio Workbench example.", "OK"); break;
    case M_QUIT: quit_flag = discard(); break;
    case M_EDIT: start_edit(); break;
    case M_CUT:
    case M_COPY: clip_c0 = c0; clip_r0 = r0; clip_c1 = c1; clip_r1 = r1; clip_set = 1; clip_cut = id == M_CUT; say(id == M_CUT ? "Cut: paste moves the cells." : "Copied."); break;
    case M_PASTE: paste(); break;
    case M_CLEAR: clear_range(c0, r0, c1, r1); ss_recalc(); break;
    case M_DOWN: fill_selection(1); break;
    case M_RIGHT: fill_selection(0); break;
    case M_SUM: auto_sum(); break;
    case M_GOTO:
        ref[0] = 0;
        if (rwb_ask(win, "Go to", "Cell (for example B12):", ref, sizeof ref)) {
            if (ss_parse_ref(ref, &c, &r)) { cur_c = anchor_c = c; cur_r = anchor_r = r; scroll_to_cursor(); }
            else say("Not a cell name.");
        }
        break;
    case M_LESS: change_decimals(-1); break;
    case M_MORE: change_decimals(1); break;
    case M_GENERAL: format_selection(SS_FMT_GENERAL); break;
    case M_NARROW: ss_set_col_width(cur_c, ss_col_width(cur_c) - 1); changed_sheet = 1; break;
    case M_WIDE: ss_set_col_width(cur_c, ss_col_width(cur_c) + 1); changed_sheet = 1; break;
    case M_CHART: show_chart = !show_chart; scroll_to_cursor(); break;
    default: break;
    }
}

static void key(const RwbEvent *ev)
{
    int shift = (ev->qualifier & (IEQUALIFIER_LSHIFT | IEQUALIFIER_RSHIFT)) != 0;
    switch (ev->raw) {
    case RWB_KEY_UP: move_cursor(0, -1, shift); return;
    case RWB_KEY_DOWN: move_cursor(0, 1, shift); return;
    case RWB_KEY_RIGHT: move_cursor(1, 0, shift); return;
    case RWB_KEY_LEFT: move_cursor(-1, 0, shift); return;
    case RWB_KEY_F1 + 1: start_edit(); return;
    case RWB_KEY_DEL: command(M_CLEAR); return;
    case RWB_KEY_HELP: command(M_ABOUT); return;
    default: break;
    }
    if (ev->ascii == '\r') { commit_edit(); move_cursor(0, 1, 0); }
    else if (ev->ascii == '\t') move_cursor(1, 0, 0);
    else if (ev->ascii == 27) { editing = 0; edit_len = 0; }
    else if (ev->ascii == 8) { if (editing) { if (edit_len > 0) edit_buf[--edit_len] = 0; } else command(M_CLEAR); }
    else if (ev->ascii >= ' ' && ev->ascii < 127) {
        if (!editing) { editing = 1; edit_len = 0; }
        if (edit_len < SS_MAX_INPUT) edit_buf[edit_len++] = (char)ev->ascii;
        edit_buf[edit_len] = 0;
    }
}

static int hit_cell(int px, int py, int *col, int *row)
{
    int x = ROWHDR_W, c;
    if (py < GRID_Y || py >= GRID_Y + grid_rows() * CELL_H || px < ROWHDR_W || px >= chart_x()) return 0;
    *row = top_r + (py - GRID_Y) / CELL_H;
    if (*row >= SS_ROWS) return 0;
    for (c = left_c; c < SS_COLS; c++) {
        if (px < x + col_px(c)) { *col = c; return 1; }
        x += col_px(c);
    }
    return 0;
}

static void seed_example(void)
{
    static const char *cells[] = {
        "A1", "Region", "B1", "Q1", "C1", "Q2", "D1", "Q3", "E1", "Q4", "F1", "Total",
        "A2", "North", "B2", "120", "C2", "135", "D2", "150", "E2", "170", "F2", "=SUM(B2:E2)",
        "A3", "South", "B3", "95", "C3", "88", "D3", "110", "E3", "132", "F3", "=SUM(B3:E3)",
        "A4", "East", "B4", "140", "C4", "152", "D4", "149", "E4", "181", "F4", "=SUM(B4:E4)",
        "A5", "West", "B5", "75", "C5", "99", "D5", "104", "E5", "120", "F5", "=SUM(B5:E5)",
        "A6", "Total", "B6", "=SUM(B2:B5)", "C6", "=SUM(C2:C5)", "D6", "=SUM(D2:D5)", "E6", "=SUM(E2:E5)", "F6", "=SUM(F2:F5)",
        "A7", "Average", "B7", "=AVERAGE(B2:B5)", "C7", "=AVERAGE(C2:C5)", "D7", "=AVERAGE(D2:D5)", "E7", "=AVERAGE(E2:E5)",
        "A8", "Growth", "C8", "=(C6-B6)/B6", "D8", "=(D6-C6)/C6", "E8", "=(E6-D6)/D6",
        "A9", "Best quarter", "B9", "=MAX(B6:E6)",
        "A10", "Target met?", "B10", "=IF(F6>=1000,1,0)"
    };
    int i, c, r;
    ss_init();
    for (i = 0; i < (int)(sizeof(cells) / sizeof(cells[0])); i += 2) {
        if (ss_parse_ref(cells[i], &c, &r)) { ss_set(c, r, cells[i + 1]); }
    }
    for (c = 1; c <= 4; c++) { ss_set_format(c, 6, 1); ss_set_format(c, 7, 3); }
    ss_set_col_width(0, 12);
    ss_recalc();
}

#ifdef SS_SELFTEST
#ifndef SS_SELFTEST_FILE
#define SS_SELFTEST_FILE "ss_selftest.txt"
#endif
/* Saves the example sheet, wipes it, loads it back and compares every cell, format, width and calculated value. */
static void selftest(void)
{
    static char saved[10 * 8][SS_MAX_INPUT + 8], now[SS_MAX_INPUT + 8];
    static ss_num values[10 * 8];
    static int formats[10 * 8];
    char msg[80];
    int c, r, n = 0, bad = 0, width, previous = 0;
    ss_file file;
    FILE *result;
    ss_set(7, 11, "'Selftest text, with a comma");
    ss_set(7, 12, "=H1*2+B6");
    ss_set_format(7, 12, 2);
    ss_set_col_width(7, 14);
    ss_recalc();
    width = ss_col_width(7);
    for (r = 0; r < 14 && n < 80; r++) { for (c = 0; c < 8 && n < 80; c++) {
        ss_source(c, r, saved[n], (int)sizeof(saved[n]));
        values[n] = ss_value(c, r);
        formats[n] = ss_get_format(c, r);
        n++;
    } }
    /* A file left by an earlier run of the program is loaded instead of written: that proves the data outlives the process. */
    file = ss_fopen(SS_SELFTEST_FILE, 0);
    if (ss_fvalid(file)) { ss_fclose(file); previous = 1; }
    else {
        file = ss_fopen(SS_SELFTEST_FILE, 1);
        if (!ss_fvalid(file)) { say("SELFTEST FAIL: cannot create file"); return; }
        if (ss_save(file) != 0) { ss_fclose(file); say("SELFTEST FAIL: write error"); return; }
        ss_fclose(file);
    }
    ss_clear_all();
    ss_recalc();
    ss_source(0, 0, now, (int)sizeof(now));
    if (now[0] != 0) { say("SELFTEST FAIL: clear did not empty the sheet"); return; }
    file = ss_fopen(SS_SELFTEST_FILE, 0);
    if (!ss_fvalid(file)) { say("SELFTEST FAIL: cannot reopen file"); return; }
    r = ss_load(file);
    ss_fclose(file);
    if (r < 0) { say("SELFTEST FAIL: not a sheet file"); return; }
    n = 0;
    for (r = 0; r < 14 && n < 80; r++) { for (c = 0; c < 8 && n < 80; c++) {
        ss_num v, diff;
        ss_source(c, r, now, (int)sizeof(now));
        v = ss_value(c, r);
        diff = v > values[n] ? v - values[n] : values[n] - v;
#ifdef SS_FIXED
        if (strcmp(now, saved[n]) != 0 || ss_get_format(c, r) != formats[n] || diff > 1) { bad++; }
#else
        if (strcmp(now, saved[n]) != 0 || ss_get_format(c, r) != formats[n] || diff > 0.0001) { bad++; }
#endif
        n++;
    } }
    if (ss_col_width(7) != width) { bad++; }
    if (bad == 0) { strcpy(msg, previous ? "SELFTEST PASS: file of the previous run loaded, all cells match" : "SELFTEST PASS: " SS_SELFTEST_FILE " saved, reloaded, all cells match"); }
    else { rwb_append(rwb_append_number(rwb_append(msg, "SELFTEST FAIL: cells differ: ", 40), (unsigned long)bad), " after reload", 16); }
    say(msg);
    result = fopen("ss_selftest.result", "w");
    if (result) { fputs(msg, result); fputs("\n", result); fclose(result); }
}
#endif

int main(void)
{
    static const unsigned char bars[6][3] = {
        { 220, 40, 40 }, { 40, 180, 70 }, { 60, 110, 220 }, { 230, 140, 30 }, { 0, 0, 0 }, { 150, 150, 150 } };
    RwbSpec spec;
    RwbEvent ev;
    int i;

    seed_example();
    memset(&spec, 0, sizeof spec);
    spec.title = "Spreadsheet";
    spec.min_width = 300;
    spec.min_height = 100;
    spec.flags = RWB_SIZABLE | RWB_MOUSEMOVE;
    spec.menu = menu;
    win = rwb_open(&spec);
    if (!win) return 20;
    for (i = 0; i < 6; i++) {
        pen_bar[i] = rwb_match_pen(win, bars[i][0], bars[i][1], bars[i][2]);
        if (pen_bar[i] == win->pens.paper) pen_bar[i] = win->pens.ink;
    }
#ifdef SS_SELFTEST
    selftest();
#endif
    say("Type a number, text or =formula.");
    draw_all();
    while (!quit_flag) {
        int redraw = 0;
        rwb_wait(win);
        while (!quit_flag && rwb_next_event(win, &ev)) {
            int c, r;
            switch (ev.type) {
            case RWB_EV_CLOSE: command(M_QUIT); redraw = 1; break;
            case RWB_EV_KEY: key(&ev); redraw = 1; break;
            case RWB_EV_MENU: command(ev.id); redraw = 1; break;
            case RWB_EV_RESIZE: scroll_to_cursor(); redraw = 1; break;
            case RWB_EV_REFRESH: redraw = 1; break;
            case RWB_EV_MOUSEDOWN:
                if (ev.button == 1 && hit_cell(ev.x, ev.y, &c, &r)) {
                    commit_edit();
                    cur_c = c;
                    cur_r = r;
                    if (!(ev.qualifier & (IEQUALIFIER_LSHIFT | IEQUALIFIER_RSHIFT))) { anchor_c = c; anchor_r = r; }
                    dragging = 1;
                    say("");
                    redraw = 1;
                }
                break;
            case RWB_EV_MOUSEUP: dragging = 0; break;
            case RWB_EV_MOVE:
                if (dragging && hit_cell(ev.x, ev.y, &c, &r) && (c != cur_c || r != cur_r)) { cur_c = c; cur_r = r; redraw = 1; }
                break;
            default: break;
            }
        }
        if (redraw && !quit_flag) draw_all();
    }
    rwb_close(win);
    return 0;
}
