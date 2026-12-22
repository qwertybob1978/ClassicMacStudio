/*
 * ss_amiga.c - the spreadsheet for the Commodore Amiga (OCS, ECS and AGA; amiga-gcc, Intuition and graphics.library).
 *
 * Two variants, chosen when the project is created (the New Project wizard writes ss_config.h for the profile):
 *   standard       640 x 256 high-resolution screen, 16 colours (A500, A500+, A600, A2000 and every Kickstart 1.3 machine).
 *   SS_HIRES_LACE  640 x 512 interlaced screen (A1200 and the other AGA/68020+ profiles): taller cells and toolbar,
 *                  about twice as many rows on screen, larger status line.
 * Toolbar buttons are Workbench-style bevelled boxes, the grid selects with the mouse, and the colourful bar chart
 * sits beside the grid. Numbers are double precision; the sheet is 26 columns by 100 rows. The calculation is the
 * portable engine in sheet.c. Files are plain text (sheet.c format) read and written through dos.library (via libnix
 * stdio); give a path such as RAM:Sheet.txt, DH0:Work/Sales.txt or a plain name for the current directory.
 *
 * SS_SELFTEST (ss_config.h) makes the program save the example sheet, clear it, load it back, compare every cell and
 * show PASS or FAIL in the status line, so the file code can be checked without typing.
 *
 *   mouse     click a cell, drag to select a range, click a toolbar button
 *   keyboard  type to enter a number, text or =formula; Return stores it; Tab and the cursor keys move
 *             F2 edit   F3 open   F4 save   F5 go to   F9 chart on/off   Ctrl-S save   Ctrl-O open   Ctrl-N new   Esc quit
 */
#include <exec/types.h>
#include <exec/memory.h>
#include <intuition/intuition.h>
#include <intuition/screens.h>
#include <graphics/gfx.h>
#include <graphics/rastport.h>
#include <graphics/text.h>
#include <libraries/dos.h>
#include <proto/exec.h>
#include <proto/intuition.h>
#include <proto/graphics.h>
#include <string.h>
#include <stdio.h>
#include "sheet.h"
#if defined(__has_include)
#if __has_include("ss_config.h")
#include "ss_config.h"
#endif
#endif

#define SCREEN_W 640
#ifdef SS_HIRES_LACE
#ifndef SS_SCREEN_H
#define SS_SCREEN_H 512
#endif
#define SCREEN_H SS_SCREEN_H
#define CELL_H 14
#define TEXT_DY 3        /* Topaz 8 is 8 pixels tall: centre it in the taller cell */
#define TOOL_Y 24
#define TOOL_H 30
#define TOOL_LABEL_DY 7
#define FORMULA_Y 60
#define FORMULA_H 16
#define HEAD_Y 82
#define GRID_Y 97
#define STATUS_H 16
#define CHART_X 440
#else
#define SCREEN_H 256
#define CELL_H 10
#define TEXT_DY 0
#define TOOL_Y 12
#define TOOL_H 20
#define TOOL_LABEL_DY 5
#define FORMULA_Y 34
#define FORMULA_H 12
#define HEAD_Y 48
#define GRID_Y 59
#define STATUS_H 11
#define CHART_X 452
#endif
#define ROWHDR_W 32

#define P_BG 0
#define P_BLACK 1
#define P_WHITE 2
#define P_SHADOW 3
#define P_BLUE 4
#define P_SEL 5
#define P_RED 6
#define P_GREEN 7
#define P_SKY 8
#define P_PURPLE 9
#define P_ORANGE 10
#define P_TEAL 11
#define P_YELLOW 12
#define P_PINK 13
#define P_CYAN 14
#define P_LIME 15

#define CMD_NEW 1
#define CMD_OPEN 2
#define CMD_SAVE 3
#define CMD_SUM 4
#define CMD_CLEAR 5
#define CMD_DEC_LESS 6
#define CMD_DEC_MORE 7
#define CMD_GENERAL 8
#define CMD_DOWN 9
#define CMD_RIGHT 10
#define CMD_NARROW 11
#define CMD_WIDE 12
#define CMD_CHART 13
#define CMD_QUIT 14

