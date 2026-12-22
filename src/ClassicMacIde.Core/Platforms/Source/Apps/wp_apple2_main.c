/*
 * Word processor for the enhanced Apple IIe (cc65, apple2enh): an 80-column text screen with a MouseText menu bar
 * and toolbar, dropdown menus (Esc), Open-Apple shortcuts and the portable editing core of wp_core.c.
 *
 *   Esc            menu bar: left / right choose a menu, up / down an item, Return runs it, Esc leaves
 *   Open-Apple +   S save, O open, N new, Q quit, B bold, I italic, U underline, F find, G find again, R replace,
 *                  W word count, 1 2 3 align left / centre / right, arrows extend a selection, A select all
 * The Apple II screen has no bold or italic: styled text is shown in inverse video (a selection is inverse too).
 * The toolbar and the status line name the styles at the cursor.
 */
#include <apple2enh.h>
#include <conio.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "wp_config.h"
#include "wp_core.h"
#ifdef WP_SELFTEST
#include "wp_selftest.h"
#endif

#define TEXT_TOP 3
#define TEXT_ROWS 20
#define WIDTH 78
#define COLS 80

#define OPEN_APPLE (*(volatile unsigned char *)0xC061)

enum {
    A_NONE, A_NEW, A_OPEN, A_SAVE, A_SAVEAS, A_QUIT, A_ALL, A_FIND, A_AGAIN, A_REPLACE, A_DELLINE,
    A_BOLD, A_ITALIC, A_UNDER, A_LEFT, A_CENTER, A_RIGHT, A_COUNT, A_HELP
};

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static unsigned int top_row;
static char file_name[24];
static char find_text[24];
static char with_text[24];
static char message[40];
static unsigned char quit;

static const char *const menu_titles[] = { "File", "Edit", "Format", "Tools" };
static const char *const file_items[] = { "New", "Open...", "Save", "Save as...", "Quit" };
static const unsigned char file_acts[] = { A_NEW, A_OPEN, A_SAVE, A_SAVEAS, A_QUIT };
static const char *const edit_items[] = { "Select all", "Find...", "Find again", "Replace...", "Delete line" };
static const unsigned char edit_acts[] = { A_ALL, A_FIND, A_AGAIN, A_REPLACE, A_DELLINE };
static const char *const format_items[] = { "Bold", "Italic", "Underline", "Align left", "Center", "Align right" };
static const unsigned char format_acts[] = { A_BOLD, A_ITALIC, A_UNDER, A_LEFT, A_CENTER, A_RIGHT };
static const char *const tools_items[] = { "Word count", "Help" };
static const unsigned char tools_acts[] = { A_COUNT, A_HELP };
static const char *const *const menu_items[] = { file_items, edit_items, format_items, tools_items };
static const unsigned char *const menu_acts[] = { file_acts, edit_acts, format_acts, tools_acts };
static const unsigned char menu_count[] = { 5, 5, 6, 2 };
static const unsigned char menu_x[] = { 3, 9, 15, 24 };

static void say(const char *m)
{
    strncpy(message, m, sizeof message - 1);
    message[sizeof message - 1] = 0;
}

/* One MouseText glyph (the enhanced IIe and IIc have them). */
static void mouse_glyph(unsigned char screen_code)
{
    revers(1);
    cputc((char)screen_code);
    revers(0);
}

static void blank_run(unsigned char n)
{
    while (n--) cputc(' ');
}

static void blank(unsigned char x, unsigned char y, unsigned char n)
{
    gotoxy(x, y);
    while (n--) cputc(' ');
}

/* ---- layout ---- */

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
    if (len >= WIDTH) return 0;
    if (doc.align == WP_CENTER) return (WIDTH - len) / 2;
    if (doc.align == WP_RIGHT) return WIDTH - len;
    return 0;
}

/* ---- drawing ---- */

static void button(const char *label, unsigned char on)
{
    revers(on);
    cputc('[');
    cputs(label);
    cputc(']');
    revers(0);
    cputc(' ');
}

