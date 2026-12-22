/*
 * ss_selftest.h - the file round-trip self-test of the spreadsheet examples (header only, included by the platform
 * programs when ss_config.h defines SS_SELFTEST).
 *
 * ss_selftest() adds a text cell, a formula, a number format and a column width to the example sheet, saves the sheet to
 * SS_TEST_FILE, clears it, loads the file and compares a checksum of every cell (source text, format) and every column
 * width. When the file already exists (an earlier run of the program wrote it) that file is loaded instead of written,
 * which proves the data outlives the program. It returns the message to show.
 */
#ifndef SS_SELFTEST_H
#define SS_SELFTEST_H

#include <string.h>
#include "sheet.h"
#ifdef __CC65__
#include <errno.h>
#endif

#ifndef SS_TEST_FILE
#define SS_TEST_FILE "SSTEST"
#endif

static unsigned long ss_selftest_hash(void)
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

static const char *ss_selftest(void)
{
    ss_file file;
    unsigned long before, after;
    int previous = 0, n;
    ss_set(5, 9, "'Selftest, text");
    ss_set(6, 9, "=D2*2+1");
    ss_set_format(6, 9, 2);
    ss_set_col_width(5, 14);
    ss_recalc();
    before = ss_selftest_hash();
    file = ss_fopen(SS_TEST_FILE, 0);
    if (ss_fvalid(file)) { ss_fclose(file); previous = 1; }
    else {
        file = ss_fopen(SS_TEST_FILE, 1);
        if (!ss_fvalid(file)) {
#ifdef __CC65__
            static char msg[40];
            char *o;
            strcpy(msg, "SELFTEST FAIL: CANNOT CREATE, ERR ");
            o = msg + strlen(msg);
            *o++ = (char)('0' + (errno / 10) % 10);
            *o++ = (char)('0' + errno % 10);
            *o = 0;
            return msg;
#else
            return "SELFTEST FAIL: CANNOT CREATE FILE";
#endif
        }
        n = ss_save(file);
        if (ss_fclose(file) != 0 || n != 0) { return "SELFTEST FAIL: WRITE ERROR"; }
    }
    ss_clear_all();
    ss_recalc();
    if (ss_selftest_hash() == before) { return "SELFTEST FAIL: CLEAR"; }
    file = ss_fopen(SS_TEST_FILE, 0);
    if (!ss_fvalid(file)) { return "SELFTEST FAIL: CANNOT REOPEN"; }
    n = ss_load(file);
    ss_fclose(file);
    after = ss_selftest_hash();
    if (n < 0 || after != before) { return "SELFTEST FAIL: DATA DIFFERS"; }
    return previous ? "SELFTEST PASS: LOADED OLD FILE" : "SELFTEST PASS: SAVED+LOADED";
}

#endif
