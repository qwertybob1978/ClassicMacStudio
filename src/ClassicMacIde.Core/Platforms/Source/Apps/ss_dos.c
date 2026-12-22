/*
 * ss_dos.c - the spreadsheet for MS-DOS on a VGA display (Open Watcom, 16-bit real mode).
 *
 * VGA mode 12h: 640 x 480 in 16 colours. The grid is 26 columns by 100 rows of double precision numbers.
 * Everything is drawn straight into video memory (the BIOS 8x16 font is used for text), the mouse comes
 * from the INT 33h driver (dos_mouse.h; without a driver the keyboard does everything) and the keyboard from the BIOS. The toolbar, the formula bar, the grid and the
 * bar chart are all on screen at once.
 *
 *   mouse        click a cell, drag to select a range, click a toolbar button
 *   keyboard     type to enter a number, text or =formula; Enter stores it; Tab and the cursor keys move
 *   F2 edit      F5 go to      F9 chart on/off      Ctrl-S save      Ctrl-O open      Esc quit
 */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <bios.h>
#include <stdio.h>
#include <string.h>
#include "sheet.h"
#include "dos_mouse.h"
#include "ss_config.h"
#ifdef SS_SELFTEST
#include "ss_selftest.h"
#endif

#define SCREEN_W 640
#define SCREEN_H 480
#define CHAR_W 8
#define CHAR_H 16

#define C_BLACK 0
#define C_BLUE 1
#define C_GREEN 2
#define C_CYAN 3
#define C_RED 4
#define C_MAGENTA 5
#define C_BROWN 6
#define C_LGRAY 7
#define C_DGRAY 8
#define C_LBLUE 9
#define C_LGREEN 10
#define C_LCYAN 11
#define C_LRED 12
#define C_LMAGENTA 13
#define C_YELLOW 14
#define C_WHITE 15

#define MENU_H 16
#define TOOL_Y 16
#define TOOL_H 32
#define FORMULA_Y 48
#define HEAD_Y 64
#define GRID_Y 80
#define ROW_H 16
#define ROWHDR_W 40
#define STATUS_H 16
#define CHART_H 112

typedef struct { const char *label; int width; int command; } Tool;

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

static const Tool tools[] = {
    { "New", 32, CMD_NEW }, { "Open", 40, CMD_OPEN }, { "Save", 40, CMD_SAVE }, { 0, 6, 0 },
    { "Sum", 32, CMD_SUM }, { "Clear", 48, CMD_CLEAR }, { 0, 6, 0 },
    { ".0-", 32, CMD_DEC_LESS }, { ".0+", 32, CMD_DEC_MORE }, { "Gen", 32, CMD_GENERAL }, { 0, 6, 0 },
    { "Down", 40, CMD_DOWN }, { "Right", 48, CMD_RIGHT }, { 0, 6, 0 },
    { "Col-", 40, CMD_NARROW }, { "Col+", 40, CMD_WIDE }, { 0, 6, 0 },
    { "Chart", 48, CMD_CHART }, { "Quit", 40, CMD_QUIT },
};
#define TOOL_COUNT ((int)(sizeof(tools) / sizeof(tools[0])))

/* A button is always wide enough for its label plus a 4 pixel margin on each side (the row must still fit 640 pixels); the table width is a minimum. */
static int tool_w(int i)
{
    int need = tools[i].label ? (int)strlen(tools[i].label) * CHAR_W + 8 : 0;
    return need > tools[i].width ? need : tools[i].width;
}

static unsigned char far *vram;
static unsigned char far *font;       /* BIOS 8x16 font, 256 glyphs */
static DosMouse mouse;
static int cur_c, cur_r, anchor_c, anchor_r;
static int top_r, left_c;
static int show_chart = 1;
static int editing, edit_len;
static char edit_buf[SS_MAX_INPUT + 2];
static char filename[40];
static char status[70];
static int quit_flag;
static int prompt_mode;               /* 0 none, 1 save, 2 open, 3 go to */

/* ------------------------------------------------------------------ video */

static void gc(unsigned char index, unsigned char value)
{
    outp(0x3CE, index);
    outp(0x3CF, value);
}

static void gc_reset(void)
{
    gc(5, 0);
    gc(8, 0xFF);
    gc(1, 0);
    gc(0, 0);
}