static void draw_menu_bar(unsigned char hot)
{
    unsigned char i;
    gotoxy(0, 0);
    revers(1);
    for (i = 0; i < COLS - 1; ++i) cputc(' ');
    gotoxy(1, 0);
    cputc('@');                                   /* open apple (MouseText when shown below) */
    for (i = 0; i < 4; ++i) {
        gotoxy(menu_x[i], 0);
        revers(hot != i);
        cputc(' ');
        cputs(menu_titles[i]);
        cputc(' ');
    }
    revers(1);
    gotoxy(34, 0);
    cputs(file_name[0] ? file_name : "Untitled");
    cputs(doc.dirty ? " *" : "");
    revers(0);
    gotoxy(1, 0);
    mouse_glyph(0x40);
}

static void draw_toolbar(void)
{
    unsigned char st = wp_current_style(&doc);
    gotoxy(0, 1);
    button("Open", 0);
    button("Save", 0);
    cputs("| ");
    button("B", (unsigned char)(st & WP_BOLD));
    button("I", (unsigned char)(st & WP_ITALIC));
    button("U", (unsigned char)(st & WP_UNDERLINE));
    cputs("| ");
    button("Left", (unsigned char)(doc.align == WP_LEFT));
    button("Ctr", (unsigned char)(doc.align == WP_CENTER));
    button("Right", (unsigned char)(doc.align == WP_RIGHT));
    cputs("| ");
    button("Find", 0);
    button("Repl", 0);
    gotoxy(0, 2);
    mt_chline(COLS - 1);
}

static void put_num(unsigned int n)
{
    char t[8];
    sprintf(t, "%u", n);
    cputs(t);
}

static void draw_status(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    gotoxy(0, 23);
    revers(1);
    cputs(" Row ");
    put_num(row + 1);
    cputs(" Col ");
    put_num(col + 1);
    cputs("  Words ");
    put_num(wp_word_count(&doc));
    cputs("  Free ");
    put_num(doc.cap - doc.len);
    cputs("  ");
    cputs(message);
    while (wherex() < COLS - 1) cputc(' ');
    revers(0);
    message[0] = 0;
}

static void draw_text(void)
{
    unsigned char y;
    unsigned int s = wp_row_start(&doc, WIDTH, top_row);
    unsigned int n;
    unsigned int e;
    unsigned int i;
    unsigned int pad;
    unsigned char inv;
    unsigned int b0 = wp_sel_start(&doc);
    unsigned int b1 = wp_sel_end(&doc);
    for (y = 0; y < TEXT_ROWS; ++y) {
        blank(0, (unsigned char)(TEXT_TOP + y), COLS - 1);
        if (s == WP_NONE) continue;
        n = wp_next_line(&doc, s, WIDTH);
        e = content_end(s, n);
        pad = row_pad(s, e);
        gotoxy((unsigned char)pad, (unsigned char)(TEXT_TOP + y));
        for (i = s; i < e; ++i) {
            inv = (unsigned char)((wp_style_at(&doc, i) != 0) ^ (i >= b0 && i < b1));
            revers(inv);
            cputc(doc.text[i] < 32 ? '?' : doc.text[i]);
        }
        revers(0);
        s = n;
    }
}

static void place_cursor(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    unsigned int s = wp_row_start(&doc, WIDTH, row);
    unsigned int e = content_end(s, wp_next_line(&doc, s, WIDTH));
    gotoxy((unsigned char)(row_pad(s, e) + col), (unsigned char)(TEXT_TOP + row - top_row));
}

static void redraw(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    if (row < top_row) top_row = row;
    if (row >= top_row + TEXT_ROWS) top_row = row - TEXT_ROWS + 1;
    cursor(0);
    draw_menu_bar(255);
    draw_toolbar();
    draw_text();
    draw_status();
    place_cursor();
    cursor(1);
}

/* ---- prompts and popups ---- */

static unsigned char ask(const char *label, char *out, unsigned char max)
{
    unsigned char n = (unsigned char)strlen(out);
    char c;
    for (;;) {
        gotoxy(0, 23);
        revers(1);
        cputs(label);
        cputs(out);
        while (wherex() < COLS - 1) cputc(' ');
        gotoxy((unsigned char)(strlen(label) + n), 23);
        revers(0);
        c = (char)cgetc();
        if (c == CH_ENTER) return 1;
        if (c == CH_ESC) return 0;
        if ((c == CH_CURS_LEFT || c == CH_DEL) && n > 0) out[--n] = 0;
        else if (c >= 32 && c < 127 && n < max) {
            out[n++] = c;
            out[n] = 0;
        }
    }
}

