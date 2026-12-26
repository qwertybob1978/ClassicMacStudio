# 15. Testing and debugging

## Goal

At the end you can write a test for the rules of a game, run it under DOS, and find a fault step by step.

## Words you need

- **Test**: a program, or a set of steps, that checks that the code does what it should.
- **Assertion**: a statement that must be true, checked by the program.
- **Bug**: a fault in a program. **Debug**: find and remove it.

## Test the rules, not the screen

Because the rules of Depot Shift do not draw (chapter 14), a test can call them directly. The level data comes from
`depot_data.h`, which the build writes. The test below loads the first level and checks what must be true whatever the
level looks like:

<!-- project: ch15 depot-shift+gfx dos-8088-hercules -->
<!-- new: tests/rules.c -->
```c
#include <stdio.h>
#include "depot_engine.h"

static int failures = 0;

static void check(int condition, const char *name)
{
    if (!condition) {
        printf("FAIL: %s\n", name);
        ++failures;
    }
}

int main(void)
{
    static const int dx[4] = {0, 0, -1, 1};
    static const int dy[4] = {-1, 1, 0, 0};
    int i;
    unsigned char start;

    check(load_level(0) == 1, "level 1 loads");
    check(moves == 0 && pushes == 0, "counters start at 0");
    check(!solved(), "a new level is not solved");
    check(undo_move() == 0, "nothing to undo at the start");
    start = player;
    for (i = 0; i < 4; ++i) {
        if (move_worker(dx[i], dy[i])) {
            check(player != start, "a move changes the square");
            check(undo_move() == 1, "a move can be undone");
            check(player == start && moves == 0, "undo restores the start");
        }
    }
    printf("failures: %d\n", failures);
    return failures != 0;
}
```

Build and run it from the project folder:

```bat
wcl -bt=dos -ml -za99 -i=src -fe=rules.exe tests\rules.c
```

Then run `rules` in DOSBox. It prints `failures: 0`. The program returns 1 when a check fails, so a script can see it.

The **Tests** pane of the IDE (**Window > Editors > Tests**) goes further: it plays the whole game with key scripts, on
your PC. It needs the GCC compiler; see the [user manual](../../userManual.md#7-game-tests-tests-pane).

## Good tests

- Test one thing per check, and name it.
- Test the edges: the first and last level, an empty history, a full history.
- A test must fail when the code is wrong. Break the code once, to see that the test notices.

## Debugging, step by step

1. **Reproduce** the fault. Find the shortest list of steps that shows it.
2. **Narrow** it down. Which part is wrong: input, rule or drawing?
3. **Look**: add a `printf` that shows the values. In graphics mode, write to a file instead.
4. **Change one thing**, and try again.
5. **Keep the test** that showed the fault, so it cannot come back unnoticed.

The compiler warnings are your first tool. Build with `-wx`.

## Follow along

1. Create the folder `tests` in a Depot Shift project, save the program above as `rules.c`, build it and run it.
2. Break the rule: in `depot_engine.h`, remove the line `--moves;` from `undo_move`. Run the test again. Then put the
   line back.

## Exercises

1. **Full history.** Make 70 moves back and forth, and check that you can undo exactly 64.
   *Check:* the 65th call of `undo_move` returns 0. (This needs a level where two moves are possible in a row.)
2. **Broken level data.** Read `load_level`. What does it return for a level with two workers? Describe a test.
3. **Find the bug.** Why does this function fail for an empty list?

   ```c
   int average(const int *v, int n) { int i, s = 0; for (i = 0; i < n; ++i) s += v[i]; return s / n; }
   ```

[Solutions](solutions/15-testing-and-debugging.md)

## Common mistakes

- Testing only the normal case.
- A test that depends on the result of an earlier test.
- Changing the code until the test is quiet, without understanding why it failed.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
