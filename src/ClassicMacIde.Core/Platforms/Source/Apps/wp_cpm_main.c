/*
 * Word processor for CP/M 2.2 and 3 (Z88DK, sccz80). A WordStar-style editor on an ANSI/VT100 terminal:
 * menu bar line, toolbar line, ruler, 20 text rows and a status line. The editing, word wrap, find and replace,
 * styles, word count and the file format come from wp_core.c; this file only draws and reads keys.
 *
 * Commands (control key, then the letter for the two-key commands):
 *   ^S ^D ^E ^X move   ^A ^F word   ^G delete   ^Y line delete   ^R ^C page   Backspace
 *   ^QS ^QD line start/end   ^QR ^QC top/bottom of the document   ^QF find   ^QA replace   ^L find again
 *   ^KS save   ^KD save and exit   ^KX exit   ^KR read a file   ^KB ^KK mark a block   ^KC copy   ^KY delete
 *   ^PB bold   ^PY italic   ^PS underline   ^OL ^OC ^OR align   ^J help
 * On MSX (Z88DK, -subtype=msxdos) the same program draws the 40-column text screen itself; styles other than
 * reverse are not visible there.
 * On the Osborne 1 (define WP_TERM_OSBORNE in wp_config.h) it uses the 52 x 24 screen; every style shows as underline.
 * Compile with -DWP_HOST to run the same code on a PC with plain stdin and stdout (the unit test does).
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "wp_config.h"
#include "wp_core.h"
#ifdef WP_SELFTEST
#include "wp_selftest.h"
#endif

#ifdef __MSX__
#include "retro_msx_text.h"
#include "retro_msx_keys.h"
#define COLS 40
#define TEXT_TOP 3
#define TEXT_ROWS 20
#define WIDTH 39
#elif defined(WP_TERM_OSBORNE)
#include <cpm.h>
#define COLS 52
#define TEXT_TOP 3
#define TEXT_ROWS 20
#define WIDTH 50
#else
#define COLS 80
#define TEXT_TOP 3
#define TEXT_ROWS 20
#define WIDTH 78
#endif

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
static unsigned int top_row;
static char file_name[40];
static char find_text[32];
static char with_text[32];
static char message[40];
static unsigned char block_on;
static unsigned int block_begin;
static unsigned int block_end;
static unsigned char attr_now;
static char clip[320];

/* ---- terminal ---- */

#ifdef WP_TERM_VT52
#include <mint/osbind.h>
static void put(char c)
{
    Cconout((unsigned char)c);
}
#elif defined(__MSX__)
static unsigned char at_x, at_y;

static void put(char c)
{
    char one[2];
    one[0] = c;
    one[1] = 0;
    if (at_x < COLS) msx_text_put(at_x++, at_y, one, (unsigned char)(attr_now != 255 && (attr_now & 8)));
}
#elif defined(WP_TERM_OSBORNE)
/* The screen is 128 columns wide with a 52-column window: text past the window is left out. */
static unsigned char at_x;

static void raw_put(char c)
{
    bdos(CPM_DCIO, (unsigned char)c);
}

static void put(char c)
{
    if (at_x < COLS) {
        ++at_x;
        raw_put(c);
    }
}
#else
static void put(char c)
{
    putchar(c);
}
#endif

static void puts_(const char *s)
{
    while (*s) put(*s++);
}

static void num(unsigned int n)
{
    char t[6];
    unsigned char i = 0;
    if (n == 0) {
        put('0');
        return;
    }
    while (n > 0) {
        t[i++] = (char)('0' + n % 10);
        n /= 10;
    }
    while (i > 0) put(t[--i]);
}

/*
 * Two terminals: ANSI/VT100 (default) and the ADM-31 console of the Commodore 128 in CP/M 3 mode
 * (define WP_TERM_ADM31 in wp_config.h; the C128 profiles do). Everything above this block is terminal independent.
 */
#ifdef WP_TERM_VT52

/* The VT52 console of TOS on the Atari ST: reverse video only. */
static void goto_xy(unsigned int x, unsigned int y)
{
    put(27);
    put('Y');
    put((char)(y + 32));
    put((char)(x + 32));
}

static void clear_eol(void)
{
    put(27);
    put('K');
}

static void clear_screen(void)
{
    put(27);
    put('E');
}

/* Attribute bits: 1 bold, 2 italic, 4 underline, 8 reverse. */
static void set_attr(unsigned char a)
{
    if (a == attr_now) return;
    put(27);
    put((a & 8) ? 'p' : 'q');
    attr_now = a;
}

