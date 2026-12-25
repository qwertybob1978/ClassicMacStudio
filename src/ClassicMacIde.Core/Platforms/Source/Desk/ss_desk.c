/*
 * The spreadsheet as a desktop application: a window with menus, a formula bar, a grid selected with the mouse and a
 * bar chart of the selection. It runs on GEM (Atari ST) and on the RISC OS Wimp through desk.h; the numbers, formulas
 * and files are the engine in sheet.c.
 */
#include <string.h>
#include <stdio.h>
#include <stdlib.h>
#include "desk.h"
#include "sheet.h"

enum { M_NEW = 1, M_OPEN, M_SAVE, M_SAVEAS, M_QUIT, M_EDIT, M_COPY, M_PASTE, M_CLEAR, M_GOTO,
       M_GENERAL, M_WHOLE, M_MONEY, M_WIDER, M_NARROWER, M_CHART };

static const desk_item file_items[] = {
    { "New       ^N", M_NEW }, { "Open...   ^O", M_OPEN }, { "Save      ^S", M_SAVE }, { "Save as...", M_SAVEAS },
    { "-", 0 }, { "Quit      ^Q", M_QUIT }, { 0, 0 }
};
static const desk_item edit_items[] = {
    { "Edit cell Return", M_EDIT }, { "Copy      ^C", M_COPY }, { "Paste     ^V", M_PASTE }, { "Clear     Del", M_CLEAR },
    { "-", 0 }, { "Go to...  ^G", M_GOTO }, { 0, 0 }
};
static const desk_item format_items[] = {
    { "General", M_GENERAL }, { "Whole numbers", M_WHOLE }, { "Two decimals", M_MONEY }, { "-", 0 },
    { "Wider column", M_WIDER }, { "Narrower column", M_NARROWER }, { "-", 0 }, { "Chart    ^D", M_CHART }, { 0, 0 }
};
static const desk_menu menus[] = { { "File", file_items }, { "Edit", edit_items }, { "Format", format_items }, { 0, 0 } };

static int cur_c, cur_r, sel_c, sel_r;               /* the selected block: cursor and the other corner */
static int left_c, top_r, visible_c, visible_r;
static int copy_c = -1, copy_r, copy_w, copy_h;
static int cw, ch, window_w, window_h, gutter;
static int editing, changed, charting;
static char entry[SS_MAX_INPUT + 2];
static char file_name[128];

#define BAR_H (ch + 4)
#define GRID_Y (BAR_H + ch)

static void layout(void)
{
    int x, c;
    desk_size(&window_w, &window_h);
    gutter = 4 * cw;
    x = gutter;
    visible_c = 0;
    for (c = left_c; c < SS_COLS; ++c) {
        int w = ss_col_width(c) * cw;
        if (x + w > window_w) break;
        x += w;
        ++visible_c;
    }
    if (!visible_c) visible_c = 1;
    visible_r = (window_h - GRID_Y) / ch;
    if (visible_r < 1) visible_r = 1;
}

static int low(int a, int b) { return a < b ? a : b; }
static int high(int a, int b) { return a > b ? a : b; }

static void draw_chart(void)
{
    int c, r, n = 0, i, bar_h, label_w = 12 * cw;
    ss_num values[40], most = 0;
    char names[40][8], text[32];
    for (r = low(cur_r, sel_r); r <= high(cur_r, sel_r); ++r)
        for (c = low(cur_c, sel_c); c <= high(cur_c, sel_c) && n < 40; ++c)
            if (ss_kind(c, r) == SS_NUMBER || ss_kind(c, r) == SS_FORMULA) {
                values[n] = ss_value(c, r);
                if (values[n] < 0) values[n] = -values[n];
                if (values[n] > most) most = values[n];
                ss_cell_name(c, r, names[n]);
                ++n;
            }
    desk_fill(0, 0, window_w, window_h, DESK_WHITE);
    desk_text(cw, 2, n ? "Chart of the selection. Click or press a key." : "Select cells with numbers first.", -1, DESK_BLACK, 0);
    if (!n) return;
    bar_h = (window_h - BAR_H) / n;
    if (bar_h > 2 * ch) bar_h = 2 * ch;
    for (i = 0; i < n; ++i) {
        int y = BAR_H + i * bar_h;
        int room = window_w - label_w - 14 * cw, length = 0;
        if (most) {
#ifdef SS_FIXED
            /* no floating point: scaled down until value * room fits 32 bits */
            long value = values[i], all = most;
            while (all > 1000000L) { all /= 10; value /= 10; }
            length = (int)(value * room / all);
#else
            length = (int)(values[i] / most * room);
#endif
        }
        if (bar_h >= ch) desk_text(cw, y + (bar_h - ch) / 2, names[i], -1, DESK_BLACK, 0);
        desk_fill(label_w, y + 1, length, bar_h > 3 ? bar_h - 3 : 1, i & 1 ? DESK_GREY : DESK_BLUE);
        ss_format_number(values[i], SS_FMT_GENERAL, text);
        if (bar_h >= ch) desk_text(label_w + length + cw, y + (bar_h - ch) / 2, text, -1, DESK_BLACK, 0);
    }
}

