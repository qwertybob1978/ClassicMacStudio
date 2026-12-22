/*
 * ss_text.c - the text-mode spreadsheet user interface, shared by the Commodore 64, Commodore 128, Apple II
 * and CP/M examples. Everything it needs from the machine is in ss_term.h; the numbers, formulas and files
 * are the portable engine in sheet.c.
 *
 *   row 0          title bar
 *   row 1          toolbar (the slash commands)
 *   row 2          formula bar: the cell name and what it holds, or what is being typed
 *   row 3          column letters
 *   rows 4..       the grid
 *   last two rows  messages, prompts and the command menu
 *
 * Keys: cursor keys move; typing starts an entry; RETURN stores it; ESC cancels; "/" opens the command menu.
 *
 * SS_SELFTEST (ss_config.h) saves the example sheet to the file SSTEST, clears it, loads it back and compares a
 * checksum of every cell (source text, format, column width), then shows SELFTEST PASS or FAIL on the message line.
 * When SSTEST already exists (an earlier run of the program wrote it) that file is loaded instead of saved.
 */
#include <string.h>
#include <stdio.h>
#include "sheet.h"
#include "ss_term.h"
#include "ss_config.h"
#ifdef __CC65__
#include <errno.h>
#endif

#define MAXW 82
#define PRINTABLE(k) (((k) >= ' ' && (k) < 0x80) || ((k) >= 0xA0 && (k) < 0x100))

static int W, H;                 /* screen size */
static int cur_c, cur_r;         /* the selected cell */
static int left_c, top_r;        /* first visible column and row */
static int lw;                   /* width of the row-number column */
static int vis_cols, vis_rows;
static int chart_c0, chart_r0, chart_c1, chart_r1, have_chart;
static char message[MAXW + 1];
static char filename[24];

static void spaces(char *buf, int n)
{
    int i;
    for (i = 0; i < n; i++) { buf[i] = ' '; }
    buf[n] = 0;
}

/* Pads or cuts text to exactly n characters. */
static void fit(char *out, const char *text, int n)
{
    int len = (int)strlen(text), i;
    for (i = 0; i < n; i++) { out[i] = i < len ? text[i] : ' '; }
    out[n] = 0;
}

static char *put_int(char *out, int value)
{
    char tmp[8];
    int n = 0;
    if (value < 0) { *out++ = '-'; value = -value; }
    do { tmp[n++] = (char)('0' + value % 10); value /= 10; } while (value != 0);
    while (n > 0) { *out++ = tmp[--n]; }
    *out = 0;
    return out;
}

static int to_int(const char *text)
{
    int v = 0;
    while (*text >= '0' && *text <= '9') { v = v * 10 + (*text - '0'); text++; }
    return v;
}

static void say(const char *text)
{
    strncpy(message, text, MAXW);
    message[MAXW] = 0;
}

/* ------------------------------------------------------------------ layout */

static void compute_layout(void)
{
    int x = lw, c;
    vis_cols = 0;
    for (c = left_c; c < SS_COLS; c++) {
        int w = ss_col_width(c);
        if (x + w > W) { break; }
        x += w;
        vis_cols++;
    }
    if (vis_cols == 0) { vis_cols = 1; }
    vis_rows = H - 6;
}

static void fix_scroll(void)
{
    compute_layout();
    if (cur_c < left_c) { left_c = cur_c; }
    if (cur_r < top_r) { top_r = cur_r; }
    if (cur_r >= top_r + vis_rows) { top_r = cur_r - vis_rows + 1; }
    compute_layout();
    while (cur_c >= left_c + vis_cols) {
        left_c++;
        compute_layout();
    }
}

/* ------------------------------------------------------------------ drawing */

static void draw_cell(int c, int r, int x, int y, int inverse)
{
    char text[44], line[44];
    int w = ss_col_width(c), right, len, pad;
    right = ss_display(c, r, text, w);
    len = (int)strlen(text);
    pad = w - len;
    if (right) { spaces(line, pad); strcpy(line + pad, text); }
    else { strcpy(line, text); spaces(line + len, pad); }
    term_at(x, y, line, inverse);
}

