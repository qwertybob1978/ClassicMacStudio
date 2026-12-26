# 17. Black box design: classes, boundaries, tables, states

## Goal

At the end you can choose a few test cases that stand for many.

## Words you need

- **Black box**: tests made from the specification, without looking inside.
- **Equivalence class**: a group of inputs that should be treated the same.
- **Boundary value**: a value at the edge of a class.

## Explanation

- **Classes**: card ranks of Twenty-One: ace; 2 to 9; 10 to king. One test from each.
- **Boundaries**: faults like edges: 9 and 10; a total of 21 and 22; 64 and 65 numbers.
- **Decision table**: list the conditions and the expected action for each combination.
- **State transitions**: draw states and events; test each arrow, and the arrows that must not exist (a window that is
  closed cannot be minimised).

## Card values

These tests use only the rules in the [manual](../../games/types/cards/blackjack/twentyone-table.md) and the names of the
functions:

<!-- project: cards twentyone-table dos-8088-hercules -->
<!-- new: tests/test_cards.c -->
```c
/* Black box tests of the card values of Twenty-One. */
#include <stdio.h>
#include "twentyone_engine.h"

static int failures;

static void check(const char *name, int actual, int expected)
{
    if (actual != expected) {
        printf("FAIL %s: got %d, expected %d\n", name, actual, expected);
        ++failures;
    }
}

/* A hand of "count" cards of the given ranks (0 = ace, 9 = ten, 12 = king). */
static int total_of(int count, int first, int second, int third)
{
    hand[0][0] = (unsigned char)first;
    hand[0][1] = (unsigned char)second;
    hand[0][2] = (unsigned char)third;
    hand_size[0] = (unsigned char)count;
    return bj_total(0);
}

int main(void)
{
    /* one value from each class, and the borders of the classes */
    check("ace", bj_value(0), 11);
    check("two", bj_value(1), 2);
    check("nine", bj_value(8), 9);
    check("ten", bj_value(9), 10);
    check("king", bj_value(12), 10);
    check("ace of the next suit", bj_value(13), 11);

    /* hands around the limit of 21 */
    check("empty hand", total_of(0, 0, 0, 0), 0);
    check("ace and king", total_of(2, 0, 12, 0), 21);
    check("two aces", total_of(2, 0, 13, 0), 12);
    check("ace, nine, ace", total_of(3, 0, 8, 13), 21);
    check("ace, king, two", total_of(3, 0, 12, 1), 13);
    check("king, queen, two", total_of(3, 12, 11, 1), 22);

    printf("%s\n", failures ? "tests failed" : "all tests passed");
    return failures != 0;
}
```

## Follow along

Make a **Twenty-One Table** (text) project. Save the file as `tests/test_cards.c`. Compile it with gcc:
`gcc -std=gnu99 -I src -o test.exe tests/test_cards.c`, then run `test.exe`.

## Exercises

1. Make a decision table for the result of a round: your total, dealer total, more than 21.
2. Draw the states of the betting, playing and end of a session.

## Common mistakes

- Testing three values from the same class and none at the edge.

## Further reading

Myers, Sandler and Badgett, *The Art of Software Testing*. Check that you have a current edition.

## Solutions

[Solutions for chapter 17](solutions/17-black-box.md).

[Previous chapter](16-levels-types.md) | [Course index](README.md) | [Next chapter](18-white-box.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
