# 21. Test-driven development

## Goal

At the end you have built `MEDIAN` test first.

## Words you need

- **Test-driven development** (TDD): write a failing test, write just enough code to pass it, then tidy the code.

## Explanation

The three steps are often called red, green, refactor. The test says what you want before you decide how. You then know
that the test can fail.

## Red

Make a spreadsheet project. Add the test file below first, without changing the engine. Compile and run it:
`gcc -std=gnu99 -I src -o test.exe tests/test_median.c`. Every check fails: the function does not exist, so the cell shows
`#NAME?`.

## Green

Now make the five changes in `src/sheet.c`, and run again: `all tests passed`. With gcc you can take the steps one
requirement at a time.

<!-- project: median spreadsheet dos-80386-vga -->

**Change 1. Keep the values: the structure of the running totals.** Find the first block and replace it with the second.

<!-- edit: src/sheet.c -->
```c
typedef struct { ss_num sum, lo, hi; long count; } ss_acc;
```

```c
#define SS_MEDIAN_MAX 64        /* requirement R5 */

typedef struct { ss_num sum, lo, hi; long count; ss_num *keep; } ss_acc;
```

**Change 2. Store each value, and fail when there are more than 64.** Find the first block and replace it with the second.

<!-- edit: src/sheet.c -->
```c
    a->sum = n_add(a->sum, v);
    a->count++;
```

```c
    a->sum = n_add(a->sum, v);
    if (a->keep != 0) {
        if (a->count < SS_MEDIAN_MAX) { a->keep[a->count] = v; } else { fail(SS_E_NUM); }
    }
    a->count++;
```

**Change 3. A new function that sorts and picks the middle.** Find the first block and replace it with the second.

<!-- edit: src/sheet.c -->
```c
static ss_num parse_function(const char *name, int len)
```

```c
/* Sorts the kept values (insertion sort) and returns the middle one, or the mean of the two middle ones. */
static ss_num median_of(ss_num *v, long n)
{
    long i, j;
    for (i = 1; i < n; i++) {
        ss_num item = v[i];
        for (j = i; j > 0 && v[j - 1] > item; j--) { v[j] = v[j - 1]; }
        v[j] = item;
    }
    if (n % 2 != 0) { return v[n / 2]; }
    return n_div(n_add(v[n / 2 - 1], v[n / 2]), ss_from_int(2));
}

static ss_num parse_function(const char *name, int len)
```

**Change 4. The other functions keep nothing.** Find the first block and replace it with the second.

<!-- edit: src/sheet.c -->
```c
        strcmp(word, "MIN") == 0 || strcmp(word, "MAX") == 0 || strcmp(word, "COUNT") == 0) {
        ss_acc acc;
        parse_aggregate(&acc);
```

```c
        strcmp(word, "MIN") == 0 || strcmp(word, "MAX") == 0 || strcmp(word, "COUNT") == 0) {
        ss_acc acc;
        acc.keep = 0;
        parse_aggregate(&acc);
```

**Change 5. Recognise the name `MEDIAN`.** Find the first block and replace it with the second.

<!-- edit: src/sheet.c -->
```c
    if (strcmp(word, "IF") == 0) {
```

```c
    if (strcmp(word, "MEDIAN") == 0) {
        ss_acc acc;
        ss_num values[SS_MEDIAN_MAX];
        acc.keep = values;
        parse_aggregate(&acc);
        close_paren();
        if (eskip || eerr != SS_OK) { return 0; }
        if (acc.count == 0) { fail(SS_E_DIV0); return 0; }
        return median_of(values, acc.count);
    }
    if (strcmp(word, "IF") == 0) {
```

Then add the test file `tests/test_median.c`:

<!-- new: tests/test_median.c -->
```c
/* Acceptance and unit tests of MEDIAN. Build: see the chapter. */
#include <stdio.h>
#include "sheet.c"

static int failures;

static void check(const char *name, int condition)
{
    if (!condition) {
        printf("FAIL %s\n", name);
        ++failures;
    }
}

/* Puts a formula in Z1, recalculates and returns its value. */
static double formula(const char *text)
{
    ss_set(25, 0, text);
    ss_recalc();
    return (double)ss_value(25, 0);
}

int main(void)
{
    int row;
    char text[8];

    ss_init();
    ss_set(0, 0, "3");                  /* A1..A5 = 3, 9, 1, label, 4 */
    ss_set(0, 1, "9");
    ss_set(0, 2, "1");
    ss_set(0, 3, "pears");
    ss_set(0, 4, "4");

    check("R1 odd count", formula("=MEDIAN(A1:A3)") == 3);
    check("R2 even count", formula("=MEDIAN(A1:A5)") == 3.5);
    check("R3 text and empty ignored", formula("=MEDIAN(A4,A2,A7)") == 9);
    formula("=MEDIAN(A4)");
    check("R4 no numbers", ss_error(25, 0) == SS_E_DIV0);
    check("R7 any case", formula("=median(A1:A3)") == 3);

    for (row = 0; row < 65; ++row) {    /* B1..B65 = 1..65 */
        sprintf(text, "%d", row + 1);
        ss_set(1, row, text);
    }
    check("R5 64 numbers work", formula("=MEDIAN(B1:B64)") == 32.5);
    formula("=MEDIAN(B1:B65)");
    check("R5 65 numbers fail", ss_error(25, 0) == SS_E_NUM);

    ss_set(2, 0, "=1/0");
    formula("=MEDIAN(C1,A1)");
    check("R6 errors pass on", ss_error(25, 0) == SS_E_DIV0);

    printf("%s\n", failures ? "tests failed" : "all tests passed");
    return failures != 0;
}
```

## Refactor

Look for repeated code and unclear names. Change, and run the tests after each change.

## Follow along

Then check it on DOS: compile the test with Open Watcom (`wcl -za99 -bt=dos -ml -i=src -fe=check.exe tests/test_median.c`)
and run `check.exe` in DOSBox.

## Exercises

1. Add a requirement R9: negative numbers sort correctly. Write the test first.
2. Why is `v[j - 1] > item` and not `>=` enough here?

## Common mistakes

- Writing all the code and then tests that agree with it.

## Further reading

Kent Beck, *Test-Driven Development: By Example*. Check that you have a current edition.

## Solutions

[Solutions for chapter 21](solutions/21-tdd.md).

[Previous chapter](20-unit-testing.md) | [Course index](README.md) | [Next chapter](22-test-doubles.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
