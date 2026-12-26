# Solutions for chapter 15

[Back to the chapter](../15-testing-and-debugging.md)

## 1. Full history

Find a direction in which the worker can move freely, then move there and back, again and again. Then call
`undo_move` until it returns 0, and count.

<!-- project: ch15s depot-shift+gfx dos-8088-hercules -->
<!-- new: tests/history.c -->
```c
#include <stdio.h>
#include "depot_engine.h"

int main(void)
{
    static const int dx[4] = {0, 0, -1, 1};
    static const int dy[4] = {-1, 1, 0, 0};
    int i;
    int direction = -1;
    int undone = 0;

    load_level(0);
    for (i = 0; i < 4 && direction < 0; ++i) {
        if (move_worker(dx[i], dy[i])) {
            if (pushes == 0) {
                direction = i;
            }
            undo_move();
        }
    }
    if (direction < 0) {
        printf("no free square\n");
        return 1;
    }
    for (i = 0; i < 35; ++i) {
        move_worker(dx[direction], dy[direction]);
        move_worker(-dx[direction], -dy[direction]);
    }
    while (undo_move()) {
        ++undone;
    }
    printf("undone: %d\n", undone);
    return undone != DEPOT_UNDO;
}
```

It prints `undone: 64`.

## 2. Broken level data

`load_level` returns 0 as soon as it finds a second worker. A test can write a row with two `@` into the level data, or
you can copy the check into a small function and test that. The game then shows `INVALID LEVEL DATA`.

## 3. Find the bug

When `n` is 0 the function divides by zero. Return early: `if (n <= 0) return 0;` and say in a comment that the average
of an empty list is 0.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