static void set_mode(unsigned char mode)
{
    union REGS regs;
    regs.h.ah = 0;
    regs.h.al = mode;
    int86(0x10, &regs, &regs);
}

/* INT 10h AX=1130h BH=6 returns the address of the 8x16 BIOS font in ES:BP. */
extern unsigned char far *bios_font16(void);
#pragma aux bios_font16 = \
    "push bp" \
    "mov ax,1130h" \
    "mov bh,6" \
    "int 10h" \
    "mov dx,es" \
    "mov ax,bp" \
    "pop bp" \
    value [dx ax] \
    modify [ax bx cx dx es];

static void load_font(void)
{
    font = bios_font16();
}

/* Fills the rectangle x0 <= x < x1, y0 <= y < y1 with a colour (write mode 2 plus the bit mask). */
static void fill(int x0, int y0, int x1, int y1, int color)
{
    int y, b, b0, b1;
    unsigned char m0, m1;
    if (x0 < 0) { x0 = 0; }
    if (y0 < 0) { y0 = 0; }
    if (x1 > SCREEN_W) { x1 = SCREEN_W; }
    if (y1 > SCREEN_H) { y1 = SCREEN_H; }
    if (x1 <= x0 || y1 <= y0) { return; }
    b0 = x0 >> 3;
    b1 = (x1 - 1) >> 3;
    m0 = (unsigned char)(0xFF >> (x0 & 7));
    m1 = (unsigned char)(0xFF << (7 - ((x1 - 1) & 7)));
    gc(5, 2);
    gc(3, 0);
    for (y = y0; y < y1; y++) {
        unsigned char far *row = vram + (unsigned)y * 80U;
        volatile unsigned char latch;
        if (b0 == b1) {
            gc(8, (unsigned char)(m0 & m1));
            latch = row[b0];
            row[b0] = (unsigned char)color;
        } else {
            gc(8, m0);
            latch = row[b0];
            row[b0] = (unsigned char)color;
            gc(8, 0xFF);
            for (b = b0 + 1; b < b1; b++) { row[b] = (unsigned char)color; }
            gc(8, m1);
            latch = row[b1];
            row[b1] = (unsigned char)color;
        }
        (void)latch;
    }
    gc_reset();
}

static void frame(int x0, int y0, int x1, int y1, int color)
{
    fill(x0, y0, x1, y0 + 1, color);
    fill(x0, y1 - 1, x1, y1, color);
    fill(x0, y0, x0 + 1, y1, color);
    fill(x1 - 1, y0, x1, y1, color);
}

/* A raised (up != 0) or sunken 3D box. */
static void bevel(int x0, int y0, int x1, int y1, int up)
{
    fill(x0, y0, x1, y1, C_LGRAY);
    fill(x0, y0, x1 - 1, y0 + 1, up ? C_WHITE : C_DGRAY);
    fill(x0, y0, x0 + 1, y1 - 1, up ? C_WHITE : C_DGRAY);
    fill(x0, y1 - 1, x1, y1, up ? C_DGRAY : C_WHITE);
    fill(x1 - 1, y0, x1, y1, up ? C_DGRAY : C_WHITE);
}

/* One character cell; x is a multiple of 8. */
static void put_char(int x, int y, unsigned char ch, int fg)
{
    int row;
    unsigned char far *glyph = font + (unsigned)ch * 16U;
    unsigned char far *p = vram + (unsigned)y * 80U + (x >> 3);
    volatile unsigned char latch;
    gc(5, 0);
    gc(0, (unsigned char)fg);
    gc(1, 0x0F);
    for (row = 0; row < 16 && y + row < SCREEN_H; row++) {
        gc(8, glyph[row]);
        latch = *p;
        *p = 0xFF;
        p += 80;
    }
    (void)latch;
    gc_reset();
}

static void put_text(int x, int y, const char *text, int fg)
{
    x &= ~7;
    while (*text && x < SCREEN_W) {
        put_char(x, y, (unsigned char)*text++, fg);
        x += CHAR_W;
    }
}

