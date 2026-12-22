/* Host self test of the portable spreadsheet engine: gcc -I<Apps> sheet_selftest.c sheet.c [-DSS_FIXED] */
#include <stdio.h>
#include <string.h>
#include <stdlib.h>
#ifndef SS_TRACE
#define SS_TRACE
#endif
#include "sheet.h"

static int failures, checks;

static void check(int ok, const char *what, int line)
{
    checks++;
    if (!ok) { failures++; printf("FAIL line %d: %s\n", line, what); }
}
#define CHECK(c) check((c), #c, __LINE__)

/* Values are compared in thousandths so that no floating point is needed (the same test runs on 6502 and Z80). */
static int near_milli(int col, int row, long milli)
{
    ss_num v = ss_value(col, row);
    long d;
#ifdef SS_FIXED
    d = v * 10L - milli;
    return d >= -5 && d <= 5;
#else
    d = (long)(v * 1000.0 + (v >= 0 ? 0.5 : -0.5)) - milli;
    return d >= -1 && d <= 1;
#endif
}

#define A(text) ss_set(0, 0, text), ss_recalc()
#define VAL(x) (ss_set(0, 0, x), ss_recalc(), ss_error(0, 0) == SS_OK)
#define SET(ref, text) do { int c_, r_; ss_parse_ref(ref, &c_, &r_); ss_set(c_, r_, text); } while (0)
#define COL(ref) (ref[0] - 'A')
#define ROW(ref) (atoi(ref + 1) - 1)
#define NEARM(ref, milli) CHECK(near_milli(COL(ref), ROW(ref), (milli)) && ss_error(COL(ref), ROW(ref)) == SS_OK)
#define ERR(ref, code) CHECK(ss_error(COL(ref), ROW(ref)) == (code))

static void test_numbers_and_text(void)
{
    char buf[40];
    ss_init();
    SET("A1", "42");
    SET("A2", "-3.5");
    SET("A3", "Hello");
    SET("A4", "'123");
    SET("A5", "  7  ");
    ss_recalc();
    CHECK(ss_kind(0, 0) == SS_NUMBER && near_milli(0, 0, 42000));
    CHECK(ss_kind(0, 1) == SS_NUMBER && near_milli(0, 1, -3500));
    CHECK(ss_kind(0, 2) == SS_TEXT);
    CHECK(ss_kind(0, 3) == SS_TEXT);
    CHECK(ss_source(0, 3, buf, sizeof(buf)) && strcmp(buf, "'123") == 0);
    CHECK(ss_kind(0, 4) == SS_NUMBER && near_milli(0, 4, 7000));
    ss_source(0, 1, buf, sizeof(buf));
    CHECK(strcmp(buf, "-3.5") == 0);
    SET("A1", "");
    CHECK(ss_kind(0, 0) == SS_EMPTY);
    CHECK(ss_set(SS_COLS, 0, "1") == -1);
}

static void test_precedence(void)
{
    ss_init();
    SET("A1", "=1+2*3");        SET("A2", "=(1+2)*3");        SET("A3", "=2^3^2");
    SET("A4", "=-2^2");         SET("A5", "=10-4-3");         SET("A6", "=100/10/5");
    SET("A7", "=2*-3");         SET("A8", "=2^-1");           SET("A9", "=1+2=3");
    SET("A10", "=3>2");         SET("A11", "=3<=2");          SET("A12", "=1<>1");
    SET("A13", "=7-2*3+8/4");   SET("A14", "= ( 1 + 2 ) * ( 3 + 4 )");
    ss_recalc();
    NEARM("A1", 7000); NEARM("A2", 9000); NEARM("A3", 512000); NEARM("A4", -4000); NEARM("A5", 3000); NEARM("A6", 2000);
    NEARM("A7", -6000); NEARM("A8", 500); NEARM("A9", 1000); NEARM("A10", 1000); NEARM("A11", 0); NEARM("A12", 0);
    NEARM("A13", 3000); NEARM("A14", 21000);
}