typedef struct { const char *label; int width; int command; } Tool;

static const Tool tools[] = {
    { "New", 32, CMD_NEW }, { "Open", 40, CMD_OPEN }, { "Save", 40, CMD_SAVE }, { 0, 8, 0 },
    { "Sum", 32, CMD_SUM }, { "Clear", 48, CMD_CLEAR }, { 0, 8, 0 },
    { ".0-", 32, CMD_DEC_LESS }, { ".0+", 32, CMD_DEC_MORE }, { "Gen", 32, CMD_GENERAL }, { 0, 8, 0 },
    { "Down", 40, CMD_DOWN }, { "Right", 48, CMD_RIGHT }, { 0, 8, 0 },
    { "Col-", 40, CMD_NARROW }, { "Col+", 40, CMD_WIDE }, { 0, 8, 0 },
    { "Chart", 48, CMD_CHART },
};
#define TOOL_COUNT ((int)(sizeof(tools) / sizeof(tools[0])))

/* Button width: the label (8 pixels a character) plus a margin, so text never runs into the bevel; every button fits the 640 pixels. */
static int tool_w(int i)
{
#ifdef SS_HIRES_LACE
    return tools[i].width + (tools[i].label ? 2 : 0);
#else
    return tools[i].width;
#endif
}

static const UWORD palette[16] = {
    0xBBB, 0x000, 0xFFF, 0x666, 0x24A, 0xFA0, 0xC22, 0x2A4,
    0x28D, 0xA4C, 0xD92, 0x2AA, 0xDD3, 0xF68, 0x7DF, 0xAFA
};

struct IntuitionBase *IntuitionBase;
struct GfxBase *GfxBase;

static struct Screen *screen;
static struct Window *window;
static struct RastPort *rp;
static int cur_c, cur_r, anchor_c, anchor_r;
static int top_r, left_c;
static int show_chart = 1;
static int editing, edit_len;
static char edit_buf[SS_MAX_INPUT + 2];
static char filename[40];
static char status[70];
static int quit_flag;
static int prompt_mode;           /* 0 none, 1 save, 2 open, 3 go to */

/* ------------------------------------------------------------------ drawing helpers */

static void rect(int x0, int y0, int x1, int y1, int pen)
{
    if (x1 <= x0 || y1 <= y0) { return; }
    SetAPen(rp, (ULONG)pen);
    RectFill(rp, x0, y0, x1 - 1, y1 - 1);
}

static void bevel(int x0, int y0, int x1, int y1, int up)
{
    rect(x0, y0, x1, y1, P_BG);
    rect(x0, y0, x1 - 1, y0 + 1, up ? P_WHITE : P_SHADOW);
    rect(x0, y0, x0 + 1, y1 - 1, up ? P_WHITE : P_SHADOW);
    rect(x0, y1 - 1, x1, y1, up ? P_SHADOW : P_WHITE);
    rect(x1 - 1, y0, x1, y1, up ? P_SHADOW : P_WHITE);
}

static void text_at(int x, int y, const char *text, int len, int pen)
{
    if (len <= 0) { return; }
    SetAPen(rp, (ULONG)pen);
    Move(rp, x, y + 7 + TEXT_DY);
    Text(rp, (STRPTR)text, (ULONG)len);
}

static int text_width(const char *text, int len)
{
    return (int)TextLength(rp, (STRPTR)text, (ULONG)len);
}

static void field(int x, int y, int w, const char *text, int pen, int bg, int right)
{
    int len = (int)strlen(text);
    int max = w / 8;
    if (len > max) { len = max; }
    rect(x, y, x + w, y + CELL_H, bg);
    if (right) { text_at(x + w - len * 8 - 1, y, text, len, pen); }
    else { text_at(x + 1, y, text, len, pen); }
}

static int col_px(int c) { return ss_col_width(c) * 8; }

static int grid_right(void) { return show_chart ? CHART_X - 1 : SCREEN_W; }

