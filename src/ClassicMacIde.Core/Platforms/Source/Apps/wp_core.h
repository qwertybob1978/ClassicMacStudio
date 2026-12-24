/*
 * wp_core - the portable text-buffer and editing core of the ClassicStudio word processor examples.
 *
 * Plain C89: it builds with Retro68, Open Watcom, cc65, Z88DK and m68k-amigaos-gcc, and with gcc on the host
 * (the unit tests in tests/ClassicMacIde.Core.Tests/Apps run it there). It owns no screen: every platform draws
 * the document its own way (QuickDraw, LVGL, PETSCII windows, VT100) and calls this core to edit, wrap, search,
 * count, style and persist the text.
 *
 * Storage is supplied by the application (wp_init), so each target picks its own capacity.
 * File format: the text itself. A style change is the byte 0x01 followed by '@' + style bits (bold 1, italic 2,
 * underline 4); a leading 0x02 followed by '0' + alignment records the paragraph alignment. A file without these
 * marks is plain text and loads unchanged.
 */
#ifndef WP_CORE_H
#define WP_CORE_H

#if defined(__SPECTRUM__) && !defined(WP_NO_STDIO)
#define WP_NO_STDIO                /* the Spectrum saves the serialized text to tape itself */
#endif

#define WP_NONE 0xFFFFu

#define WP_BOLD 1
#define WP_ITALIC 2
#define WP_UNDERLINE 4

#define WP_LEFT 0
#define WP_CENTER 1
#define WP_RIGHT 2

typedef struct wp_doc {
    char *text;                 /* the characters; '\n' ends a paragraph */
    unsigned char *style;       /* one style byte per character, or 0 when the platform shows no styles */
    unsigned int len;
    unsigned int cap;
    unsigned int cursor;
    unsigned int anchor;        /* selection anchor; equal to cursor when nothing is selected */
    unsigned int goal;          /* column kept while moving up and down */
    unsigned char cur_style;    /* style of the next typed character */
    unsigned char align;
    unsigned char dirty;
} wp_doc;

void wp_init(wp_doc *d, char *text, unsigned char *style, unsigned int cap);
void wp_clear(wp_doc *d);

/* ---- editing ---- */
unsigned char wp_insert(wp_doc *d, char c);                 /* replaces a selection; 0 when the buffer is full */
unsigned char wp_insert_text(wp_doc *d, const char *s);
void wp_backspace(wp_doc *d);                               /* deletes the selection, else the character before */
void wp_delete(wp_doc *d);                                  /* deletes the selection, else the character at the cursor */
void wp_delete_range(wp_doc *d, unsigned int from, unsigned int to);

/* ---- selection ---- */
unsigned char wp_has_selection(const wp_doc *d);
unsigned int wp_sel_start(const wp_doc *d);
unsigned int wp_sel_end(const wp_doc *d);
void wp_select_all(wp_doc *d);
void wp_select(wp_doc *d, unsigned int from, unsigned int to);

/* ---- layout (width is the number of columns a visual line holds) ---- */
unsigned int wp_next_line(const wp_doc *d, unsigned int start, unsigned int width);   /* WP_NONE after the last row */
unsigned int wp_row_start(const wp_doc *d, unsigned int width, unsigned int row);     /* WP_NONE past the last row */
unsigned int wp_row_count(const wp_doc *d, unsigned int width);
unsigned int wp_row_of(const wp_doc *d, unsigned int width, unsigned int pos, unsigned int *col);
unsigned int wp_pos_at(const wp_doc *d, unsigned int width, unsigned int row, unsigned int col);   /* position under a click at visual row/column (clamped) */
unsigned int wp_row_end(const wp_doc *d, unsigned int start, unsigned int width);     /* last position the cursor may take on the row */

/* ---- cursor ---- */
void wp_left(wp_doc *d, unsigned char extend);
void wp_right(wp_doc *d, unsigned char extend);
void wp_word_left(wp_doc *d, unsigned char extend);
void wp_word_right(wp_doc *d, unsigned char extend);
void wp_home(wp_doc *d, unsigned int width, unsigned char extend);
void wp_end(wp_doc *d, unsigned int width, unsigned char extend);
void wp_up(wp_doc *d, unsigned int width, unsigned char extend);
void wp_down(wp_doc *d, unsigned int width, unsigned char extend);
void wp_doc_start(wp_doc *d, unsigned char extend);
void wp_doc_end(wp_doc *d, unsigned char extend);

/* ---- find and replace ---- */
unsigned int wp_find(const wp_doc *d, const char *needle, unsigned int from, unsigned char ignore_case);
unsigned char wp_replace_at(wp_doc *d, unsigned int pos, unsigned int old_len, const char *with);
unsigned int wp_replace_all(wp_doc *d, const char *needle, const char *with, unsigned char ignore_case);

/* ---- statistics ---- */
unsigned int wp_word_count(const wp_doc *d);
unsigned int wp_paragraph_count(const wp_doc *d);

/* ---- character styles ---- */
unsigned char wp_style_at(const wp_doc *d, unsigned int pos);
void wp_style_range(wp_doc *d, unsigned int from, unsigned int to, unsigned char mask, unsigned char on);
void wp_toggle_style(wp_doc *d, unsigned char mask);        /* selection when present, else the typing style */
unsigned char wp_current_style(const wp_doc *d);            /* style at the cursor, or the typing style */
void wp_set_align(wp_doc *d, unsigned char align);

/* ---- persistence ---- */
extern const char wp_welcome[];                             /* the styled page every example starts with (wp_deserialize it) */
unsigned int wp_serialize(const wp_doc *d, char *out, unsigned int out_cap);   /* bytes written, 0 when out is too small */
unsigned char wp_deserialize(wp_doc *d, const char *in, unsigned int length);
#ifndef WP_NO_STDIO
unsigned char wp_load(wp_doc *d, const char *path);         /* 1 on success */
unsigned char wp_save(wp_doc *d, const char *path);         /* 1 on success; clears the dirty flag */
#endif

#endif