static void reset_attr(void)
{
    attr_now = 255;
    set_attr(0);
}

#elif defined(__MSX__)

static void goto_xy(unsigned int x, unsigned int y)
{
    at_x = (unsigned char)x;
    at_y = (unsigned char)y;
}

static void set_attr(unsigned char a)
{
    attr_now = a;
}

static void clear_eol(void)
{
    unsigned char keep = attr_now;
    attr_now = 0;
    while (at_x < COLS) put(' ');
    attr_now = keep;
}

static void clear_screen(void)
{
    msx_text_clear();
}

static void reset_attr(void)
{
    attr_now = 0;
}

#elif defined(WP_TERM_OSBORNE)

static void goto_xy(unsigned int x, unsigned int y)
{
    raw_put(27);
    raw_put('=');
    raw_put((char)(y + 32));
    raw_put((char)(x + 32));
    at_x = (unsigned char)x;
}

static void clear_eol(void)
{
    raw_put(27);
    raw_put('T');
}

static void clear_screen(void)
{
    raw_put(26);
    at_x = 0;
}

/* The console has underline and half intensity, no reverse video: every style is shown underlined. */
static void set_attr(unsigned char a)
{
    if (a == attr_now) return;
    raw_put(27);
    raw_put(a ? 'l' : 'm');
    attr_now = a;
}

static void reset_attr(void)
{
    attr_now = 255;
    set_attr(0);
}

#elif defined(WP_TERM_ADM31)

static void goto_xy(unsigned int x, unsigned int y)
{
    put(27);
    put('=');
    put((char)(y + 32));
    put((char)(x + 32));
}

static void clear_eol(void)
{
    put(27);
    put('T');
}

static void clear_screen(void)
{
    put(26);
}

/* Attribute bits: 1 bold, 2 italic, 4 underline, 8 reverse. The ADM-31 has reverse and underline only. */
static void set_attr(unsigned char a)
{
    if (a == attr_now) return;
    put(27);
    put('G');
    put((a & 9) ? '4' : ((a & 6) ? '8' : '0'));
    attr_now = a;
}

static void reset_attr(void)
{
    attr_now = 255;
    set_attr(0);
}

#else

static void esc(const char *s)
{
    put(27);
    put('[');
    puts_(s);
}

static void goto_xy(unsigned int x, unsigned int y)
{
    put(27);
    put('[');
    num(y + 1);
    put(';');
    num(x + 1);
    put('H');
}

static void clear_eol(void)
{
    esc("K");
}

static void clear_screen(void)
{
    esc("2J");
    esc("H");
}

/* Attribute bits: 1 bold, 2 italic, 4 underline, 8 reverse. */
static void set_attr(unsigned char a)
{
    if (a == attr_now) return;
    esc("0m");
    if (a & 1) esc("1m");
    if (a & 2) esc("3m");
    if (a & 4) esc("4m");
    if (a & 8) esc("7m");
    attr_now = a;
}

static void reset_attr(void)
{
    attr_now = 255;
    set_attr(0);
}

#endif

#ifdef WP_HOST
static int read_key(void)
{
    int c = getchar();
    if (c == EOF) {
        exit(0);
    }
    return c;
}
#elif defined(WP_TERM_VT52)
/* Keys through the BIOS (no Ctrl-C or Ctrl-S handling); the cursor keys become the WordStar control keys. */
static int read_key(void)
{
    long key = Bconin(2);
    switch ((int)((key >> 16) & 0xFF)) {
    case 0x48: return 5;
    case 0x50: return 24;
    case 0x4B: return 19;
    case 0x4D: return 4;
    default: return (int)(key & 0xFF);
    }
}
#elif defined(__MSX__)
static int read_key(void)
{
    unsigned int key;
    do {
        msx_wait_frame();
        key = msx_read_event();
    } while (!key);
    switch (key) {
    case MSX_KEY_UP: return 5;       /* the WordStar control codes of the cursor keys */
    case MSX_KEY_DOWN: return 24;
    case MSX_KEY_LEFT: return 19;
    case MSX_KEY_RIGHT: return 4;
    case MSX_KEY_HOME: return 17;
    case MSX_KEY_STOP: return 27;
    default: return (int)key;
    }
}
#elif defined(WP_TERM_OSBORNE)
/* Direct console input, so that ^S and ^C reach the editor. */
static int read_key(void)
{
    int c;
    do {
        c = bdos(CPM_DCIO, 0xFF) & 0xFF;
    } while (c == 0);
    return c;
}
#else
static int read_key(void)
{
    int c;
    do {
        c = fgetc_cons();
    } while (c < 0);
    return c;
}
#endif

