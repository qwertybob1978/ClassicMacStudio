/*
 * ss_mac.c - the spreadsheet for the classic Macintosh (System 6 and 7, Retro68).
 *
 * A real Macintosh window: menu bar (File, Edit, Format, Chart), a toolbar of tool_buttons, a formula bar, a grid with
 * row and column headers, scroll bars, a grow box and a bar chart drawn with QuickDraw patterns. Numbers are
 * double precision, the sheet is 26 columns by 100 rows. All the calculation is the portable engine in sheet.c.
 *
 * Mouse: click a cell to select it, drag to select a range, click a toolbar button, drag a scroll bar.
 * Keyboard: type to enter a number, text or =formula; Return stores it; Tab and the arrow keys move.
 */
#include <Dialogs.h>
#include <Events.h>
#include <Files.h>
#include <Fonts.h>
#include <Menus.h>
#include <OSUtils.h>
#include <Quickdraw.h>
#include <StandardFile.h>
#include <TextEdit.h>
#include <Windows.h>
#include <string.h>
#include "sheet.h"
#include "ss_config.h"
#ifdef SS_SELFTEST
#include "ss_selftest.h"
#endif

/* The Toolbox prototypes take a plain Ptr; the strings here are const. */
#define DrawText(t, a, b) DrawText((Ptr)(t), (a), (b))
#define TextWidth(t, a, b) TextWidth((Ptr)(t), (a), (b))

#define MENU_APPLE  128
#define MENU_FILE   129
#define MENU_EDIT   130
#define MENU_FORMAT 131
#define MENU_CHART  132

#define CMD_NEW        1
#define CMD_OPEN       2
#define CMD_SAVE       3
#define CMD_SAVEAS     4
#define CMD_QUIT       5
#define CMD_EDITCELL   6
#define CMD_CLEARCELL  7
#define CMD_COPYDOWN   8
#define CMD_COPYRIGHT  9
#define CMD_SUM        10
#define CMD_DEC_LESS   11
#define CMD_DEC_MORE   12
#define CMD_GENERAL    13
#define CMD_NARROW     14
#define CMD_WIDE       15
#define CMD_CHART      16
#define CMD_ABOUT      17

#define TOOLBAR_H 28
#define FORMULA_H 20
#define HEADER_H  14
#define ROW_H     15
#define ROWHDR_W  32
#define SCROLL_W  16
#define CHART_H   100

typedef struct { const char *label; short width; short command; } ToolButton;

static const ToolButton tool_buttons[] = {
    { "New", 26, CMD_NEW }, { "Open", 32, CMD_OPEN }, { "Save", 32, CMD_SAVE }, { 0, 6, 0 },
    { "Sum", 26, CMD_SUM }, { "Clear", 38, CMD_CLEARCELL }, { 0, 6, 0 },
    { ".0-", 26, CMD_DEC_LESS }, { ".0+", 26, CMD_DEC_MORE }, { "Gen", 26, CMD_GENERAL }, { 0, 6, 0 },
    { "Down", 32, CMD_COPYDOWN }, { "Right", 38, CMD_COPYRIGHT }, { 0, 6, 0 },
    { "Col-", 32, CMD_NARROW }, { "Col+", 32, CMD_WIDE }, { 0, 6, 0 },
    { "Chart", 38, CMD_CHART },
};
#define BUTTON_COUNT ((int)(sizeof(tool_buttons) / sizeof(tool_buttons[0])))

static WindowPtr win;
static ControlHandle vbar, hbar;
static MenuHandle menu_file, menu_edit, menu_format, menu_chart;
static int cur_c, cur_r, anchor_c, anchor_r;       /* active cell and the corner opposite to it */
static int top_r, left_c;
static int show_chart = 1;
static int editing, edit_len;
static char edit_buf[SS_MAX_INPUT + 2];
static char filename[64];
static char status[80];
static short font_ui, font_grid;
static int quit_flag, dirty;

/* ------------------------------------------------------------------ helpers */

static void to_pascal(const char *text, unsigned char *out)
{
    int n = 0;
    while (text[n] && n < 254) { out[n + 1] = (unsigned char)text[n]; n++; }
    out[0] = (unsigned char)n;
}

static void say(const char *text)
{
    strncpy(status, text, sizeof(status) - 1);
    status[sizeof(status) - 1] = 0;
}

static short col_px(int c)
{
    return (short)(ss_col_width(c) * 7);
}