static unsigned char confirm(const char *label)
{
    char c;
    gotoxy(0, 23);
    revers(1);
    cputs(label);
    cputs(" (Y/N) ");
    while (wherex() < COLS - 1) cputc(' ');
    revers(0);
    c = (char)cgetc();
    return (unsigned char)(c == 'y' || c == 'Y');
}

static void box(unsigned char x, unsigned char y, unsigned char w, unsigned char h)
{
    unsigned char r;
    for (r = 0; r < h; ++r) {
        gotoxy(x, (unsigned char)(y + r));
        revers(1);
        cputc(' ');
        revers(0);
        {
            unsigned char c;
            for (c = 1; c < w - 1; ++c) cputc(' ');
        }
        revers(1);
        cputc(' ');
        revers(0);
    }
}

static void show_help(void)
{
    static const char *const lines[] = {
        "Esc  menu bar            Open-Apple + key:",
        "S save  O open  N new  Q quit   B bold  I italic  U underline",
        "F find  G find again  R replace  W word count  A select all",
        "1 2 3 align left / centre / right   arrows extend a selection",
        "Arrows move, Delete erases, Return starts a paragraph.",
        "Styled text and a selection are shown in inverse video.",
        "Press any key.",
    };
    unsigned char i;
    box(8, 6, 66, 10);
    for (i = 0; i < sizeof lines / sizeof lines[0]; ++i) {
        gotoxy(10, (unsigned char)(8 + i));
        cputs(lines[i]);
    }
    cgetc();
}

/* ---- commands ---- */

static void do_save(unsigned char as)
{
    if (as || !file_name[0]) {
        if (!ask("Save as: ", file_name, 15)) return;
    }
    say(wp_save(&doc, file_name) ? "Saved" : "Could not save");
}

static void do_open(void)
{
    char name[24];
    name[0] = 0;
    if (doc.dirty && !confirm("Discard changes?")) return;
    if (!ask("Open: ", name, 15)) return;
    if (wp_load(&doc, name)) {
        strcpy(file_name, name);
        top_row = 0;
        say("Opened");
    } else {
        say("File not found");
    }
}

static void do_find(unsigned char again)
{
    unsigned int pos;
    if (!again && !ask("Find: ", find_text, 20)) return;
    if (!find_text[0]) return;
    pos = wp_find(&doc, find_text, wp_has_selection(&doc) ? wp_sel_end(&doc) : doc.cursor, 1);
    if (pos == WP_NONE) pos = wp_find(&doc, find_text, 0, 1);
    if (pos == WP_NONE) {
        say("Not found");
        return;
    }
    wp_select(&doc, pos, pos + (unsigned int)strlen(find_text));
}

static void do_replace(void)
{
    unsigned int n;
    if (!ask("Find: ", find_text, 20)) return;
    if (!ask("Replace with: ", with_text, 20)) return;
    n = wp_replace_all(&doc, find_text, with_text, 1);
    say(n ? "Replaced all" : "Not found");
}

static void do_count(void)
{
    char t[40];
    sprintf(t, "%u words, %u paragraphs", wp_word_count(&doc), wp_paragraph_count(&doc));
    say(t);
}

static void delete_line(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    unsigned int s = wp_row_start(&doc, WIDTH, row);
    unsigned int n = wp_next_line(&doc, s, WIDTH);
    wp_delete_range(&doc, s, n == WP_NONE ? doc.len : n);
}

static void act(unsigned char a)
{
    switch (a) {
    case A_NEW:
        if (!doc.dirty || confirm("Discard changes?")) {
            wp_clear(&doc);
            file_name[0] = 0;
            top_row = 0;
        }
        break;
    case A_OPEN: do_open(); break;
    case A_SAVE: do_save(0); break;
    case A_SAVEAS: do_save(1); break;
    case A_QUIT:
        if (!doc.dirty || confirm("Abandon changes?")) quit = 1;
        break;
    case A_ALL: wp_select_all(&doc); break;
    case A_FIND: do_find(0); break;
    case A_AGAIN: do_find(1); break;
    case A_REPLACE: do_replace(); break;
    case A_DELLINE: delete_line(); break;
    case A_BOLD: wp_toggle_style(&doc, WP_BOLD); break;
    case A_ITALIC: wp_toggle_style(&doc, WP_ITALIC); break;
    case A_UNDER: wp_toggle_style(&doc, WP_UNDERLINE); break;
    case A_LEFT: wp_set_align(&doc, WP_LEFT); break;
    case A_CENTER: wp_set_align(&doc, WP_CENTER); break;
    case A_RIGHT: wp_set_align(&doc, WP_RIGHT); break;
    case A_COUNT: do_count(); break;
    case A_HELP: show_help(); break;
    default: break;
    }
}

