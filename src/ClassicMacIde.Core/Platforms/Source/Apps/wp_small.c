/*
 * wp_small.c - the word processor of the small screens: Atari 8-bit (40 columns), ZX Spectrum (32) and VIC-20 (22).
 *
 * The editing, word wrap, find and replace, styles, word count and the file format come from wp_core.c. The screen
 * and keyboard come from ss_term.h (ss_term_cc65.c or ss_term_zx.c), the same layer the spreadsheet uses:
 *
 *   row 0         title: the file name and the styles at the cursor
 *   rows 1..      the text
 *   last row      line, column, words, or a message or prompt
 *
 * Type to write, move with the cursor keys, DELETE removes the character before the cursor and ESC opens the menu
 * (Atari ESC, VIC-20 RUN/STOP, Spectrum BREAK). These machines show no bold or italic: styled characters are in
 * inverse video and the title names the styles.
 *
 * On the Spectrum files are on tape (zx_tape.c); everywhere else they are ordinary files of the machine's DOS.
 */
#include <string.h>
#include "wp_config.h"
#include "wp_core.h"
#include "ss_term.h"
#ifdef __SPECTRUM__
#include "zx_tape.h"
#endif
#if defined(WP_SELFTEST) && !defined(__SPECTRUM__)
#include "wp_selftest.h"
#endif

#ifdef DUAL_SCREEN
#include "dualscreen.h"
#include "dualscreen_config.h"
#define MAXW 80
#else
#define MAXW 40
#endif
#define MAXROWS 23
#define CLIP 128

static wp_doc doc;
static char text_store[WP_CAPACITY];
static unsigned char style_store[WP_CAPACITY];
#ifdef __SPECTRUM__
static char tape_buffer[WP_CAPACITY + WP_CAPACITY / 4];
#endif
static unsigned char W, ROWS;            /* screen width and the number of text rows */
static unsigned char width;              /* wrap width: one column is left for the cursor */
static unsigned int top_row;
static unsigned int drawn[MAXROWS];      /* a checksum per screen row: unchanged rows are not drawn again */
static char file_name[20];
static char find_text[20];
static char with_text[20];
static char clip[CLIP];
static const char *message;
static unsigned char marking;
static unsigned char quit;

/* ---- small helpers ---- */

static void number(char *out, unsigned int value)
{
    char tmp[6];
    unsigned char n = 0;
    do {
        tmp[n++] = (char)('0' + value % 10);
        value /= 10;
    } while (value != 0);
    out += strlen(out);
    while (n > 0) *out++ = tmp[--n];
    *out = 0;
}

/* Writes a whole screen line: the text, then blanks. */
static void line_at(unsigned char y, const char *text, unsigned char inverse)
{
    char line[MAXW + 1];
    unsigned char i;
    for (i = 0; i < W; ++i) line[i] = *text ? *text++ : ' ';
    /* The last cell of the screen stays empty: printing there would scroll some machines. */
    if (y == (unsigned char)(ROWS + 1)) line[W - 1] = 0;
    else line[W] = 0;
    term_at(0, y, line, inverse);
}

static void forget_rows(void)
{
    memset(drawn, 0, sizeof drawn);
}

/* ---- drawing ---- */

static void draw_title(void)
{
    char line[MAXW + 24];
    unsigned char style = wp_current_style(&doc);
    line[0] = 0;
    strcat(line, file_name[0] ? file_name : "Untitled");
    if (doc.dirty) strcat(line, " *");
    if (style || marking) {
        strcat(line, " ");
        if (marking) strcat(line, "[MARK]");
        if (style & WP_BOLD) strcat(line, "[B]");
        if (style & WP_ITALIC) strcat(line, "[I]");
        if (style & WP_UNDERLINE) strcat(line, "[U]");
    }
    line_at(0, line, 1);
}