static void sel_bounds(int *c0, int *r0, int *c1, int *r1)
{
    *c0 = anchor_c < cur_c ? anchor_c : cur_c;
    *c1 = anchor_c < cur_c ? cur_c : anchor_c;
    *r0 = anchor_r < cur_r ? anchor_r : cur_r;
    *r1 = anchor_r < cur_r ? cur_r : anchor_r;
}

static void layout(Rect *grid, Rect *chart)
{
    Rect all = win->portRect;
    grid->left = ROWHDR_W;
    grid->top = TOOLBAR_H + FORMULA_H + HEADER_H;
    grid->right = all.right - SCROLL_W;
    grid->bottom = all.bottom - SCROLL_W - (show_chart ? CHART_H : 0);
    if (grid->bottom < grid->top + ROW_H * 3) { grid->bottom = grid->top + ROW_H * 3; }
    chart->left = 0;
    chart->right = all.right - SCROLL_W;
    chart->top = grid->bottom + 1;
    chart->bottom = all.bottom - SCROLL_W;
}

static int visible_rows(const Rect *grid)
{
    return (grid->bottom - grid->top) / ROW_H;
}

static int visible_cols(const Rect *grid)
{
    int x = grid->left, c = left_c, n = 0;
    while (c < SS_COLS && x + col_px(c) <= grid->right) { x += col_px(c); c++; n++; }
    return n < 1 ? 1 : n;
}

static void place_controls(void)
{
    Rect grid, chart, all = win->portRect;
    layout(&grid, &chart);
    HideControl(vbar);
    HideControl(hbar);
    MoveControl(vbar, all.right - SCROLL_W, TOOLBAR_H + FORMULA_H);
    SizeControl(vbar, SCROLL_W + 1, all.bottom - SCROLL_W - TOOLBAR_H - FORMULA_H + 1);
    MoveControl(hbar, -1, all.bottom - SCROLL_W);
    SizeControl(hbar, all.right - SCROLL_W + 2, SCROLL_W + 1);
    SetControlMaximum(vbar, SS_ROWS - 1);
    SetControlMaximum(hbar, SS_COLS - 1);
    SetControlValue(vbar, top_r);
    SetControlValue(hbar, left_c);
    ShowControl(vbar);
    ShowControl(hbar);
}

static void scroll_to_cursor(void)
{
    Rect grid, chart;
    layout(&grid, &chart);
    if (cur_r < top_r) { top_r = cur_r; }
    if (cur_r >= top_r + visible_rows(&grid)) { top_r = cur_r - visible_rows(&grid) + 1; }
    if (cur_c < left_c) { left_c = cur_c; }
    while (cur_c >= left_c + visible_cols(&grid) && left_c < SS_COLS - 1) { left_c++; }
    SetControlValue(vbar, top_r);
    SetControlValue(hbar, left_c);
}

/* ------------------------------------------------------------------ drawing */

static void draw_text_right(const char *text, int len, int right, int baseline)
{
    MoveTo((short)(right - TextWidth(text, 0, (short)len) - 4), (short)baseline);
    DrawText(text, 0, (short)len);
}

static void draw_toolbar(void)
{
    Rect bar, r;
    int i, x = 6;
    SetRect(&bar, 0, 0, win->portRect.right, TOOLBAR_H);
    EraseRect(&bar);
    PenNormal();
    MoveTo(0, TOOLBAR_H - 1);
    LineTo(bar.right, TOOLBAR_H - 1);
    TextFont(font_ui);
    TextSize(9);
    TextFace(0);
    for (i = 0; i < BUTTON_COUNT; i++) {
        if (tool_buttons[i].label == 0) { x += tool_buttons[i].width; continue; }
        SetRect(&r, x, 4, x + tool_buttons[i].width, TOOLBAR_H - 5);
        EraseRoundRect(&r, 6, 6);
        FrameRoundRect(&r, 6, 6);
        MoveTo((short)(x + (tool_buttons[i].width - TextWidth(tool_buttons[i].label, 0, (short)strlen(tool_buttons[i].label))) / 2),
               (short)(TOOLBAR_H - 10));
        DrawText(tool_buttons[i].label, 0, (short)strlen(tool_buttons[i].label));
        if (tool_buttons[i].command == CMD_CHART && show_chart) { InvertRoundRect(&r, 6, 6); }
        x += tool_buttons[i].width + 4;
    }
}

