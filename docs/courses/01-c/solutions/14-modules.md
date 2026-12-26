# Solutions for chapter 14

[Back to the chapter](../14-modules.md)

## 1. Count down

<!-- program: ch14/main.c -->
```c
#include <stdio.h>

typedef struct {
    int value;
} Counter;

static int counter_down(Counter *counter)
{
    if (counter->value <= 0) {
        return 0;
    }
    --counter->value;
    return 1;
}

int main(void)
{
    Counter counter = {1};
    int first = counter_down(&counter);
    int second = counter_down(&counter);

    printf("%d %d %d\n", first, second, counter.value);
    return 0;
}
```

<!-- output: ch14 -->
```text
1 0 0
```

## 2. A move count you can query

<!-- project: ch14 depot-shift+gfx dos-8088-hercules -->
<!-- edit: src/depot_engine.h -->
```c
static int solved(void)
{
```
```c
static unsigned long move_count(void)
{
    return moves;
}

static int solved(void)
{
```
<!-- edit: src/depot_gfx.h -->
```c
    sprintf(text, "MOVES %lu  PUSHES %lu", moves, pushes);
```
```c
    sprintf(text, "MOVES %lu  PUSHES %lu", move_count(), pushes);
```

## 3. Draw the parts

`main.c` uses the engine and the view. The view uses the engine and `retro_gfx.h`. The engine uses only the generated
level header. No arrow goes from the engine to the view.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
