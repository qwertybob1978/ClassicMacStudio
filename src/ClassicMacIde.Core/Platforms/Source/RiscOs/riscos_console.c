#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "riscos.h"
#include "riscos_wimp.h"
#include "riscos_console.h"

#define CELL_W 16
#define CELL_H 32
#define WIDTH (CONSOLE_COLS * CELL_W)
#define HEIGHT (CONSOLE_ROWS * CELL_H)

static char cells[CONSOLE_ROWS][CONSOLE_COLS];
static unsigned char inverse[CONSOLE_ROWS][CONSOLE_COLS];
static unsigned char dirty[CONSOLE_ROWS];
static int window, at_x, at_y, attribute, escape, params[2], param_count;

static void char_size(int w, int h)
{
    char vdu[10];
    vdu[0] = 23; vdu[1] = 17; vdu[2] = 7; vdu[3] = 6;
    vdu[4] = (char)w; vdu[5] = 0; vdu[6] = (char)h; vdu[7] = 0; vdu[8] = 0; vdu[9] = 0;
    riscos_write(vdu, 10);
}

/* VDU 23,17,7 takes pixels, the cells are in OS units: a pixel is (1 << eig) units. This is also the size of the
 * desktop's system font, so it is what the other tasks find afterwards. */
static void cell_char_size(void)
{
    static const int wanted[] = { 4, 5, -1 };
    int eig[2];
    riscos_vdu_variables(wanted, eig);
    char_size(CELL_W >> eig[0], CELL_H >> eig[1]);
}

static void draw_row(int row, int ox, int oy)
{
    int x = 0, top = oy - row * CELL_H;
    wimp_colour(0);
    wimp_fill(ox, top - CELL_H, ox + WIDTH, top);
    while (x < CONSOLE_COLS) {
        int end = x, inv = inverse[row][x];
        while (end < CONSOLE_COLS && inverse[row][end] == inv) ++end;
        if (inv) {
            wimp_colour(7);
            wimp_fill(ox + x * CELL_W, top - CELL_H, ox + end * CELL_W, top);
        }
        wimp_colour(inv ? 0 : 7);
        wimp_text(ox + x * CELL_W, top, cells[row] + x, end - x);
        x = end;
    }
}

static void draw(int first, int last, int ox, int oy)
{
    int row;
    cell_char_size();
    for (row = first; row <= last; ++row) draw_row(row, ox, oy);
}

static void flush(void)
{
    WimpBlock block;
    int row, ox, oy, more;
    for (row = 0; row < CONSOLE_ROWS; ++row) {
        if (!dirty[row]) continue;
        dirty[row] = 0;
        more = wimp_update(window, 0, -(row + 1) * CELL_H, WIDTH, -row * CELL_H, &block, &ox, &oy);
        while (more) {
            draw(row, row, ox, oy);
            more = wimp_next_rectangle(&block);
        }
    }
}

static void put_cell(char c)
{
    if (at_x < CONSOLE_COLS && at_y < CONSOLE_ROWS) {
        cells[at_y][at_x] = c >= 32 && c != 127 ? c : ' ';
        inverse[at_y][at_x] = (unsigned char)attribute;
        dirty[at_y] = 1;
    }
    ++at_x;
}

void riscos_console_clear(void)
{
    memset(cells, ' ', sizeof cells);
    memset(inverse, 0, sizeof inverse);
    memset(dirty, 1, sizeof dirty);
    at_x = at_y = 0;
}

static void clear_to_end(void)
{
    int x;
    for (x = at_x; at_y < CONSOLE_ROWS && x < CONSOLE_COLS; ++x) { cells[at_y][x] = ' '; inverse[at_y][x] = 0; }
    if (at_y < CONSOLE_ROWS) dirty[at_y] = 1;
}

/* The subset of VT100 the terminal programs use: ESC [ row ; column H, ESC [ 2 J, ESC [ K and ESC [ n m. */
static void console_putc(int c)
{
    if (escape == 1) {
        escape = c == '[' ? 2 : 0;
        params[0] = params[1] = 0;
        param_count = 0;
        return;
    }
    if (escape == 2) {
        if (c >= '0' && c <= '9') { params[param_count] = params[param_count] * 10 + c - '0'; return; }
        if (c == ';') { param_count = 1; return; }
        escape = 0;
        if (c == 'H') { at_y = params[0] ? params[0] - 1 : 0; at_x = params[1] ? params[1] - 1 : 0; }
        else if (c == 'J') riscos_console_clear();
        else if (c == 'K') clear_to_end();
        else if (c == 'm') attribute = params[0] != 0 && params[0] != 1;
        return;
    }
    if (c == 27) escape = 1;
    else if (c == '\r') at_x = 0;
    else if (c == '\n') { at_x = 0; if (at_y < CONSOLE_ROWS - 1) ++at_y; }
    else if (c == 8) { if (at_x) --at_x; }
    else put_cell((char)c);
}

void riscos_console_at(int x, int y, const char *text, int invert)
{
    at_x = x;
    at_y = y;
    attribute = invert;
    while (*text) put_cell(*text++);
    attribute = 0;
}

void riscos_console_open(const char *title)
{
    wimp_start(title);
    window = wimp_create_window(title, WIDTH, HEIGHT);
    riscos_console_clear();
    wimp_open_centred(window, WIDTH, HEIGHT);
    wimp_caret(window);
    riscos_putc_hook = console_putc;
}

void riscos_console_close(void)
{
    wimp_stop();
}

static int translate(int key)
{
    switch (key) {
    case 0x18c: return CONSOLE_LEFT;
    case 0x18d: return CONSOLE_RIGHT;
    case 0x18e: return CONSOLE_DOWN;
    case 0x18f: return CONSOLE_UP;
    case 30: return CONSOLE_HOME;
    case 0x18b: return CONSOLE_END;
    case 0x19f: return CONSOLE_PAGE_UP;
    case 0x19e: return CONSOLE_PAGE_DOWN;
    }
    return key < 256 ? key : -1;
}

int riscos_console_key(void)
{
    WimpBlock block;
    int ox, oy, more, key;
    flush();
    for (;;) {
        switch (wimp_poll(&block)) {
        case WIMP_REDRAW:
            more = wimp_redraw(&block, &ox, &oy);
            while (more) {
                draw(0, CONSOLE_ROWS - 1, ox, oy);
                more = wimp_next_rectangle(&block);
            }
            break;
        case WIMP_OPEN:
            wimp_open(&block);
            break;
        case WIMP_CLOSE:
            wimp_close(window);
            wimp_stop();
            exit(0);
            break;
        case WIMP_CLICK:
            wimp_caret(window);
            break;
        case WIMP_KEY:
            key = translate(block.w[6]);
            if (key >= 0) return key;
            wimp_key_pass(block.w[6]);
            break;
        case WIMP_MESSAGE:
            if (wimp_quit_requested(&block)) { wimp_stop(); exit(0); }
            break;
        }
    }
}

/* The key call of Z88DK terminal programs, with the cursor keys as their WordStar control keys. */
int fgetc_cons(void)
{
    int key = riscos_console_key();
    if (key == CONSOLE_UP) return 5;
    if (key == CONSOLE_DOWN) return 24;
    if (key == CONSOLE_LEFT) return 19;
    if (key == CONSOLE_RIGHT) return 4;
    if (key == CONSOLE_PAGE_UP) return 18;
    if (key == CONSOLE_PAGE_DOWN) return 3;
    return key > 255 ? 0 : key;
}