static int grid_rows(void) { return (SCREEN_H - GRID_Y - STATUS_H - 1) / CELL_H; }

static int visible_cols(void)
{
    int x = ROWHDR_W, c = left_c, n = 0;
    while (c < SS_COLS && x + col_px(c) <= grid_right()) { x += col_px(c); c++; n++; }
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
    if (cur_r < top_r) { top_r = cur_r; }
    if (cur_r >= top_r + grid_rows()) { top_r = cur_r - grid_rows() + 1; }
    if (cur_c < left_c) { left_c = cur_c; }
    while (cur_c >= left_c + visible_cols() && left_c < SS_COLS - 1) { left_c++; }
}

static void say(const char *text)
{
    strncpy(status, text, sizeof(status) - 1);
    status[sizeof(status) - 1] = 0;
}

static int is_number(int c, int r)
{
    return ss_kind(c, r) == SS_NUMBER || (ss_kind(c, r) == SS_FORMULA && ss_error(c, r) == SS_OK);
}

/* ------------------------------------------------------------------ drawing */

static void draw_toolbar(void)
{
    int i, x = 6;
    rect(0, TOOL_Y - 1, SCREEN_W, FORMULA_Y - 2, P_BG);
    for (i = 0; i < TOOL_COUNT; i++) {
        int len;
        if (tools[i].label == 0) { x += tool_w(i); continue; }
        len = (int)strlen(tools[i].label);
        bevel(x, TOOL_Y, x + tool_w(i), TOOL_Y + TOOL_H - 2, !(tools[i].command == CMD_CHART && show_chart));
        text_at(x + (tool_w(i) - len * 8) / 2, TOOL_Y + TOOL_LABEL_DY, tools[i].label, len, P_BLACK);
        x += tool_w(i) + 4;
    }
}

static void draw_formula_bar(void)
{
    char name[8], text[SS_MAX_INPUT + 8];
    rect(0, FORMULA_Y - 1, SCREEN_W, HEAD_Y - 1, P_BG);
    ss_cell_name(cur_c, cur_r, name);
    field(6, FORMULA_Y, 40, name, P_BLUE, P_WHITE, 0);
    text_at(52, FORMULA_Y, "=", 1, P_RED);
    if (prompt_mode || editing) { strcpy(text, edit_buf); strcat(text, "_"); }
    else { ss_source(cur_c, cur_r, text, (int)sizeof(text)); }
    field(64, FORMULA_Y, 440, text, P_BLACK, P_WHITE, 0);
    if (prompt_mode) {
        const char *label = prompt_mode == 1 ? "Save as" : prompt_mode == 2 ? "Open" : "Go to";
        text_at(512, FORMULA_Y, label, (int)strlen(label), P_RED);
    }
}

