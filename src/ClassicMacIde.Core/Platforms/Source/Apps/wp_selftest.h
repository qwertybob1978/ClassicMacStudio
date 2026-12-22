/*
 * wp_selftest.h - the file round-trip self-test of the word processor examples (header only, included by the
 * platform programs when wp_config.h defines WP_SELFTEST).
 *
 * wp_selftest() types a styled, centred text, saves it, clears the document, loads the file and compares a checksum of
 * text, styles and alignment. When the file already exists (an earlier run of the program wrote it) that file is loaded
 * instead of written, which proves the data outlives the program. It returns the message to show.
 */
#ifndef WP_SELFTEST_H
#define WP_SELFTEST_H

#include <stdio.h>
#include <string.h>
#include "wp_core.h"

static unsigned long wp_selftest_hash(const wp_doc *d)
{
    unsigned long h = 17;
    unsigned int i;
    for (i = 0; i < d->len; ++i) {
        h = h * 31 + (unsigned char)d->text[i];
        h = h * 31 + (unsigned long)wp_style_at(d, i);
    }
    return h * 31 + (unsigned long)d->align + (unsigned long)d->len;
}

static const char *wp_selftest(wp_doc *d, const char *path)
{
    unsigned long before;
    unsigned char previous = 0;
    FILE *probe;
    wp_clear(d);
    wp_insert_text(d, "Selftest plain ");
    wp_toggle_style(d, WP_BOLD);
    wp_insert_text(d, "bold ");
    wp_toggle_style(d, WP_BOLD);
    wp_toggle_style(d, WP_ITALIC);
    wp_insert_text(d, "italic ");
    wp_toggle_style(d, WP_ITALIC);
    wp_toggle_style(d, WP_UNDERLINE);
    wp_insert_text(d, "under\nSecond paragraph: 1+2=3;\n");
    wp_set_align(d, WP_CENTER);
    before = wp_selftest_hash(d);
    probe = fopen(path, "r");
    if (probe) {
        fclose(probe);
        previous = 1;
    }
    if (!previous && !wp_save(d, path)) return "SELFTEST FAIL: SAVE";
    wp_clear(d);
    if (!wp_load(d, path)) return "SELFTEST FAIL: LOAD";
    if (wp_selftest_hash(d) != before) return "SELFTEST FAIL: DIFFERENT";
    return previous ? "SELFTEST PASS: OLD FILE LOADED" : "SELFTEST PASS: SAVED+LOADED";
}

#endif