/* ---- layout helpers ---- */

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

static void clear_row(unsigned int y)
{
    goto_xy(0, y);
    set_attr(0);
    clear_eol();
}

static void say(const char *m)
{
    strncpy(message, m, sizeof message - 1);
    message[sizeof message - 1] = 0;
}

/* ---- drawing ---- */

static void draw_button(const char *label, unsigned char on)
{
    set_attr(on ? 8 : 0);
    put('[');
    puts_(label);
    put(']');
    set_attr(0);
}

static void draw_chrome(void)
{
    unsigned char st = wp_current_style(&doc);
    unsigned int i;
    goto_xy(0, 0);
    set_attr(8);
#ifdef WP_TERM_OSBORNE
    puts_(" ^K File ^Q Find ^P Style ^O Align ^J Help ");
#else
    puts_(" WordStar-style  ^K File  ^Q Search  ^P Style  ^O Format  ^J Help ");
#endif
    puts_(file_name[0] ? file_name : "(untitled)");
    puts_(doc.dirty ? " *" : "  ");
    clear_eol();
    set_attr(0);
    goto_xy(0, 1);
#ifdef WP_TERM_OSBORNE
    draw_button("^KS Save", 0);
    draw_button("^KR Open", 0);
    draw_button("^PB B", (unsigned char)(st & WP_BOLD));
    draw_button("^PY I", (unsigned char)(st & WP_ITALIC));
    draw_button("^PS U", (unsigned char)(st & WP_UNDERLINE));
    draw_button("^QF Find", 0);
#else
    draw_button("^KS Save", 0);
    draw_button("^KR Open", 0);
    draw_button("^PB Bold", (unsigned char)(st & WP_BOLD));
    draw_button("^PY Ital", (unsigned char)(st & WP_ITALIC));
    draw_button("^PS Undl", (unsigned char)(st & WP_UNDERLINE));
    draw_button("^OL", (unsigned char)(doc.align == WP_LEFT));
    draw_button("^OC", (unsigned char)(doc.align == WP_CENTER));
    draw_button("^OR", (unsigned char)(doc.align == WP_RIGHT));
    draw_button("^QF Find", 0);
#endif
    clear_eol();
    goto_xy(0, 2);
    for (i = 0; i < COLS - 1; ++i) put(i % 10 == 0 ? '+' : '-');
    clear_eol();
}

static void draw_status(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    goto_xy(0, 23);
    set_attr(8);
    puts_(" Row ");
    num(row + 1);
    puts_(" Col ");
    num(col + 1);
    puts_("  Words ");
    num(wp_word_count(&doc));
    puts_("  Chars ");
    num(doc.len);
    put('/');
    num(doc.cap);
    puts_("  ");
    puts_(message);
    clear_eol();
    set_attr(0);
    message[0] = 0;
}

static void draw_text(void)
{
    unsigned int y;
    unsigned int s = wp_row_start(&doc, WIDTH, top_row);
    unsigned int n;
    unsigned int e;
    unsigned int i;
    unsigned int pad;
    unsigned char a;
    unsigned char in_block;
    unsigned int b0 = wp_sel_start(&doc);
    unsigned int b1 = wp_sel_end(&doc);
    for (y = 0; y < TEXT_ROWS; ++y) {
        goto_xy(0, TEXT_TOP + y);
        set_attr(0);
        if (s == WP_NONE) {
            clear_eol();
            continue;
        }
        n = wp_next_line(&doc, s, WIDTH);
        e = content_end(s, n);
        pad = row_pad(s, e);
        for (i = 0; i < pad; ++i) put(' ');
        for (i = s; i < e; ++i) {
            a = (unsigned char)(wp_style_at(&doc, i) & 7);
            in_block = (unsigned char)(i >= b0 && i < b1);
            if (in_block) a = (unsigned char)(a | 8);
            set_attr(a);
            put(doc.text[i] < 32 ? '?' : doc.text[i]);
        }
        set_attr(0);
        clear_eol();
        s = n;
    }
}

static void place_cursor(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    unsigned int s = wp_row_start(&doc, WIDTH, row);
    unsigned int e = content_end(s, wp_next_line(&doc, s, WIDTH));
    goto_xy(row_pad(s, e) + col, TEXT_TOP + row - top_row);
#ifdef __MSX__
    {
        /* The text mode has no hardware cursor: show it as an inverted character. */
        unsigned int address = (unsigned int)at_y * COLS + at_x;
        unsigned char c;
        msx_vram_read_address(address);
        c = msx_vdp_data;
        msx_vram_write_address(address);
        msx_vdp_data = (unsigned char)(c ^ 0x80);
    }
#endif
}

