/*
 * Spreadsheet, graphical: a coloured grid with column and row headers, a tool bar with icons and a formula bar, on the
 * portable engine of the project's sheet.c (apps.cfg kind "grid").
 *
 * Mouse: click selects a cell, dragging selects a range, dragging the right edge of a column header sets its width, a
 * second click edits. Keys: arrows, PgUp, PgDn and Home move; typing or Enter starts an entry, F2 edits, Esc gives up;
 * Del clears; Ctrl+C and Ctrl+V copy and paste; Ctrl+S saves and Ctrl+O opens.
 *
 * The sheet is changed only under the LVGL lock: the shell task draws the grid from it.
 */
#include <stdio.h>
#include <string.h>
#include "FreeRTOS.h"
#include "task.h"
#include "../dwm_internal.h"
#include "../dwm_icon.h"
#include "../dwm_video.h"
#include "sheet.h"

#define ROW_H 12
#define HEAD_W 28
#define BAR_Y 23
#define GRID_Y 37
#define KEY_HOME 0x147
#define KEY_PGUP 0x149
#define KEY_PGDN 0x151
#define KEY_DEL 0x153
#define KEY_F2 0x13C

enum { CMD_NEW = 1, CMD_OPEN, CMD_SAVE, CMD_COPY, CMD_PASTE, CMD_CLEAR, CMD_SUM, CMD_OK, CMD_CANCEL };
enum { MODE_GRID, MODE_ENTRY, MODE_SAVE, MODE_OPEN };

static DwmWindow *window;
static lv_obj_t *grid;
static void *bar_label, *bar_text, *ok_button, *cancel_button;
static int view_width, view_height;
static int column, row, mark_column, mark_row;        /* the cell, and the other corner of the selection */
static int left, top;                                 /* first column and row shown */
static int copy_c0 = -1, copy_r0, copy_c1, copy_r1;
static int mode;
static char entry[SS_MAX_INPUT + 1];
static char file_name[64] = "SHEET.SHT";

static int low(int a, int b) { return a < b ? a : b; }
static int high(int a, int b) { return a > b ? a : b; }
static int column_pixels(int c) { return ss_col_width(c) * 8 + 4; }

static lv_color_t colour(unsigned char index)
{
    lv_color_t value;
    value.full = index;
    return value;
}

/* ---- drawing (in the shell task) ---------------------------------------------------------------------------- */

static void box(lv_draw_ctx_t *ctx, int x, int y, int w, int h, unsigned char fill)
{
    lv_draw_rect_dsc_t style;
    lv_area_t area;
    lv_draw_rect_dsc_init(&style);
    style.bg_color = colour(fill);
    area.x1 = (lv_coord_t)x;
    area.y1 = (lv_coord_t)y;
    area.x2 = (lv_coord_t)(x + w - 1);
    area.y2 = (lv_coord_t)(y + h - 1);
    lv_draw_rect(ctx, &style, &area);
}

/* One line of text, cut off at the box. */
static void text_in(lv_draw_ctx_t *ctx, int x, int y, int w, const char *text, unsigned char ink)
{
    lv_draw_label_dsc_t style;
    lv_area_t area, clip;
    const lv_area_t *outer = ctx->clip_area;
    area.x1 = (lv_coord_t)x;
    area.y1 = (lv_coord_t)y;
    area.x2 = (lv_coord_t)(x + w - 1);
    area.y2 = (lv_coord_t)(y + ROW_H - 1);
    if (!_lv_area_intersect(&clip, outer, &area)) return;
    lv_draw_label_dsc_init(&style);
    style.color = colour(ink);
    style.font = &lv_font_unscii_8;
    style.flag = LV_TEXT_FLAG_EXPAND;
    ctx->clip_area = &clip;
    area.y1 = (lv_coord_t)(y + 2);
    lv_draw_label(ctx, &style, &area, text, NULL);
    ctx->clip_area = outer;
}

