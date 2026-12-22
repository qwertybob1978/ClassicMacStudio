/* wp_core - portable text-buffer and editing core (see wp_core.h). Plain C89. */
#include <string.h>
#ifndef WP_NO_STDIO
#include <stdio.h>
#endif
#include "wp_core.h"

static char lower(char c)
{
    return (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;
}

static unsigned char is_blank(char c)
{
    return (unsigned char)(c == ' ' || c == '\n' || c == '\t');
}

void wp_init(wp_doc *d, char *text, unsigned char *style, unsigned int cap)
{
    d->text = text;
    d->style = style;
    d->cap = cap;
    wp_clear(d);
}

void wp_clear(wp_doc *d)
{
    d->len = 0;
    d->cursor = 0;
    d->anchor = 0;
    d->goal = 0;
    d->cur_style = 0;
    d->align = WP_LEFT;
    d->dirty = 0;
}

/* ---- selection ---- */

unsigned char wp_has_selection(const wp_doc *d)
{
    return (unsigned char)(d->anchor != d->cursor);
}

unsigned int wp_sel_start(const wp_doc *d)
{
    return d->anchor < d->cursor ? d->anchor : d->cursor;
}

unsigned int wp_sel_end(const wp_doc *d)
{
    return d->anchor < d->cursor ? d->cursor : d->anchor;
}

static void follow_style(wp_doc *d);

void wp_select(wp_doc *d, unsigned int from, unsigned int to)
{
    if (from > d->len) from = d->len;
    if (to > d->len) to = d->len;
    d->anchor = from;
    d->cursor = to;
    follow_style(d);
}

void wp_select_all(wp_doc *d)
{
    d->anchor = 0;
    d->cursor = d->len;
}

/* ---- editing ---- */

void wp_delete_range(wp_doc *d, unsigned int from, unsigned int to)
{
    unsigned int n;
    if (to > d->len) to = d->len;
    if (from >= to) return;
    n = to - from;
    memmove(d->text + from, d->text + to, d->len - to);
    if (d->style) memmove(d->style + from, d->style + to, d->len - to);
    d->len = (unsigned int)(d->len - n);
    if (d->cursor > to) d->cursor = (unsigned int)(d->cursor - n);
    else if (d->cursor > from) d->cursor = from;
    d->anchor = d->cursor;
    d->dirty = 1;
}

static void drop_selection(wp_doc *d)
{
    if (wp_has_selection(d)) {
        wp_delete_range(d, wp_sel_start(d), wp_sel_end(d));
    }
}

unsigned char wp_insert(wp_doc *d, char c)
{
    drop_selection(d);
    if (d->len >= d->cap) return 0;
    memmove(d->text + d->cursor + 1, d->text + d->cursor, d->len - d->cursor);
    if (d->style) memmove(d->style + d->cursor + 1, d->style + d->cursor, d->len - d->cursor);
    d->text[d->cursor] = c;
    if (d->style) d->style[d->cursor] = d->cur_style;
    ++d->len;
    ++d->cursor;
    d->anchor = d->cursor;
    d->dirty = 1;
    return 1;
}

unsigned char wp_insert_text(wp_doc *d, const char *s)
{
    while (*s) {
        if (!wp_insert(d, *s)) return 0;
        ++s;
    }
    return 1;
}

void wp_backspace(wp_doc *d)
{
    if (wp_has_selection(d)) {
        drop_selection(d);
    } else if (d->cursor > 0) {
        wp_delete_range(d, d->cursor - 1, d->cursor);
    }
}

void wp_delete(wp_doc *d)
{
    if (wp_has_selection(d)) {
        drop_selection(d);
    } else if (d->cursor < d->len) {
        wp_delete_range(d, d->cursor, d->cursor + 1);
    }
}

/* ---- layout ---- */

unsigned int wp_next_line(const wp_doc *d, unsigned int start, unsigned int width)
{
    unsigned int i = start;
    unsigned int n = 0;
    unsigned int last_space = WP_NONE;
    char c;
    if (width == 0) width = 1;
    while (i < d->len && n < width) {
        c = d->text[i];
        if (c == '\n') return (unsigned int)(i + 1);
        if (c == ' ') last_space = i;
        ++i;
        ++n;
    }
    if (i >= d->len) return WP_NONE;
    c = d->text[i];
    if (c == '\n' || c == ' ') return (unsigned int)(i + 1);
    if (last_space != WP_NONE && last_space > start) return (unsigned int)(last_space + 1);
    return i;
}

unsigned int wp_row_start(const wp_doc *d, unsigned int width, unsigned int row)
{
    unsigned int s = 0;
    unsigned int n;
    while (row > 0) {
        n = wp_next_line(d, s, width);
        if (n == WP_NONE) return WP_NONE;
        s = n;
        --row;
    }
    return s;
}

unsigned int wp_row_count(const wp_doc *d, unsigned int width)
{
    unsigned int s = 0;
    unsigned int rows = 1;
    unsigned int n;
    while ((n = wp_next_line(d, s, width)) != WP_NONE) {
        s = n;
        ++rows;
    }
    return rows;
}

unsigned int wp_row_of(const wp_doc *d, unsigned int width, unsigned int pos, unsigned int *col)
{
    unsigned int s = 0;
    unsigned int row = 0;
    unsigned int n;
    for (;;) {
        n = wp_next_line(d, s, width);
        if (n == WP_NONE || pos < n) break;
        s = n;
        ++row;
    }
    if (col) *col = (unsigned int)(pos - s);
    return row;
}

unsigned int wp_row_end(const wp_doc *d, unsigned int start, unsigned int width)
{
    unsigned int n = wp_next_line(d, start, width);
    if (n == WP_NONE) return d->len;
    return (unsigned int)(n - 1);
}

/* The document position for a click at visual row `row`, column `col`: past the last row it is the end of the text, past
 * the end of a row it is that row's last position. */
unsigned int wp_pos_at(const wp_doc *d, unsigned int width, unsigned int row, unsigned int col)
{
    unsigned int start = wp_row_start(d, width, row);
    unsigned int end;
    if (start == WP_NONE) return d->len;
    end = wp_row_end(d, start, width);
    return (unsigned int)(start + col) > end ? end : (unsigned int)(start + col);
}

/* ---- cursor ---- */

/* The typing style follows the character before the cursor, as in other word processors. */
static void follow_style(wp_doc *d)
{
    if (!d->style || d->len == 0) return;
    d->cur_style = d->cursor > 0 ? d->style[d->cursor - 1] : d->style[0];
}

static void settle(wp_doc *d, unsigned int pos, unsigned char extend)
{
    d->cursor = pos;
    if (!extend) d->anchor = pos;
    follow_style(d);
}

void wp_left(wp_doc *d, unsigned char extend)
{
    if (!extend && wp_has_selection(d)) settle(d, wp_sel_start(d), 0);
    else if (d->cursor > 0) settle(d, (unsigned int)(d->cursor - 1), extend);
    d->goal = WP_NONE;
}

void wp_right(wp_doc *d, unsigned char extend)
{
    if (!extend && wp_has_selection(d)) settle(d, wp_sel_end(d), 0);
    else if (d->cursor < d->len) settle(d, (unsigned int)(d->cursor + 1), extend);
    d->goal = WP_NONE;
}

void wp_word_left(wp_doc *d, unsigned char extend)
{
    unsigned int p = d->cursor;
    while (p > 0 && is_blank(d->text[p - 1])) --p;
    while (p > 0 && !is_blank(d->text[p - 1])) --p;
    settle(d, p, extend);
    d->goal = WP_NONE;
}

void wp_word_right(wp_doc *d, unsigned char extend)
{
    unsigned int p = d->cursor;
    while (p < d->len && !is_blank(d->text[p])) ++p;
    while (p < d->len && is_blank(d->text[p])) ++p;
    settle(d, p, extend);
    d->goal = WP_NONE;
}

void wp_home(wp_doc *d, unsigned int width, unsigned char extend)
{
    unsigned int col;
    unsigned int row = wp_row_of(d, width, d->cursor, &col);
    (void)row;
    settle(d, (unsigned int)(d->cursor - col), extend);
    d->goal = WP_NONE;
}

void wp_end(wp_doc *d, unsigned int width, unsigned char extend)
{
    unsigned int col;
    unsigned int row = wp_row_of(d, width, d->cursor, &col);
    (void)row;
    settle(d, wp_row_end(d, (unsigned int)(d->cursor - col), width), extend);
    d->goal = WP_NONE;
}

static void vertical(wp_doc *d, unsigned int width, unsigned char extend, unsigned char down)
{
    unsigned int col;
    unsigned int row = wp_row_of(d, width, d->cursor, &col);
    unsigned int target;
    unsigned int start;
    unsigned int end;
    if (d->goal == WP_NONE) d->goal = col;
    if (down) target = (unsigned int)(row + 1);
    else if (row == 0) return;
    else target = (unsigned int)(row - 1);
    start = wp_row_start(d, width, target);
    if (start == WP_NONE) return;
    end = wp_row_end(d, start, width);
    settle(d, (unsigned int)(start + d->goal) > end ? end : (unsigned int)(start + d->goal), extend);
}

void wp_up(wp_doc *d, unsigned int width, unsigned char extend)
{
    vertical(d, width, extend, 0);
}

void wp_down(wp_doc *d, unsigned int width, unsigned char extend)
{
    vertical(d, width, extend, 1);
}

void wp_doc_start(wp_doc *d, unsigned char extend)
{
    settle(d, 0, extend);
    d->goal = WP_NONE;
}

void wp_doc_end(wp_doc *d, unsigned char extend)
{
    settle(d, d->len, extend);
    d->goal = WP_NONE;
}

/* ---- find and replace ---- */

unsigned int wp_find(const wp_doc *d, const char *needle, unsigned int from, unsigned char ignore_case)
{
    unsigned int n = (unsigned int)strlen(needle);
    unsigned int i;
    unsigned int k;
    char a;
    char b;
    if (n == 0 || n > d->len) return WP_NONE;
    for (i = from; (unsigned int)(i + n) <= d->len; ++i) {
        for (k = 0; k < n; ++k) {
            a = d->text[i + k];
            b = needle[k];
            if (ignore_case) {
                a = lower(a);
                b = lower(b);
            }
            if (a != b) break;
        }
        if (k == n) return i;
    }
    return WP_NONE;
}

unsigned char wp_replace_at(wp_doc *d, unsigned int pos, unsigned int old_len, const char *with)
{
    unsigned int n = (unsigned int)strlen(with);
    unsigned int k;
    unsigned char keep = 0;
    if (pos > d->len || (unsigned int)(pos + old_len) > d->len) return 0;
    if (n > old_len && (unsigned int)(d->len + n - old_len) > d->cap) return 0;
    if (d->style && old_len > 0) keep = d->style[pos];
    else if (d->style) keep = d->cur_style;
    if (n != old_len) {
        memmove(d->text + pos + n, d->text + pos + old_len, d->len - pos - old_len);
        if (d->style) memmove(d->style + pos + n, d->style + pos + old_len, d->len - pos - old_len);
    }
    for (k = 0; k < n; ++k) {
        d->text[pos + k] = with[k];
        if (d->style) d->style[pos + k] = keep;
    }
    d->len = (unsigned int)(d->len + n - old_len);
    d->cursor = (unsigned int)(pos + n);
    d->anchor = d->cursor;
    d->dirty = 1;
    return 1;
}

unsigned int wp_replace_all(wp_doc *d, const char *needle, const char *with, unsigned char ignore_case)
{
    unsigned int count = 0;
    unsigned int pos = 0;
    unsigned int n = (unsigned int)strlen(needle);
    unsigned int w = (unsigned int)strlen(with);
    while ((pos = wp_find(d, needle, pos, ignore_case)) != WP_NONE) {
        if (!wp_replace_at(d, pos, n, with)) break;
        pos = (unsigned int)(pos + w);
        ++count;
    }
    return count;
}

/* ---- statistics ---- */

unsigned int wp_word_count(const wp_doc *d)
{
    unsigned int i;
    unsigned int words = 0;
    unsigned char in_word = 0;
    for (i = 0; i < d->len; ++i) {
        if (is_blank(d->text[i])) {
            in_word = 0;
        } else if (!in_word) {
            in_word = 1;
            ++words;
        }
    }
    return words;
}

unsigned int wp_paragraph_count(const wp_doc *d)
{
    unsigned int i;
    unsigned int n = 1;
    for (i = 0; i < d->len; ++i) {
        if (d->text[i] == '\n') ++n;
    }
    return n;
}

/* ---- styles ---- */

unsigned char wp_style_at(const wp_doc *d, unsigned int pos)
{
    if (!d->style || pos >= d->len) return 0;
    return d->style[pos];
}

void wp_style_range(wp_doc *d, unsigned int from, unsigned int to, unsigned char mask, unsigned char on)
{
    unsigned int i;
    if (!d->style) return;
    if (to > d->len) to = d->len;
    for (i = from; i < to; ++i) {
        if (on) d->style[i] = (unsigned char)(d->style[i] | mask);
        else d->style[i] = (unsigned char)(d->style[i] & ~mask);
    }
    d->dirty = 1;
}

unsigned char wp_current_style(const wp_doc *d)
{
    if (wp_has_selection(d)) return wp_style_at(d, wp_sel_start(d));
    return d->cur_style;
}

void wp_toggle_style(wp_doc *d, unsigned char mask)
{
    unsigned int i;
    unsigned char all = 1;
    if (wp_has_selection(d)) {
        if (!d->style) return;
        for (i = wp_sel_start(d); i < wp_sel_end(d); ++i) {
            if (!(d->style[i] & mask)) all = 0;
        }
        wp_style_range(d, wp_sel_start(d), wp_sel_end(d), mask, (unsigned char)!all);
        d->cur_style = wp_style_at(d, wp_sel_start(d));
    } else {
        d->cur_style = (unsigned char)(d->cur_style ^ mask);
    }
}

void wp_set_align(wp_doc *d, unsigned char align)
{
    d->align = (unsigned char)(align > WP_RIGHT ? WP_LEFT : align);
    d->dirty = 1;
}

/* ---- persistence ---- */

const char wp_welcome[] =
    "\001AWord Processor\001@\n"
    "A ClassicStudio example with \001Abold\001@, \001Bitalic\001@ and \001Dunderlined\001@ text, "
    "find and replace and a word count.\n"
    "Type to edit, then save the document under a new name.\n";

typedef struct wp_sink {
#ifndef WP_NO_STDIO
    FILE *file;
#endif
    char *buf;
    unsigned int cap;
    unsigned int n;
    unsigned char error;
} wp_sink;

static void put(wp_sink *s, char c)
{
#ifndef WP_NO_STDIO
    if (s->file) {
        if (fputc(c, s->file) == EOF) s->error = 1;
        return;
    }
#endif
    if (s->n < s->cap) s->buf[s->n] = c;
    else s->error = 1;
    ++s->n;
}

static void write_doc(const wp_doc *d, wp_sink *s)
{
    unsigned int i;
    unsigned char last = 0;
    if (d->align != WP_LEFT) {
        put(s, 2);
        put(s, (char)('0' + d->align));
    }
    for (i = 0; i < d->len; ++i) {
        if (d->style && d->style[i] != last) {
            last = d->style[i];
            put(s, 1);
            put(s, (char)('@' + last));
        }
        put(s, d->text[i]);
    }
}

unsigned int wp_serialize(const wp_doc *d, char *out, unsigned int out_cap)
{
    wp_sink s;
    memset(&s, 0, sizeof s);
    s.buf = out;
    s.cap = out_cap;
    write_doc(d, &s);
    return s.error ? 0 : s.n;
}

/* Byte-wise reader state shared by wp_deserialize and wp_load. */
static unsigned char feed(wp_doc *d, unsigned char *state, char c)
{
    if (*state == 1) {
        d->cur_style = (unsigned char)((c - '@') & 7);
        *state = 0;
        return 1;
    }
    if (*state == 2) {
        d->align = (unsigned char)((c - '0') > WP_RIGHT ? WP_LEFT : (c - '0'));
        *state = 0;
        return 1;
    }
    if (c == 1) {
        *state = 1;
        return 1;
    }
    if (c == 2) {
        *state = 2;
        return 1;
    }
    if (c == '\r' || c == 26 || c == 0) return 1;
    return wp_insert(d, c);
}

unsigned char wp_deserialize(wp_doc *d, const char *in, unsigned int length)
{
    unsigned int i;
    unsigned char state = 0;
    unsigned char ok = 1;
    wp_clear(d);
    for (i = 0; i < length; ++i) {
        if (!feed(d, &state, in[i])) {
            ok = 0;
            break;
        }
    }
    d->cur_style = 0;
    d->cursor = 0;
    d->anchor = 0;
    d->dirty = 0;
    return ok;
}

#ifndef WP_NO_STDIO
unsigned char wp_load(wp_doc *d, const char *path)
{
    FILE *f = fopen(path, "rb");
    int c;
    unsigned char state = 0;
    unsigned char ok = 1;
    if (!f) return 0;
    wp_clear(d);
    while ((c = fgetc(f)) != EOF) {
        if (!feed(d, &state, (char)c)) {
            ok = 0;
            break;
        }
    }
    fclose(f);
    d->cur_style = 0;
    d->cursor = 0;
    d->anchor = 0;
    d->dirty = 0;
    return ok;
}

unsigned char wp_save(wp_doc *d, const char *path)
{
    wp_sink s;
    FILE *f = fopen(path, "wb");
    if (!f) return 0;
    memset(&s, 0, sizeof s);
    s.file = f;
    write_doc(d, &s);
    if (fclose(f) != 0) s.error = 1;
    if (!s.error) d->dirty = 0;
    return (unsigned char)!s.error;
}
#endif
