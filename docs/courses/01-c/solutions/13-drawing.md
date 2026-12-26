# Solutions for chapter 13

[Back to the chapter](../13-drawing.md)

## 1 and 3. A frame and a diagonal

<!-- program: ch13/frame.c -->
```c
#include <stdio.h>
#include <string.h>

#define W 8
#define H 5

static char screen[H][W + 1];

static void clear(void)
{
    int y;

    for (y = 0; y < H; ++y) {
        memset(screen[y], '.', W);
        screen[y][W] = '\0';
    }
}

static void fill(int x, int y, int w, int h, char pen)
{
    int row;
    int column;

    for (row = y; row < y + h; ++row) {
        for (column = x; column < x + w; ++column) {
            if (row >= 0 && row < H && column >= 0 && column < W) {
                screen[row][column] = pen;
            }
        }
    }
}

static void frame(int x, int y, int w, int h, char pen)
{
    fill(x, y, w, 1, pen);
    fill(x, y + h - 1, w, 1, pen);
    fill(x, y, 1, h, pen);
    fill(x + w - 1, y, 1, h, pen);
}

static void show(void)
{
    int y;

    for (y = 0; y < H; ++y) {
        printf("%s\n", screen[y]);
    }
}

int main(void)
{
    int i;

    clear();
    frame(1, 0, 5, 4, '#');
    show();
    clear();
    for (i = 0; i < H; ++i) {
        fill(i, i, 1, 1, '\\');
    }
    show();
    return 0;
}
```

<!-- output: ch13 -->
```text
.#####..
.#...#..
.#...#..
.#####..
........
\.......
.\......
..\.....
...\....
....\...
```

## 2. A double border

<!-- project: ch13 depot-shift+gfx dos-8088-hercules -->
<!-- edit: src/depot_gfx.h -->
```c
    retro_gfx_frame(DEPOT_BOARD_COL * 8 - 3, DEPOT_BOARD_ROW * 8 - 3, DEPOT_WIDTH * 16 + 6, DEPOT_HEIGHT * 16 + 6, RETRO_DARK_GREY);
```
```c
    retro_gfx_frame(DEPOT_BOARD_COL * 8 - 3, DEPOT_BOARD_ROW * 8 - 3, DEPOT_WIDTH * 16 + 6, DEPOT_HEIGHT * 16 + 6, RETRO_DARK_GREY);
    retro_gfx_frame(DEPOT_BOARD_COL * 8 - 7, DEPOT_BOARD_ROW * 8 - 7, DEPOT_WIDTH * 16 + 14, DEPOT_HEIGHT * 16 + 14, RETRO_WHITE);
```

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
