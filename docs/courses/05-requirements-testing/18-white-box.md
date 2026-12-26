# 18. White box design: statement and branch coverage

## Goal

At the end you can design tests from the code and measure what they reach.

## Words you need

- **White box**: tests made from the structure of the code.
- **Statement coverage**: which lines ran. **Branch coverage**: which directions of each decision ran.

## Explanation

Flip Fields gives each square a weight for the computer player: corner, the square diagonal to a corner, the squares next
to a corner on the edge, other edges, and the middle. The function `flip_weight` in `src/flip_engine.h` has one `if` for
each. A test for each path covers all branches:

<!-- project: flip flip-fields dos-8088-hercules -->
<!-- new: tests/test_flip.c -->
```c
/* White box tests of flip_weight: one test for each path through the function. */
#include <stdio.h>
#include "flip_engine.h"

static int failures;

static void check(const char *name, int column, int row, int expected)
{
    int actual = flip_weight((unsigned char)(row * FLIP_N + column));

    if (actual != expected) {
        printf("FAIL %s: got %d, expected %d\n", name, actual, expected);
        ++failures;
    }
}

int main(void)
{
    check("corner", 0, 0, FLIP_RULE_CORNER);
    check("square diagonal to a corner", 1, 1, FLIP_RULE_X_SQUARE);
    check("next to a corner, on an edge", 1, 0, FLIP_RULE_C_SQUARE);
    check("next to a corner, other way", 0, 6, FLIP_RULE_C_SQUARE);
    check("edge", 3, 0, FLIP_RULE_EDGE);
    check("middle", 3, 3, 1);

    printf("%s\n", failures ? "tests failed" : "all tests passed");
    return failures != 0;
}
```

Full coverage does not mean correct. These tests use the constants of the rules file; if a constant is wrong, they still
pass.

## Follow along

Run the test as in chapter 17. To measure coverage with gcc, add `--coverage`, run the program and then run `gcov` on the
test file.

## Exercises

1. Delete the last test. Which statement no longer runs?
2. In the condition `(ex && ny) || (ey && nx)`, which of the two parts do the tests cover?

## Common mistakes

- Aiming for a percentage instead of for faults.

## Solutions

[Solutions for chapter 18](solutions/18-white-box.md).

[Previous chapter](17-black-box.md) | [Course index](README.md) | [Next chapter](19-static-testing.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
