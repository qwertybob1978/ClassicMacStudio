# Solutions for chapter 3

[Back to the chapter](../03-values-and-types.md)

## 1. A richer bottom row

In `src/arcade_engine.h`, change the last number:

<!-- project: ch03 starfall-guard+gfx dos-8088-hercules -->
<!-- edit: src/arcade_engine.h -->
```c
        arc_score += (idx / ARC_COLS) == 0 ? 30 : (idx / ARC_COLS) < 3 ? 20 : 10;
```
```c
        arc_score += (idx / ARC_COLS) == 0 ? 30 : (idx / ARC_COLS) < 3 ? 20 : 15;
```

## 2. Five lives

No code changes. The table value goes into the generated header, and `arc_reset` reads it with
`arc_lives = tuning[0].lives;`. The editor allows values from 1 to 9.

## 3. A countdown that stops

`n` is unsigned, so `n >= 0` is always true. After 0 it wraps to 255. Use a signed type, or test before you subtract:

<!-- program: ch03/count.c -->
```c
#include <stdio.h>

int main(void)
{
    int n;

    for (n = 3; n >= 0; n--) {
        printf("%d\n", n);
    }
    return 0;
}
```

<!-- output: ch03 -->
```text
3
2
1
0
```

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
