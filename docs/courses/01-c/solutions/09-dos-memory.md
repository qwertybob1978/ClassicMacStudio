# Solutions for chapter 9

[Back to the chapter](../09-dos-memory.md)

## 1. Another pair

`0xA000:0x0000` and `0x9FFF:0x0010` are both address `0xA0000`, because `0x9FFF x 16 + 0x10 = 0xA0000`.

## 2. A row of stars

<!-- program: ch09/stars.c dos -->
```c
#include <i86.h>
#include <stdio.h>

#define COLUMNS 80

int main(void)
{
    unsigned char __far *screen = (unsigned char __far *)MK_FP(0xB800u, 0);
    int column;
    int seen = 0;

    for (column = 0; column < COLUMNS; ++column) {
        screen[column * 2] = '*';
    }
    for (column = 0; column < COLUMNS; ++column) {
        if (screen[column * 2] == '*') {
            ++seen;
        }
    }
    printf("\n%d\n", seen);
    return 0;
}
```

Each character uses two bytes, so the index is `column * 2`.

## 3. Too big

The two arrays together are 80,000 bytes. All near data must fit in one segment of 64 KB, so the linker reports that the
data segment is too large. Use the large model, or keep one array far with `__far`, or make the arrays smaller.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