static void draw_status(unsigned int row, unsigned int col)
{
    char line[MAXW + 24];
    line[0] = 0;
    if (message) {
        strcat(line, message);
    } else {
        strcat(line, "L");
        number(line, row + 1);
        strcat(line, " C");
        number(line, col + 1);
        strcat(line, W > 30 ? "  ESC=menu" : " ESC=menu");
    }
    line_at((unsigned char)(ROWS + 1), line, 1);
}

/* A row without text and without the cursor. */
#define BLANK_ROW 0

/* The drawing loops are the slow part on a 6502: cc65 reaches static locals much faster than stack locals. */
#ifdef __CC65__
#pragma static-locals(push, on)
#endif

/* Draws the text rows that changed and the cursor (an inverse cell). */
static void draw(void)
{
    unsigned int row, col, start, next, end, i, sum, pad, len, b0, b1;
    unsigned char y, x, attr_run, run;
    char line[MAXW + 1];
    unsigned char inv[MAXW];

    row = wp_row_of(&doc, width, doc.cursor, &col);
    if (row < top_row) top_row = row;
    if (row >= top_row + ROWS) top_row = row - ROWS + 1;
    b0 = wp_sel_start(&doc);
    b1 = wp_sel_end(&doc);
    start = wp_row_start(&doc, width, top_row);
    for (y = 0; y < ROWS; ++y) {
        if (start == WP_NONE && drawn[y] == BLANK_ROW + 1) continue;   /* most rows of a short text */
        memset(line, ' ', W);
        memset(inv, 0, W);
        sum = BLANK_ROW + 1;
        len = 0;
        if (start != WP_NONE) {
            next = wp_next_line(&doc, start, width);
            end = next == WP_NONE ? doc.len : next;
            if (end > start && doc.text[end - 1] == '\n') --end;
            len = end - start;
            while (len > 0 && doc.text[start + len - 1] == ' ') --len;
            pad = 0;
            if (len < width) {
                if (doc.align == WP_CENTER) pad = (width - len) / 2;
                else if (doc.align == WP_RIGHT) pad = width - len;
            }
            for (i = start; i < end && pad + i - start < W; ++i) {
                x = (unsigned char)(pad + i - start);
                line[x] = doc.text[i];
                inv[x] = (unsigned char)((wp_style_at(&doc, i) != 0) || (i >= b0 && i < b1));
            }
            if (top_row + y == row && pad + col < W) inv[pad + col] ^= 1;
            start = next;
        }
        if (start != WP_NONE || len != 0 || top_row + y == row) {
            for (x = 0; x < W; ++x) sum = (sum << 5) - sum + (unsigned char)line[x] + ((unsigned int)inv[x] << 8);
            sum |= 0x8000u;                    /* never the value of a blank row */
        }
        if (sum == drawn[y]) continue;
        drawn[y] = sum;
        /* Print the row in runs of the same video mode. */
        for (x = 0; x < W; x = run) {
            attr_run = inv[x];
            for (run = (unsigned char)(x + 1); run < W && inv[run] == attr_run; ++run) {
            }
            {
                char saved = line[run];
                line[run] = 0;
                term_at(x, y + 1, line + x, attr_run);
                line[run] = saved;
            }
        }
    }
    draw_title();
    draw_status(row, col);
    message = 0;
}
#ifdef __CC65__
#pragma static-locals(pop)
#endif

/* ---- prompts ---- */

/* Edits out on the last line; returns 0 when cancelled. */
static unsigned char ask(const char *question, char *out, unsigned char max)
{
    char line[MAXW + 24];
    unsigned char n = (unsigned char)strlen(out);
    int key;
    for (;;) {
        line[0] = 0;
        strcat(line, question);
        strcat(line, out);
        strcat(line, "_");
        line_at((unsigned char)(ROWS + 1), line, 1);
        key = term_key();
        if (key == K_ENTER) return 1;
        if (key == K_ESC) return 0;
        if ((key == K_BS || key == K_LEFT) && n > 0) out[--n] = 0;
        else if (key >= ' ' && (key < 0x80 || key >= 0xA0) && n < max) {
            out[n++] = (char)key;
            out[n] = 0;
        }
    }
}