static void header(lv_draw_ctx_t *ctx, int x, int y, int w, const char *text, int marked)
{
    box(ctx, x, y, w, ROW_H, dwm_theme[marked ? DWM_C_SELECT : DWM_C_FACE]);
    if (!marked) {
        box(ctx, x, y, w, 1, dwm_theme[DWM_C_LIGHT]);
        box(ctx, x, y, 1, ROW_H, dwm_theme[DWM_C_LIGHT]);
    }
    box(ctx, x, y + ROW_H - 1, w, 1, dwm_theme[DWM_C_SHADOW]);
    box(ctx, x + w - 1, y, 1, ROW_H, dwm_theme[DWM_C_SHADOW]);
    text_in(ctx, x + (w - (int)strlen(text) * 8) / 2, y, w, text,
            dwm_theme[marked ? DWM_C_SELECTTEXT : DWM_C_TEXT]);
}

static void on_grid_draw(lv_event_t *e)
{
    lv_draw_ctx_t *ctx = lv_event_get_draw_ctx(e);
    lv_area_t area;
    unsigned char line = dwm_video_depth() == 1 ? 0 : dwm_rgb(192, 192, 192);
    unsigned char negative = dwm_video_depth() == 1 ? 0 : dwm_rgb(170, 0, 0);
    char cell[SS_MAX_INPUT + 1], name[8];
    int c, r, x, y, w, rows;

    lv_obj_get_coords(grid, &area);
    rows = (lv_area_get_height(&area) - ROW_H + ROW_H - 1) / ROW_H;
    box(ctx, area.x1, area.y1, lv_area_get_width(&area), lv_area_get_height(&area), 255);
    header(ctx, area.x1, area.y1, HEAD_W, "", 0);
    for (c = left, x = area.x1 + HEAD_W; c < SS_COLS && x <= area.x2; ++c) {
        w = column_pixels(c);
        name[0] = (char)('A' + c);
        name[1] = 0;
        header(ctx, x, area.y1, w, name, c >= low(column, mark_column) && c <= high(column, mark_column));
        x += w;
    }
    for (r = top, y = area.y1 + ROW_H; r < SS_ROWS && r < top + rows; ++r, y += ROW_H) {
        if (y > ctx->clip_area->y2 || y + ROW_H <= ctx->clip_area->y1) continue;
        sprintf(name, "%d", r + 1);
        header(ctx, area.x1, y, HEAD_W, name, r >= low(row, mark_row) && r <= high(row, mark_row));
        for (c = left, x = area.x1 + HEAD_W; c < SS_COLS && x <= area.x2; ++c, x += w) {
            int marked = c >= low(column, mark_column) && c <= high(column, mark_column) && r >= low(row, mark_row) &&
                         r <= high(row, mark_row);
            int current = c == column && r == row;
            unsigned char ink = 0;
            w = column_pixels(c);
            if (marked && !current) {
                box(ctx, x, y, w, ROW_H, dwm_theme[DWM_C_SELECT]);
                ink = dwm_theme[DWM_C_SELECTTEXT];
            }
            box(ctx, x, y + ROW_H - 1, w, 1, line);
            box(ctx, x + w - 1, y, 1, ROW_H, line);
            if (ss_kind(c, r) != SS_EMPTY) {
                int right = ss_display(c, r, cell, ss_col_width(c));
                int pixels = (int)strlen(cell) * 8;
                if (ink == 0 && ss_kind(c, r) != SS_TEXT && ss_value(c, r) < 0) ink = negative;
                text_in(ctx, right && pixels < w - 3 ? x + w - 2 - pixels : x + 2, y, w - 3, cell, ink);
            }
            if (current) {                                   /* the frame of the cell */
                box(ctx, x - 1, y - 1, w + 1, 2, 0);
                box(ctx, x - 1, y + ROW_H - 2, w + 1, 2, 0);
                box(ctx, x - 1, y - 1, 2, ROW_H + 1, 0);
                box(ctx, x + w - 2, y - 1, 2, ROW_H + 1, 0);
            }
        }
    }
}