/* Esc: the menu bar. Returns the chosen action or A_NONE. */
static unsigned char run_menu(void)
{
    unsigned char m = 0;
    unsigned char item = 0;
    unsigned char i;
    char c;
    for (;;) {
        draw_menu_bar(m);
        for (i = 0; i < menu_count[m]; ++i) {
            gotoxy(menu_x[m], (unsigned char)(1 + i));
            revers(i != item);
            cputc(' ');
            cputs(menu_items[m][i]);
            blank_run(14 - (unsigned char)strlen(menu_items[m][i]));
            revers(0);
        }
        c = (char)cgetc();
        if (c == CH_ESC) {
            draw_menu_bar(255);
            return A_NONE;
        }
        if (c == CH_ENTER) return menu_acts[m][item];
        if (c == CH_CURS_LEFT) {
            m = (unsigned char)(m == 0 ? 3 : m - 1);
            item = 0;
        } else if (c == CH_CURS_RIGHT) {
            m = (unsigned char)(m == 3 ? 0 : m + 1);
            item = 0;
        } else if (c == CH_CURS_UP) {
            item = (unsigned char)(item == 0 ? menu_count[m] - 1 : item - 1);
        } else if (c == CH_CURS_DOWN) {
            item = (unsigned char)(item + 1 >= menu_count[m] ? 0 : item + 1);
        }
        draw_text();
        draw_toolbar();
    }
}

static void open_apple_key(char c)
{
    if (c >= 'a' && c <= 'z') c = (char)(c - 32);
    switch (c) {
    case 'S': act(A_SAVE); break;
    case 'O': act(A_OPEN); break;
    case 'N': act(A_NEW); break;
    case 'Q': act(A_QUIT); break;
    case 'B': act(A_BOLD); break;
    case 'I': act(A_ITALIC); break;
    case 'U': act(A_UNDER); break;
    case 'F': act(A_FIND); break;
    case 'G': act(A_AGAIN); break;
    case 'R': act(A_REPLACE); break;
    case 'W': act(A_COUNT); break;
    case 'A': act(A_ALL); break;
    case '1': act(A_LEFT); break;
    case '2': act(A_CENTER); break;
    case '3': act(A_RIGHT); break;
    case CH_CURS_LEFT: wp_left(&doc, 1); break;
    case CH_CURS_RIGHT: wp_right(&doc, 1); break;
    case CH_CURS_UP: wp_up(&doc, WIDTH, 1); break;
    case CH_CURS_DOWN: wp_down(&doc, WIDTH, 1); break;
    default: break;
    }
}

int main(void)
{
    char c;
    videomode(VIDEOMODE_80COL);
    clrscr();
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
#ifdef WP_SELFTEST
    say(wp_selftest(&doc, "WPTEST"));
#endif
    redraw();
    while (!quit) {
        c = (char)cgetc();
        if (OPEN_APPLE & 0x80) {
            open_apple_key(c);
        } else if (c == CH_ESC) {
            act(run_menu());
        } else if (c == CH_CURS_LEFT) wp_left(&doc, 0);
        else if (c == CH_CURS_RIGHT) wp_right(&doc, 0);
        else if (c == CH_CURS_UP) wp_up(&doc, WIDTH, 0);
        else if (c == CH_CURS_DOWN) wp_down(&doc, WIDTH, 0);
        else if (c == CH_DEL) wp_backspace(&doc);
        else if (c == CH_ENTER) wp_insert(&doc, '\n');
        else if (c == 9) wp_insert_text(&doc, "    ");
        else if (c >= 32 && c < 127) {
            if (!wp_insert(&doc, c)) say("Document full");
        }
        redraw();
    }
    clrscr();
    videomode(VIDEOMODE_40COL);
    cputs("Bye.\r\n");
    return 0;
}
