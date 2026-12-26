# 5. Functions and header files

## Goal

At the end you can write functions with parameters and results, split them into a module, and change a slot machine.

## Words you need

- **Parameter**: a name in a function that receives a value from the caller.
- **Argument**: the value the caller gives.
- **Return value**: the result the function gives back.
- **Module**: a header file and a source file that belong together.
- **Local variable**: a variable inside a function. It exists only while the function runs.

## A function

```c
static int clamp(int value, int low, int high)
{
    if (value < low) {
        value = low;
    } else if (value > high) {
        value = high;
    }
    return value;
}
```

- `int` before the name is the type of the result.
- The three names in brackets are parameters.
- `static` means: only this source file may use this function.
- C gives the function a **copy** of each argument. Changing `value` does not change the caller's variable.

## The helpers of Lucky Reels

Lucky Reels is a slot machine with three reels. Its rules are a few small functions, each with one job:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/reels_engine.h -->
```c
static unsigned char reel_symbol(unsigned char reel, unsigned char stop)
{
    stop = (unsigned char)(stop % REELS_STOPS);
    return reel == 0 ? strips[stop].reel1 : reel == 1 ? strips[stop].reel2 : strips[stop].reel3;
}
```

`reel_symbol` answers one question: which symbol is at this stop of this reel? The line with `%` makes sure that a stop
past the end starts again at 0.

A function can give back more than one result through a **pointer** (chapter 8 explains pointers). Here the function
returns the payout factor and also stores which kind of win it was in `kind`:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/reels_engine.h -->
```c
static unsigned reels_multiplier(const unsigned char *line, unsigned char *kind)
{
    const pays_row *row = pay_row(line[0]);
    *kind = 0;
    if (line[0] == line[1] && line[1] == line[2]) { *kind = 3; return row->three; }
    if (line[0] == line[1] && row->two) { *kind = 2; return row->two; }
    if (row->one) { *kind = 1; return row->one; }
    return 0;
}
```

Each `return` leaves the function at once. So the order matters: three equal symbols are tested first.

## Splitting into a module

A module has a header that says **what** and a source file that says **how**.

<!-- program: money/money.h -->
```c
#ifndef CMS_MONEY_H
#define CMS_MONEY_H

int money_clamp(int value, int low, int high);

#endif
```

<!-- program: money/money.c -->
```c
#include "money.h"

int money_clamp(int value, int low, int high)
{
    if (value < low) {
        value = low;
    } else if (value > high) {
        value = high;
    }
    return value;
}
```

<!-- program: money/main.c -->
```c
#include <stdio.h>
#include "money.h"

int main(void)
{
    printf("%d\n", money_clamp(3, 1, 5));
    printf("%d\n", money_clamp(-2, 1, 5));
    printf("%d\n", money_clamp(99, 1, 5));
    return 0;
}
```

<!-- output: money -->
```text
3
1
5
```

The name starts with `money_`, so anyone who reads a call knows which module it belongs to. This is a rule of the
[coding standard](../../coding-standard.md).

## Follow along

1. Create a **Lucky Reels (graphics)** project (Hercules profile), build and play.
2. Open `assets/data/reels.cmdata` in the **Data** editor. The table `pays` holds the payouts. The table `strips` holds
   the three reels. Change the payout of `SEVEN`, save and build.

## Exercises

1. **A better cherry.** In the `pays` table, make two cherries pay 5 instead of 4.
   *Check:* two cherries on the line pay 5 times your bet.
2. **A doubled jackpot.** Do it in code instead: in `reels_multiplier`, give twice the payout for three equal symbols.
   *Check:* build; a three-of-a-kind win is twice as high as before.
3. **A module of your own.** Add `int money_add(int credits, int win)` to the `money` module. It never gives more than
   30,000. Test it with `credits` 29,990 and `win` 50.
   *Check:* it prints `30000`. Think about why `credits + win` must be calculated in a `long`.

[Solutions](solutions/05-functions-and-headers.md)

## Common mistakes

- A function without a `return` on some path, when it promises a result.
- Changing a parameter and expecting the caller's variable to change.
- Writing a function's body in a header that two source files include. The linker then finds it twice. Put only the
  declaration in the header, or mark the function `static`.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