static void draw(void)
{
    char line[SS_MAX_INPUT + 24], cell[SS_MAX_INPUT + 2], name[16], shown[48];
    int c, r, x, y, i;
    layout();
    if (charting) {
        draw_chart();
        return;
    }
    ss_cell_name(cur_c, cur_r, name);
    if (editing) sprintf(line, "%s: %s_", name, entry);
    else {
        ss_source(cur_c, cur_r, cell, sizeof cell);
        sprintf(line, "%s: %s", name, cell);
    }
    desk_fill(0, 0, window_w, BAR_H - 1, DESK_WHITE);
    desk_text(cw / 2, 2, line, -1, DESK_BLACK, 0);
    desk_fill(0, BAR_H - 1, window_w, 1, DESK_BLACK);
    /* column letters */
    desk_fill(0, BAR_H, window_w, ch, DESK_WHITE);
    x = gutter;
    for (c = left_c; c < left_c + visible_c && c < SS_COLS; ++c) {
        int w = ss_col_width(c) * cw;
        char letter[2];
        letter[0] = (char)('A' + c);
        letter[1] = 0;
        desk_text(x + w / 2 - cw / 2, BAR_H, letter, 1, DESK_BLACK, c >= low(cur_c, sel_c) && c <= high(cur_c, sel_c) ? DESK_BOLD | DESK_UNDERLINE : DESK_BOLD);
        x += w;
    }
    for (i = 0; i < visible_r; ++i) {
        r = top_r + i;
        y = GRID_Y + i * ch;
        desk_fill(0, y, window_w, ch, DESK_WHITE);
        if (r >= SS_ROWS) continue;
        sprintf(name, "%3d", r + 1);
        desk_text(0, y, name, -1, DESK_BLACK, r >= low(cur_r, sel_r) && r <= high(cur_r, sel_r) ? DESK_BOLD | DESK_UNDERLINE : 0);
        x = gutter;
        for (c = left_c; c < left_c + visible_c && c < SS_COLS; ++c) {
            int width = ss_col_width(c), right = ss_display(c, r, shown, width), length = (int)strlen(shown);
            int inside = c >= low(cur_c, sel_c) && c <= high(cur_c, sel_c) && r >= low(cur_r, sel_r) && r <= high(cur_r, sel_r);
            if (inside) desk_fill(x, y, width * cw, ch, c == cur_c && r == cur_r ? DESK_BLACK : DESK_BLUE);
            desk_text(x + (right ? (width - length) * cw : 0), y, shown, length, inside ? DESK_WHITE : DESK_BLACK, 0);
            x += width * cw;
        }
    }
    desk_fill(0, GRID_Y + visible_r * ch, window_w, window_h - GRID_Y - visible_r * ch, DESK_WHITE);
}

static void show_title(void)
{
    char title[160];
    const char *name = file_name, *p;
    for (p = file_name; *p; ++p) if (*p == '\\') name = p + 1;
    sprintf(title, "Spreadsheet - %s%s", name[0] ? name : "Untitled", changed ? " *" : "");
    desk_title(title);
}

static void update(void)
{
    layout();
    if (cur_r < top_r) top_r = cur_r;
    if (cur_r >= top_r + visible_r) top_r = cur_r - visible_r + 1;
    if (cur_c < left_c) left_c = cur_c;
    layout();
    while (cur_c >= left_c + visible_c) {
        ++left_c;
        layout();
    }
    desk_scroll_range(SS_ROWS, visible_r, top_r);
    desk_refresh(0, 0, window_w, window_h);
}

static void move_to(int c, int r, int extend)
{
    cur_c = c < 0 ? 0 : (c >= SS_COLS ? SS_COLS - 1 : c);
    cur_r = r < 0 ? 0 : (r >= SS_ROWS ? SS_ROWS - 1 : r);
    if (!extend) { sel_c = cur_c; sel_r = cur_r; }
}

