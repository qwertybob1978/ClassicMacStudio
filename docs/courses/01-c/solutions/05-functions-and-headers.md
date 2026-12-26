# Solutions for chapter 5

[Back to the chapter](../05-functions-and-headers.md)

## 1. A better cherry

No code changes. The table value goes into the generated header `reels_data.h` at the next build.

## 2. A doubled jackpot

<!-- project: ch05 lucky-reels+gfx dos-8088-hercules -->
<!-- edit: src/reels_engine.h -->
```c
    if (line[0] == line[1] && line[1] == line[2]) { *kind = 3; return row->three; }
```
```c
    if (line[0] == line[1] && line[1] == line[2]) {
        *kind = 3;
        return row->three * 2u;
    }
```

## 3. A module of your own

<!-- program: ch05/money.h -->
```c
#ifndef CMS_MONEY_H
#define CMS_MONEY_H

int money_add(int credits, int win);

#endif
```

<!-- program: ch05/money.c -->
```c
#include "money.h"

#define MONEY_LIMIT 30000

int money_add(int credits, int win)
{
    long sum = (long)credits + win;

    if (sum > MONEY_LIMIT) {
        sum = MONEY_LIMIT;
    }
    return (int)sum;
}
```

<!-- program: ch05/main.c -->
```c
#include <stdio.h>
#include "money.h"

int main(void)
{
    printf("%d\n", money_add(29990, 50));
    return 0;
}
```

<!-- output: ch05 -->
```text
30000
```

Under DOS an `int` holds at most 32,767. `29990 + 50` still fits, but larger values would not. Calculating in a `long`
is safe for all inputs.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