static void draw_formula_bar(const char *editing)
{
    char name[8], line[MAXW + 1], body[SS_MAX_INPUT + 2];
    ss_cell_name(cur_c, cur_r, name);
    if (editing != NULL) { strncpy(body, editing, SS_MAX_INPUT + 1); body[SS_MAX_INPUT + 1] = 0; }
    else { ss_source(cur_c, cur_r, body, sizeof(body)); }
    strcpy(line, name);
    strcat(line, ": ");
    strncat(line, body, (size_t)(W - (int)strlen(line) - 1));
    if (editing != NULL && (int)strlen(line) < W - 1) { strcat(line, "_"); }
    {
        char padded[MAXW + 1];
        fit(padded, line, W);
        term_at(0, 2, padded, 0);
    }
}

static void draw_grid(void)
{
    char head[MAXW + 1], num[8];
    int c, r, x, y;
    compute_layout();
    spaces(head, lw);
    term_at(0, 3, head, 1);
    x = lw;
    for (c = left_c; c < left_c + vis_cols; c++) {
        int w = ss_col_width(c);
        char label[44];
        spaces(label, w);
        label[w / 2] = (char)('A' + c);
        term_at(x, 3, label, 1);
        x += w;
    }
    if (x < W) { spaces(head, W - x); term_at(x, 3, head, 1); }
    for (r = top_r; r < top_r + vis_rows; r++) {
        y = 4 + (r - top_r);
        if (r >= SS_ROWS) { spaces(head, W); term_at(0, y, head, 0); continue; }
        put_int(num, r + 1);
        fit(head, num, lw - 1);
        head[lw - 1] = ' ';
        head[lw] = 0;
        term_at(0, y, head, 1);
        x = lw;
        for (c = left_c; c < left_c + vis_cols; c++) {
            draw_cell(c, r, x, y, c == cur_c && r == cur_r);
            x += ss_col_width(c);
        }
        if (x < W) { spaces(head, W - x); term_at(x, y, head, 0); }
    }
}

static void draw_chrome(void)
{
    char line[MAXW + 1], title[MAXW + 1];
    strcpy(title, " SHEET - ");
    strcat(title, term_name());
    strcat(title, " - ");
    strcat(title, filename[0] ? filename : "NEW");
    fit(line, title, W);
    term_at(0, 0, line, 1);
    if (W >= 70) {
        fit(line, " /S)AVE /L)OAD /B)LANK /C)LEAR /F)ORMAT /R)EPL /W)IDTH /G)OTO /V)CHART /Q)UIT", W);
    } else {
        fit(line, " /S SAVE /L LOAD /F FMT /V CHART /?", W);
    }
    term_at(0, 1, line, 0);
}

static void draw_status(void)
{
    char line[MAXW + 1];
    fit(line, message, W);
    term_at(0, H - 2, line, 0);
    if (W >= 70) { fit(line, " ARROWS MOVE  TYPE TO ENTER  = FORMULA  / COMMANDS  ESC CANCEL", W); }
    else { fit(line, " TYPE=ENTER  /=MENU  ESC=CANCEL", W); }
    term_at(0, H - 1, line, 0);
}

static void draw_all(void)
{
    fix_scroll();
    draw_chrome();
    draw_formula_bar(NULL);
    draw_grid();
    draw_status();
}

/* ------------------------------------------------------------------ input */

static void prompt(const char *text)
{
    char line[MAXW + 1];
    fit(line, text, W);
    term_at(0, H - 1, line, 1);
}

