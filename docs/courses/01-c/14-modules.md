# 14. Modules: rules apart from drawing

## Goal

At the end you can split a program into rules, view and input, and use one set of rules with two different views.

## Words you need

- **Model**: the data and rules of a program.
- **View**: what shows the model to the user.
- **Controller**: what turns input into actions on the model.
- **Interface**: the functions that a module offers.
- **Coupling**: how much one part depends on another. Less is better.

## Depot Shift in three parts

| File | Part | Contents |
|---|---|---|
| `depot_engine.h` | model | the board, moves, undo, `solved()` |
| `depot_gfx.h` and `retro_art.h` | view | pictures and drawing |
| `main.c` | controller | the loop that reads keys and calls the model |

The model never draws. It knows nothing about pixels or keys. So the same rules also run in a **text** version, where
`main.c` shows the board with characters:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/depot_main.c -->
```c
#if RETRO_GRAPHICS
#include "game_sound.h"
#include "depot_gfx.h"
#else
#include "retro_game.h"
```

`#if` is handled by the **preprocessor**, before the compiler reads the code. The build chooses one of the two views.

### The patterns

- **Model and view**: you can change how the game looks without risking the rules.
- **Back end**: `retro_game.h` and `retro_gfx.h` are interfaces with one implementation per machine.

## A small design of your own

A counter with one model and two views:

<!-- program: counter/counter.h -->
```c
#ifndef CMS_COUNTER_H
#define CMS_COUNTER_H

typedef struct {
    int value;
    int limit;
} Counter;

void counter_init(Counter *counter, int limit);
int counter_up(Counter *counter);

#endif
```

<!-- program: counter/counter.c -->
```c
#include "counter.h"

void counter_init(Counter *counter, int limit)
{
    counter->value = 0;
    counter->limit = limit;
}

int counter_up(Counter *counter)
{
    if (counter->value >= counter->limit) {
        return 0;
    }
    ++counter->value;
    return 1;
}
```

<!-- program: counter/main.c -->
```c
#include <stdio.h>
#include "counter.h"

static void show_number(const Counter *counter)
{
    printf("%d of %d\n", counter->value, counter->limit);
}

static void show_bar(const Counter *counter)
{
    int i;

    for (i = 0; i < counter->value; ++i) {
        putchar('#');
    }
    putchar('\n');
}

int main(void)
{
    Counter counter;

    counter_init(&counter, 3);
    while (counter_up(&counter)) {
        show_number(&counter);
        show_bar(&counter);
    }
    return 0;
}
```

<!-- output: counter -->
```text
1 of 3
#
2 of 3
##
3 of 3
###
```

All the state is in a `Counter` that the caller owns. So a program can have many counters.

The games keep their state in `static` variables of the engine instead. That is simpler and small, but allows only one
game at a time. Choose what the program needs.

## Follow along

1. In a Depot Shift project, open `depot_engine.h`. Check that it includes no drawing header.
2. List the functions that `main.c` calls from the model.

## Exercises

1. **Count down.** Add `counter_down` to the module, with the same kind of result.
   *Check:* it returns 0 when the value is 0.
2. **A move count you can query.** Add `static unsigned long move_count(void)` to the model of Depot Shift that returns
   the number of moves, and use it in the view instead of the variable `moves`.
   *Check:* the build succeeds and the move line still works.
3. **Draw the parts.** Draw a picture of the files of one game and which file uses which.
   *Check:* no arrow goes from the engine to the drawing file.

[Solutions](solutions/14-modules.md)

## Common mistakes

- Printing from inside a rule function. Return a result and let the view print.
- A header that includes everything.
- Two modules that include each other.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
