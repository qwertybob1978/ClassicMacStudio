# 3. Values and types on a 16-bit machine

## Goal

At the end you can choose a type for a number, explain why a value can "wrap around", and change the scoring of a game.

## Words you need

- **Variable**: a named place in memory that holds a value.
- **Type**: what kind of value a variable holds, and so how many bytes it needs.
- **Bit**: the smallest piece of memory, `0` or `1`. A **byte** is 8 bits.
- **16-bit machine**: a computer whose normal working size is 16 bits. The DOS computers in this course are 16-bit.
- **Signed** types can hold negative numbers. **Unsigned** types cannot.

## Sizes

| Type | Bytes under 16-bit DOS | Range |
|---|---|---|
| `unsigned char` | 1 | 0 to 255 |
| `signed char` | 1 | -128 to 127 |
| `int` | 2 | -32,768 to 32,767 |
| `unsigned int` | 2 | 0 to 65,535 |
| `long` | 4 | about -2,147 million to 2,147 million |
| `unsigned long` | 4 | 0 to about 4,294 million |

On a modern PC, `int` usually has 4 bytes. That is why the same program can behave differently on the two machines.
Ask the compiler with `sizeof`:

<!-- program: sizes/sizes.c dos -->
```c
#include <limits.h>
#include <stdio.h>

int main(void)
{
    printf("char %u\n", (unsigned)sizeof(char));
    printf("int %u\n", (unsigned)sizeof(int));
    printf("long %u\n", (unsigned)sizeof(long));
    printf("INT_MAX %d\n", INT_MAX);
    printf("UINT_MAX %u\n", UINT_MAX);
    printf("LONG_MAX %ld\n", LONG_MAX);
    return 0;
}
```

Under DOS it prints:

<!-- output: sizes -->
```text
char 1
int 2
long 4
INT_MAX 32767
UINT_MAX 65535
LONG_MAX 2147483647
```

Each `%` code in `printf` must fit the type: `%d` for `int`, `%u` for `unsigned int`, `%ld` for `long` and `%lu` for
`unsigned long`. A wrong code prints nonsense.

## Wrapping around

An unsigned value that passes its largest value starts again at 0. Going below 0 gives the largest value. This is
defined in C, but it is often not what you want.

<!-- program: wrap/wrap.c -->
```c
#include <stdio.h>

int main(void)
{
    unsigned char lives = 0;
    unsigned char level = 255;

    lives--;
    level++;
    printf("lives %u\n", (unsigned)lives);
    printf("level %u\n", (unsigned)level);
    return 0;
}
```

<!-- output: wrap -->
```text
lives 255
level 0
```

For **signed** types, going past the limit is an error in your program. C does not promise any result. Avoid it.

## In the game

Starfall Guard is a shooting game. Its rules keep the score and the lives in these variables:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/arcade_engine.h -->
```c
static unsigned long arc_score, arc_seed = 4242ul;
static unsigned char arc_lives, arc_wave, arc_dirty;
```

- The score is an `unsigned long`, because a score can easily pass 65,535.
- The lives are an `unsigned char`: one byte is enough.
- `ul` after `4242` means that this constant is an `unsigned long`.

When the cannon is hit, the program takes one life away, but only if there is a life to take:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/arcade_engine.h -->
```c
    if (arc_lives) --arc_lives;
```

`--arc_lives` subtracts one. The test `if (arc_lives)` is true when the value is not 0. Without it, `arc_lives` would
wrap from 0 to 255.

The points for a hit depend on the row of the invader:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/arcade_engine.h -->
```c
        arc_score += (idx / ARC_COLS) == 0 ? 30 : (idx / ARC_COLS) < 3 ? 20 : 10;
```

`+=` adds to the variable. `idx / ARC_COLS` gives the row number, because `/` between whole numbers throws away the
rest. `a ? b : c` means: if `a` is true then `b`, else `c`. So the top row is worth 30, the two middle rows 20 and the
bottom row 10.

## Follow along

1. Create a new **Starfall Guard (graphics)** project with the Hercules profile, as in chapter 1. Build and run it.
2. Move with `A` and `D`, stop with `S`, fire with the space bar.
3. In the game, shoot one invader of the bottom row. The score shows 10.

## Exercises

1. **A richer bottom row.** Make an invader of the bottom row worth 15 points instead of 10. Change `src/arcade_engine.h`.
   *Check:* your first hit on the bottom row shows a score of 15.
2. **Five lives.** Do not change code. Open `assets/data/arcade.cmdata` in the **Data** editor. In the table `tuning`,
   set `lives` to 5, save, then build. The IDE writes the header `arcade_data.h` from the table.
   *Check:* the game starts with 5 lives.
3. **A countdown that stops.** This loop never ends. Explain why, then repair it in a small program of your own:

   ```c
   unsigned char n;
   for (n = 3; n >= 0; n--) {
       printf("%u\n", (unsigned)n);
   }
   ```

   A `for` loop repeats code; chapter 4 explains it. *Check:* your program prints 3, 2, 1, 0 and then ends.

[Solutions](solutions/03-values-and-types.md)

## Common mistakes

- Using `int` for a value that can pass 32,767. It works on your PC and fails under DOS.
- Testing an unsigned value with `< 0` or `>= 0`. The answer is always the same.
- Printing a `long` with `%d`.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