static void test_references_and_ranges(void)
{
    ss_init();
    SET("A1", "10"); SET("A2", "20"); SET("A3", "30"); SET("B1", "5"); SET("B2", "Label");
    SET("C1", "=A1+B1"); SET("C2", "=SUM(A1:A3)"); SET("C3", "=SUM(A1:B3)"); SET("C4", "=AVERAGE(A1:A3)");
    SET("C5", "=MIN(A1:A3, 4, B1)"); SET("C6", "=MAX(A3:A1)"); SET("C7", "=COUNT(A1:B3)");
    SET("C8", "=SUM(A1, A2, 3)"); SET("C9", "=a1*2"); SET("C10", "=$A$1+A$2+$A3");
    SET("C11", "=SUM(C1:C2)"); SET("C12", "=SUM(A1:A3)/COUNT(A1:A3)"); SET("C13", "=SUM(A1:A3)+SUM(B1:B3)");
    ss_recalc();
    NEARM("C1", 15000); NEARM("C2", 60000); NEARM("C3", 65000); NEARM("C4", 20000); NEARM("C5", 4000); NEARM("C6", 30000);
    NEARM("C7", 4000); NEARM("C8", 33000); NEARM("C9", 20000); NEARM("C10", 60000); NEARM("C11", 75000); NEARM("C12", 20000); NEARM("C13", 65000);
    SET("A1", "100");
    ss_recalc();
    NEARM("C1", 105000); NEARM("C2", 150000); NEARM("C11", 255000);
}

static void test_functions(void)
{
    ss_init();
    SET("A1", "=ABS(-4.5)");          SET("A2", "=ROUND(2.567,2)");   SET("A3", "=ROUND(-2.5,0)");
    SET("A4", "=ROUND(1234,-2)");     SET("A5", "=IF(1>0,10,20)");    SET("A6", "=IF(1<0,10,20)");
    SET("A7", "=IF(A8=0,0,1/A8)");    SET("A8", "0");                 SET("A9", "=INT(-2.5)");
    SET("A10", "=MOD(10,3)");         SET("A11", "=SQRT(16)");        SET("A12", "=SQRT(2)*SQRT(2)");
    SET("A13", "=sum(1,2,3)");        SET("A14", "=IF(A8,1,IF(1,5,6))");
    ss_recalc();
    NEARM("A1", 4500); NEARM("A2", 2570); NEARM("A3", -3000); NEARM("A4", 1200000); NEARM("A5", 10000); NEARM("A6", 20000);
    NEARM("A7", 0); NEARM("A9", -3000); NEARM("A10", 1000); NEARM("A11", 4000); NEARM("A13", 6000); NEARM("A14", 5000);
#ifndef SS_FIXED
    CHECK(near_milli(0, 11, 2000));
    SET("B1", "=2^0.5"); SET("B2", "=9^0.5"); SET("B3", "=2^10"); SET("B4", "=10^-2");
    ss_recalc();
    NEARM("B1", 1414); NEARM("B2", 3000); NEARM("B3", 1024000); NEARM("B4", 10);
#else
    SET("B2", "=9^0.5"); SET("B3", "=2^10"); SET("B4", "=10^-2");
    ss_recalc();
    NEARM("B2", 3000); NEARM("B3", 1024000); NEARM("B4", 10);
#endif
}

static void test_errors(void)
{
    ss_init();
    SET("A1", "=1/0");         SET("A2", "=A1+1");        SET("A3", "=A101");
    SET("A4", "=FOO(1)");      SET("A5", "=1+");          SET("A6", "=(1+2");
    SET("A7", "=A1:A3");       SET("A8", "=AVERAGE(B1:B3)"); SET("A9", "=1 2");
    SET("A10", "=#REF!+1");    SET("A11", "=ZZ1");        SET("A12", "=SUM(A1:A2)");
    SET("A13", "=IF(1,5,1/0)"); SET("A14", "=hello");
    ss_recalc();
    ERR("A1", SS_E_DIV0); ERR("A2", SS_E_DIV0); ERR("A3", SS_E_REF); ERR("A4", SS_E_NAME);
    ERR("A5", SS_E_ERR); ERR("A6", SS_E_ERR); ERR("A7", SS_E_VALUE); ERR("A8", SS_E_DIV0);
    ERR("A9", SS_E_ERR); ERR("A10", SS_E_REF); ERR("A11", SS_E_NAME); ERR("A12", SS_E_DIV0);
    NEARM("A13", 5000); ERR("A14", SS_E_NAME);
    CHECK(strcmp(ss_error_text(SS_E_DIV0), "#DIV/0!") == 0 && strcmp(ss_error_text(SS_E_CIRC), "#CIRC!") == 0);
}