static void draw_grid(void)
{
    int c, r, x, y, c0, r0, c1, r1, rows = grid_rows();
    char text[44], num[8], head[2];
    sel_bounds(&c0, &r0, &c1, &r1);
    bevel(0, HEAD_Y, ROWHDR_W, GRID_Y, 1);
    x = ROWHDR_W;
    head[1] = 0;
    for (c = left_c; c < SS_COLS && x + col_px(c) <= grid_right(); c++) {
        bevel(x, HEAD_Y, x + col_px(c), GRID_Y, !(c >= c0 && c <= c1));
        head[0] = (char)('A' + c);
        text_at(x + col_px(c) / 2 - 4, HEAD_Y + 2, head, 1, P_BLACK);
        x += col_px(c);
    }
    if (x < grid_right()) { rect(x, HEAD_Y, grid_right(), GRID_Y, P_BG); }
    for (r = top_r; r < top_r + rows; r++) {
        y = GRID_Y + (r - top_r) * CELL_H;
        if (r >= SS_ROWS) { rect(0, y, grid_right(), y + CELL_H, P_BG); continue; }
        {
            int v = r + 1, n = 0;
            char tmp[6];
            char *o = num;
            do { tmp[n++] = (char)('0' + v % 10); v /= 10; } while (v > 0);
            while (n > 0) { *o++ = tmp[--n]; }
            *o = 0;
        }
        bevel(0, y, ROWHDR_W, y + CELL_H, !(r >= r0 && r <= r1));
        text_at(ROWHDR_W - 8 * (int)strlen(num) - 2, y + 1, num, (int)strlen(num), P_BLACK);
        x = ROWHDR_W;
        for (c = left_c; c < SS_COLS && x + col_px(c) <= grid_right(); c++) {
            int selected = c >= c0 && c <= c1 && r >= r0 && r <= r1;
            int right = ss_display(c, r, text, ss_col_width(c));
            int bg = selected ? (c == cur_c && r == cur_r ? P_BLUE : P_SEL) : P_WHITE;
            int fg = selected && c == cur_c && r == cur_r ? P_WHITE : P_BLACK;
            if (!selected && ss_error(c, r) != SS_OK) { fg = P_RED; }
            else if (!selected && ss_kind(c, r) == SS_FORMULA) { fg = P_BLUE; }
            field(x, y + 1, col_px(c), text, fg, bg, right);
            rect(x + col_px(c) - 1, y, x + col_px(c), y + CELL_H, P_SHADOW);
            rect(x, y + CELL_H - 1, x + col_px(c), y + CELL_H, P_SHADOW);
            x += col_px(c);
        }
        if (x < grid_right()) { rect(x, y, grid_right(), y + CELL_H, P_BG); }
    }
}

/* The colourful bar chart of the selection, or of the numbers of the current column. */
static void draw_chart(void)
{
    static const int pens[] = { P_RED, P_GREEN, P_SKY, P_PURPLE, P_ORANGE, P_TEAL, P_YELLOW, P_PINK };
    int c0, r0, c1, r1, r, c, n = 0, count = 0, bottom, topy, slot, plot_h;
    ss_num top = 0;
    char title[24], label[12], value[20];
    if (!show_chart) { return; }
    rect(CHART_X - 1, HEAD_Y, SCREEN_W, SCREEN_H, P_BG);
    bevel(CHART_X, HEAD_Y, SCREEN_W - 2, SCREEN_H - STATUS_H - 1, 0);
    rect(CHART_X + 2, HEAD_Y + 2, SCREEN_W - 4, SCREEN_H - STATUS_H - 3, P_WHITE);
    sel_bounds(&c0, &r0, &c1, &r1);
    if (c0 == c1 && r0 == r1) {
        c0 = cur_c;
        r0 = 0;
        for (;;) {
            r1 = SS_ROWS - 1;
            while (r1 > 0 && !is_number(c0, r1)) { r1--; }
            if (r1 > 0 || is_number(c0, 0) || c0 >= SS_COLS - 1) { break; }
            c0++;   /* a text column: chart the next column that holds numbers */
        }
        c1 = c0;
    }
    ss_cell_name(c0, r0, title);
    strcat(title, ":");
    ss_cell_name(c1, r1, title + strlen(title));
    text_at(CHART_X + 6, HEAD_Y + 4, "Chart ", 6, P_BLACK);
    text_at(CHART_X + 6 + 48, HEAD_Y + 4, title, (int)strlen(title), P_BLUE);
    for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) {
        if (is_number(c, r)) { count++; if (ss_value(c, r) > top) { top = ss_value(c, r); } }
    } }
    if (count == 0) { text_at(CHART_X + 6, HEAD_Y + 24, "No numbers.", 11, P_SHADOW); return; }
    topy = HEAD_Y + 12 + CELL_H + TEXT_DY * 2;
    bottom = SCREEN_H - STATUS_H - 20;
    plot_h = bottom - topy;
    rect(CHART_X + 8, topy, CHART_X + 9, bottom + 1, P_BLACK);
    rect(CHART_X + 8, bottom, SCREEN_W - 8, bottom + 1, P_BLACK);
    slot = (SCREEN_W - 8 - (CHART_X + 14)) / count;
    if (slot > 40) { slot = 40; }
    if (slot < 10) { slot = 10; }
    for (r = r0; r <= r1; r++) {
        for (c = c0; c <= c1; c++) {
            int height, bx;
            ss_num v;
            if (!is_number(c, r) || n >= count) { continue; }
            v = ss_value(c, r);
#ifdef SS_FIXED
            /* fixed-point numbers: scale down first so the product stays inside 32 bits (no floating point on Kickstart 1.3) */
            height = top > 0 && v > 0 ? (int)(((v >> 6) * plot_h) / ((top >> 6) > 0 ? (top >> 6) : 1)) : 0;
#else
            height = top > 0 && v > 0 ? (int)(v * plot_h / top) : 0;
#endif
            bx = CHART_X + 14 + n * slot;
            if (bx + slot > SCREEN_W - 6) { break; }
            rect(bx, bottom - height, bx + slot - 4, bottom, pens[n % 8]);
            rect(bx, bottom - height, bx + slot - 4, bottom - height + 1, P_BLACK);
            ss_format_number(ss_value(c, r), SS_FMT_GENERAL, value);
            if ((int)strlen(value) * 8 <= slot) { text_at(bx, bottom - height - 9 < topy - 10 ? topy - 10 : bottom - height - 9, value, (int)strlen(value), P_BLACK); }
            if (c0 > 0 && ss_kind(c0 - 1, r) == SS_TEXT) { ss_display(c0 - 1, r, label, slot / 8 > 6 ? 6 : slot / 8); }
            else { ss_cell_name(c, r, label); }
            text_at(bx, bottom + 3, label, (int)strlen(label), P_BLACK);
            n++;
        }
    }
}

