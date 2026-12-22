/*
 * Word processor for MS-DOS in 80-column text mode (Open Watcom, 16-bit): runs on every PC display from MDA to VGA.
 * It writes straight to video memory (B000 for a monochrome adapter, B800 otherwise), has a menu bar (F10 or a mouse
 * click on a title), a toolbar line that the mouse can click, a ruler, 21 text rows and a status line. Styles use the
 * text attributes: bold = bright, italic = cyan, underline = the underline attribute on a monochrome adapter and blue
 * on a colour one. The editing, wrapping, find and replace, word count and the file format are wp_core.c.
 *
 * Keys: cursors, Home, End, PgUp, PgDn; Backspace, Delete; F10 menu; Ctrl+S save, Ctrl+O open, Ctrl+N new,
 * Ctrl+B bold, Ctrl+T italic, Ctrl+U underline, Ctrl+F find, Ctrl+G find again, Ctrl+R replace, Ctrl+W word count,
 * Ctrl+A select all, Ctrl+Q quit. Shift is not available through getch, so Ctrl+K starts / stops marking a block.
 * Mouse (INT 33h through dos_mouse.h, optional): click a menu title or item, a toolbar button, or the text to put the
 * caret there. Without a driver the keyboard does everything.
 */
#include <conio.h>
#include <dos.h>
#include <i86.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "wp_config.h"
#include "wp_core.h"
#include "dos_mouse.h"
#ifdef WP_SELFTEST
#include "wp_selftest.h"
#endif

#define COLS 80
#define TEXT_TOP 3
#define TEXT_ROWS 21
#define WIDTH 78

#define A_NORMAL 0x07
#define A_BOLD 0x0F
#define A_ITALIC 0x03
#define A_UNDER 0x01
#define A_REV 0x70
#define A_BAR 0x70
#define A_BUTTON 0x30
#define A_ON 0x1F

enum {
    ACT_NONE, ACT_NEW, ACT_OPEN, ACT_SAVE, ACT_SAVEAS, ACT_QUIT, ACT_ALL, ACT_FIND, ACT_AGAIN, ACT_REPLACE,
    ACT_DELLINE, ACT_BOLD, ACT_ITALIC, ACT_UNDER, ACT_LEFT, ACT_CENTER, ACT_RIGHT, ACT_COUNT, ACT_HELP
};

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static unsigned int top_row;
static char file_name[40];
static char find_text[32];
static char with_text[32];
static char message[40];
static unsigned char quit;
static unsigned char mark;
static DosMouse mouse;
static unsigned char mono;
static unsigned short far *video;

static const char *const menu_titles[] = { "File", "Edit", "Format", "Tools" };
static const char *const file_items[] = { "New  ^N", "Open ^O", "Save ^S", "Save as", "Quit ^Q" };
static const unsigned char file_acts[] = { ACT_NEW, ACT_OPEN, ACT_SAVE, ACT_SAVEAS, ACT_QUIT };
static const char *const edit_items[] = { "Select all ^A", "Find ^F", "Find again ^G", "Replace ^R", "Delete line" };
static const unsigned char edit_acts[] = { ACT_ALL, ACT_FIND, ACT_AGAIN, ACT_REPLACE, ACT_DELLINE };
static const char *const format_items[] = { "Bold ^B", "Italic ^T", "Underline ^U", "Align left", "Center", "Align right" };
static const unsigned char format_acts[] = { ACT_BOLD, ACT_ITALIC, ACT_UNDER, ACT_LEFT, ACT_CENTER, ACT_RIGHT };
static const char *const tools_items[] = { "Word count ^W", "Help" };
static const unsigned char tools_acts[] = { ACT_COUNT, ACT_HELP };
static const char *const *const menu_items[] = { file_items, edit_items, format_items, tools_items };
static const unsigned char *const menu_acts[] = { file_acts, edit_acts, format_acts, tools_acts };
static const unsigned char menu_count[] = { 5, 5, 6, 2 };
static const unsigned char menu_x[] = { 2, 8, 14, 23 };

/* ---- video ---- */

static void put(unsigned char x, unsigned char y, char c, unsigned char attr)
{
    video[(unsigned)y * COLS + x] = (unsigned short)((unsigned)attr << 8 | (unsigned char)c);
}

static void write(unsigned char x, unsigned char y, const char *s, unsigned char attr)
{
    while (*s && x < COLS) put(x++, y, *s++, attr);
}