/* Reads a line at the bottom of the screen; returns 0 when cancelled. */
static int ask(const char *question, char *buf, int size)
{
    int len = (int)strlen(buf), key;
    for (;;) {
        char line[MAXW + 1];
        strcpy(line, question);
        strcat(line, " ");
        strncat(line, buf, (size_t)(W - (int)strlen(line) - 2));
        strcat(line, "_");
        prompt(line);
        key = term_key();
        if (key == K_ENTER) { return 1; }
        if (key == K_ESC) { return 0; }
        if ((key == K_BS || key == K_LEFT) && len > 0) { buf[--len] = 0; }
        else if (PRINTABLE(key) && len < size - 1) { buf[len++] = (char)key; buf[len] = 0; }
    }
}

static void move_to(int c, int r)
{
    if (c < 0) { c = 0; }
    if (c >= SS_COLS) { c = SS_COLS - 1; }
    if (r < 0) { r = 0; }
    if (r >= SS_ROWS) { r = SS_ROWS - 1; }
    cur_c = c;
    cur_r = r;
}

static void commit(const char *buf)
{
    int rc = ss_set(cur_c, cur_r, buf);
    if (rc == -2) { say("OUT OF MEMORY FOR TEXT AND FORMULAS - CLEAR SOME CELLS"); }
    else { message[0] = 0; }
    ss_recalc();
}

/* Typing in the formula bar. first is the character that started the entry (or 0 to edit the cell). */
static void edit_cell(int first)
{
    char buf[SS_MAX_INPUT + 2];
    int len = 0, key;
    buf[0] = 0;
    if (first == 0) { ss_source(cur_c, cur_r, buf, sizeof(buf)); len = (int)strlen(buf); }
    else { buf[0] = (char)first; buf[1] = 0; len = 1; }
    for (;;) {
        draw_formula_bar(buf);
        key = term_key();
        if (key == K_ESC) { break; }
        if (key == K_ENTER) { commit(buf); move_to(cur_c, cur_r + 1); break; }
        if (key == K_UP) { commit(buf); move_to(cur_c, cur_r - 1); break; }
        if (key == K_DOWN) { commit(buf); move_to(cur_c, cur_r + 1); break; }
        if (key == K_RIGHT) { commit(buf); move_to(cur_c + 1, cur_r); break; }
        if (key == K_BS || key == K_LEFT) { if (len > 0) { buf[--len] = 0; } continue; }
        if (PRINTABLE(key) && len < SS_MAX_INPUT) { buf[len++] = (char)key; buf[len] = 0; }
    }
}

/* ------------------------------------------------------------------ commands */

static int parse_range(const char *text, int *c0, int *r0, int *c1, int *r1)
{
    char first[12];
    const char *colon = strchr(text, ':');
    int t;
    if (colon == NULL) {
        if (!ss_parse_ref(text, c0, r0)) { return 0; }
        *c1 = *c0;
        *r1 = *r0;
        return 1;
    }
    if (colon - text > 8) { return 0; }
    memcpy(first, text, (size_t)(colon - text));
    first[colon - text] = 0;
    if (!ss_parse_ref(first, c0, r0) || !ss_parse_ref(colon + 1, c1, r1)) { return 0; }
    if (*c1 < *c0) { t = *c0; *c0 = *c1; *c1 = t; }
    if (*r1 < *r0) { t = *r0; *r0 = *r1; *r1 = t; }
    return 1;
}

static void cmd_save(void)
{
    char name[24];
    ss_file file;
    strcpy(name, filename[0] ? filename : "SHEET");
    if (!ask("SAVE AS:", name, sizeof(name))) { return; }
    file = ss_fopen(name, 1);
    if (!ss_fvalid(file)) { say("CANNOT OPEN THE FILE FOR WRITING"); return; }
    if (ss_save(file) != 0) { say("WRITE ERROR"); }
    else { strcpy(filename, name); say("SAVED"); }
    if (ss_fclose(file) != 0) { say("WRITE ERROR"); }
}

static void cmd_load(void)
{
    char name[24];
    ss_file file;
    int n;
    strcpy(name, filename[0] ? filename : "SHEET");
    if (!ask("LOAD:", name, sizeof(name))) { return; }
    file = ss_fopen(name, 0);
    if (!ss_fvalid(file)) { say("FILE NOT FOUND"); return; }
    n = ss_load(file);
    ss_fclose(file);
    if (n < 0) { say("NOT A SHEET FILE"); return; }
    strcpy(filename, name);
    cur_c = 0; cur_r = 0; left_c = 0; top_r = 0;
    say("LOADED");
}