static void draw_formula_bar(void)
{
    Rect bar, name;
    char label[8], text[SS_MAX_INPUT + 8];
    int n;
    SetRect(&bar, 0, TOOLBAR_H, win->portRect.right, TOOLBAR_H + FORMULA_H);
    EraseRect(&bar);
    SetRect(&name, 4, TOOLBAR_H + 2, 44, TOOLBAR_H + FORMULA_H - 2);
    FrameRect(&name);
    ss_cell_name(cur_c, cur_r, label);
    TextFont(font_ui);
    TextSize(9);
    TextFace(bold);
    MoveTo(8, TOOLBAR_H + 14);
    DrawText(label, 0, (short)strlen(label));
    TextFace(0);
    MoveTo(52, TOOLBAR_H + 14);
    DrawText("=", 0, 1);
    if (editing) { strcpy(text, edit_buf); strcat(text, "|"); }
    else { ss_source(cur_c, cur_r, text, (int)sizeof(text)); }
    n = (int)strlen(text);
    if (n > 70) { n = 70; }
    MoveTo(62, TOOLBAR_H + 14);
    DrawText(text, 0, (short)n);
    if (status[0]) {
        TextFace(italic);
        draw_text_right(status, (int)strlen(status), win->portRect.right - 2, TOOLBAR_H + 14);
        TextFace(0);
    }
    MoveTo(0, TOOLBAR_H + FORMULA_H - 1);
    LineTo(bar.right, TOOLBAR_H + FORMULA_H - 1);
}

static void draw_grid(void)
{
    Rect grid, chart, cell, hdr;
    int r, c, x, rows, y, c0, r0, c1, r1;
    char text[44], name[8];
    layout(&grid, &chart);
    rows = visible_rows(&grid);
    sel_bounds(&c0, &r0, &c1, &r1);
    TextFont(font_grid);
    TextSize(9);
    SetRect(&hdr, 0, grid.top - HEADER_H, win->portRect.right - SCROLL_W, grid.top);
    EraseRect(&hdr);
    FrameRect(&hdr);
    /* column headers */
    x = grid.left;
    for (c = left_c; c < SS_COLS && x < grid.right; c++) {
        short w = col_px(c);
        Rect h;
        SetRect(&h, x, grid.top - HEADER_H, x + w, grid.top);
        FrameRect(&h);
        name[0] = (char)('A' + c);
        MoveTo((short)(x + w / 2 - 3), (short)(grid.top - 3));
        DrawText(name, 0, 1);
        if (c >= c0 && c <= c1) { InvertRect(&h); }
        x += w;
    }
    ClipRect(&grid);
    for (r = top_r; r < top_r + rows + 1 && r < SS_ROWS; r++) {
        y = grid.top + (r - top_r) * ROW_H;
        x = grid.left;
        for (c = left_c; c < SS_COLS && x < grid.right; c++) {
            short w = col_px(c);
            int right_align, len;
            SetRect(&cell, x, y, x + w, y + ROW_H);
            EraseRect(&cell);
            FrameRect(&cell);
            right_align = ss_display(c, r, text, ss_col_width(c) + 6);
            len = (int)strlen(text);
            while (len > 0 && TextWidth(text, 0, (short)len) > w - 6) { len--; }
            if (len > 0) {
                if (right_align) { draw_text_right(text, len, x + w, y + ROW_H - 4); }
                else { MoveTo((short)(x + 3), (short)(y + ROW_H - 4)); DrawText(text, 0, (short)len); }
            }
            if (c >= c0 && c <= c1 && r >= r0 && r <= r1) {
                Rect inner = cell;
                InsetRect(&inner, 1, 1);
                InvertRect(&inner);
            }
            x += w;
        }
    }
    /* row headers */
    ClipRect(&win->portRect);
    {
        Rect rh;
        SetRect(&rh, 0, grid.top, ROWHDR_W, grid.bottom);
        EraseRect(&rh);
    }
    for (r = top_r; r < top_r + rows + 1 && r < SS_ROWS; r++) {
        Rect h;
        char num[8];
        char *o = num;
        int v = r + 1, n = 0;
        char tmp[6];
        y = grid.top + (r - top_r) * ROW_H;
        SetRect(&h, 0, y, ROWHDR_W, y + ROW_H);
        if (y + ROW_H > grid.bottom + ROW_H) { break; }
        FrameRect(&h);
        do { tmp[n++] = (char)('0' + v % 10); v /= 10; } while (v > 0);
        while (n > 0) { *o++ = tmp[--n]; }
        *o = 0;
        draw_text_right(num, (int)strlen(num), ROWHDR_W, y + ROW_H - 4);
        if (r >= r0 && r <= r1) { InvertRect(&h); }
    }
}

static const Pattern *bar_pattern(int index)
{
    switch (index % 4) {
    case 0: return &qd.dkGray;
    case 1: return &qd.gray;
    case 2: return &qd.ltGray;
    default: return &qd.black;
    }
}