static void fill(unsigned char x, unsigned char y, unsigned char w, unsigned char attr)
{
    while (w-- && x < COLS) put(x++, y, ' ', attr);
}

static void set_cursor(unsigned char x, unsigned char y)
{
    union REGS r;
    r.h.ah = 2;
    r.h.bh = 0;
    r.h.dh = y;
    r.h.dl = x;
    int86(0x10, &r, &r);
}

static void init_video(void)
{
    union REGS r;
    r.h.ah = 0x0F;
    int86(0x10, &r, &r);
    mono = (unsigned char)(r.h.al == 7);
    if (!mono && r.h.al != 2 && r.h.al != 3) {
        r.x.ax = 3;
        int86(0x10, &r, &r);
    }
    video = (unsigned short far *)MK_FP(mono ? 0xB000 : 0xB800, 0);
    /* The driver draws its pointer in the text cells; read_key() shows it while waiting and hides it again before the
     * program draws, so it never leaves marks. No driver: dosmouse_reset() says so and nothing else changes. */
    dosmouse_reset(&mouse);
}

static unsigned char style_attr(unsigned char style)
{
    if (style & WP_BOLD) return A_BOLD;
    if (style & WP_ITALIC) return A_ITALIC;
    if (style & WP_UNDERLINE) return mono ? 0x01 : A_UNDER;
    return A_NORMAL;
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

static void say(const char *m)
{
    strncpy(message, m, sizeof message - 1);
    message[sizeof message - 1] = 0;
}

/* ---- drawing ---- */

static unsigned char toolbar_x[12];

static void button(unsigned char *x, unsigned char index, const char *label, unsigned char on)
{
    toolbar_x[index] = *x;
    write(*x, 1, "[", on ? A_ON : A_BUTTON);
    write((unsigned char)(*x + 1), 1, label, on ? A_ON : A_BUTTON);
    *x = (unsigned char)(*x + 1 + strlen(label));
    write(*x, 1, "]", on ? A_ON : A_BUTTON);
    *x = (unsigned char)(*x + 2);
}

static void draw_menu_bar(unsigned char hot)
{
    unsigned char i;
    fill(0, 0, COLS, A_BAR);
    for (i = 0; i < 4; ++i) {
        write((unsigned char)(menu_x[i] - 1), 0, " ", hot == i ? 0x07 : A_BAR);
        write(menu_x[i], 0, menu_titles[i], hot == i ? 0x07 : A_BAR);
        write((unsigned char)(menu_x[i] + strlen(menu_titles[i])), 0, " ", hot == i ? 0x07 : A_BAR);
    }
    write(34, 0, "F10 menu   ", A_BAR);
    write(46, 0, file_name[0] ? file_name : "Untitled", A_BAR);
    write((unsigned char)(46 + (file_name[0] ? strlen(file_name) : 8)), 0, doc.dirty ? " *" : "  ", A_BAR);
}

static void draw_toolbar(void)
{
    unsigned char x = 1;
    unsigned char st = wp_current_style(&doc);
    unsigned char i;
    fill(0, 1, COLS, A_NORMAL);
    button(&x, 0, "Open", 0);
    button(&x, 1, "Save", 0);
    x = (unsigned char)(x + 1);
    button(&x, 2, "B", (unsigned char)(st & WP_BOLD));
    button(&x, 3, "I", (unsigned char)(st & WP_ITALIC));
    button(&x, 4, "U", (unsigned char)(st & WP_UNDERLINE));
    x = (unsigned char)(x + 1);
    button(&x, 5, "Left", (unsigned char)(doc.align == WP_LEFT));
    button(&x, 6, "Ctr", (unsigned char)(doc.align == WP_CENTER));
    button(&x, 7, "Right", (unsigned char)(doc.align == WP_RIGHT));
    x = (unsigned char)(x + 1);
    button(&x, 8, "Find", 0);
    button(&x, 9, "Repl", 0);
    button(&x, 10, "Count", 0);
    toolbar_x[11] = x;
    for (i = 0; i < COLS; ++i) put(i, 2, i % 10 == 0 ? '+' : (char)0xC4, A_NORMAL);
}

static void number(char *out, unsigned int n)
{
    sprintf(out, "%u", n);
}

static void draw_status(void)
{
    char line[96];
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    sprintf(line, " Row %u Col %u  Words %u  Free %u  %s%s", row + 1, col + 1, wp_word_count(&doc), doc.cap - doc.len,
            mark ? "MARK  " : "", message);
    (void)number;
    fill(0, 24, COLS, A_BAR);
    write(0, 24, line, A_BAR);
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
    unsigned char x;
    unsigned char attr;
    unsigned int b0 = wp_sel_start(&doc);
    unsigned int b1 = wp_sel_end(&doc);
    for (y = 0; y < TEXT_ROWS; ++y) {
        fill(0, (unsigned char)(TEXT_TOP + y), COLS, A_NORMAL);
        if (s == WP_NONE) continue;
        n = wp_next_line(&doc, s, WIDTH);
        e = content_end(s, n);
        pad = row_pad(s, e);
        x = (unsigned char)(1 + pad);
        for (i = s; i < e; ++i) {
            attr = style_attr(wp_style_at(&doc, i));
            if (i >= b0 && i < b1) attr = A_REV;
            put(x++, (unsigned char)(TEXT_TOP + y), doc.text[i] < 32 ? '?' : doc.text[i], attr);
        }
        s = n;
    }
}

static void place_cursor(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    unsigned int s = wp_row_start(&doc, WIDTH, row);
    unsigned int e = content_end(s, wp_next_line(&doc, s, WIDTH));
    set_cursor((unsigned char)(1 + row_pad(s, e) + col), (unsigned char)(TEXT_TOP + row - top_row));
}

static void redraw(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    if (row < top_row) top_row = row;
    if (row >= top_row + TEXT_ROWS) top_row = row - TEXT_ROWS + 1;
    draw_menu_bar(255);
    draw_toolbar();
    draw_text();
    draw_status();
    place_cursor();
}

/* ---- input ---- */

/* Returns a key (an extended key is 0x100 + scan code) or 0 when the mouse made the decision. */
static unsigned short read_key(unsigned char *mouse_x, unsigned char *mouse_y, unsigned char *clicked)
{
    *clicked = 0;
    dosmouse_show(&mouse);
    for (;;) {
        if (kbhit()) {
            int c = getch();
            dosmouse_hide(&mouse);
            if (c == 0) return (unsigned short)(0x100 | getch());
            return (unsigned short)c;
        }
        if (mouse.present) {
            dosmouse_poll(&mouse);
            if (mouse.pressed & DOSMOUSE_LEFT) {
                /* 80 column text mode: one cell is 8 virtual pixels wide and high */
                *mouse_x = (unsigned char)dosmouse_text_cell(mouse.x, COLS);
                *mouse_y = (unsigned char)dosmouse_text_cell(mouse.y, 80);
                *clicked = 1;
                dosmouse_hide(&mouse);
                return 0;
            }
        }
    }
}

static unsigned char ask(const char *label, char *out, unsigned char max)
{
    unsigned char n = (unsigned char)strlen(out);
    unsigned char mx;
    unsigned char my;
    unsigned char clicked;
    unsigned short k;
    for (;;) {
        fill(0, 24, COLS, A_REV);
        write(0, 24, label, A_REV);
        write((unsigned char)strlen(label), 24, out, A_REV);
        set_cursor((unsigned char)(strlen(label) + n), 24);
        k = read_key(&mx, &my, &clicked);
        if (k == 13) return 1;
        if (k == 27) return 0;
        if (k == 8 && n > 0) out[--n] = 0;
        else if (k >= 32 && k < 127 && n < max) {
            out[n++] = (char)k;
            out[n] = 0;
        }
    }
}

static unsigned char confirm(const char *label)
{
    unsigned char mx;
    unsigned char my;
    unsigned char clicked;
    unsigned short k;
    fill(0, 24, COLS, A_REV);
    write(0, 24, label, A_REV);
    write((unsigned char)(strlen(label) + 1), 24, "(Y/N)", A_REV);
    do {
        k = read_key(&mx, &my, &clicked);
    } while (k == 0);
    return (unsigned char)(k == 'y' || k == 'Y');
}

/* ---- commands ---- */

static void do_save(unsigned char as)
{
    if (as || !file_name[0]) {
        if (!ask("Save as: ", file_name, 30)) return;
    }
    say(wp_save(&doc, file_name) ? "Saved" : "Could not save");
}

static void do_open(void)
{
    char name[40];
    name[0] = 0;
    if (doc.dirty && !confirm("Discard changes?")) return;
    if (!ask("Open: ", name, 30)) return;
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
    if (!again && !ask("Find: ", find_text, 30)) return;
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
    if (!ask("Find: ", find_text, 30)) return;
    if (!ask("Replace with: ", with_text, 30)) return;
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

static void show_help(void)
{
    static const char *const lines[] = {
        "F10 or a click on a title opens the menus; the toolbar line is clickable.",
        "Ctrl+S save  Ctrl+O open  Ctrl+N new  Ctrl+Q quit",
        "Ctrl+B bold  Ctrl+T italic  Ctrl+U underline",
        "Ctrl+F find  Ctrl+G find again  Ctrl+R replace  Ctrl+W word count",
        "Ctrl+K start / stop marking a block, then use the cursors  Ctrl+A select all",
        "Press any key.",
    };
    unsigned char i;
    unsigned char mx;
    unsigned char my;
    unsigned char clicked;
    for (i = 0; i < sizeof lines / sizeof lines[0]; ++i) {
        fill(2, (unsigned char)(5 + i), 76, A_REV);
        write(3, (unsigned char)(5 + i), lines[i], A_REV);
    }
    while (read_key(&mx, &my, &clicked) == 0 && !clicked) {
    }
}

static void act(unsigned char a)
{
    switch (a) {
    case ACT_NEW:
        if (!doc.dirty || confirm("Discard changes?")) {
            wp_clear(&doc);
            file_name[0] = 0;
            top_row = 0;
        }
        break;
    case ACT_OPEN: do_open(); break;
    case ACT_SAVE: do_save(0); break;
    case ACT_SAVEAS: do_save(1); break;
    case ACT_QUIT:
        if (!doc.dirty || confirm("Abandon changes?")) quit = 1;
        break;
    case ACT_ALL: wp_select_all(&doc); break;
    case ACT_FIND: do_find(0); break;
    case ACT_AGAIN: do_find(1); break;
    case ACT_REPLACE: do_replace(); break;
    case ACT_DELLINE: delete_line(); break;
    case ACT_BOLD: wp_toggle_style(&doc, WP_BOLD); break;
    case ACT_ITALIC: wp_toggle_style(&doc, WP_ITALIC); break;
    case ACT_UNDER: wp_toggle_style(&doc, WP_UNDERLINE); break;
    case ACT_LEFT: wp_set_align(&doc, WP_LEFT); break;
    case ACT_CENTER: wp_set_align(&doc, WP_CENTER); break;
    case ACT_RIGHT: wp_set_align(&doc, WP_RIGHT); break;
    case ACT_COUNT: do_count(); break;
    case ACT_HELP: show_help(); break;
    default: break;
    }
}

/* The menu bar: keys or mouse. Returns the chosen action. */
static unsigned char run_menu(unsigned char start)
{
    unsigned char m = start;
    unsigned char item = 0;
    unsigned char i;
    unsigned char width;
    unsigned char mx;
    unsigned char my;
    unsigned char clicked;
    unsigned short k;
    for (;;) {
        draw_menu_bar(m);
        draw_text();
        width = 0;
        for (i = 0; i < menu_count[m]; ++i) {
            if (strlen(menu_items[m][i]) > width) width = (unsigned char)strlen(menu_items[m][i]);
        }
        for (i = 0; i < menu_count[m]; ++i) {
            fill((unsigned char)(menu_x[m] - 1), (unsigned char)(1 + i), (unsigned char)(width + 2), i == item ? 0x07 : A_BAR);
            write(menu_x[m], (unsigned char)(1 + i), menu_items[m][i], i == item ? 0x07 : A_BAR);
        }
        k = read_key(&mx, &my, &clicked);
        if (clicked) {
            if (my >= 1 && my <= menu_count[m] && mx >= menu_x[m] - 1 && mx <= menu_x[m] + width) {
                return menu_acts[m][my - 1];
            }
            if (my == 0) {
                for (i = 0; i < 4; ++i) {
                    if (mx >= menu_x[i] - 1 && mx <= menu_x[i] + strlen(menu_titles[i])) {
                        m = i;
                        item = 0;
                    }
                }
                continue;
            }
            return ACT_NONE;
        }
        if (k == 27 || k == 0x144) return ACT_NONE;
        if (k == 13) return menu_acts[m][item];
        if (k == 0x14B) { m = (unsigned char)(m == 0 ? 3 : m - 1); item = 0; }
        else if (k == 0x14D) { m = (unsigned char)(m == 3 ? 0 : m + 1); item = 0; }
        else if (k == 0x148) item = (unsigned char)(item == 0 ? menu_count[m] - 1 : item - 1);
        else if (k == 0x150) item = (unsigned char)(item + 1 >= menu_count[m] ? 0 : item + 1);
    }
}

static void toolbar_click(unsigned char x)
{
    static const unsigned char acts[11] = {
        ACT_OPEN, ACT_SAVE, ACT_BOLD, ACT_ITALIC, ACT_UNDER, ACT_LEFT, ACT_CENTER, ACT_RIGHT, ACT_FIND, ACT_REPLACE, ACT_COUNT
    };
    short starts[11];
    short i = 0;
    for (; i < 11; ++i) starts[i] = toolbar_x[i];
    i = dosmouse_span_index(x, starts, 11, toolbar_x[11]);
    if (i >= 0) act(acts[i]);
}

/* A click in the text area puts the caret under the pointer (and drops a selection). */
static void text_click(unsigned char x, unsigned char y)
{
    unsigned int row = top_row + (unsigned int)(y - TEXT_TOP);
    unsigned int s = wp_row_start(&doc, WIDTH, row);
    unsigned int col = 0;
    unsigned int pos;
    if (s != WP_NONE) {
        unsigned int pad = row_pad(s, content_end(s, wp_next_line(&doc, s, WIDTH)));
        col = x > 1 + pad ? x - 1 - pad : 0;
    }
    pos = wp_pos_at(&doc, WIDTH, row, col);
    wp_select(&doc, pos, pos);
    doc.cursor = pos;
    doc.goal = WP_NONE;
}

static void edit_key(unsigned short k)
{
    unsigned int i;
    switch (k) {
    case 0x14B: wp_left(&doc, mark); break;
    case 0x14D: wp_right(&doc, mark); break;
    case 0x148: wp_up(&doc, WIDTH, mark); break;
    case 0x150: wp_down(&doc, WIDTH, mark); break;
    case 0x147: wp_home(&doc, WIDTH, mark); break;
    case 0x14F: wp_end(&doc, WIDTH, mark); break;
    case 0x149: for (i = 0; i + 1 < TEXT_ROWS; ++i) wp_up(&doc, WIDTH, mark); break;
    case 0x151: for (i = 0; i + 1 < TEXT_ROWS; ++i) wp_down(&doc, WIDTH, mark); break;
    case 0x153: wp_delete(&doc); break;
    case 8: wp_backspace(&doc); break;
    case 13: wp_insert(&doc, '\n'); break;
    case 9: wp_insert_text(&doc, "    "); break;
    case 0x144: act(run_menu(0)); break;
    case 19: act(ACT_SAVE); break;
    case 15: act(ACT_OPEN); break;
    case 14: act(ACT_NEW); break;
    case 17: act(ACT_QUIT); break;
    case 2: act(ACT_BOLD); break;
    case 20: act(ACT_ITALIC); break;
    case 21: act(ACT_UNDER); break;
    case 6: act(ACT_FIND); break;
    case 7: act(ACT_AGAIN); break;
    case 18: act(ACT_REPLACE); break;
    case 23: act(ACT_COUNT); break;
    case 1: act(ACT_ALL); break;
    case 11:
        mark = (unsigned char)!mark;
        if (mark) doc.anchor = doc.cursor;
        break;
    default:
        if (k >= 32 && k < 127) {
            if (!wp_insert(&doc, (char)k)) say("Document full");
        }
        break;
    }
    if (!mark && wp_has_selection(&doc) && k >= 0x147 && k <= 0x151) doc.anchor = doc.cursor;
}

int main(void)
{
    unsigned short k;
    unsigned char mx = 0;
    unsigned char my = 0;
    unsigned char clicked;
    init_video();
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
#ifdef WP_SELFTEST
    say(wp_selftest(&doc, "WPTEST.WPS"));
#endif
    redraw();
    while (!quit) {
        k = read_key(&mx, &my, &clicked);
        if (clicked) {
            if (my == 0) {
                unsigned char i;
                for (i = 0; i < 4; ++i) {
                    if (mx >= menu_x[i] - 1 && mx <= menu_x[i] + strlen(menu_titles[i])) act(run_menu(i));
                }
            } else if (my == 1) {
                toolbar_click(mx);
            } else if (my >= TEXT_TOP && my < TEXT_TOP + TEXT_ROWS) {
                text_click(mx, my);
            }
        } else {
            edit_key(k);
        }
        redraw();
    }
    set_cursor(0, 24);
    return 0;
}
