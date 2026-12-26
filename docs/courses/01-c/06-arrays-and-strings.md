# 6. Arrays and strings

## Goal

At the end you can store many values in an array, treat a grid as one array, and work with text.

## Words you need

- **Array**: a row of values of the same type, with a number for each place.
- **Index**: the number of a place. The first place has index 0.
- **String**: text. In C it is an array of characters that ends with a special character with the value 0, written
  `'\0'`.

## Arrays

```c
int scores[4];          /* four places: scores[0] to scores[3] */
scores[0] = 10;
```

C does not check the index. `scores[4]` reads or writes memory that belongs to something else. That gives strange
faults, sometimes long afterwards.

## A board as one array

Flip Fields has a board of 8 by 8 squares. It stores the board as one array of 64 bytes:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/flip_engine.h -->
```c
static unsigned char board[FLIP_CELLS];
```

The square in column `x` and row `y` is at index `y * 8 + x`. Going the other way, column is `cell % 8` and row is
`cell / 8`. The game also keeps two small arrays with the eight directions:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/flip_engine.h -->
```c
static const signed char flip_dx[8] = {-1, 0, 1, -1, 1, -1, 0, 1};
static const signed char flip_dy[8] = {-1, -1, -1, 0, 0, 1, 1, 1};
```

Direction 0 is up and left (x -1, y -1), direction 1 is up, and so on. A loop over `dir` from 0 to 7 then looks in all
eight directions with the same code.

## Strings

```c
char name[8] = "Ada";   /* 'A' 'd' 'a' '\0' and four unused places */
```

The `'\0'` at the end tells functions where the text stops. An array for a string of `n` characters needs `n + 1`
places. Useful functions are in `<string.h>`: `strlen` (length), `strcmp` (compare, 0 means equal) and `memcpy` (copy
bytes).

## A maze made of strings

Cellar Chase keeps each row of its maze as a string. `#` is a wall, `.` a dot, `o` a large dot:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/maze_engine.h -->
```c
            c = (unsigned char)row[x];
            maze_cells[y * MAZE_W + x] = c == '#' ? MAZE_WALL_CELL : c == '.' ? MAZE_DOT_CELL : c == 'o' ? MAZE_PELLET_CELL : 0;
```

The maze strings are not typed by hand. They come from the file `assets/levels/maze.cmlevel`, which you edit in the
level editor. The build turns it into the header `maze_level.h`.

## A program

<!-- program: grid/grid.c -->
```c
#include <stdio.h>
#include <string.h>

#define WIDTH 5
#define HEIGHT 3

static const char *const rows[HEIGHT] = {
    "#####",
    "#..o#",
    "#####"
};

int main(void)
{
    int x;
    int y;
    int dots = 0;

    for (y = 0; y < HEIGHT; ++y) {
        if (strlen(rows[y]) != WIDTH) {
            printf("row %d is wrong\n", y);
            return 1;
        }
        for (x = 0; x < WIDTH; ++x) {
            if (rows[y][x] == '.' || rows[y][x] == 'o') {
                ++dots;
            }
        }
    }
    printf("dots %d\n", dots);
    return 0;
}
```

<!-- output: grid -->
```text
dots 3
```

`rows` is an array of three strings. `rows[y][x]` is character `x` of row `y`. The program checks the length of each
row first. This is the same check that Depot Shift makes before it reads a level.

## Follow along

1. Create a **Cellar Chase (graphics)** project (Hercules profile). Build and play.
2. Open the maze in the level editor, move a wall, save, build and look for your change.

## Exercises

1. **Count the discs.** Write a program that holds a board of 4 by 4 squares in an array of 16 `char`, with a few `x`
   and `o`. Count each kind.
   *Check:* count them by eye and compare.
2. **Richer dots.** In Cellar Chase, a dot gives 10 points. Make it 15.
   *Check:* the score shows 15 after the first dot.
3. **Reverse a string.** Write a function `void reverse(char *text)` that turns `"DOS"` into `"SOD"`.
   *Check:* the program prints `SOD`.

[Solutions](solutions/06-arrays-and-strings.md)

## Common mistakes

- Index `n` in an array of `n` places. The last index is `n - 1`.
- Forgetting the place for `'\0'`.
- Comparing strings with `==`. It compares addresses, not text. Use `strcmp`.
- `for (i = 0; i < strlen(s); ++i)` inside a loop that changes `s`.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