static void touched(void)
{
    ss_recalc();
    if (!changed) { changed = 1; show_title(); }
}

static void commit(void)
{
    if (!editing) return;
    editing = 0;
    if (ss_set(cur_c, cur_r, entry) == -2) desk_alert("The sheet is full.", "OK");
    touched();
}

static void edit(const char *start)
{
    if (start) strcpy(entry, start);
    else ss_source(cur_c, cur_r, entry, sizeof entry);
    editing = 1;
    sel_c = cur_c;
    sel_r = cur_r;
}

static int may_discard(void)
{
    return !changed || desk_alert("The sheet has changes that are not saved. Discard them?", "Discard|Cancel") == 0;
}

static void save(int ask)
{
    char path[128];
    ss_file file;
    strcpy(path, file_name[0] ? file_name : "sheet.ss");
    if ((ask || !file_name[0]) && !desk_ask_file("Save sheet as", path, sizeof path, 1)) return;
    file = ss_fopen(path, 1);
    if (!ss_fvalid(file) || ss_save(file) | ss_fclose(file)) {
        desk_alert("The sheet could not be saved.", "OK");
        return;
    }
    strcpy(file_name, path);
    changed = 0;
    show_title();
}

static void open_file(const char *path)
{
    ss_file file = ss_fopen(path, 0);
    int loaded = -1;
    if (ss_fvalid(file)) {
        loaded = ss_load(file);
        ss_fclose(file);
    }
    if (loaded < 0) {
        desk_alert("That is not a sheet.", "OK");
        return;
    }
    ss_recalc();
    strncpy(file_name, path, sizeof file_name - 1);
    changed = 0;
    move_to(0, 0, 0);
    left_c = top_r = 0;
    show_title();
}

static void format(int how)
{
    int c, r;
    for (r = low(cur_r, sel_r); r <= high(cur_r, sel_r); ++r)
        for (c = low(cur_c, sel_c); c <= high(cur_c, sel_c); ++c) ss_set_format(c, r, how);
    touched();
}

static int command(int id)
{
    char path[128];
    int c, r;
    switch (id) {
    case M_NEW:
        if (may_discard()) { ss_init(); file_name[0] = 0; changed = 0; move_to(0, 0, 0); left_c = top_r = 0; show_title(); }
        break;
    case M_OPEN:
        strcpy(path, file_name[0] ? file_name : "sheet.ss");
        if (may_discard() && desk_ask_file("Open sheet", path, sizeof path, 0)) open_file(path);
        break;
    case M_SAVE: save(0); break;
    case M_SAVEAS: save(1); break;
    case M_QUIT: return may_discard();
    case M_EDIT: edit(0); break;
    case M_COPY:
        copy_c = low(cur_c, sel_c);
        copy_r = low(cur_r, sel_r);
        copy_w = high(cur_c, sel_c) - copy_c + 1;
        copy_h = high(cur_r, sel_r) - copy_r + 1;
        break;
    case M_PASTE:
        if (copy_c < 0) break;
        for (r = 0; r < copy_h && cur_r + r < SS_ROWS; ++r)
            for (c = 0; c < copy_w && cur_c + c < SS_COLS; ++c) ss_copy(copy_c + c, copy_r + r, cur_c + c, cur_r + r);
        touched();
        break;
    case M_CLEAR:
        for (r = low(cur_r, sel_r); r <= high(cur_r, sel_r); ++r)
            for (c = low(cur_c, sel_c); c <= high(cur_c, sel_c); ++c) ss_clear(c, r);
        touched();
        break;
    case M_GOTO:
        path[0] = 0;
        if (desk_ask_text("Go to cell:", path, 8) && ss_parse_ref(path, &c, &r)) move_to(c, r, 0);
        break;
    case M_GENERAL: format(SS_FMT_GENERAL); break;
    case M_WHOLE: format(0); break;
    case M_MONEY: format(2); break;
    case M_WIDER: if (ss_col_width(cur_c) < 24) ss_set_col_width(cur_c, ss_col_width(cur_c) + 1); touched(); break;
    case M_NARROWER: if (ss_col_width(cur_c) > 4) ss_set_col_width(cur_c, ss_col_width(cur_c) - 1); touched(); break;
    case M_CHART: charting = 1; break;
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
    case 3: return M_COPY;
    case 22: return M_PASTE;
    case 7: return M_GOTO;
    case 4: return M_CHART;
    default: return 0;
    }
}