/* ---- the view ----------------------------------------------------------------------------------------------- */

static void show(void)
{
    char name[24], text[SS_MAX_INPUT + 24];
    size_t length;
    dwm_lock();
    if (mode == MODE_GRID) {
        ss_cell_name(column, row, name);
        (void)ss_source(column, row, text, sizeof text);
    } else {
        if (mode == MODE_ENTRY) ss_cell_name(column, row, name);
        else strcpy(name, mode == MODE_SAVE ? "Save" : "Open");
        length = strlen(entry);
        /* The end of a long entry is what is being typed. */
        sprintf(text, "%s_", entry + (length > (size_t)(view_width / 8 - 16) ? length - (view_width / 8 - 16) : 0));
    }
    dwm_set_text(bar_label, name);
    dwm_set_text(bar_text, text);
    if (mode == MODE_GRID) {
        lv_obj_add_flag((lv_obj_t *)ok_button, LV_OBJ_FLAG_HIDDEN);
        lv_obj_add_flag((lv_obj_t *)cancel_button, LV_OBJ_FLAG_HIDDEN);
    } else {
        lv_obj_clear_flag((lv_obj_t *)ok_button, LV_OBJ_FLAG_HIDDEN);
        lv_obj_clear_flag((lv_obj_t *)cancel_button, LV_OBJ_FLAG_HIDDEN);
    }
    lv_obj_invalidate(grid);
    dwm_unlock();
}

static int visible_rows(void) { return high(1, (view_height - GRID_Y) / ROW_H - 1); }

static int column_shown(int c)
{
    int x = HEAD_W, i;
    for (i = left; i <= c; ++i) x += column_pixels(i);
    return x <= view_width;
}

/* Scrolls so that the cell can be seen. */
static void follow(void)
{
    if (column < left) left = column;
    while (left < column && !column_shown(column)) ++left;
    if (row < top) top = row;
    if (row >= top + visible_rows()) top = row - visible_rows() + 1;
}

static void move_to(int c, int r, int extend)
{
    column = high(0, low(SS_COLS - 1, c));
    row = high(0, low(SS_ROWS - 1, r));
    if (!extend) { mark_column = column; mark_row = row; }
    follow();
}

static void lay_out(int width, int height)
{
    view_width = width;
    view_height = height;
    dwm_lock();
    lv_obj_set_size(grid, (lv_coord_t)width, (lv_coord_t)(height - GRID_Y));
    lv_obj_set_width((lv_obj_t *)bar_text, (lv_coord_t)(width - 130));
    lv_obj_set_x((lv_obj_t *)ok_button, (lv_coord_t)(width - 92));
    lv_obj_set_x((lv_obj_t *)cancel_button, (lv_coord_t)(width - 62));
    dwm_unlock();
    follow();
}

/* ---- commands ----------------------------------------------------------------------------------------------- */

static void set_cell(int c, int r, const char *input)
{
    dwm_lock();
    if (ss_set(c, r, input) == -2) dwm_message("The sheet is full.");
    ss_recalc();
    dwm_unlock();
}

static void files(int write)
{
    ss_file file;
    int ok = 0;
    dwm_lock();
    vTaskSuspendAll();                                 /* DOS is not re-entrant */
    file = ss_fopen(file_name, write);
    if (ss_fvalid(file)) {
        if (write) ok = ss_save(file) == 0;
        else ok = ss_load(file) >= 0;
        if (ss_fclose(file) != 0 && write) ok = 0;
    }
    (void)xTaskResumeAll();
    ss_recalc();
    dwm_unlock();
    if (!ok) dwm_message(write ? "The sheet could not be saved." : "That is not a sheet that can be read.");
}