/* The bar chart: the selected range, or the numbers of the current column when only one cell is selected. */
static void draw_chart(void)
{
    Rect grid, area, plot, bar;
    int c0, r0, c1, r1, r, c, n = 0, count = 0, i;
    ss_num top = 0;
    char title[24], label[12], value[24];
    layout(&grid, &area);
    if (!show_chart) { return; }
    EraseRect(&area);
    MoveTo(0, area.top);
    LineTo(area.right, area.top);
    sel_bounds(&c0, &r0, &c1, &r1);
    if (c0 == c1 && r0 == r1) {
        c0 = cur_c;
        r0 = 0;
        for (;;) {
            r1 = SS_ROWS - 1;
            while (r1 > 0 && !(ss_kind(c0, r1) == SS_NUMBER || ss_kind(c0, r1) == SS_FORMULA)) { r1--; }
            if (r1 > 0 || (ss_kind(c0, 0) == SS_NUMBER || ss_kind(c0, 0) == SS_FORMULA) || c0 >= SS_COLS - 1) { break; }
            c0++;   /* a text column: chart the next column that holds numbers */
        }
        c1 = c0;
    }
    ss_cell_name(c0, r0, title);
    strcat(title, ":");
    ss_cell_name(c1, r1, title + strlen(title));
    TextFont(font_ui);
    TextSize(9);
    TextFace(bold);
    MoveTo(6, area.top + 12);
    DrawText("Chart ", 0, 6);
    DrawText(title, 0, (short)strlen(title));
    TextFace(0);
    for (r = r0; r <= r1; r++) {
        for (c = c0; c <= c1; c++) {
            if (ss_kind(c, r) == SS_NUMBER || (ss_kind(c, r) == SS_FORMULA && ss_error(c, r) == SS_OK)) {
                count++;
                if (ss_value(c, r) > top) { top = ss_value(c, r); }
            }
        }
    }
    if (count == 0) { MoveTo(6, area.top + 30); DrawText("No numbers selected.", 0, 20); return; }
    SetRect(&plot, 40, area.top + 18, area.right - 8, area.bottom - 22);
    MoveTo(plot.left, plot.bottom);
    LineTo(plot.right, plot.bottom);
    MoveTo(plot.left, plot.top);
    LineTo(plot.left, plot.bottom);
    {
        int slot = (plot.right - plot.left) / (count > 0 ? count : 1);
        if (slot > 48) { slot = 48; }
        if (slot < 6) { slot = 6; }
        for (r = r0; r <= r1; r++) {
            for (c = c0; c <= c1; c++) {
                int height, labw;
                double v;
                if (!(ss_kind(c, r) == SS_NUMBER || (ss_kind(c, r) == SS_FORMULA && ss_error(c, r) == SS_OK))) { continue; }
                if (n >= count) { break; }
                v = (double)ss_value(c, r);
                height = top > 0 && v > 0 ? (int)(v * (plot.bottom - plot.top - 12) / (double)top) : 0;
                SetRect(&bar, plot.left + 6 + n * slot, plot.bottom - height, plot.left + 6 + n * slot + slot - 6, plot.bottom);
                PenPat(bar_pattern(n));
                PaintRect(&bar);
                PenNormal();
                FrameRect(&bar);
                ss_format_number(ss_value(c, r), SS_FMT_GENERAL, value);
                for (i = (int)strlen(value); i > 0 && TextWidth(value, 0, (short)i) > slot + 8; i--) { }
                TextSize(9);
                MoveTo((short)(bar.left), (short)(bar.top - 2));
                if (slot >= 20) { DrawText(value, 0, (short)i); }
                if (c0 > 0 && ss_kind(c0 - 1, r) == SS_TEXT) { ss_display(c0 - 1, r, label, 5); }
                else { ss_cell_name(c, r, label); }
                labw = (int)strlen(label);
                MoveTo((short)bar.left, (short)(plot.bottom + 12));
                DrawText(label, 0, (short)labw);
                n++;
            }
        }
    }
}

static void draw_all(void)
{
    SetPort(win);
    ClipRect(&win->portRect);
    draw_toolbar();
    draw_formula_bar();
    draw_grid();
    draw_chart();
    DrawControls(win);
    DrawGrowIcon(win);
}

static void redraw(void)
{
    SetPort(win);
    EraseRect(&win->portRect);
    draw_all();
}

/* ------------------------------------------------------------------ commands */