static void cmd_format(void)
{
    char buf[6];
    int c0, r0, c1, r1, c, r;
    buf[0] = 0;
    if (!ask("FORMAT 0-9 DECIMALS OR G FOR GENERAL:", buf, sizeof(buf))) { return; }
    {
        int fmt = (buf[0] >= '0' && buf[0] <= '9') ? buf[0] - '0' : SS_FMT_GENERAL;
        c0 = c1 = cur_c; r0 = r1 = cur_r;
        for (r = r0; r <= r1; r++) { for (c = c0; c <= c1; c++) { ss_set_format(c, r, fmt); } }
    }
}

static void cmd_width(void)
{
    char buf[6];
    buf[0] = 0;
    if (!ask("COLUMN WIDTH 3-40:", buf, sizeof(buf))) { return; }
    ss_set_col_width(cur_c, to_int(buf));
}

static void cmd_goto(void)
{
    char buf[10];
    int c, r;
    buf[0] = 0;
    if (!ask("GO TO CELL:", buf, sizeof(buf))) { return; }
    if (ss_parse_ref(buf, &c, &r)) { move_to(c, r); } else { say("NOT A CELL NAME"); }
}

static void cmd_replicate(void)
{
    char buf[20];
    int c0, r0, c1, r1, c, r, count = 0;
    buf[0] = 0;
    if (!ask("COPY TO (A1 OR B2:B9):", buf, sizeof(buf))) { return; }
    if (!parse_range(buf, &c0, &r0, &c1, &r1)) { say("NOT A RANGE"); return; }
    for (r = r0; r <= r1; r++) {
        for (c = c0; c <= c1; c++) {
            if (c != cur_c || r != cur_r) { ss_copy(cur_c, cur_r, c, r); count++; }
        }
    }
    ss_recalc();
    put_int(buf, count);
    strcat(buf, " CELLS COPIED");
    say(buf);
}

/* Horizontal bar chart of a range: the numbers of the range, labelled from the column on its left. */
static void cmd_chart(void)
{
    char buf[20], line[MAXW + 1], label[12], value[16];
    int c0, r0, c1, r1, r, c, rows, labw = 8, valw = 10, barw, n = 0;
    ss_num top = 0, v;
    long scaled;
    if (have_chart) { ss_cell_name(chart_c0, chart_r0, buf); }
    else {
        /* Default range: the numbers below the heading row of the current column (the last column when on the labels). */
        int cc = cur_c == 0 ? 3 : cur_c, last = 1;
        if (cc >= SS_COLS) { cc = SS_COLS - 1; }
        while (last + 1 < SS_ROWS && ss_kind(cc, last + 1) != SS_EMPTY) { last++; }
        chart_c0 = chart_c1 = cc; chart_r0 = 1; chart_r1 = last;
        ss_cell_name(chart_c0, chart_r0, buf);
    }
    strcat(buf, ":");
    ss_cell_name(chart_c1, chart_r1, buf + strlen(buf));
    if (!ask("CHART RANGE:", buf, sizeof(buf))) { return; }
    if (!parse_range(buf, &c0, &r0, &c1, &r1)) { say("NOT A RANGE"); return; }
    chart_c0 = c0; chart_r0 = r0; chart_c1 = c1; chart_r1 = r1; have_chart = 1;
    term_clear();
    fit(line, " BAR CHART", W);
    term_at(0, 0, line, 1);
    rows = H - 4;
    for (r = r0; r <= r1; r++) {
        for (c = c0; c <= c1; c++) { if (ss_kind(c, r) != SS_TEXT && ss_kind(c, r) != SS_EMPTY && ss_value(c, r) > top) { top = ss_value(c, r); } }
    }
    barw = W - labw - valw - 3;
    for (r = r0; r <= r1 && n < rows; r++) {
        for (c = c0; c <= c1 && n < rows; c++) {
            int len, i, y = 2 + n;
            if (ss_kind(c, r) == SS_TEXT || ss_kind(c, r) == SS_EMPTY) { continue; }
            v = ss_value(c, r);
            if (c0 > 0 && ss_kind(c0 - 1, r) == SS_TEXT) { ss_display(c0 - 1, r, label, labw); }
            else { ss_cell_name(c, r, label); }
            fit(line, label, labw);
            term_at(0, y, line, 0);
            scaled = 0;
            if (top > 0 && v > 0) {
#ifdef SS_FIXED
                scaled = (v * (long)barw) / top;
#else
                scaled = (long)(v * barw / top);
#endif
            }
            len = (int)scaled;
            if (len < 0) { len = 0; }
            if (len > barw) { len = barw; }
            for (i = 0; i < len; i++) { line[i] = '#'; }
            line[len] = 0;
            term_at(labw + 1, y, line, 0);
            ss_format_number(v, SS_FMT_GENERAL, value);
            term_at(labw + 2 + len, y, value, 0);
            n++;
        }
    }
    if (n == 0) { term_at(0, 3, " NO NUMBERS IN THAT RANGE", 0); }
    prompt(" PRESS ANY KEY");
    term_key();
    term_clear();
}