static void scroll_to_cursor(void)
{
    unsigned int col;
    unsigned int row = wp_row_of(&doc, WIDTH, doc.cursor, &col);
    if (row < top_row) top_row = row;
    if (row >= top_row + TEXT_ROWS) top_row = row - TEXT_ROWS + 1;
}

static void redraw(void)
{
    scroll_to_cursor();
    draw_chrome();
    draw_text();
    draw_status();
    place_cursor();
}

/* ---- prompts ---- */

static unsigned char ask(const char *label, char *out, unsigned char max)
{
    unsigned char n = (unsigned char)strlen(out);
    int c;
    for (;;) {
        goto_xy(0, 23);
        set_attr(8);
        puts_(label);
        puts_(out);
        clear_eol();
        set_attr(0);
        c = read_key();
        if (c == 13 || c == 10) return 1;
        if (c == 27 || c == 3) return 0;
        if ((c == 8 || c == 127) && n > 0) out[--n] = 0;
        else if (c >= 32 && c < 127 && n < max) {
            out[n++] = (char)c;
            out[n] = 0;
        }
    }
}

static unsigned char confirm(const char *label)
{
    int c;
    goto_xy(0, 23);
    set_attr(8);
    puts_(label);
    puts_(" (Y/N) ");
    clear_eol();
    set_attr(0);
    c = read_key();
    return (unsigned char)(c == 'y' || c == 'Y');
}

/* ---- commands ---- */

static void do_save(void)
{
    if (!file_name[0] && !ask("Save as: ", file_name, 30)) return;
    if (wp_save(&doc, file_name)) say("Saved");
    else say("Could not save");
}

static void do_open(void)
{
    char name[40];
    name[0] = 0;
    if (doc.dirty && !confirm("Discard changes?")) return;
    if (!ask("Open file: ", name, 30)) return;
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

static void copy_block(unsigned char remove)
{
    unsigned int b0 = wp_sel_start(&doc);
    unsigned int b1 = wp_sel_end(&doc);
    unsigned int n = b1 - b0;
    if (n == 0) {
        say("No block marked");
        return;
    }
    if (n > sizeof clip - 1) n = sizeof clip - 1;
    memcpy(clip, doc.text + b0, n);
    clip[n] = 0;
    if (remove) {
        wp_delete_range(&doc, b0, b1);
    } else {
        doc.anchor = doc.cursor;
        wp_insert_text(&doc, clip);
    }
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
    unsigned int y;
    static const char *const lines[] = {
#ifdef WP_TERM_OSBORNE
        "WORDSTAR-STYLE COMMANDS",
        "",
        "^S ^D ^E ^X  move       ^A ^F  word left / right",
        "^G delete   ^Y delete line   left arrow  backspace",
        "^R ^C  page     ^QS ^QD  line start / end",
        "^QR ^QC  top / bottom of the document",
        "^QF find  ^L find again  ^QA replace all",
        "^KS save  ^KD save and exit  ^KX exit  ^KR open",
        "^KB ^KK mark block  ^KC copy  ^KY delete  ^KV move",
        "^PB bold  ^PY italic  ^PS underline",
        "^OL ^OC ^OR  align left / centre / right",
        "",
        "Press any key.",
    };
#else
        "WORDSTAR-STYLE COMMANDS",
        "",
        "^S ^D ^E ^X  left right up down     ^A ^F  word left / right",
        "^G delete char   ^Y delete line      Backspace  delete before",
        "^R ^C  page up / down                ^QS ^QD  line start / end",
        "^QR ^QC  top / bottom of document",
        "^QF find   ^L find again   ^QA find and replace (all)",
        "^KS save   ^KD save and exit   ^KX exit   ^KR open a file",
        "^KB ^KK  mark block begin / end   ^KC copy   ^KY delete   ^KV move",
        "^PB bold   ^PY italic   ^PS underline   (type, or mark a block first)",
        "^OL ^OC ^OR  align left / centre / right",
        "",
        "Press any key.",
    };
#endif
    for (y = 0; y < sizeof lines / sizeof lines[0]; ++y) {
        clear_row(TEXT_TOP + y);
        puts_(lines[y]);
    }
    read_key();
}

static unsigned char second_key(void)
{
    int c = read_key();
    if (c >= 1 && c <= 26) c += 64;
    if (c >= 'a' && c <= 'z') c -= 32;
    return (unsigned char)c;
}