static void set_title(void)
{
    unsigned char title[80];
    char text[80];
    strcpy(text, filename[0] ? filename : "Untitled Sheet");
    if (dirty) { strcat(text, " *"); }
    to_pascal(text, title);
    SetWTitle(win, title);
}

static void recalc(void)
{
    ss_recalc();
    dirty = 1;
    set_title();
}

static void commit_edit(void)
{
    int rc;
    if (!editing) { return; }
    rc = ss_set(cur_c, cur_r, edit_buf);
    editing = 0;
    edit_len = 0;
    if (rc == -2) { say("Out of room for text and formulas."); }
    recalc();
}

static void move_cursor(int dc, int dr, int extend)
{
    commit_edit();
    cur_c += dc;
    cur_r += dr;
    if (cur_c < 0) { cur_c = 0; }
    if (cur_c >= SS_COLS) { cur_c = SS_COLS - 1; }
    if (cur_r < 0) { cur_r = 0; }
    if (cur_r >= SS_ROWS) { cur_r = SS_ROWS - 1; }
    if (!extend) { anchor_c = cur_c; anchor_r = cur_r; }
    say("");
    scroll_to_cursor();
    redraw();
}

static void format_selection(int fmt)
{
    int c0, r0, c1, r1, r, c;
    sel_bounds(&c0, &r0, &c1, &r1);
    for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) { ss_set_format(c, r, fmt); } }
    dirty = 1;
    set_title();
}

static void change_decimals(int delta)
{
    int fmt = ss_get_format(cur_c, cur_r);
    if (fmt == SS_FMT_GENERAL) { fmt = delta > 0 ? 0 : 2; }
    else { fmt += delta; }
    if (fmt < 0) { fmt = 0; }
    if (fmt > 6) { fmt = 6; }
    format_selection(fmt);
}

static void copy_selection(int down)
{
    int c0, r0, c1, r1, r, c;
    commit_edit();
    sel_bounds(&c0, &r0, &c1, &r1);
    if (c0 == c1 && r0 == r1) {
        /* a single cell: copy it into the next cell below or to the right */
        if (down && r0 + 1 < SS_ROWS) { ss_copy(c0, r0, c0, r0 + 1); }
        else if (!down && c0 + 1 < SS_COLS) { ss_copy(c0, r0, c0 + 1, r0); }
    } else if (down) {
        for (c = c0; c <= c1; c++) { for (r = r0 + 1; r <= r1; r++) { ss_copy(c, r0, c, r); } }
    } else {
        for (r = r0; r <= r1; r++) { for (c = c0 + 1; c <= c1; c++) { ss_copy(c0, r, c, r); } }
    }
    recalc();
    redraw();
}

static void auto_sum(void)
{
    char text[32], first[8], last[8];
    int r = cur_r - 1;
    commit_edit();
    while (r >= 0 && (ss_kind(cur_c, r) == SS_NUMBER || ss_kind(cur_c, r) == SS_FORMULA)) { r--; }
    r++;
    if (r >= cur_r) { say("No numbers above the cell."); redraw(); return; }
    ss_cell_name(cur_c, r, first);
    ss_cell_name(cur_c, cur_r - 1, last);
    strcpy(text, "=SUM(");
    strcat(text, first);
    strcat(text, ":");
    strcat(text, last);
    strcat(text, ")");
    ss_set(cur_c, cur_r, text);
    recalc();
    redraw();
}

static void new_sheet(void)
{
    ss_clear_all();
    ss_recalc();
    cur_c = cur_r = anchor_c = anchor_r = 0;
    top_r = left_c = 0;
    filename[0] = 0;
    dirty = 0;
    set_title();
    scroll_to_cursor();
    redraw();
}

static void p_to_c(const unsigned char *p, char *c)
{
    memcpy(c, p + 1, p[0]);
    c[p[0]] = 0;
}

static int save_to(const char *name)
{
    ss_file file = ss_fopen(name, 1);
    int rc;
    if (!ss_fvalid(file)) { say("Cannot create the file."); return 0; }
    rc = ss_save(file);
    ss_fclose(file);
    if (rc != 0) { say("Write error."); return 0; }
    dirty = 0;
    set_title();
    say("Saved.");
    return 1;
}

static void save_as(void)
{
    SFReply reply;
    Point where;
    char name[64];
    unsigned char prompt[16], def[40];
    where.h = 90;
    where.v = 80;
    to_pascal("Save sheet as:", prompt);
    to_pascal(filename[0] ? filename : "Sheet", def);
    SFPutFile(where, prompt, def, 0, &reply);
    if (!reply.good) { return; }
    SetVol(0, reply.vRefNum);
    p_to_c(reply.fName, name);
    if (save_to(name)) { strcpy(filename, name); set_title(); }
}