/* Text on a background: draws len character cells at x (a multiple of 8) with the text padded or cut. */
static void put_field(int x, int y, const char *text, int len, int fg, int bg, int right)
{
    char line[64];
    int n = (int)strlen(text), i, pad;
    if (len > 60) { len = 60; }
    if (n > len) { n = len; }
    pad = len - n;
    for (i = 0; i < len; i++) { line[i] = ' '; }
    if (right) { memcpy(line + pad, text, (size_t)n); } else { memcpy(line, text, (size_t)n); }
    line[len] = 0;
    fill(x, y, x + len * CHAR_W, y + CHAR_H, bg);
    put_text(x, y, line, fg);
}

/* ------------------------------------------------------------------ mouse and keyboard */

static void mouse_show(void) { dosmouse_show(&mouse); }
static void mouse_hide(void) { dosmouse_hide(&mouse); }

/* VGA mode 12h is a BIOS mode: the driver reports real pixels (640 x 480). Returns 1 while the left button is down. */
static int mouse_state(int *x, int *y)
{
    if (!mouse.present) { return 0; }
    dosmouse_poll(&mouse);
    *x = (int)mouse.x;
    *y = (int)mouse.y;
    return (int)(mouse.state & DOSMOUSE_LEFT);
}

#define K_UP 0x148
#define K_DOWN 0x150
#define K_LEFT 0x14B
#define K_RIGHT 0x14D
#define K_HOME 0x147
#define K_F2 0x13C
#define K_F5 0x13F
#define K_F9 0x143
#define K_DEL 0x153
#define K_PGUP 0x149
#define K_PGDN 0x151

static int key_ready(void)
{
    return _bios_keybrd(_KEYBRD_READY) != 0;
}

static int key_read(void)
{
    unsigned code = _bios_keybrd(_KEYBRD_READ);
    if ((code & 0xFF) == 0 || (code & 0xFF) == 0xE0) { return 0x100 | (int)(code >> 8); }
    return (int)(code & 0xFF);
}

static int shift_down(void)
{
    return (_bios_keybrd(_KEYBRD_SHIFTSTATUS) & 3) != 0;
}

/* ------------------------------------------------------------------ layout */

static int col_px(int c) { return ss_col_width(c) * CHAR_W; }

static int grid_rows(void)
{
    return (SCREEN_H - GRID_Y - STATUS_H - (show_chart ? CHART_H : 0)) / ROW_H;
}

static int grid_bottom(void) { return GRID_Y + grid_rows() * ROW_H; }