/* =SUM() of the selected cells below each column; of the numbers above for a single empty cell. */
static void sum(void)
{
    char formula[24], from[8], to[8];
    int c, first;
    if (column == mark_column && row == mark_row) {
        for (first = row; first > 0 && (ss_kind(column, first - 1) == SS_NUMBER ||
                                        ss_kind(column, first - 1) == SS_FORMULA); --first) {}
        if (first == row) { dwm_message("Select the cells to add up."); return; }
        ss_cell_name(column, first, from);
        ss_cell_name(column, row - 1, to);
        sprintf(formula, "=SUM(%s:%s)", from, to);
        set_cell(column, row, formula);
        return;
    }
    if (high(row, mark_row) + 1 >= SS_ROWS) return;
    for (c = low(column, mark_column); c <= high(column, mark_column); ++c) {
        int r, numbers = 0;
        for (r = low(row, mark_row); r <= high(row, mark_row); ++r)
            if (ss_kind(c, r) == SS_NUMBER || ss_kind(c, r) == SS_FORMULA) numbers = 1;
        if (!numbers) continue;                        /* a column of names gets no total */
        ss_cell_name(c, low(row, mark_row), from);
        ss_cell_name(c, high(row, mark_row), to);
        sprintf(formula, "=SUM(%s:%s)", from, to);
        set_cell(c, high(row, mark_row) + 1, formula);
    }
}

static void clear_selection(void)
{
    int c, r;
    dwm_lock();
    for (c = low(column, mark_column); c <= high(column, mark_column); ++c)
        for (r = low(row, mark_row); r <= high(row, mark_row); ++r) ss_clear(c, r);
    ss_recalc();
    dwm_unlock();
}

static void paste(void)
{
    int c, r, to_c, to_r, backwards_c, backwards_r, i, j;
    if (copy_c0 < 0) { dwm_message("Copy something first."); return; }
    /* Away from the source, so an overlapping paste reads cells before it writes over them. */
    backwards_c = column > copy_c0;
    backwards_r = row > copy_r0;
    dwm_lock();
    for (i = 0; i <= copy_c1 - copy_c0; ++i)
        for (j = 0; j <= copy_r1 - copy_r0; ++j) {
            c = backwards_c ? copy_c1 - i : copy_c0 + i;
            r = backwards_r ? copy_r1 - j : copy_r0 + j;
            to_c = column + c - copy_c0;
            to_r = row + r - copy_r0;
            if (to_c < SS_COLS && to_r < SS_ROWS) (void)ss_copy(c, r, to_c, to_r);
        }
    ss_recalc();
    dwm_unlock();
}

static void begin(int what, const char *text)
{
    mode = what;
    strncpy(entry, text, SS_MAX_INPUT);
    entry[SS_MAX_INPUT] = 0;
}

static void finish(int accept)
{
    int what = mode;
    mode = MODE_GRID;
    if (!accept) return;
    if (what == MODE_ENTRY) {
        set_cell(column, row, entry);
    } else if (entry[0]) {
        strncpy(file_name, entry, sizeof file_name - 1);
        files(what == MODE_SAVE);
    }
}

static void command(int which)
{
    switch (which) {
    case CMD_NEW:
        dwm_lock();
        ss_clear_all();
        ss_recalc();
        dwm_unlock();
        move_to(0, 0, 0);
        break;
    case CMD_OPEN: begin(MODE_OPEN, file_name); break;
    case CMD_SAVE: begin(MODE_SAVE, file_name); break;
    case CMD_COPY:
        copy_c0 = low(column, mark_column);
        copy_c1 = high(column, mark_column);
        copy_r0 = low(row, mark_row);
        copy_r1 = high(row, mark_row);
        break;
    case CMD_PASTE: paste(); break;
    case CMD_CLEAR: clear_selection(); break;
    case CMD_SUM: sum(); break;
    case CMD_OK: finish(1); break;
    case CMD_CANCEL: finish(0); break;
    default: break;
    }
}

/* ---- input -------------------------------------------------------------------------------------------------- */