static void do_save(void)
{
    commit_edit();
    if (filename[0]) { save_to(filename); } else { save_as(); }
    redraw();
}

static void open_sheet(void)
{
    SFReply reply;
    Point where;
    char name[64];
    ss_file file;
    int n;
    where.h = 90;
    where.v = 80;
    SFGetFile(where, "\p", 0, -1, 0, 0, &reply);
    if (!reply.good) { return; }
    SetVol(0, reply.vRefNum);
    p_to_c(reply.fName, name);
    file = ss_fopen(name, 0);
    if (!ss_fvalid(file)) { say("Cannot open the file."); redraw(); return; }
    n = ss_load(file);
    ss_fclose(file);
    if (n < 0) { say("Not a sheet file."); redraw(); return; }
    strcpy(filename, name);
    cur_c = cur_r = anchor_c = anchor_r = 0;
    top_r = left_c = 0;
    dirty = 0;
    set_title();
    scroll_to_cursor();
    redraw();
}

static void change_width(int delta)
{
    ss_set_col_width(cur_c, ss_col_width(cur_c) + delta);
    dirty = 1;
    set_title();
    redraw();
}

static void do_command(int cmd)
{
    switch (cmd) {
    case CMD_NEW: new_sheet(); break;
    case CMD_OPEN: open_sheet(); break;
    case CMD_SAVE: do_save(); break;
    case CMD_SAVEAS: commit_edit(); save_as(); redraw(); break;
    case CMD_QUIT: quit_flag = 1; break;
    case CMD_EDITCELL:
        if (!editing) { ss_source(cur_c, cur_r, edit_buf, (int)sizeof(edit_buf)); edit_len = (int)strlen(edit_buf); editing = 1; }
        redraw();
        break;
    case CMD_CLEARCELL: {
        int c0, r0, c1, r1, r, c;
        commit_edit();
        sel_bounds(&c0, &r0, &c1, &r1);
        for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) { ss_clear(c, r); } }
        recalc();
        redraw();
        break;
    }
    case CMD_COPYDOWN: copy_selection(1); break;
    case CMD_COPYRIGHT: copy_selection(0); break;
    case CMD_SUM: auto_sum(); break;
    case CMD_DEC_LESS: change_decimals(-1); redraw(); break;
    case CMD_DEC_MORE: change_decimals(1); redraw(); break;
    case CMD_GENERAL: format_selection(SS_FMT_GENERAL); redraw(); break;
    case CMD_NARROW: change_width(-1); break;
    case CMD_WIDE: change_width(1); break;
    case CMD_CHART:
        show_chart = !show_chart;
        CheckItem(menu_chart, 1, (Boolean)show_chart);
        place_controls();
        scroll_to_cursor();
        redraw();
        break;
    case CMD_ABOUT:
        say("Spreadsheet - ClassicStudio example");
        redraw();
        break;
    default: break;
    }
}

/* ------------------------------------------------------------------ menus */

static void build_menus(void)
{
    MenuHandle apple = NewMenu(MENU_APPLE, "\p\024");
    AppendMenu(apple, "\pAbout Spreadsheet...;(-");
    AppendResMenu(apple, 'DRVR');
    InsertMenu(apple, 0);
    menu_file = NewMenu(MENU_FILE, "\pFile");
    AppendMenu(menu_file, "\pNew/N;Open.../O;(-;Save/S;Save As...;(-;Quit/Q");
    InsertMenu(menu_file, 0);
    menu_edit = NewMenu(MENU_EDIT, "\pEdit");
    AppendMenu(menu_edit, "\pEdit Cell/E;Clear/B;(-;Copy Down/D;Copy Right/R;(-;AutoSum/T");
    InsertMenu(menu_edit, 0);
    menu_format = NewMenu(MENU_FORMAT, "\pFormat");
    AppendMenu(menu_format, "\pGeneral;0 decimals;1 decimal;2 decimals;3 decimals;4 decimals;(-;Narrower Column;Wider Column");
    InsertMenu(menu_format, 0);
    menu_chart = NewMenu(MENU_CHART, "\pChart");
    AppendMenu(menu_chart, "\pShow Bar Chart/K");
    CheckItem(menu_chart, 1, (Boolean)show_chart);
    InsertMenu(menu_chart, 0);
    DrawMenuBar();
}