/* The cell under a point, clamped to the visible grid. */
static void cell_at(int x, int y, int *col, int *row)
{
    int c, at = gutter;
    for (c = left_c; c < left_c + visible_c - 1 && x >= at + ss_col_width(c) * cw; ++c) at += ss_col_width(c) * cw;
    *col = c;
    *row = top_r + (y < GRID_Y ? 0 : (y - GRID_Y) / ch);
}

static void example(void)
{
    static const char *const cells[] = {
        "A1", "Item", "B1", "Price", "C1", "Count", "D1", "Total",
        "A2", "Disks", "B2", "1.50", "C2", "10", "D2", "=B2*C2",
        "A3", "Paper", "B3", "4", "C3", "3", "D3", "=B3*C3",
        "A4", "Ribbon", "B4", "7.25", "C4", "2", "D4", "=B4*C4",
        "A6", "Sum", "D6", "=SUM(D2:D4)", 0 };
    int i, c, r;
    for (i = 0; cells[i]; i += 2)
        if (ss_parse_ref(cells[i], &c, &r)) ss_set(c, r, cells[i + 1]);
    ss_recalc();
}

int main(void)
{
    desk_event e;
    int done = 0, c, r;
    ss_init();
    example();
    desk_draw_handler(draw);
    if (desk_open("Spreadsheet", menus, 0, 0, 1)) return 1;
    cw = desk_char_width();
    ch = desk_char_height();
    show_title();
    update();
    while (!done) {
        desk_wait(&e, -1);
        if (charting && (e.type == DESK_KEY || e.type == DESK_CLICK)) {
            charting = 0;
            update();
            continue;
        }
        switch (e.type) {
        case DESK_QUIT:
            commit();
            done = may_discard();
            break;
        case DESK_MENU:
            commit();
            done = command(e.id);
            break;
        case DESK_DROP:
            if (may_discard()) open_file(e.path);
            break;
        case DESK_SCROLL:
            commit();
            top_r = e.position;
            if (cur_r < top_r) move_to(cur_c, top_r, 0);
            if (cur_r >= top_r + visible_r) move_to(cur_c, top_r + visible_r - 1, 0);
            break;
        case DESK_CLICK:
            if (e.y < BAR_H) { edit(0); break; }
            commit();
            cell_at(e.x, e.y, &c, &r);
            move_to(c, r, e.shift && 0);
            break;
        case DESK_DRAG:
            cell_at(e.x, e.y, &c, &r);
            move_to(c, r, 1);
            break;
        case DESK_KEY:
            if (editing) {
                int n = (int)strlen(entry);
                if (e.key == DESK_K_ENTER || e.key == DESK_K_DOWN) { commit(); move_to(cur_c, cur_r + 1, 0); }
                else if (e.key == DESK_K_UP) { commit(); move_to(cur_c, cur_r - 1, 0); }
                else if (e.key == DESK_K_RIGHT || e.key == DESK_K_TAB) { commit(); move_to(cur_c + 1, cur_r, 0); }
                else if (e.key == DESK_K_LEFT) { commit(); move_to(cur_c - 1, cur_r, 0); }
                else if (e.key == DESK_K_ESC) editing = 0;
                else if ((e.key == DESK_K_BACKSPACE || e.key == DESK_K_DELETE) && n) entry[n - 1] = 0;
                else if (e.key >= 32 && e.key < 127 && n < SS_MAX_INPUT) { entry[n] = (char)e.key; entry[n + 1] = 0; }
            } else if (shortcut(e.key)) done = command(shortcut(e.key));
            else if (e.key == DESK_K_UP) move_to(cur_c, cur_r - 1, e.shift);
            else if (e.key == DESK_K_DOWN) move_to(cur_c, cur_r + 1, e.shift);
            else if (e.key == DESK_K_LEFT) move_to(cur_c - 1, cur_r, e.shift);
            else if (e.key == DESK_K_RIGHT || e.key == DESK_K_TAB) move_to(cur_c + 1, cur_r, e.shift);
            else if (e.key == DESK_K_HOME) move_to(0, 0, 0);
            else if (e.key == DESK_K_ENTER) edit(0);
            else if (e.key == DESK_K_DELETE || e.key == DESK_K_BACKSPACE) command(M_CLEAR);
            else if (e.key >= 32 && e.key < 127) {
                char first[2];
                first[0] = (char)e.key;
                first[1] = 0;
                edit(first);
            }
            break;
        default:
            break;
        }
        if (!done) update();
    }
    desk_close();
    return 0;
}