static unsigned char confirm(const char *question)
{
    int key;
    line_at((unsigned char)(ROWS + 1), question, 1);
    key = term_key();
    return (unsigned char)(key == 'y' || key == 'Y');
}

/* ---- files ---- */

static unsigned char write_file(const char *name)
{
#ifdef __SPECTRUM__
    unsigned int n = wp_serialize(&doc, tape_buffer, sizeof tape_buffer);
    if ((n == 0 && doc.len != 0) || zx_tape_save(name, tape_buffer, n) != 0) return 0;
    doc.dirty = 0;
    return 1;
#else
    return wp_save(&doc, name);
#endif
}

static unsigned char read_file(const char *name)
{
#ifdef __SPECTRUM__
    int n = zx_tape_load(name, tape_buffer, sizeof tape_buffer);
    if (n < 0) return 0;
    wp_deserialize(&doc, tape_buffer, (unsigned int)n);
    return 1;
#else
    return wp_load(&doc, name);
#endif
}

static void do_save(unsigned char as)
{
    if ((as || !file_name[0]) && !ask("Save as:", file_name, sizeof file_name - 2)) return;
    if (!file_name[0]) return;
#ifdef __SPECTRUM__
    if (!confirm("Start tape, then press Y")) return;
#endif
    message = write_file(file_name) ? "Saved" : "Could not save";
}

static void do_load(void)
{
    char name[20];
    if (doc.dirty && !confirm("Discard changes? Y/N")) return;
    strcpy(name, file_name);
    if (!ask("Load:", name, sizeof name - 2)) return;
#ifdef __SPECTRUM__
    line_at((unsigned char)(ROWS + 1), "Play the tape...", 1);
#endif
    if (read_file(name)) {
        strcpy(file_name, name);
        top_row = 0;
        message = "Loaded";
    } else {
        message = "Could not load";
    }
}

/* ---- commands ---- */

static void do_find(unsigned char again)
{
    unsigned int pos;
    if (!again && !ask("Find:", find_text, sizeof find_text - 2)) return;
    if (!find_text[0]) return;
    pos = wp_find(&doc, find_text, wp_has_selection(&doc) ? wp_sel_end(&doc) : doc.cursor, 1);
    if (pos == WP_NONE) pos = wp_find(&doc, find_text, 0, 1);
    if (pos == WP_NONE) message = "Not found";
    else wp_select(&doc, pos, pos + (unsigned int)strlen(find_text));
}

static void do_replace(void)
{
    if (!ask("Find:", find_text, sizeof find_text - 2)) return;
    if (!ask("Replace by:", with_text, sizeof with_text - 2)) return;
    message = wp_replace_all(&doc, find_text, with_text, 1) ? "Replaced all" : "Not found";
}

static void do_copy(unsigned char cut)
{
    unsigned int from = wp_sel_start(&doc);
    unsigned int n = wp_sel_end(&doc) - from;
    if (n == 0) {
        message = "Nothing marked";
        return;
    }
    if (n >= CLIP) {
        message = "Too long to copy";
        return;
    }
    memcpy(clip, doc.text + from, n);
    clip[n] = 0;
    if (cut) wp_delete_range(&doc, from, from + n);
    else doc.anchor = doc.cursor;
    marking = 0;
}

static void do_count(void)
{
    static char text[MAXW + 1];
    text[0] = 0;
    number(text, wp_word_count(&doc));
    strcat(text, " words ");
    number(text, doc.len);
    strcat(text, "/");
    number(text, doc.cap);
    message = text;
}

