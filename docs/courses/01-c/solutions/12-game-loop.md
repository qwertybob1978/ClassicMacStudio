# Solutions for chapter 12

[Back to the chapter](../12-game-loop.md)

## 1. A heavier world

Change `gravity` in the Data editor. In the small program, change `#define GRAVITY 3` to `5`: the height falls, because
the speed reaches 0 sooner.

## 2. Pause with another key

<!-- project: ch12 ember-ledges+gfx dos-8088-hercules -->
<!-- edit: src/main.c -->
```c
        case 'p': case 'P': paused = !paused; break;
```
```c
        case 'p': case 'P': case 'm': case 'M': paused = !paused; break;
```

## 3. Fixed steps

<!-- program: ch12/ticks.c -->
```c
#include <stdio.h>

int main(void)
{
    int speed = -38;
    int ticks = 0;

    while (speed < 0) {
        speed += 3;
        ++ticks;
    }
    printf("%d ticks\n", ticks);
    return 0;
}
```

<!-- output: ch12 -->
```text
13 ticks
```

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