/* Returns 0 to leave the program. */
static unsigned char handle_key(int c)
{
    unsigned char k;
    switch (c) {
    case 19: wp_left(&doc, 0); break;                 /* ^S */
    case 4: wp_right(&doc, 0); break;                 /* ^D */
    case 5: wp_up(&doc, WIDTH, 0); break;                          /* ^E */
    case 24: wp_down(&doc, WIDTH, 0); break;                       /* ^X */
    case 1: wp_word_left(&doc, 0); break;                          /* ^A */
    case 6: wp_word_right(&doc, 0); break;                         /* ^F */
    case 7: wp_delete(&doc); break;                                /* ^G */
    case 25: delete_line(); break;                                 /* ^Y */
    case 18: { unsigned int i; for (i = 0; i < TEXT_ROWS - 1; ++i) wp_up(&doc, WIDTH, 0); break; }
    case 3: { unsigned int i; for (i = 0; i < TEXT_ROWS - 1; ++i) wp_down(&doc, WIDTH, 0); break; }
    case 8: case 127: wp_backspace(&doc); break;
    case 12: do_find(1); break;                                    /* ^L */
    case 13: wp_insert(&doc, '\n'); break;
    case 9: wp_insert_text(&doc, "    "); break;
    case 10: show_help(); break;                                   /* ^J */
    case 11:                                                       /* ^K */
        k = second_key();
        if (k == 'S') do_save();
        else if (k == 'D') {
            do_save();
            return 0;
        } else if (k == 'X') {
            if (!doc.dirty || confirm("Abandon changes?")) return 0;
        } else if (k == 'R') do_open();
        else if (k == 'B') {
            block_begin = doc.cursor;
            block_on = 1;
            say("Block begin");
        } else if (k == 'K') {
            block_end = doc.cursor;
            if (block_on && block_end > block_begin) wp_select(&doc, block_begin, block_end);
            say("Block end");
        } else if (k == 'C') copy_block(0);
        else if (k == 'Y') copy_block(1);
        else if (k == 'V') {
            copy_block(1);
            wp_insert_text(&doc, clip);
        }
        break;
    case 17:                                                       /* ^Q */
        k = second_key();
        if (k == 'S') wp_home(&doc, WIDTH, 0);
        else if (k == 'D') wp_end(&doc, WIDTH, 0);
        else if (k == 'R') wp_doc_start(&doc, 0);
        else if (k == 'C') wp_doc_end(&doc, 0);
        else if (k == 'F') do_find(0);
        else if (k == 'A') do_replace();
        break;
    case 16:                                                       /* ^P */
        k = second_key();
        if (k == 'B') wp_toggle_style(&doc, WP_BOLD);
        else if (k == 'Y') wp_toggle_style(&doc, WP_ITALIC);
        else if (k == 'S') wp_toggle_style(&doc, WP_UNDERLINE);
        break;
    case 15:                                                       /* ^O */
        k = second_key();
        if (k == 'L') wp_set_align(&doc, WP_LEFT);
        else if (k == 'C') wp_set_align(&doc, WP_CENTER);
        else if (k == 'R') wp_set_align(&doc, WP_RIGHT);
        break;
    default:
        if (c >= 32 && c < 127) {
            if (!wp_insert(&doc, (char)c)) say("Document full");
        }
        break;
    }
    return 1;
}

int main(void)
{
    int c;
#ifdef __MSX__
    msx_ei();
    msx_text_open();
#endif
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
#ifdef WP_SELFTEST
    say(wp_selftest(&doc, "WPTEST.WPS"));
#endif
#ifdef WP_TERM_VT52
    /* 80 columns: medium resolution on a colour monitor; the text cursor on, no line wrap. */
    {
        short rez = Getrez(), paper = 0, ink = 0;
        if (rez == 0) {
            /* Medium resolution writes text in colour 3, which the low resolution palette has in yellow. */
            Setscreen((void *)-1L, (void *)-1L, 1);
            paper = Setcolor(0, -1);
            ink = Setcolor(3, -1);
            Setcolor(0, 0x777);
            Setcolor(3, 0x000);
        }
        put(27);
        put('w');
        Cursconf(1, 0);
#endif
    clear_screen();
    redraw();
    for (;;) {
        c = read_key();
        if (!handle_key(c)) break;
        redraw();
    }
    reset_attr();
    clear_screen();
#ifdef WP_TERM_VT52
        if (rez == 0) {
            Setcolor(0, paper);
            Setcolor(3, ink);
            Setscreen((void *)-1L, (void *)-1L, 0);
        }
    }
#endif
    puts_("Bye.\r\n");
#ifdef __MSX__
    __asm__("jp 0");
#endif
    return 0;
}