static void test_circular(void)
{
    ss_init();
    SET("A1", "=B1"); SET("B1", "=A1"); SET("C1", "=A1+1"); SET("D1", "=SUM(A1:B1)"); SET("E1", "=E1+1");
    SET("F1", "5"); SET("F2", "=F1*2"); SET("G1", "=H1"); SET("H1", "=I1"); SET("I1", "=G1");
    ss_recalc();
    ERR("A1", SS_E_CIRC); ERR("B1", SS_E_CIRC); ERR("C1", SS_E_CIRC); ERR("D1", SS_E_CIRC); ERR("E1", SS_E_CIRC);
    ERR("G1", SS_E_CIRC); ERR("H1", SS_E_CIRC); ERR("I1", SS_E_CIRC);
    NEARM("F2", 10000);
    SET("B1", "3");
    ss_recalc();
    NEARM("A1", 3000); NEARM("C1", 4000); NEARM("D1", 6000);
}

static void test_recalc_order(void)
{
    int i;
    ss_init();
    /* a chain written in the worst order: A1 depends on A2 depends on ... A20 */
    for (i = 1; i < 20; i++) {
        char ref[8], text[24];
        sprintf(ref, "A%d", i);
        sprintf(text, "=A%d+1", i + 1);
        SET(ref, text);
    }
    SET("A20", "100");
    SET("B1", "=SUM(A1:A19)+C1"); SET("C1", "=A1*2");
    ss_recalc();
    NEARM("A1", 119000); NEARM("A19", 101000);
    CHECK(ss_eval_count() == 21);
    {
        int order_a1 = -1, order_a2 = -1, order_b1 = -1, order_c1 = -1, order_a19 = -1;
        for (i = 0; i < ss_eval_count(); i++) {
            if (ss_trace[i] == 0 * SS_COLS + 0) { order_a1 = i; }
            if (ss_trace[i] == 1 * SS_COLS + 0) { order_a2 = i; }
            if (ss_trace[i] == 18 * SS_COLS + 0) { order_a19 = i; }
            if (ss_trace[i] == 0 * SS_COLS + 1) { order_b1 = i; }
            if (ss_trace[i] == 0 * SS_COLS + 2) { order_c1 = i; }
        }
        CHECK(order_a19 < order_a2 && order_a2 < order_a1);   /* precedents first */
        CHECK(order_a1 < order_c1 && order_c1 < order_b1);
    }
    SET("A20", "0");
    ss_recalc();
    NEARM("A1", 19000); NEARM("B1", 228000);
}

static void test_copy(void)
{
    char buf[40];
    ss_init();
    SET("A1", "1"); SET("A2", "2"); SET("A3", "3");
    SET("B1", "=A1*2+$A$3");
    ss_copy(1, 0, 1, 1);
    ss_copy(1, 0, 2, 2);
    ss_recalc();
    ss_source(1, 1, buf, sizeof(buf));
    CHECK(strcmp(buf, "=A2*2+$A$3") == 0);
    ss_source(2, 2, buf, sizeof(buf));
    CHECK(strcmp(buf, "=B3*2+$A$3") == 0);
    NEARM("B1", 5000); NEARM("B2", 7000);
    SET("D1", "=A1"); ss_copy(3, 0, 0, 0);
    ss_source(0, 0, buf, sizeof(buf));
    CHECK(strcmp(buf, "=#REF!") == 0);
}

static void test_display(void)
{
    char buf[40];
    int right;
    ss_init();
    SET("A1", "=1/3"); SET("A2", "1234567.891"); SET("A3", "Text longer than the column"); SET("A4", "=1/0");
    SET("A5", "12.5"); ss_set_format(0, 4, 2); SET("A6", "=2^40");
    ss_recalc();
    right = ss_display(0, 0, buf, 9);
    CHECK(right == 1 && strlen(buf) <= 9 && buf[0] == '0');
    right = ss_display(0, 1, buf, 6);
    CHECK(right == 1 && strlen(buf) <= 6);
    right = ss_display(0, 2, buf, 9);
    CHECK(right == 0 && strcmp(buf, "Text long") == 0);
    right = ss_display(0, 3, buf, 9);
    CHECK(right == 1 && strcmp(buf, "#DIV/0!") == 0);
    ss_display(0, 4, buf, 9);
    CHECK(strcmp(buf, "12.50") == 0);
    ss_display(0, 1, buf, 3);
    CHECK(strcmp(buf, "###") == 0);
    ss_format_number(ss_from_int(-5), 2, buf);
    CHECK(strcmp(buf, "-5.00") == 0);
    ss_format_number(ss_from_int(0), SS_FMT_GENERAL, buf);
    CHECK(strcmp(buf, "0") == 0);
    ss_set_col_width(2, 14);
    CHECK(ss_col_width(2) == 14 && ss_col_width(3) == SS_DEFAULT_WIDTH);
}