static void do_menu(long result)
{
    short menu = HiWord(result), item = LoWord(result);
    if (menu == 0) { return; }
    switch (menu) {
    case MENU_APPLE:
        if (item == 1) { do_command(CMD_ABOUT); }
        else {
            Str255 name;
            GetMenuItemText(GetMenuHandle(MENU_APPLE), item, name);
            OpenDeskAcc(name);
        }
        break;
    case MENU_FILE: {
        static const short map[] = { CMD_NEW, CMD_OPEN, 0, CMD_SAVE, CMD_SAVEAS, 0, CMD_QUIT };
        if (item >= 1 && item <= 7 && map[item - 1]) { do_command(map[item - 1]); }
        break;
    }
    case MENU_EDIT: {
        static const short map[] = { CMD_EDITCELL, CMD_CLEARCELL, 0, CMD_COPYDOWN, CMD_COPYRIGHT, 0, CMD_SUM };
        if (item >= 1 && item <= 7 && map[item - 1]) { do_command(map[item - 1]); }
        break;
    }
    case MENU_FORMAT:
        if (item == 1) { do_command(CMD_GENERAL); }
        else if (item >= 2 && item <= 6) { format_selection(item - 2); redraw(); }
        else if (item == 8) { do_command(CMD_NARROW); }
        else if (item == 9) { do_command(CMD_WIDE); }
        break;
    case MENU_CHART:
        do_command(CMD_CHART);
        break;
    default: break;
    }
    HiliteMenu(0);
}

/* ------------------------------------------------------------------ mouse and keys */

static int hit_cell(Point where, int *col, int *row)
{
    Rect grid, chart;
    int x, c;
    layout(&grid, &chart);
    if (where.v < grid.top || where.v >= grid.bottom || where.h < grid.left || where.h >= grid.right) { return 0; }
    *row = top_r + (where.v - grid.top) / ROW_H;
    if (*row >= SS_ROWS) { return 0; }
    x = grid.left;
    for (c = left_c; c < SS_COLS; c++) {
        if (where.h < x + col_px(c)) { *col = c; return 1; }
        x += col_px(c);
    }
    return 0;
}

static void click_toolbar(Point where)
{
    int i, x = 6;
    for (i = 0; i < BUTTON_COUNT; i++) {
        if (tool_buttons[i].label == 0) { x += tool_buttons[i].width; continue; }
        if (where.h >= x && where.h < x + tool_buttons[i].width && where.v >= 4 && where.v < TOOLBAR_H - 5) {
            Rect r;
            SetRect(&r, x, 4, x + tool_buttons[i].width, TOOLBAR_H - 5);
            InvertRoundRect(&r, 6, 6);
            while (StillDown()) { }
            InvertRoundRect(&r, 6, 6);
            do_command(tool_buttons[i].command);
            return;
        }
        x += tool_buttons[i].width + 4;
    }
}

static void click_grid(Point where, int shift)
{
    int c, r;
    if (!hit_cell(where, &c, &r)) { return; }
    commit_edit();
    cur_c = c;
    cur_r = r;
    if (!shift) { anchor_c = c; anchor_r = r; }
    redraw();
    while (StillDown()) {
        Point now;
        GetMouse(&now);
        if (hit_cell(now, &c, &r) && (c != cur_c || r != cur_r)) {
            cur_c = c;
            cur_r = r;
            SetPort(win);
            draw_grid();
            draw_formula_bar();
            draw_chart();
        }
    }
    redraw();
}

static void click_scrollbar(ControlHandle ctl, Point where, int vertical)
{
    short part = TrackControl(ctl, where, 0);
    int value = GetControlValue(ctl);
    Rect grid, chart;
    layout(&grid, &chart);
    switch (part) {
    case inUpButton: value -= 1; break;
    case inDownButton: value += 1; break;
    case inPageUp: value -= vertical ? visible_rows(&grid) : visible_cols(&grid); break;
    case inPageDown: value += vertical ? visible_rows(&grid) : visible_cols(&grid); break;
    default: break;
    }
    if (value < 0) { value = 0; }
    if (value > GetControlMaximum(ctl)) { value = GetControlMaximum(ctl); }
    SetControlValue(ctl, value);
    if (vertical) { top_r = value; } else { left_c = value; }
    redraw();
}

