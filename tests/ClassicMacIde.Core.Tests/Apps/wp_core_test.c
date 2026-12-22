/* Host unit tests of the portable word processor core (gcc, run by WordProcessorCoreTests). */
#include <stdio.h>
#include <string.h>
#include "wp_core.h"

static int failures;
static int checks;
#define CHECK(cond) do { ++checks; if (!(cond)) { ++failures; printf("FAIL line %d: %s\n", __LINE__, #cond); } } while (0)

static char text[400];
static unsigned char style[400];
static char other_text[400];
static unsigned char other_style[400];

static void type(wp_doc *d, const char *s) { wp_insert_text(d, s); }

int main(void)
{
    wp_doc d;
    wp_doc e;
    unsigned int col;
    unsigned int row;
    char out[600];
    unsigned int n;

    wp_init(&d, text, style, 300);

    /* insert, cursor, delete */
    type(&d, "Hello world");
    CHECK(d.len == 11 && d.cursor == 11 && d.dirty);
    wp_left(&d, 0); wp_left(&d, 0);
    wp_insert(&d, '!');
    CHECK(d.len == 12 && memcmp(d.text, "Hello wor!ld", 12) == 0);
    wp_backspace(&d);
    CHECK(d.len == 11 && memcmp(d.text, "Hello world", 11) == 0);
    wp_delete(&d);
    CHECK(d.len == 10 && memcmp(d.text, "Hello word", 10) == 0);
    wp_doc_start(&d, 0); wp_backspace(&d);
    CHECK(d.len == 10);
    wp_doc_end(&d, 0); wp_delete(&d);
    CHECK(d.len == 10);

    /* full buffer */
    wp_init(&e, other_text, other_style, 4);
    type(&e, "abcdef");
    CHECK(e.len == 4);
    CHECK(wp_insert(&e, 'x') == 0);

    /* word wrap */
    wp_init(&d, text, style, 300);
    type(&d, "the quick brown fox jumps");
    CHECK(wp_row_count(&d, 10) == 3);               /* "the quick " "brown fox " "jumps" */
    CHECK(wp_row_start(&d, 10, 1) == 10);
    CHECK(wp_row_start(&d, 10, 2) == 20);
    CHECK(wp_row_start(&d, 10, 3) == WP_NONE);
    row = wp_row_of(&d, 10, 12, &col);
    CHECK(row == 1 && col == 2);
    row = wp_row_of(&d, 10, d.len, &col);
    CHECK(row == 2 && col == 5);
    /* a word longer than the width breaks hard */
    wp_init(&d, text, style, 300);
    type(&d, "abcdefghijklmnop");
    CHECK(wp_row_count(&d, 6) == 3);
    /* newline ends a paragraph, trailing newline adds an empty row */
    wp_init(&d, text, style, 300);
    type(&d, "ab\ncd\n");
    CHECK(wp_row_count(&d, 20) == 3);
    CHECK(wp_paragraph_count(&d) == 3);

    /* up, down, home, end keep the column */
    wp_init(&d, text, style, 300);
    type(&d, "first line\nab\nthird line");
    wp_doc_start(&d, 0);
    wp_right(&d, 0); wp_right(&d, 0); wp_right(&d, 0); wp_right(&d, 0); wp_right(&d, 0);
    wp_down(&d, 40, 0);
    CHECK(d.cursor == 13);                            /* clamped to the end of "ab" */
    wp_down(&d, 40, 0);
    CHECK(d.cursor == 14 + 5);                        /* goal column 5 restored in "third line" */
    wp_up(&d, 40, 0); wp_up(&d, 40, 0);
    CHECK(d.cursor == 5);
    wp_end(&d, 40, 0);
    CHECK(d.cursor == 10);
    wp_home(&d, 40, 0);
    CHECK(d.cursor == 0);
    wp_word_right(&d, 0);
    CHECK(d.cursor == 6);
    wp_word_left(&d, 0);
    CHECK(d.cursor == 0);

    /* selection and delete */
    wp_init(&d, text, style, 300);
    type(&d, "one two three");
    wp_select(&d, 4, 7);
    CHECK(wp_has_selection(&d) && wp_sel_start(&d) == 4 && wp_sel_end(&d) == 7);
    wp_insert(&d, 'X');
    CHECK(d.len == 11 && memcmp(d.text, "one X three", 11) == 0);
    wp_select_all(&d); wp_delete(&d);
    CHECK(d.len == 0);

    /* find and replace */
    wp_init(&d, text, style, 300);
    type(&d, "Cat and cat and CAT");
    CHECK(wp_find(&d, "cat", 0, 0) == 8);
    CHECK(wp_find(&d, "cat", 0, 1) == 0);
    CHECK(wp_find(&d, "dog", 0, 1) == WP_NONE);
    CHECK(wp_find(&d, "cat", 9, 1) == 16);
    CHECK(wp_replace_all(&d, "cat", "bird", 1) == 3);
    CHECK(d.len == 22 && memcmp(d.text, "bird and bird and bird", 22) == 0);
    CHECK(wp_replace_all(&d, "bird", "x", 0) == 3);
    CHECK(d.len == 13 && memcmp(d.text, "x and x and x", 13) == 0);
    /* replace that does not fit */
    wp_init(&e, other_text, other_style, 6);
    type(&e, "aaa");
    CHECK(wp_replace_all(&e, "a", "bb", 0) == 3 || e.len <= 6);

    /* word count */
    wp_init(&d, text, style, 300);
    CHECK(wp_word_count(&d) == 0);
    type(&d, "  two   words\nand\tthree ");
    CHECK(wp_word_count(&d) == 4);

    /* styles */
    wp_init(&d, text, style, 300);
    type(&d, "plain bold plain");
    wp_select(&d, 6, 10);
    wp_toggle_style(&d, WP_BOLD);
    CHECK(wp_style_at(&d, 5) == 0 && wp_style_at(&d, 6) == WP_BOLD && wp_style_at(&d, 9) == WP_BOLD && wp_style_at(&d, 10) == 0);
    wp_toggle_style(&d, WP_ITALIC);
    CHECK(wp_style_at(&d, 7) == (WP_BOLD | WP_ITALIC));
    wp_toggle_style(&d, WP_BOLD);
    CHECK(wp_style_at(&d, 7) == WP_ITALIC);
    wp_select(&d, 16, 16);
    wp_toggle_style(&d, WP_UNDERLINE);
    wp_insert(&d, '!');
    CHECK(wp_style_at(&d, 16) == WP_UNDERLINE);
    wp_set_align(&d, WP_CENTER);

    /* serialise and load back */
    n = wp_serialize(&d, out, sizeof out);
    CHECK(n > d.len);
    wp_init(&e, other_text, other_style, 300);
    CHECK(wp_deserialize(&e, out, n));
    CHECK(e.len == d.len && memcmp(e.text, d.text, d.len) == 0);
    CHECK(memcmp(e.style, d.style, d.len) == 0);
    CHECK(e.align == WP_CENTER && e.dirty == 0 && e.cursor == 0);
    CHECK(wp_serialize(&d, out, 3) == 0);

    /* a plain text file with CR LF loads unchanged */
    wp_init(&e, other_text, other_style, 300);
    CHECK(wp_deserialize(&e, "line one\r\nline two\r\n", 20));
    CHECK(e.len == 18 && wp_paragraph_count(&e) == 3);

    /* stdio round trip */
    CHECK(wp_save(&d, "wp_core_test.tmp"));
    wp_init(&e, other_text, other_style, 300);
    CHECK(wp_load(&e, "wp_core_test.tmp"));
    CHECK(e.len == d.len && memcmp(e.text, d.text, d.len) == 0 && memcmp(e.style, d.style, d.len) == 0);
    remove("wp_core_test.tmp");
    CHECK(wp_load(&e, "no/such/file") == 0);

    /* click placement: a visual row and column map to a position, clamped to the row and to the text */
    wp_init(&e, other_text, other_style, 300);
    wp_deserialize(&e, "abcdef\nxy\nlast line", 20);
    CHECK(wp_pos_at(&e, 40, 0, 0) == 0);
    CHECK(wp_pos_at(&e, 40, 0, 3) == 3);
    CHECK(wp_pos_at(&e, 40, 0, 30) == 6);      /* past the end of row 0: its last position */
    CHECK(wp_pos_at(&e, 40, 1, 1) == 8);
    CHECK(wp_pos_at(&e, 40, 1, 9) == 9);
    CHECK(wp_pos_at(&e, 40, 2, 4) == 14);
    CHECK(wp_pos_at(&e, 40, 20, 0) == e.len);  /* below the text: the end */
    CHECK(wp_pos_at(&e, 3, 1, 0) == 3);        /* wrapped rows */
    /* a document filled to its capacity with every style and alignment survives a file round trip */
    wp_init(&d, text, style, 300);
    {
        unsigned int i;
        for (i = 0; i < 200; i++) {
            if (i % 13 == 0) { wp_toggle_style(&d, (unsigned char)(1 << (i % 3))); }
            wp_insert(&d, i % 29 == 28 ? '\n' : (char)('a' + i % 26));
        }
        wp_set_align(&d, WP_RIGHT);
    }
    CHECK(wp_save(&d, "wp_core_full.tmp"));
    CHECK(d.dirty == 0);
    wp_init(&e, other_text, other_style, 300);
    CHECK(wp_load(&e, "wp_core_full.tmp"));
    CHECK(e.len == d.len && memcmp(e.text, d.text, d.len) == 0 && memcmp(e.style, d.style, d.len) == 0);
    CHECK(e.align == WP_RIGHT && e.dirty == 0);
    /* the saved file loaded into a document that is too small is refused or truncated, never overruns */
    wp_init(&e, other_text, other_style, 50);
    wp_load(&e, "wp_core_full.tmp");
    CHECK(e.len <= 50);
    /* loading twice into the same document replaces the text */
    wp_init(&e, other_text, other_style, 300);
    CHECK(wp_load(&e, "wp_core_full.tmp") && wp_load(&e, "wp_core_full.tmp"));
    CHECK(e.len == d.len);
    remove("wp_core_full.tmp");

    /* without style storage everything still works */
    wp_init(&e, other_text, 0, 300);
    type(&e, "no styles");
    wp_toggle_style(&e, WP_BOLD);
    CHECK(wp_style_at(&e, 0) == 0);

    printf("%d checks, %d failures\n", checks, failures);
    return failures == 0 ? 0 : 1;
}