/* The menu fills the screen: one command per line, so it fits 22 columns too. */
static void menu(void)
{
    static const char *const items[] = {
        "MENU - press a key", "",
        "S Save     A Save as", "L Load     N New", "F Find     G Again", "R Replace all",
        "M Mark on/off", "C Copy     X Cut", "V Paste", "B Bold     I Italic", "U Underline",
        "1 Left     2 Centre", "3 Right", "T Top      E End", "W Word count", "Q Quit", "ESC Back"
    };
    unsigned char y;
    int key;
    term_clear();
    for (y = 0; y < sizeof items / sizeof items[0]; ++y) term_at(0, y + 1, items[y], 0);
    key = term_key();
    term_clear();
    forget_rows();
    if (key >= 'a' && key <= 'z') key = key - 'a' + 'A';
    switch (key) {
    case 'S': do_save(0); break;
    case 'A': do_save(1); break;
    case 'L': do_load(); break;
    case 'N':
        if (!doc.dirty || confirm("Discard changes? Y/N")) {
            wp_clear(&doc);
            file_name[0] = 0;
            top_row = 0;
            marking = 0;
        }
        break;
    case 'F': do_find(0); break;
    case 'G': do_find(1); break;
    case 'R': do_replace(); break;
    case 'M':
        marking = (unsigned char)!marking;
        doc.anchor = doc.cursor;
        break;
    case 'C': do_copy(0); break;
    case 'X': do_copy(1); break;
    case 'V':
        if (clip[0] && !wp_insert_text(&doc, clip)) message = "Document full";
        break;
    case 'B': wp_toggle_style(&doc, WP_BOLD); break;
    case 'I': wp_toggle_style(&doc, WP_ITALIC); break;
    case 'U': wp_toggle_style(&doc, WP_UNDERLINE); break;
    case '1': wp_set_align(&doc, WP_LEFT); break;
    case '2': wp_set_align(&doc, WP_CENTER); break;
    case '3': wp_set_align(&doc, WP_RIGHT); break;
    case 'T': wp_doc_start(&doc, marking); break;
    case 'E': wp_doc_end(&doc, marking); break;
    case 'W': do_count(); break;
    case 'Q': quit = (unsigned char)(!doc.dirty || confirm("Quit unsaved? Y/N")); break;
    default: break;
    }
}

static void handle(int key)
{
    if (key == K_ESC) menu();
    else if (key == K_LEFT) wp_left(&doc, marking);
    else if (key == K_RIGHT) wp_right(&doc, marking);
    else if (key == K_UP) wp_up(&doc, width, marking);
    else if (key == K_DOWN) wp_down(&doc, width, marking);
    else if (key == K_HOME) wp_home(&doc, width, marking);
    else if (key == K_BS) {
        marking = 0;
        wp_backspace(&doc);
    } else if (key == K_ENTER) {
        marking = 0;
        if (!wp_insert(&doc, '\n')) message = "Document full";
    } else if (key >= ' ' && (key < 0x80 || key >= 0xA0)) {
        marking = 0;
        if (!wp_insert(&doc, (char)key)) message = "Document full";
    }
}

int main(void)
{
    term_init();
    term_mixed_case();
#ifdef DUAL_SCREEN
    if (ds_start(DS_MANUAL_SCREEN) == DS_NO_REU) {
        term_done();
        return 1;
    }
#endif
    W = (unsigned char)(term_width() > MAXW ? MAXW : term_width());
    ROWS = (unsigned char)(term_height() - 2);
    if (ROWS > MAXROWS) ROWS = MAXROWS;
    width = (unsigned char)(W - 1);
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
    wp_deserialize(&doc, wp_welcome, (unsigned int)strlen(wp_welcome));
#if defined(WP_SELFTEST) && !defined(__SPECTRUM__)
    message = wp_selftest(&doc, "WPTEST.WPS");
#endif
#ifdef DUAL_SCREEN
    {
        static ds_block blocks[3];
        blocks[0].data = &doc;          blocks[0].size = sizeof doc;
        blocks[1].data = text_store;    blocks[1].size = sizeof text_store;
        blocks[2].data = style_store;   blocks[2].size = sizeof style_store;
        ds_document(blocks, 3);
    }
#endif
    while (!quit) {
        draw();
        handle(term_key());
    }
    term_done();
    return 0;
}