static void handle_key(EventRecord *event)
{
    int ch = (int)(event->message & charCodeMask);
    int shift = (event->modifiers & shiftKey) != 0;
    if (ch == 0x1C) { move_cursor(-1, 0, shift); return; }
    if (ch == 0x1D) { move_cursor(1, 0, shift); return; }
    if (ch == 0x1E) { move_cursor(0, -1, shift); return; }
    if (ch == 0x1F) { move_cursor(0, 1, shift); return; }
    if (ch == '\r' || ch == 0x03) { if (editing) { commit_edit(); } move_cursor(0, 1, 0); return; }
    if (ch == '\t') { move_cursor(1, 0, 0); return; }
    if (ch == 0x1B) { editing = 0; edit_len = 0; redraw(); return; }
    if (ch == 0x08) {
        if (editing) { if (edit_len > 0) { edit_buf[--edit_len] = 0; } redraw(); }
        else { do_command(CMD_CLEARCELL); }
        return;
    }
    if (ch >= ' ' && ch < 0x7F) {
        if (!editing) { editing = 1; edit_len = 0; edit_buf[0] = 0; }
        if (edit_len < SS_MAX_INPUT) { edit_buf[edit_len++] = (char)ch; edit_buf[edit_len] = 0; }
        SetPort(win);
        draw_formula_bar();
    }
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

int main(void)
{
    Rect bounds;
    EventRecord event;
    short fnum;
    InitGraf(&qd.thePort);
    InitFonts();
    InitWindows();
    InitMenus();
    TEInit();
    InitDialogs(0);
    InitCursor();
    GetFNum("\pGeneva", &fnum);
    font_ui = fnum;
    GetFNum("\pGeneva", &fnum);
    font_grid = fnum;
    seed_example();
#ifdef SS_SELFTEST
    say(ss_selftest());
#endif
    build_menus();
    SetRect(&bounds, 4, 42, qd.screenBits.bounds.right - 4, qd.screenBits.bounds.bottom - 4);
    win = NewWindow(0, &bounds, "\pSheet", true, 8, (WindowPtr)-1, true, 0);
    if (!win) { return 1; }
    SetPort(win);
    {
        Rect r = win->portRect;
        vbar = NewControl(win, &r, "\p", true, 0, 0, SS_ROWS - 1, scrollBarProc, 0);
        hbar = NewControl(win, &r, "\p", true, 0, 0, SS_COLS - 1, scrollBarProc, 0);
    }
    place_controls();
    set_title();
    dirty = 0;
    set_title();
    redraw();
    while (!quit_flag) {
        if (!WaitNextEvent(everyEvent, &event, 10, 0)) { continue; }
        switch (event.what) {
        case mouseDown: {
            WindowPtr where;
            short part = FindWindow(event.where, &where);
            if (part == inMenuBar) { do_menu(MenuSelect(event.where)); }
            else if (part == inSysWindow) { SystemClick(&event, where); }
            else if (where == win) {
                if (part == inDrag) { DragWindow(win, event.where, &qd.screenBits.bounds); }
                else if (part == inGoAway) { if (TrackGoAway(win, event.where)) { quit_flag = 1; } }
                else if (part == inGrow) {
                    Rect limit;
                    long size;
                    SetRect(&limit, 300, 200, 2000, 2000);
                    size = GrowWindow(win, event.where, &limit);
                    if (size) {
                        SizeWindow(win, LoWord(size), HiWord(size), true);
                        place_controls();
                        scroll_to_cursor();
                        redraw();
                    }
                }
                else if (part == inZoomIn || part == inZoomOut) {
                    if (TrackBox(win, event.where, part)) {
                        SetPort(win);
                        EraseRect(&win->portRect);
                        ZoomWindow(win, part, true);
                        place_controls();
                        scroll_to_cursor();
                        redraw();
                    }
                }
                else if (part == inContent) {
                    Point local = event.where;
                    ControlHandle ctl;
                    short cpart;
                    SetPort(win);
                    GlobalToLocal(&local);
                    cpart = FindControl(local, win, &ctl);
                    if (cpart && ctl == vbar) { click_scrollbar(vbar, local, 1); }
                    else if (cpart && ctl == hbar) { click_scrollbar(hbar, local, 0); }
                    else if (local.v < TOOLBAR_H) { click_toolbar(local); }
                    else { click_grid(local, (event.modifiers & shiftKey) != 0); }
                }
            }
            break;
        }
        case keyDown:
        case autoKey:
            if (event.modifiers & cmdKey) { do_menu(MenuKey((char)(event.message & charCodeMask))); }
            else { handle_key(&event); }
            break;
        case updateEvt:
            if ((WindowPtr)event.message == win) {
                BeginUpdate(win);
                SetPort(win);
                EraseRect(&win->portRect);
                draw_all();
                EndUpdate(win);
            }
            break;
        case activateEvt:
            if ((WindowPtr)event.message == win) { SetPort(win); DrawGrowIcon(win); }
            break;
        default: break;
        }
    }
    return 0;
}