static void cmd_clear_all(void)
{
    char buf[4];
    buf[0] = 0;
    if (!ask("CLEAR THE WHOLE SHEET? (Y/N):", buf, sizeof(buf))) { return; }
    if (buf[0] == 'Y' || buf[0] == 'y') {
        ss_clear_all();
        ss_recalc();
        cur_c = 0; cur_r = 0; left_c = 0; top_r = 0;
        filename[0] = 0;
        say("SHEET CLEARED");
    }
}

/* The slash menu. Returns 1 to quit. */
static int slash_menu(void)
{
    int key;
    prompt(W >= 70 ? "/ B)LANK C)LEAR E)DIT F)ORMAT G)OTO R)EPLICATE S)AVE L)OAD V)CHART W)IDTH Q)UIT"
                   : "/ B C E F G R S L V W Q");
    key = term_key();
    if (key >= 'a' && key <= 'z') { key = key - 'a' + 'A'; }
    switch (key) {
    case 'B': ss_clear(cur_c, cur_r); ss_recalc(); break;
    case 'C': cmd_clear_all(); break;
    case 'E': edit_cell(0); break;
    case 'F': cmd_format(); break;
    case 'G': cmd_goto(); break;
    case 'R': cmd_replicate(); break;
    case 'S': cmd_save(); break;
    case 'L': cmd_load(); break;
    case 'V': cmd_chart(); break;
    case 'W': cmd_width(); break;
    case 'Q': return 1;
    default: break;
    }
    return 0;
}

static void seed_example(void)
{
    static const char *rows[] = {
        "A1", "ITEM", "B1", "QTY", "C1", "PRICE", "D1", "TOTAL",
        "A2", "PENS", "B2", "12", "C2", "1.5", "D2", "=B2*C2",
        "A3", "PAPER", "B3", "5", "C3", "4.25", "D3", "=B3*C3",
        "A4", "INK", "B4", "3", "C4", "9.99", "D4", "=B4*C4",
        "A5", "TOTAL", "D5", "=SUM(D2:D4)",
        "A6", "AVERAGE", "D6", "=AVERAGE(D2:D4)",
        "A7", "LARGEST", "D7", "=MAX(D2:D4)",
        "A8", "BIG ORDER?", "D8", "=IF(D5>50,D5,0)"
    };
    int i, c, r;
    for (i = 0; i < (int)(sizeof(rows) / sizeof(rows[0])); i += 2) {
        if (ss_parse_ref(rows[i], &c, &r)) { ss_set(c, r, rows[i + 1]); }
    }
    for (r = 1; r < 8; r++) { ss_set_format(3, r, 2); }
    ss_set_col_width(0, 12);
    ss_recalc();
}