static void draw_status(void)
{
    const char *text = status[0] ? status : "Type a number, text or =formula.  Drag to select a range.";
    rect(0, SCREEN_H - STATUS_H, SCREEN_W, SCREEN_H, P_BG);
    text_at(4, SCREEN_H - STATUS_H + 1, text, (int)strlen(text), P_BLACK);
}

static void draw_all(void)
{
    char title[80];
    strcpy(title, "Spreadsheet - ");
    strcat(title, filename[0] ? filename : "untitled");
    rect(0, 0, SCREEN_W, TOOL_Y - 1, P_BG);
    text_at(4, 1 + TEXT_DY * 2, title, (int)strlen(title), P_BLACK);
    draw_toolbar();
    draw_formula_bar();
    draw_grid();
    draw_chart();
    draw_status();
}

/* ------------------------------------------------------------------ commands */

static void commit_edit(void)
{
    if (!editing) { return; }
    if (ss_set(cur_c, cur_r, edit_buf) == -2) { say("Out of room for text and formulas."); }
    editing = 0;
    edit_len = 0;
    ss_recalc();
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
}

static void format_selection(int fmt)
{
    int c0, r0, c1, r1, r, c;
    sel_bounds(&c0, &r0, &c1, &r1);
    for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) { ss_set_format(c, r, fmt); } }
}

static void change_decimals(int delta)
{
    int fmt = ss_get_format(cur_c, cur_r);
    if (fmt == SS_FMT_GENERAL) { fmt = delta > 0 ? 0 : 2; } else { fmt += delta; }
    if (fmt < 0) { fmt = 0; }
    if (fmt > 6) { fmt = 6; }
    format_selection(fmt);
}

static void fill_selection(int down)
{
    int c0, r0, c1, r1, r, c;
    commit_edit();
    sel_bounds(&c0, &r0, &c1, &r1);
    if (c0 == c1 && r0 == r1) {
        if (down && r0 + 1 < SS_ROWS) { ss_copy(c0, r0, c0, r0 + 1); }
        else if (!down && c0 + 1 < SS_COLS) { ss_copy(c0, r0, c0 + 1, r0); }
    } else if (down) {
        for (c = c0; c <= c1; c++) { for (r = r0 + 1; r <= r1; r++) { ss_copy(c, r0, c, r); } }
    } else {
        for (r = r0; r <= r1; r++) { for (c = c0 + 1; c <= c1; c++) { ss_copy(c0, r, c, r); } }
    }
    ss_recalc();
}