static int visible_cols(void)
{
    int x = ROWHDR_W, c = left_c, n = 0;
    while (c < SS_COLS && x + col_px(c) <= SCREEN_W) { x += col_px(c); c++; n++; }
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

/* ------------------------------------------------------------------ drawing */

static void draw_menu(void)
{
    char title[70];
    fill(0, 0, SCREEN_W, MENU_H, C_BLUE);
    strcpy(title, " SHEET  -  ");
    strcat(title, filename[0] ? filename : "untitled");
    put_text(0, 0, title, C_WHITE);
    put_text(SCREEN_W - 37 * CHAR_W, 0, "F2 Edit  F5 GoTo  F9 Chart  Esc Quit", C_LCYAN);
}

static void draw_toolbar(void)
{
    int i, x = 6;
    fill(0, TOOL_Y, SCREEN_W, TOOL_Y + TOOL_H, C_LGRAY);
    for (i = 0; i < TOOL_COUNT; i++) {
        if (tools[i].label == 0) { x += tools[i].width; continue; }
        bevel(x, TOOL_Y + 4, x + tool_w(i), TOOL_Y + TOOL_H - 4, !(tools[i].command == CMD_CHART && show_chart));
        put_text(x + (tool_w(i) - (int)strlen(tools[i].label) * CHAR_W) / 2, TOOL_Y + 8, tools[i].label, C_BLACK);
        x += tool_w(i) + 4;
    }
}

static void draw_formula_bar(void)
{
    char name[8], text[SS_MAX_INPUT + 8];
    fill(0, FORMULA_Y, SCREEN_W, FORMULA_Y + 16, C_LGRAY);
    ss_cell_name(cur_c, cur_r, name);
    put_field(8, FORMULA_Y, name, 4, C_BLACK, C_WHITE, 0);
    frame(7, FORMULA_Y - 1, 8 + 4 * CHAR_W + 1, FORMULA_Y + 16, C_DGRAY);
    put_text(48, FORMULA_Y, "=", C_BLUE);
    if (prompt_mode) { strcpy(text, edit_buf); strcat(text, "_"); }
    else if (editing) { strcpy(text, edit_buf); strcat(text, "_"); }
    else { ss_source(cur_c, cur_r, text, (int)sizeof(text)); }
    put_field(64, FORMULA_Y, text, 57, C_BLACK, C_WHITE, 0);
    frame(63, FORMULA_Y - 1, 64 + 57 * CHAR_W + 1, FORMULA_Y + 16, C_DGRAY);
    {
        const char *label = prompt_mode == 1 ? "Save as" : prompt_mode == 2 ? "Open" : prompt_mode == 3 ? "Go to" : "";
        if (label[0]) { put_text(SCREEN_W - 8 * CHAR_W, FORMULA_Y, label, C_RED); }
    }
}

static void draw_cell(int c, int r, int x, int y, int selected, int active)
{
    char text[44];
    int right = ss_display(c, r, text, ss_col_width(c));
    int bg = selected ? (active ? C_BLUE : C_LCYAN) : C_WHITE;
    int fg = selected && active ? C_WHITE : C_BLACK;
    if (!selected && ss_error(c, r) != SS_OK) { fg = C_RED; }
    else if (!selected && ss_kind(c, r) == SS_FORMULA) { fg = C_BLUE; }
    put_field(x, y, text, ss_col_width(c), fg, bg, right);
    fill(x + col_px(c) - 1, y, x + col_px(c), y + ROW_H, C_LGRAY);
    fill(x, y + ROW_H - 1, x + col_px(c), y + ROW_H, C_LGRAY);
}

static void draw_grid(void)
{
    int c, r, x, y, c0, r0, c1, r1, rows = grid_rows();
    char num[8], head[2];
    sel_bounds(&c0, &r0, &c1, &r1);
    bevel(0, HEAD_Y, ROWHDR_W, GRID_Y, 1);
    x = ROWHDR_W;
    head[1] = 0;
    for (c = left_c; c < SS_COLS && x + col_px(c) <= SCREEN_W; c++) {
        bevel(x, HEAD_Y, x + col_px(c), GRID_Y, !(c >= c0 && c <= c1));
        head[0] = (char)('A' + c);
        put_text(x + (col_px(c) / 2 / CHAR_W) * CHAR_W, HEAD_Y, head, C_BLACK);
        x += col_px(c);
    }
    if (x < SCREEN_W) { fill(x, HEAD_Y, SCREEN_W, GRID_Y, C_LGRAY); }
    for (r = top_r; r < top_r + rows; r++) {
        y = GRID_Y + (r - top_r) * ROW_H;
        if (r >= SS_ROWS) { fill(0, y, SCREEN_W, y + ROW_H, C_LGRAY); continue; }
        {
            int v = r + 1, n = 0;
            char tmp[6];
            char *o = num;
            do { tmp[n++] = (char)('0' + v % 10); v /= 10; } while (v > 0);
            while (n > 0) { *o++ = tmp[--n]; }
            *o = 0;
        }
        bevel(0, y, ROWHDR_W, y + ROW_H, !(r >= r0 && r <= r1));
        put_field(0, y, num, 5, C_BLACK, !(r >= r0 && r <= r1) ? C_LGRAY : C_LCYAN, 1);
        x = ROWHDR_W;
        for (c = left_c; c < SS_COLS && x + col_px(c) <= SCREEN_W; c++) {
            int selected = c >= c0 && c <= c1 && r >= r0 && r <= r1;
            draw_cell(c, r, x, y, selected, c == cur_c && r == cur_r);
            x += col_px(c);
        }
        if (x < SCREEN_W) { fill(x, y, SCREEN_W, y + ROW_H, C_LGRAY); }
    }
}

static int is_number(int c, int r)
{
    return ss_kind(c, r) == SS_NUMBER || (ss_kind(c, r) == SS_FORMULA && ss_error(c, r) == SS_OK);
}

/* Bar chart of the selection, or of the numbers of the current column when only one cell is selected. */
static void draw_chart(void)
{
    static const int colors[] = { C_LBLUE, C_LGREEN, C_YELLOW, C_LRED, C_LMAGENTA, C_LCYAN, C_BROWN, C_GREEN };
    int c0, r0, c1, r1, r, c, n = 0, count = 0, top_y, bottom_y, left_x, slot, plot_h;
    double top = 0;
    char title[24], label[12], value[20];
    int y0 = grid_bottom() + 1;
    if (!show_chart) { return; }
    fill(0, y0, SCREEN_W, y0 + CHART_H, C_WHITE);
    fill(0, y0 - 1, SCREEN_W, y0, C_DGRAY);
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
    put_text(8, y0, "Chart ", C_BLACK);
    put_text(8 + 6 * CHAR_W, y0, title, C_BLUE);
    for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) {
        if (is_number(c, r)) { count++; if ((double)ss_value(c, r) > top) { top = (double)ss_value(c, r); } }
    } }
    if (count == 0) { put_text(8, y0 + 24, "No numbers in the selection.", C_DGRAY); return; }
    top_y = y0 + 20;
    bottom_y = y0 + CHART_H - 20;
    left_x = 48;
    plot_h = bottom_y - top_y;
    fill(left_x, top_y, left_x + 1, bottom_y + 1, C_BLACK);
    fill(left_x, bottom_y, SCREEN_W - 8, bottom_y + 1, C_BLACK);
    slot = (SCREEN_W - 8 - left_x - 8) / count;
    if (slot > 72) { slot = 72; }
    if (slot < 16) { slot = 16; }
    for (r = r0; r <= r1; r++) {
        for (c = c0; c <= c1; c++) {
            int height, bx;
            double v;
            if (!is_number(c, r) || n >= count) { continue; }
            v = (double)ss_value(c, r);
            height = top > 0 && v > 0 ? (int)(v * plot_h / top) : 0;
            bx = left_x + 8 + n * slot;
            if (bx + slot > SCREEN_W) { break; }
            fill(bx, bottom_y - height, bx + slot - 8, bottom_y, colors[n % 8]);
            frame(bx, bottom_y - height, bx + slot - 8, bottom_y, C_BLACK);
            ss_format_number(ss_value(c, r), SS_FMT_GENERAL, value);
            if (strlen(value) * CHAR_W <= (unsigned)slot) { put_text(bx & ~7, bottom_y - height - 16 < y0 + 16 ? y0 + 16 : bottom_y - height - 16, value, C_BLACK); }
            if (c0 > 0 && ss_kind(c0 - 1, r) == SS_TEXT) { ss_display(c0 - 1, r, label, slot / CHAR_W > 8 ? 8 : slot / CHAR_W); }
            else { ss_cell_name(c, r, label); }
            put_text(bx & ~7, bottom_y + 2, label, C_BLACK);
            n++;
        }
    }
}

