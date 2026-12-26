# 23. Integration testing

## Goal

At the end you can test that two parts that each work also work together.

## Words you need

- **Integration test**: checks the connection between parts.
- **Interface**: what the parts agree on.

## Explanation

The level editor writes a table; the game reads it. Each part may be right and the agreement still broken. This test loads
every exported level into the engine and checks the agreement:

<!-- project: levels depot-shift dos-8088-hercules -->
<!-- new: tests/test_levels.c -->
```c
/* Integration test: the level table that the editor exports must fit what the engine needs. */
#include <stdio.h>
#include <string.h>
#include "depot_engine.h"

int main(void)
{
    int failures = 0;
    int level;

    for (level = 0; level < LEVELS_COUNT; ++level) {
        const char *rows[7];
        int workers = 0;
        int crates = 0;
        int goals = 0;
        int y, x;

        rows[0] = levels[level].r0;
        rows[1] = levels[level].r1;
        rows[2] = levels[level].r2;
        rows[3] = levels[level].r3;
        rows[4] = levels[level].r4;
        rows[5] = levels[level].r5;
        rows[6] = levels[level].r6;
        for (y = 0; y < DEPOT_HEIGHT; ++y) {
            if (strlen(rows[y]) != DEPOT_WIDTH) {
                printf("FAIL %s: row %d has the wrong length\n", levels[level].name, y);
                ++failures;
            }
            for (x = 0; rows[y][x] != '\0'; ++x) {
                char c = rows[y][x];

                workers += c == '@' || c == '+';
                crates += c == '$' || c == '*';
                goals += c == '.' || c == '*' || c == '+';
            }
        }
        if (workers != 1 || crates != goals || crates == 0) {
            printf("FAIL %s: %d workers, %d crates, %d goals\n",
                   levels[level].name, workers, crates, goals);
            ++failures;
        }
        if (load_level((unsigned char)level) == 0) {
            printf("FAIL %s: the engine refuses the level\n", levels[level].name);
            ++failures;
        }
    }
    printf("%d levels checked, %d faults\n", LEVELS_COUNT, failures);
    return failures != 0;
}
```

Another interface is the serial link of RetroLink between the IDE and a PC; its test sends a file to DOSBox over a
simulated null modem cable (`RetroLinkEmulatorTests`).

## Saving and loading (R8)

For the spreadsheet, the interface is the file format. Test: set values and a `MEDIAN` formula, `ss_save` to a file,
`ss_clear_all`, `ss_load`, recalculate and compare.

## Follow along

Run the level test in a **Depot Shift** project. Then remove a goal from a level in `src/depot_data.h` and run it again.

## Exercises

1. Write the R8 test. **Check:** it fails when you skip `ss_load`.
2. Name an interface in the IDE whose two sides are written in different languages.

## Common mistakes

- Testing both sides only with their own assumptions.

## Solutions

[Solutions for chapter 23](solutions/23-integration.md).

[Previous chapter](22-test-doubles.md) | [Course index](README.md) | [Next chapter](24-system-testing.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