static void auto_sum(void)
{
    char text[32], first[8], last[8];
    int r = cur_r - 1;
    commit_edit();
    while (r >= 0 && is_number(cur_c, r)) { r--; }
    r++;
    if (r >= cur_r) { say("No numbers above the cell."); return; }
    ss_cell_name(cur_c, r, first);
    ss_cell_name(cur_c, cur_r - 1, last);
    strcpy(text, "=SUM(");
    strcat(text, first);
    strcat(text, ":");
    strcat(text, last);
    strcat(text, ")");
    ss_set(cur_c, cur_r, text);
    ss_recalc();
}

static void start_prompt(int mode, const char *initial)
{
    commit_edit();
    prompt_mode = mode;
    strcpy(edit_buf, initial);
    edit_len = (int)strlen(edit_buf);
}

static void finish_prompt(void)
{
    ss_file file;
    int mode = prompt_mode, n, c, r;
    prompt_mode = 0;
    if (edit_len == 0) { return; }
    if (mode == 1) {
        file = ss_fopen(edit_buf, 1);
        if (!ss_fvalid(file)) { say("Cannot create the file."); return; }
        n = ss_save(file);
        ss_fclose(file);
        if (n != 0) { say("Write error."); } else { strcpy(filename, edit_buf); say("Saved."); }
    } else if (mode == 2) {
        file = ss_fopen(edit_buf, 0);
        if (!ss_fvalid(file)) { say("File not found."); return; }
        n = ss_load(file);
        ss_fclose(file);
        if (n < 0) { say("Not a sheet file."); return; }
        strcpy(filename, edit_buf);
        cur_c = cur_r = anchor_c = anchor_r = 0;
        top_r = left_c = 0;
        say("Loaded.");
    } else if (mode == 3) {
        if (ss_parse_ref(edit_buf, &c, &r)) { cur_c = anchor_c = c; cur_r = anchor_r = r; scroll_to_cursor(); }
        else { say("Not a cell name."); }
    }
}

static void do_command(int cmd)
{
    switch (cmd) {
    case CMD_NEW:
        ss_clear_all();
        ss_recalc();
        cur_c = cur_r = anchor_c = anchor_r = 0;
        top_r = left_c = 0;
        filename[0] = 0;
        break;
    case CMD_OPEN: start_prompt(2, filename[0] ? filename : "Sheet.txt"); break;
    case CMD_SAVE: start_prompt(1, filename[0] ? filename : "Sheet.txt"); break;
    case CMD_SUM: auto_sum(); break;
    case CMD_CLEAR: {
        int c0, r0, c1, r1, r, c;
        commit_edit();
        sel_bounds(&c0, &r0, &c1, &r1);
        for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) { ss_clear(c, r); } }
        ss_recalc();
        break;
    }
    case CMD_DEC_LESS: change_decimals(-1); break;
    case CMD_DEC_MORE: change_decimals(1); break;
    case CMD_GENERAL: format_selection(SS_FMT_GENERAL); break;
    case CMD_DOWN: fill_selection(1); break;
    case CMD_RIGHT: fill_selection(0); break;
    case CMD_NARROW: ss_set_col_width(cur_c, ss_col_width(cur_c) - 1); break;
    case CMD_WIDE: ss_set_col_width(cur_c, ss_col_width(cur_c) + 1); break;
    case CMD_CHART: show_chart = !show_chart; scroll_to_cursor(); break;
    case CMD_QUIT: quit_flag = 1; break;
    default: break;
    }
}

static int hit_cell(int px, int py, int *col, int *row)
{
    int x = ROWHDR_W, c;
    if (py < GRID_Y || py >= GRID_Y + grid_rows() * CELL_H || px < ROWHDR_W || px >= grid_right()) { return 0; }
    *row = top_r + (py - GRID_Y) / CELL_H;
    if (*row >= SS_ROWS) { return 0; }
    for (c = left_c; c < SS_COLS; c++) {
        if (px < x + col_px(c)) { *col = c; return 1; }
        x += col_px(c);
    }
    return 0;
}

