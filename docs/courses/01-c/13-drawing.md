# 13. Drawing: text mode, Hercules and VGA

## Goal

At the end you can name the three kinds of screen used here, and draw shapes with the portable graphics functions.

## Words you need

- **Pixel**: one dot of the picture.
- **Text mode**: the screen shows characters only, 80 by 25 of them.
- **Graphics mode**: the program sets single pixels.
- **Tile**: a small picture, here 8 by 8 pixels, used again and again.
- **Sprite**: a picture that moves over the background.

## Three screens

| Screen | Size | Colours | Memory |
|---|---|---|---|
| Text | 80 x 25 characters | 16 | `0xB800` (colour) |
| Hercules graphics | 720 x 348 pixels | 2 | `0xB000` |
| VGA mode 13h | 320 x 200 pixels | 256 | `0xA000` |

In VGA mode 13h each pixel is one byte, and the address of pixel `(x, y)` is `y * 320 + x`. In Hercules mode each byte
holds 8 pixels, and the rows are spread over four blocks of memory. The DOS code computes the start of screen row `r`
like this:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/retro_gfx_dos.c -->
```c
            offset = (unsigned)(((r + 30) & 3) * 0x2000u) + (unsigned)((r + 30) >> 2) * 90u + 13u;
```

`& 3` gives the block (the remainder of division by 4), `>> 2` divides by 4, and 90 is the number of bytes in one row
(720 / 8). The 30 and 13 centre the picture.

## One interface for all

A game does not write these formulas. It draws with the functions of `retro_gfx.h`, on a **logical** screen of
256 x 192 pixels. Each machine has its own file that implements them: `retro_gfx_dos.c` here, `retro_gfx_c64.c`,
`retro_gfx_amiga.c` and more elsewhere. This is the **back end** pattern again.

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/retro_gfx.h -->
```c
void retro_gfx_clear(unsigned char color);
void retro_gfx_tile(unsigned char col, unsigned char row, unsigned char id);
void retro_gfx_fill(short x, short y, short w, short h, unsigned char color);
void retro_gfx_frame(short x, short y, short w, short h, unsigned char color);
```

Drawing goes into a buffer in memory. `retro_gfx_present()` then copies it to the screen. This avoids flicker. It
copies only the parts that changed, because copying everything is too slow for an old PC.

The DOS code **clips**: it cuts a rectangle to the screen before drawing.

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/retro_gfx_dos.c -->
```c
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > RETRO_GFX_WIDTH) x1 = RETRO_GFX_WIDTH;
    if (y1 > RETRO_GFX_HEIGHT) y1 = RETRO_GFX_HEIGHT;
```

## Practise on a small screen of your own

To understand drawing, draw into an array of characters and print it:

<!-- program: canvas/canvas.c -->
```c
#include <stdio.h>
#include <string.h>

#define W 10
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

int main(void)
{
    int y;

    clear();
    fill(1, 1, 4, 3, '#');
    fill(8, -1, 5, 3, '*');
    for (y = 0; y < H; ++y) {
        printf("%s\n", screen[y]);
    }
    return 0;
}
```

<!-- output: canvas -->
```text
........**
.####...**
.####.....
.####.....
..........
```

The second rectangle sticks out of the screen. The test inside `fill` clips it.

## Follow along

1. Open `src/depot_gfx.h` in a Depot Shift project. Find the two calls of `retro_gfx_frame`. They draw the border of the
   board.
2. Change a border colour from `RETRO_GREY` to `RETRO_WHITE`, and build. On Hercules, colours become patterns or
   light and dark.

## Exercises

1. **A frame.** In the small program, write `frame(x, y, w, h, pen)` that draws only the edge of a rectangle, using
   `fill`.
   *Check:* a box with an empty middle.
2. **A double border.** In Depot Shift, add a third frame around the board, one pixel wider than the outer one.
   *Check:* three lines are visible around the board.
3. **A diagonal.** Draw a line of `\` from the top left to the bottom left corner plus four columns.
   *Check:* five characters on a slope.

[Solutions](solutions/13-drawing.md)

## Common mistakes

- Writing outside the screen buffer. Clip first.
- Drawing straight to the visible screen while the picture is being read: flicker and tearing.
- Forgetting `retro_gfx_present()`, so nothing appears.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
