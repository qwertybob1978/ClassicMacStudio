# Solutions for chapter 8

[Back to the chapter](../08-pointers.md)

## 1. More undo

<!-- project: ch08 depot-shift+gfx dos-8088-hercules -->
<!-- edit: src/depot_engine.h -->
```c
#define DEPOT_UNDO 64
```
```c
#define DEPOT_UNDO 200
```

`history_head` and `history_count` are `unsigned char`, which holds 0 to 255. A larger ring needs a larger type.

## 2. Smallest and largest

<!-- program: ch08a/range.c -->
```c
#include <stdio.h>

static void range(const int *values, int count, int *low, int *high)
{
    int i;

    *low = values[0];
    *high = values[0];
    for (i = 1; i < count; ++i) {
        if (values[i] < *low) {
            *low = values[i];
        }
        if (values[i] > *high) {
            *high = values[i];
        }
    }
}

int main(void)
{
    static const int values[4] = {4, 9, -2, 7};
    int low;
    int high;

    range(values, 4, &low, &high);
    printf("%d %d\n", low, high);
    return 0;
}
```

<!-- output: ch08a -->
```text
-2 9
```

The function needs `count` of at least 1.

## 3. Redo

Keep a second count of steps that were taken back. A new `record` empties it.

<!-- program: ch08b/history.c -->
```c
#include <stdio.h>

#define HISTORY 4

static int steps[HISTORY];
static int head = 0;
static int count = 0;
static int undone = 0;

static void record(int step)
{
    steps[head] = step;
    head = (head + 1) % HISTORY;
    if (count < HISTORY) {
        ++count;
    }
    undone = 0;
}

static int take_back(int *step)
{
    if (count == 0) {
        return 0;
    }
    --count;
    ++undone;
    head = (head + HISTORY - 1) % HISTORY;
    *step = steps[head];
    return 1;
}

static int give_back(int *step)
{
    if (undone == 0) {
        return 0;
    }
    --undone;
    ++count;
    *step = steps[head];
    head = (head + 1) % HISTORY;
    return 1;
}

int main(void)
{
    int step = 0;

    record(1);
    record(2);
    record(3);
    take_back(&step);
    take_back(&step);
    if (give_back(&step)) {
        printf("%d\n", step);
    }
    return 0;
}
```

<!-- output: ch08b -->
```text
2
```

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
