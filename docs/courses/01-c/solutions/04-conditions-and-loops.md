# Solutions for chapter 4

[Back to the chapter](../04-conditions-and-loops.md)

## 1. Total of a hand

<!-- program: ch04a/hand.c -->
```c
#include <stdio.h>

int main(void)
{
    int cards[3] = {11, 11, 9};
    int total = 0;
    int aces = 0;
    int i;

    for (i = 0; i < 3; ++i) {
        total += cards[i];
        if (cards[i] == 11) {
            ++aces;
        }
    }
    while (total > 21 && aces > 0) {
        total -= 10;
        --aces;
    }
    printf("total %d\n", total);
    return 0;
}
```

<!-- output: ch04a -->
```text
total 21
```

## 2. The soft 17

<!-- project: ch04 twentyone-table+gfx dos-8088-hercules -->
<!-- edit: src/twentyone_engine.h -->
```c
    while (bj_total(1) < TWENTYONE_RULE_DEALER_STANDS) bj_give(1);
```
```c
    while (bj_total(1) < TWENTYONE_RULE_DEALER_STANDS ||
           (bj_total(1) == TWENTYONE_RULE_DEALER_STANDS && bj_soft(1))) {
        bj_give(1);
    }
```

The new condition has two parts joined by `||`. The loop continues when either part is true. `bj_soft` is defined
above this function, so the compiler already knows it.

## 3. Count the divisible

<!-- program: ch04b/three.c -->
```c
#include <stdio.h>

int main(void)
{
    int n;

    for (n = 1; n <= 30; ++n) {
        if (n % 3 == 0) {
            printf("%d three\n", n);
        } else {
            printf("%d\n", n);
        }
    }
    return 0;
}
```

A number can be divided by 3 when the remainder is 0.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