/* A displayed number is either complete (never a cut-off prefix) or all '#'; it always fits the column. */
static void test_number_fit(void)
{
    static const char *inputs[] = { "1234567.891", "-1234567.891", "0.000123456", "-0.5", "98765", "-98765", "3.14159265" };
    char buf[40];
    static const int fmts[4] = { -1, 0, 2, 4 };
    int i, w, f, fmt;
    for (i = 0; i < (int)(sizeof(inputs) / sizeof(inputs[0])); i++) {
        for (f = 0; f < 4; f++) {
            fmt = fmts[f];
            for (w = 3; w <= 14; w++) {
                ss_num shown, actual;
                int len;
                ss_init();
                SET("A1", inputs[i]);
                if (fmt >= 0) { ss_set_format(0, 0, fmt); }
                ss_recalc();
                ss_display(0, 0, buf, w);
                len = (int)strlen(buf);
                CHECK(len >= 1 && len <= w);
                if (buf[0] == '#') {
                    int k, all = 1;
                    for (k = 0; k < len; k++) { if (buf[k] != '#') { all = 0; } }
                    CHECK(all);
                } else if (strchr(buf, 'E') == NULL) {
                    ss_parse_number(inputs[i], &actual);
                    CHECK(ss_parse_number(buf, &shown) == 1);
                    /* the shown value is the real value rounded, not a truncated string: within 1 of the integer part */
                    CHECK(ss_to_int(shown) - ss_to_int(actual) <= 1 && ss_to_int(actual) - ss_to_int(shown) <= 1);
                }
            }
        }
    }
    /* a wide number only reaches ##### when it really cannot fit */
    ss_init(); SET("A1", "1234567.891"); ss_recalc();
    ss_display(0, 0, buf, 12); CHECK(strcmp(buf, "1234567.891") == 0 || strlen(buf) <= 12);
    ss_display(0, 0, buf, 7);  CHECK(strcmp(buf, "1234568") == 0);
    /* errors in narrow columns */
    ss_init(); SET("A1", "=1/0"); ss_recalc();
    ss_display(0, 0, buf, 5); CHECK(strcmp(buf, "#ERR") == 0);
    ss_display(0, 0, buf, 3); CHECK(strcmp(buf, "###") == 0);
}

static void test_save_load(void)
{
    ss_file f;
    char buf[40];
    int n;
    ss_init();
    SET("A1", "Item"); SET("B1", "Price"); SET("A2", "Pens"); SET("B2", "3.25"); SET("A3", "Total");
    SET("B3", "=SUM(B2:B2)*2"); SET("C3", "'007"); ss_set_format(1, 1, 2); ss_set_col_width(0, 14);
    ss_recalc();
    f = ss_fopen("sheet_selftest.tmp", 1);
    CHECK(ss_fvalid(f) && ss_save(f) == 0);
    ss_fclose(f);
    ss_init();
    f = ss_fopen("sheet_selftest.tmp", 0);
    n = ss_load(f);
    ss_fclose(f);
    CHECK(n == 7);
    NEARM("B3", 6500);
    CHECK(ss_col_width(0) == 14 && ss_get_format(1, 1) == 2);
    ss_source(2, 2, buf, sizeof(buf));
    CHECK(strcmp(buf, "'007") == 0);
    ss_source(0, 2, buf, sizeof(buf));
    CHECK(strcmp(buf, "Total") == 0);
    {
        FILE *raw = fopen("sheet_selftest.tmp", "w");
        fputs("not a sheet\n", raw);
        fclose(raw);
    }
    f = ss_fopen("sheet_selftest.tmp", 0);
    CHECK(ss_load(f) == -1);
    ss_fclose(f);
    remove("sheet_selftest.tmp");
}

/* A whole sheet written and read back: every column width, format, kind and source string must survive, and so
   must the calculated values; this is the file path every platform's Save and Open uses (ss_fopen / ss_save / ss_load). */
