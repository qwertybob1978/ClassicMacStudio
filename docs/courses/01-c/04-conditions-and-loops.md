# 4. Conditions and loops

## Goal

At the end you can make a program choose between actions and repeat work, and you can change a rule of a card game.

## Words you need

- **Condition**: an expression that is true or false. In C, 0 is false and every other value is true.
- **Loop**: code that runs again and again while a condition holds.
- **Operator**: a sign that does something with values, such as `+`, `==` or `&&`.

## Conditions

```c
if (score > 100) {
    printf("Well done\n");
} else {
    printf("Try again\n");
}
```

| Operator | Meaning |
|---|---|
| `==` `!=` | equal, not equal |
| `<` `<=` `>` `>=` | smaller and larger |
| `&&` `||` `!` | and, or, not |

A single `=` stores a value. A double `==` compares. Mixing them up is a classic mistake. The compiler warns when you
write `if (x = 3)`.

`condition ? a : b` chooses between two values. Twenty-One Table uses it for the value of a card:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/twentyone_engine.h -->
```c
static unsigned char bj_value(unsigned char card)
{
    unsigned char rank = (unsigned char)(card % BJ_RANKS);
    return rank == 0 ? 11 : rank >= 9 ? 10 : (unsigned char)(rank + 1);
}
```

`%` gives the remainder of a division. The cards are numbered 0, 1, 2 and so on, and there are 13 ranks. So
`card % 13` is the rank: 0 is the ace, 9 to 12 are the ten, jack, queen and king.

## Loops

A `for` loop has three parts: start, condition and step.

```c
for (i = 0; i < 5; ++i) {
    printf("%d\n", i);
}
```

A `while` loop has only a condition. Twenty-One uses both. First it adds up the cards. Then, while the total is too high
and there is an ace counted as 11, it counts that ace as 1:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/twentyone_engine.h -->
```c
    for (i = 0; i < hand_size[who]; ++i) {
        total = (unsigned char)(total + bj_value(hand[who][i]));
        if (bj_value(hand[who][i]) == 11) ++aces;
    }
    while (total > 21 && aces) {
        total = (unsigned char)(total - 10);
        --aces;
    }
```

`(unsigned char)` is a **cast**: it converts a value to another type. The sum of two `unsigned char` values is an `int`
in C, and the cast puts it back.

The dealer's turn is one line with a loop:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/twentyone_engine.h -->
```c
    while (bj_total(1) < TWENTYONE_RULE_DEALER_STANDS) bj_give(1);
```

The number `TWENTYONE_RULE_DEALER_STANDS` comes from the rules file `assets/rules/twentyone.cmrules`. It is 17.

## Try it in a small program

This program prints the value of each rank. Build it with `wcl`, as in chapter 2.

<!-- program: values/values.c -->
```c
#include <stdio.h>

int main(void)
{
    int rank;
    int value;

    for (rank = 0; rank < 13; ++rank) {
        value = rank == 0 ? 11 : rank >= 9 ? 10 : rank + 1;
        printf("rank %2d is worth %2d\n", rank, value);
    }
    return 0;
}
```

<!-- output: values -->
```text
rank  0 is worth 11
rank  1 is worth  2
rank  2 is worth  3
rank  3 is worth  4
rank  4 is worth  5
rank  5 is worth  6
rank  6 is worth  7
rank  7 is worth  8
rank  8 is worth  9
rank  9 is worth 10
rank 10 is worth 10
rank 11 is worth 10
rank 12 is worth 10
```

`%2d` prints a number in at least 2 places, so the columns line up.

## Follow along

1. Create a **Twenty-One Table (graphics)** project (Hercules profile). Build, run and play a few hands. The screen
   tells you which keys to press.
2. Open `assets/rules/twentyone.cmrules` in the **Rules** editor. Change the starting chips, build, and see the result.

## Exercises

1. **Total of a hand.** Write a program with the card values `{11, 11, 9}` in an array (a list; see chapter 6). Use the
   two loops above to find the total.
   *Check:* the total is 21.
2. **The soft 17.** Many casinos make the dealer take another card on a "soft 17": a total of 17 with an ace counted as
   11. The game already has a function `bj_soft` that tells if a hand is soft. Change the dealer's loop in
   `src/twentyone_engine.h`.
   *Check:* the build succeeds; in play, a dealer with an ace and a 6 takes another card.
3. **Count the divisible.** Print the numbers 1 to 30. After each number that can be divided by 3, print `three`.
   *Check:* `three` appears ten times.

[Solutions](solutions/04-conditions-and-loops.md)

## Common mistakes

- `if (a = b)` instead of `if (a == b)`.
- A `;` right after `for (...)` or `if (...)`. It makes an empty body.
- A loop whose condition never becomes false. Press `Ctrl` + `F9` to close DOSBox.
- Counting from 1 to the size of an array. C counts from 0.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
