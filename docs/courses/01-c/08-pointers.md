# 8. Pointers

## Goal

At the end you can explain what a pointer is, pass pointers to functions, and follow the undo feature of a puzzle game.

## Words you need

- **Address**: the number of a place in memory.
- **Pointer**: a variable that holds an address.
- **Dereference**: use the value at the address, written `*p`.

## The idea

```c
int lives = 3;
int *p = &lives;    /* p holds the address of lives */

*p = 2;             /* changes lives */
```

- `&lives` means "the address of `lives`".
- `int *p` means "`p` points to an `int`".
- `*p` means "the thing that `p` points to".

A pointer that points nowhere is `NULL`. Using `*p` when `p` is `NULL` or has no valid value is a serious fault. Under
DOS nothing stops you: the program may crash, or change something else.

## Why pointers

C copies arguments. A function that should change the caller's variable needs its address:

<!-- program: swap/swap.c -->
```c
#include <stdio.h>

static void swap(int *a, int *b)
{
    int keep = *a;

    *a = *b;
    *b = keep;
}

int main(void)
{
    int left = 1;
    int right = 2;

    swap(&left, &right);
    printf("%d %d\n", left, right);
    return 0;
}
```

<!-- output: swap -->
```text
2 1
```

Also, a large thing is not copied: you pass its address. The name of an array, used in an expression, is the address of
its first element. So `p = scores;` and `p[2]` both work.

## Depot Shift: a pointer to one level

The levels are an array of structures. `load_level` makes a pointer to the one it wants:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/depot_engine.h -->
```c
static int load_level(unsigned char index)
{
    const levels_row *level = &levels[index];
```

`level->r0` is the same as `(*level).r0`. The word `const` says that the function reads the level and does not change
it.

## Depot Shift: undo

Each move is stored in a small structure:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/depot_engine.h -->
```c
typedef struct {
    unsigned char player_before, crate_after;
} DepotMove;
```

and added to an array that is used as a **ring**: when the end is reached, writing starts again at the beginning.

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/depot_engine.h -->
```c
    history[history_head].player_before = player;
    history[history_head].crate_after = destination;
    history_head = (history_head + 1) % DEPOT_UNDO;
    if (history_count < DEPOT_UNDO) ++history_count;
```

`undo_move` reads the last entry, moves the worker and the crate back, and reduces the counts. `DEPOT_UNDO` is 64, so
you can take back the last 64 moves.

### The pattern: command history

A **design pattern** is a named solution to a common design problem. Here it is **command history**: store what was done
in a form that can be reversed. Store only what is needed to reverse it: two bytes, not a copy of the board. Text editors
and drawing programs use the same idea.

## A small history of your own

<!-- program: history/history.c -->
```c
#include <stdio.h>

#define HISTORY 4

static int steps[HISTORY];
static int head = 0;
static int count = 0;

static void record(int step)
{
    steps[head] = step;
    head = (head + 1) % HISTORY;
    if (count < HISTORY) {
        ++count;
    }
}

static int take_back(int *step)
{
    if (count == 0) {
        return 0;
    }
    --count;
    head = (head + HISTORY - 1) % HISTORY;
    *step = steps[head];
    return 1;
}

int main(void)
{
    int step;
    int i;

    for (i = 1; i <= 6; ++i) {
        record(i);
    }
    while (take_back(&step)) {
        printf("%d\n", step);
    }
    return 0;
}
```

<!-- output: history -->
```text
6
5
4
3
```

Six steps were recorded in four places, so steps 1 and 2 are gone. `take_back` returns 0 or 1 and writes the step through
the pointer.

## Follow along

1. Create a **Depot Shift (graphics)** project (Hercules profile). Build and play.
2. Make a move and press `U`. The worker goes back.

## Exercises

1. **More undo.** Allow 200 moves of undo. Change one number in `src/depot_engine.h`.
   *Check:* build. Why must the number be at most 255?
2. **Smallest and largest.** Write `void range(const int *values, int count, int *low, int *high)`. Test it with
   `{4, 9, -2, 7}`.
   *Check:* it prints `-2 9`.
3. **Redo.** Extend the small history program with `give_back`, which returns the last step taken back.
   *Check:* take back two steps, give back one, and print it.

[Solutions](solutions/08-pointers.md)

## Common mistakes

- Returning the address of a local variable. The variable is gone when the function ends.
- `int *a, b;` makes `a` a pointer and `b` a plain `int`.
- Confusing `*p++` (move the pointer) with `(*p)++` (add one to the value).

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