static void click_toolbar(int px, int py)
{
    int i, x = 6;
    if (py < TOOL_Y || py >= TOOL_Y + TOOL_H) { return; }
    for (i = 0; i < TOOL_COUNT; i++) {
        if (tools[i].label == 0) { x += tool_w(i); continue; }
        if (px >= x && px < x + tool_w(i)) { do_command(tools[i].command); return; }
        x += tool_w(i) + 4;
    }
}

static void handle_key(int key, int raw, int shift)
{
    if (prompt_mode) {
        if (key == 13) { finish_prompt(); }
        else if (key == 27) { prompt_mode = 0; }
        else if (key == 8) { if (edit_len > 0) { edit_buf[--edit_len] = 0; } }
        else if (key >= ' ' && key < 127 && edit_len < 38) { edit_buf[edit_len++] = (char)key; edit_buf[edit_len] = 0; }
        return;
    }
    if (key == 0) {
        switch (raw) {
        case 0x4C: move_cursor(0, -1, shift); break;     /* cursor up */
        case 0x4D: move_cursor(0, 1, shift); break;      /* down */
        case 0x4E: move_cursor(1, 0, shift); break;      /* right */
        case 0x4F: move_cursor(-1, 0, shift); break;     /* left */
        case 0x51:                                       /* F2 */
            if (!editing) { ss_source(cur_c, cur_r, edit_buf, (int)sizeof(edit_buf)); edit_len = (int)strlen(edit_buf); editing = 1; }
            break;
        case 0x52: start_prompt(2, filename[0] ? filename : "Sheet.txt"); break;   /* F3 open */
        case 0x53: start_prompt(1, filename[0] ? filename : "Sheet.txt"); break;   /* F4 save */
        case 0x54: start_prompt(3, ""); break;           /* F5 */
        case 0x58: do_command(CMD_CHART); break;         /* F9 */
        case 0x5F: say("Spreadsheet example - ClassicStudio"); break;  /* Help */
        default: break;
        }
        return;
    }
    switch (key) {
    case 13: if (editing) { commit_edit(); } move_cursor(0, 1, 0); return;
    case 9: move_cursor(1, 0, 0); return;
    case 27: if (editing) { editing = 0; edit_len = 0; } else { quit_flag = 1; } return;
    case 8: if (editing) { if (edit_len > 0) { edit_buf[--edit_len] = 0; } } else { do_command(CMD_CLEAR); } return;
    case 127: do_command(CMD_CLEAR); return;
    case 19: do_command(CMD_SAVE); return;           /* Ctrl-S */
    case 15: do_command(CMD_OPEN); return;           /* Ctrl-O */
    case 14: do_command(CMD_NEW); return;            /* Ctrl-N */
    default: break;
    }
    if (key >= ' ' && key < 127) {
        if (!editing) { editing = 1; edit_len = 0; edit_buf[0] = 0; }
        if (edit_len < SS_MAX_INPUT) { edit_buf[edit_len++] = (char)key; edit_buf[edit_len] = 0; }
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
    else { sprintf(msg, "SELFTEST FAIL: %d cells differ after reload", bad); }
    say(msg);
    result = fopen("ss_selftest.result", "w");
    if (result) { fputs(msg, result); fputs("\n", result); fclose(result); }
}
#endif

int main(void)
{
    int dragging = 0;
    IntuitionBase = (struct IntuitionBase *)OpenLibrary("intuition.library", 33);
    GfxBase = (struct GfxBase *)OpenLibrary("graphics.library", 33);
    if (!IntuitionBase || !GfxBase) { return 20; }
    seed_example();
    {
        /* NewScreen/NewWindow work on every Kickstart from 1.2 up (the tag calls need 2.0). */
        struct NewScreen ns;
        memset(&ns, 0, sizeof(ns));
        ns.Width = SCREEN_W; ns.Height = SCREEN_H; ns.Depth = 4;
        ns.DetailPen = 0; ns.BlockPen = 1;
#ifdef SS_HIRES_LACE
        ns.ViewModes = HIRES | LACE;
#else
        ns.ViewModes = HIRES;
#endif
        ns.Type = CUSTOMSCREEN | SCREENQUIET;
        ns.DefaultTitle = (UBYTE *)"Spreadsheet";
        screen = OpenScreen(&ns);
    }
    if (!screen) {
        CloseLibrary((struct Library *)GfxBase);
        CloseLibrary((struct Library *)IntuitionBase);
        return 20;
    }
    LoadRGB4(&screen->ViewPort, (UWORD *)palette, 16);
    {
        struct NewWindow nw;
        memset(&nw, 0, sizeof(nw));
        nw.Width = SCREEN_W; nw.Height = SCREEN_H;
        nw.DetailPen = 0; nw.BlockPen = 1;
        nw.IDCMPFlags = IDCMP_VANILLAKEY | IDCMP_RAWKEY | IDCMP_MOUSEBUTTONS | IDCMP_MOUSEMOVE;
        nw.Flags = WFLG_BORDERLESS | WFLG_BACKDROP | WFLG_ACTIVATE | WFLG_RMBTRAP | WFLG_REPORTMOUSE | WFLG_SIMPLE_REFRESH;
        nw.Screen = screen;
        nw.Type = CUSTOMSCREEN;
        window = OpenWindow(&nw);
    }
    if (!window) {
        CloseScreen(screen);
        CloseLibrary((struct Library *)GfxBase);
        CloseLibrary((struct Library *)IntuitionBase);
        return 20;
    }
    rp = window->RPort;
    SetDrMd(rp, JAM1);
    {
        /* Topaz 8 (ROM font): every character is exactly 8 pixels wide, which the column and button widths rely on. */
        static struct TextAttr topaz = { (STRPTR)"topaz.font", 8, 0, FPF_ROMFONT };
        struct TextFont *font = OpenFont(&topaz);
        if (font != NULL) { SetFont(rp, font); }
    }
#ifdef SS_SELFTEST
    selftest();
#endif
    draw_all();
    while (!quit_flag) {
        struct IntuiMessage *message;
        int redraw = 0;
        WaitPort(window->UserPort);
        while ((message = (struct IntuiMessage *)GetMsg(window->UserPort)) != NULL) {
            ULONG class = message->Class;
            UWORD code = message->Code, qualifier = message->Qualifier;
            WORD mx = message->MouseX, my = message->MouseY;
            ReplyMsg((struct Message *)message);
            if (class == IDCMP_VANILLAKEY) {
                handle_key((int)code, 0, 0);
                redraw = 1;
            } else if (class == IDCMP_RAWKEY) {
                if (!(code & 0x80)) { handle_key(0, (int)code, (qualifier & (IEQUALIFIER_LSHIFT | IEQUALIFIER_RSHIFT)) != 0); redraw = 1; }
            } else if (class == IDCMP_MOUSEBUTTONS) {
                if (code == SELECTDOWN) {
                    int c, r;
                    if (my < HEAD_Y) { click_toolbar(mx, my); redraw = 1; }
                    else if (hit_cell(mx, my, &c, &r)) {
                        commit_edit();
                        prompt_mode = 0;
                        cur_c = c;
                        cur_r = r;
                        if (!(qualifier & (IEQUALIFIER_LSHIFT | IEQUALIFIER_RSHIFT))) { anchor_c = c; anchor_r = r; }
                        dragging = 1;
                        say("");
                        redraw = 1;
                    }
                } else if (code == SELECTUP) {
                    dragging = 0;
                }
            } else if (class == IDCMP_MOUSEMOVE && dragging) {
                int c, r;
                if (hit_cell(mx, my, &c, &r) && (c != cur_c || r != cur_r)) { cur_c = c; cur_r = r; redraw = 1; }
            }
        }
        if (redraw) { draw_all(); }
    }
    CloseWindow(window);
    CloseScreen(screen);
    CloseLibrary((struct Library *)GfxBase);
    CloseLibrary((struct Library *)IntuitionBase);
    return 0;
}