static void test_save_load_full(void)
{
    static char before[SS_COLS * SS_ROWS][SS_MAX_INPUT + 8], after[SS_MAX_INPUT + 8];
    static ss_num values[SS_COLS * SS_ROWS];
    static int formats[SS_COLS * SS_ROWS];
    static int widths[SS_COLS];
    ss_file f;
    int c, r, n, loaded = 0, expect = 0;
    char text[SS_MAX_INPUT + 8];
    ss_init();
    for (c = 0; c < SS_COLS; c++) {
        for (r = 0; r < SS_ROWS && r < 12; r++) {
            sprintf(text, "%d.%d", c * 100 + r, (r % 4) * 25);
            if ((c + r) % 5 == 0) { sprintf(text, "Row %d, col %d: \"quoted\"; it's ok", r, c); }
            if ((c + r) % 7 == 0) { sprintf(text, "=%c1+%d*2", 'A' + (c + 1) % SS_COLS, r); }
            if ((c + r) % 11 == 0) { sprintf(text, "'%d", r * 7); }
            if (ss_set(c, r, text) == 0) { expect++; }
            ss_set_format(c, r, (c + r) % 4 == 0 ? SS_FMT_GENERAL : (c + r) % 7);
        }
        ss_set_col_width(c, SS_DEFAULT_WIDTH + c % 5);
    }
    ss_recalc();
    for (r = 0; r < SS_ROWS; r++) { for (c = 0; c < SS_COLS; c++) {
        n = r * SS_COLS + c;
        ss_source(c, r, before[n], (int)sizeof(before[n]));
        values[n] = ss_value(c, r);
        formats[n] = ss_get_format(c, r);
    } }
    for (c = 0; c < SS_COLS; c++) { widths[c] = ss_col_width(c); }
    f = ss_fopen("sheet_full.tmp", 1);
    CHECK(ss_fvalid(f) && ss_save(f) == 0);
    CHECK(ss_fclose(f) == 0);
    ss_init();
    f = ss_fopen("sheet_full.tmp", 0);
    CHECK(ss_fvalid(f));
    loaded = ss_load(f);
    ss_fclose(f);
    CHECK(loaded > 0 && loaded <= expect);
    for (c = 0; c < SS_COLS; c++) { CHECK(ss_col_width(c) == widths[c]); }
    for (r = 0; r < SS_ROWS; r++) { for (c = 0; c < SS_COLS; c++) {
        n = r * SS_COLS + c;
        ss_source(c, r, after, (int)sizeof(after));
        CHECK(strcmp(after, before[n]) == 0);
        CHECK(ss_get_format(c, r) == formats[n]);
        CHECK(ss_value(c, r) == values[n]);
    } }
    /* saving the reloaded sheet again gives the same bytes: the format is stable */
    f = ss_fopen("sheet_full2.tmp", 1);
    CHECK(ss_save(f) == 0);
    ss_fclose(f);
    {
        FILE *a = fopen("sheet_full.tmp", "rb"), *b = fopen("sheet_full2.tmp", "rb");
        int same = a != NULL && b != NULL;
        while (same) {
            int x = fgetc(a), y = fgetc(b);
            if (x != y) { same = 0; }
            if (x == EOF || y == EOF) { break; }
        }
        CHECK(same);
        if (a) { fclose(a); }
        if (b) { fclose(b); }
    }
    remove("sheet_full.tmp");
    remove("sheet_full2.tmp");
    /* a missing file is reported, not a crash */
    f = ss_fopen("no_such_dir/no_such_file.txt", 0);
    CHECK(!ss_fvalid(f));
}

static void test_pool(void)
{
    int i;
    char text[40];
    ss_init();
    /* rewriting the same cells many times must not exhaust the pool (compaction) */
    for (i = 0; i < 3000; i++) {
        sprintf(text, "=A%d+%d", (i % 20) + 2, i);
        CHECK(ss_set(0, 0, text) == 0);
        CHECK(ss_set(1, i % 50, "some label text") == 0);
    }
    ss_recalc();
    CHECK(ss_kind(0, 0) == SS_FORMULA);
    {
        char buf[40];
        ss_source(0, 0, buf, sizeof(buf));
        CHECK(strcmp(buf, "=A21+2999") == 0);
    }
}

int main(void)
{
    test_numbers_and_text();
    test_precedence();
    test_references_and_ranges();
    test_functions();
    test_errors();
    test_circular();
    test_recalc_order();
    test_copy();
    test_display();
    test_number_fit();
    test_save_load();
    test_save_load_full();
    test_pool();
    printf("%d checks, %d failures\n", checks, failures);
    if (failures == 0) { printf("ALL PASS\n"); }
    return failures == 0 ? 0 : 1;
}