#ifdef SS_SELFTEST
#ifndef SS_TEST_FILE
#define SS_TEST_FILE "SSTEST"
#endif
static unsigned long sheet_hash(void)
{
    char text[SS_MAX_INPUT + 8];
    unsigned long h = 17;
    int c, r, i;
    for (r = 0; r < SS_ROWS; r++) {
        for (c = 0; c < SS_COLS; c++) {
            ss_source(c, r, text, (int)sizeof(text));
            for (i = 0; text[i] != 0; i++) { h = h * 31 + (unsigned char)text[i]; }
            h = h * 31 + (unsigned long)(ss_get_format(c, r) + 3);
        }
    }
    for (c = 0; c < SS_COLS; c++) { h = h * 31 + (unsigned long)ss_col_width(c); }
    return h;
}

static void selftest(void)
{
    ss_file file;
    unsigned long before, after;
    int previous = 0, n;
    ss_set(5, 9, "'Selftest, text");
    ss_set(6, 9, "=D2*2+1");
    ss_set_format(6, 9, 2);
    ss_set_col_width(5, 14);
    ss_recalc();
    before = sheet_hash();
    file = ss_fopen(SS_TEST_FILE, 0);
    if (ss_fvalid(file)) { ss_fclose(file); previous = 1; }
    else {
        file = ss_fopen(SS_TEST_FILE, 1);
        if (!ss_fvalid(file)) {
#ifdef __CC65__
            char msg[40];
            strcpy(msg, "SELFTEST FAIL: CANNOT CREATE, ERR ");
            put_int(msg + strlen(msg), (int)_oserror);
            strcat(msg, "/");
            put_int(msg + strlen(msg), errno);
            say(msg);
#else
            say("SELFTEST FAIL: CANNOT CREATE FILE");
#endif
            return;
        }
        n = ss_save(file);
        if (ss_fclose(file) != 0 || n != 0) { say("SELFTEST FAIL: WRITE ERROR"); return; }
    }
    ss_clear_all();
    ss_recalc();
    if (sheet_hash() == before) { say("SELFTEST FAIL: CLEAR"); return; }
    file = ss_fopen(SS_TEST_FILE, 0);
    if (!ss_fvalid(file)) { say("SELFTEST FAIL: CANNOT REOPEN"); return; }
    n = ss_load(file);
    ss_fclose(file);
    after = sheet_hash();
    if (n < 0 || after != before) { say("SELFTEST FAIL: DATA DIFFERS"); return; }
    say(previous ? "SELFTEST PASS: LOADED OLD FILE" : "SELFTEST PASS: SAVED+LOADED");
}
#endif

void ss_text_main(void)
{
    int key, quit = 0;
    term_init();
    W = term_width();
    H = term_height();
    if (W > MAXW - 1) { W = MAXW - 1; }
    lw = SS_ROWS >= 100 ? 4 : 3;
    ss_init();
    seed_example();
    say("WELCOME - TYPE A NUMBER, TEXT OR =FORMULA; / OPENS THE COMMAND MENU");
#ifdef SS_SELFTEST
    selftest();
#endif
    while (!quit) {
        draw_all();
        key = term_key();
        message[0] = 0;
        if (key == K_UP) { move_to(cur_c, cur_r - 1); }
        else if (key == K_DOWN) { move_to(cur_c, cur_r + 1); }
        else if (key == K_LEFT) { move_to(cur_c - 1, cur_r); }
        else if (key == K_RIGHT) { move_to(cur_c + 1, cur_r); }
        else if (key == K_HOME) { move_to(0, 0); }
        else if (key == K_ENTER) { edit_cell(0); }
        else if (key == '/') { quit = slash_menu(); }
        else if (key == K_BS) { ss_clear(cur_c, cur_r); ss_recalc(); }
        else if (PRINTABLE(key)) { edit_cell(key); }
    }
    term_done();
}