/* The column under x (of the grid), with its right edge; -1 on the row headers. */
static int column_at(int x, int *edge)
{
    int c, at = HEAD_W;
    if (x < HEAD_W) return -1;
    for (c = left; c < SS_COLS; ++c) {
        at += column_pixels(c);
        if (x < at + 3) { *edge = at; return c; }
    }
    *edge = at;
    return SS_COLS - 1;
}

static void click(int x, int y)
{
    int c, r, edge, px, py;
    y -= GRID_Y;
    if (y < 0) return;
    c = column_at(x, &edge);
    if (y < ROW_H) {                                   /* the column headers: the right edge sets the width */
        if (c < 0) return;
        if (x >= edge - 4) {
            int start = edge - column_pixels(c);
            while (dwm_pointer(window, &px, &py) == 1) {
                int characters = (px - start - 4) / 8;
                if (characters >= 3 && characters <= 30 && characters != ss_col_width(c)) {
                    dwm_lock();
                    ss_set_col_width(c, characters);
                    lv_obj_invalidate(grid);
                    dwm_unlock();
                }
                dwm_sleep(60);
            }
        } else {
            move_to(c, 0, 0);
            mark_row = SS_ROWS - 1;
        }
        return;
    }
    r = top + (y - ROW_H) / ROW_H;
    if (mode != MODE_GRID) finish(1);
    if (c < 0) { move_to(0, r, 0); mark_column = SS_COLS - 1; return; }
    {
        /* A click on the selected cell edits it, unless it turns into a drag. */
        int again = c == column && r == row && column == mark_column && row == mark_row, dragged = 0;
        move_to(c, r, 0);
        show();
        while (dwm_pointer(window, &px, &py) == 1) {   /* dragged: the selection grows */
            int to_c = column_at(px, &edge), to_r = top + (py - GRID_Y - ROW_H) / ROW_H;
            if (to_c >= 0 && py - GRID_Y >= ROW_H && to_r < SS_ROWS && (to_c != mark_column || to_r != mark_row)) {
                mark_column = to_c;
                mark_row = to_r;
                dragged = 1;
                show();
            }
            dwm_sleep(60);
        }
        if (again && !dragged) {
            char text[SS_MAX_INPUT + 1];
            (void)ss_source(column, row, text, sizeof text);
            begin(MODE_ENTRY, text);
        }
    }
}

static void key(int code)
{
    size_t length = strlen(entry);
    char text[SS_MAX_INPUT + 1];

    if (mode != MODE_GRID) {
        if (code == 13) {
            int entering = mode == MODE_ENTRY;
            finish(1);
            if (entering) move_to(column, row + 1, 0);
        } else if (code == 27) finish(0);
        else if (code == 8) { if (length) entry[length - 1] = 0; }
        else if (code >= 32 && code < 127 && length < SS_MAX_INPUT) { entry[length] = (char)code; entry[length + 1] = 0; }
        else if (mode == MODE_ENTRY && (code == DWM_KEY_UP || code == DWM_KEY_DOWN || code == 9)) {
            finish(1);
            move_to(column + (code == 9), row + (code == DWM_KEY_DOWN) - (code == DWM_KEY_UP), 0);
        }
        return;
    }
    switch (code) {
    case DWM_KEY_UP: move_to(column, row - 1, 0); break;
    case DWM_KEY_DOWN: move_to(column, row + 1, 0); break;
    case DWM_KEY_LEFT: move_to(column - 1, row, 0); break;
    case DWM_KEY_RIGHT: case 9: move_to(column + 1, row, 0); break;
    case KEY_PGUP: move_to(column, row - visible_rows(), 0); break;
    case KEY_PGDN: move_to(column, row + visible_rows(), 0); break;
    case KEY_HOME: move_to(0, 0, 0); break;
    case KEY_DEL: case 8: clear_selection(); break;
    case 3: command(CMD_COPY); break;
    case 22: command(CMD_PASTE); break;
    case 19: command(CMD_SAVE); break;
    case 15: command(CMD_OPEN); break;
    case 13: case KEY_F2:
        (void)ss_source(column, row, text, sizeof text);
        begin(MODE_ENTRY, text);
        break;
    default:
        if (code >= 32 && code < 127) {
            text[0] = (char)code;
            text[1] = 0;
            begin(MODE_ENTRY, text);
        }
        break;
    }
}