static void draw_status(void)
{
    char line[82];
    int y = SCREEN_H - STATUS_H;
    strcpy(line, status[0] ? status : "Type a number, text or =formula.  Drag to select a range.");
    put_field(0, y, line, 80, C_BLACK, C_LGRAY, 0);
}

static void draw_all(void)
{
    mouse_hide();
    draw_menu();
    draw_toolbar();
    draw_formula_bar();
    draw_grid();
    draw_chart();
    draw_status();
    mouse_show();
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

static void new_sheet(void)
{
    ss_clear_all();
    ss_recalc();
    cur_c = cur_r = anchor_c = anchor_r = 0;
    top_r = left_c = 0;
    filename[0] = 0;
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
    case CMD_NEW: new_sheet(); break;
    case CMD_OPEN: start_prompt(2, filename[0] ? filename : "SHEET.TXT"); break;
    case CMD_SAVE: start_prompt(1, filename[0] ? filename : "SHEET.TXT"); break;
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
    short widths[SS_COLS];
    short c, r;
    if (py >= grid_bottom()) { return 0; }
    r = dosmouse_row_at((short)py, GRID_Y, ROW_H, (short)(SS_ROWS - top_r));
    if (r < 0) { return 0; }
    for (c = left_c; c < SS_COLS; c++) { widths[c - left_c] = (short)col_px(c); }
    c = dosmouse_col_at((short)px, ROWHDR_W, widths, (short)(SS_COLS - left_c));
    if (c < 0) { return 0; }
    *row = top_r + r;
    *col = left_c + c;
    return 1;
}

/* The toolbar button under x, or -1 (a separator or the gap past the last button). Buttons start at x = 6 and are
 * `width` wide with 4 pixels between them; separators take their own width. */
static int hit_tool(int px)
{
    short starts[TOOL_COUNT];
    short x = 6, i, index;
    for (i = 0; i < TOOL_COUNT; i++) {
        starts[i] = x;
        x = (short)(x + tool_w(i) + (tools[i].label ? 4 : 0));
    }
    index = dosmouse_span_index((short)px, starts, TOOL_COUNT, x);
    return index >= 0 && tools[index].label ? index : -1;
}

static void click(int px, int py, int shift)
{
    int c, r, i;
    if (py >= TOOL_Y && py < TOOL_Y + TOOL_H) {
        i = hit_tool(px);
        if (i >= 0) {
            int mx, my;
            while (mouse_state(&mx, &my)) { }
            do_command(tools[i].command);
        }
        return;
    }
    if (hit_cell(px, py, &c, &r)) {
        int mx, my;
        commit_edit();
        prompt_mode = 0;
        cur_c = c;
        cur_r = r;
        if (!shift) { anchor_c = c; anchor_r = r; }
        draw_all();
        while (mouse_state(&mx, &my)) {
            if (hit_cell(mx, my, &c, &r) && (c != cur_c || r != cur_r)) {
                cur_c = c;
                cur_r = r;
                draw_all();
            }
        }
        say("");
    }
}

static void handle_key(int key, int shift)
{
    if (prompt_mode) {
        if (key == 13) { finish_prompt(); }
        else if (key == 27) { prompt_mode = 0; }
        else if (key == 8) { if (edit_len > 0) { edit_buf[--edit_len] = 0; } }
        else if (key >= ' ' && key < 127 && edit_len < 38) { edit_buf[edit_len++] = (char)key; edit_buf[edit_len] = 0; }
        return;
    }
    switch (key) {
    case K_UP: move_cursor(0, -1, shift); return;
    case K_DOWN: move_cursor(0, 1, shift); return;
    case K_LEFT: move_cursor(-1, 0, shift); return;
    case K_RIGHT: move_cursor(1, 0, shift); return;
    case K_HOME: move_cursor(-cur_c, -cur_r, 0); return;
    case K_PGUP: move_cursor(0, -grid_rows(), 0); return;
    case K_PGDN: move_cursor(0, grid_rows(), 0); return;
    case K_DEL: do_command(CMD_CLEAR); return;
    case K_F2:
        if (!editing) { ss_source(cur_c, cur_r, edit_buf, (int)sizeof(edit_buf)); edit_len = (int)strlen(edit_buf); editing = 1; }
        return;
    case K_F5: start_prompt(3, ""); return;
    case K_F9: do_command(CMD_CHART); return;
    case 13: if (editing) { commit_edit(); } move_cursor(0, 1, 0); return;
    case 9: move_cursor(1, 0, 0); return;
    case 27:
        if (editing) { editing = 0; edit_len = 0; } else { quit_flag = 1; }
        return;
    case 8:
        if (editing) { if (edit_len > 0) { edit_buf[--edit_len] = 0; } } else { do_command(CMD_CLEAR); }
        return;
    case 19: start_prompt(1, filename[0] ? filename : "SHEET.TXT"); return;     /* Ctrl-S */
    case 15: start_prompt(2, filename[0] ? filename : "SHEET.TXT"); return;     /* Ctrl-O */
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

int main(void)
{
    int was_down = 0;
    vram = (unsigned char far *)MK_FP(0xA000, 0);
    seed_example();
    dosmouse_reset(&mouse);   /* no driver: mouse.present stays 0 and the keyboard does everything */
    set_mode(0x12);
    load_font();
#ifdef SS_SELFTEST
    say(ss_selftest());
#endif
    draw_all();
    while (!quit_flag) {
        if (key_ready()) {
            int shift = shift_down();
            int key = key_read();
            handle_key(key, shift);
            draw_all();
        } else {
            int mx, my, down = mouse_state(&mx, &my);
            if (down && !was_down) {
                click(mx, my, shift_down());
                draw_all();
            }
            was_down = down;
        }
    }
    set_mode(0x03);
    return 0;
}