static void example(void)
{
    static const char *const cells[] = {
        "A1", "Item", "B1", "Count", "C1", "Price", "D1", "Total",
        "A2", "Disks", "B2", "10", "C2", "0.50", "D2", "=B2*C2",
        "A3", "Paper", "B3", "3", "C3", "4.25", "D3", "=B3*C3",
        "A4", "Ribbon", "B4", "2", "C4", "7.95", "D4", "=B4*C4",
        "A6", "Sum", "D6", "=SUM(D2:D4)", "A7", "Budget", "D7", "30", "A8", "Left", "D8", "=D7-D6", 0 };
    int i, c, r;
    for (i = 0; cells[i] != 0; i += 2)
        if (ss_parse_ref(cells[i], &c, &r)) (void)ss_set(c, r, cells[i + 1]);
    for (r = 1; r < 8; ++r) { ss_set_format(2, r, 2); ss_set_format(3, r, 2); }
    ss_recalc();
}

int main(void)
{
    static const struct { int icon, id; } tools[] = {
        { DWM_ICON_NEW, CMD_NEW }, { DWM_ICON_FOLDER_OPEN, CMD_OPEN }, { DWM_ICON_SAVE, CMD_SAVE },
        { DWM_ICON_COPY, CMD_COPY }, { DWM_ICON_PASTE, CMD_PASTE }, { DWM_ICON_DELETE, CMD_CLEAR },
        { DWM_ICON_SUM, CMD_SUM }
    };
    const DwmScreen *screen = dwm_screen();
    DwmEvent event;
    int i, x, width, height;

    width = screen->width - 72;
    height = screen->height - screen->menu_height - 32;
    window = dwm_open("Spreadsheet", width, height);
    if (window == NULL) return 1;
    mode = MODE_GRID;
    column = row = mark_column = mark_row = left = top = 0;
    copy_c0 = -1;

    dwm_lock();
    ss_init();
    example();
    for (i = 0, x = 2; i < (int)(sizeof tools / sizeof tools[0]); ++i) {
        dwm_icon_button(window, x, 1, 24, 19, tools[i].icon, tools[i].id);
        x += i == 2 || i == 5 ? 30 : 25;
    }
    bar_label = dwm_label(window, 4, BAR_Y + 2, "");
    bar_text = dwm_label(window, 42, BAR_Y + 2, "");
    lv_label_set_long_mode((lv_obj_t *)bar_text, LV_LABEL_LONG_CLIP);
    ok_button = dwm_button(window, 0, BAR_Y, 28, 12, "OK", CMD_OK);
    cancel_button = dwm_button(window, 0, BAR_Y, 60, 12, "Cancel", CMD_CANCEL);
    grid = lv_obj_create((lv_obj_t *)dwm_client(window));
    lv_obj_remove_style_all(grid);
    lv_obj_clear_flag(grid, LV_OBJ_FLAG_SCROLLABLE);
    lv_obj_clear_flag(grid, LV_OBJ_FLAG_CLICKABLE);    /* clicks go to the window, which reports them to us */
    lv_obj_set_pos(grid, 0, GRID_Y);
    lv_obj_add_event_cb(grid, on_grid_draw, LV_EVENT_DRAW_MAIN, NULL);
    dwm_unlock();
    lay_out(width, height);
    show();

    while (dwm_wait(window, &event, -1) != DWM_EV_CLOSE) {
        if (event.type == DWM_EV_COMMAND) command(event.code);
        else if (event.type == DWM_EV_CLICK && event.code == 1) click(event.x, event.y);
        else if (event.type == DWM_EV_KEY) key(event.code);
        else if (event.type == DWM_EV_RESIZE) lay_out(event.x, event.y);
        show();
    }
    return 0;
}
