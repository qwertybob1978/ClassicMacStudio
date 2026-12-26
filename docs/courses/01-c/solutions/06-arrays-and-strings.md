# Solutions for chapter 6

[Back to the chapter](../06-arrays-and-strings.md)

## 1. Count the discs

<!-- program: ch06a/discs.c -->
```c
#include <stdio.h>
#include <string.h>

int main(void)
{
    const char *board = "x..o" ".xo." ".ox." "o..x";
    int dark = 0;
    int light = 0;
    int cell;

    for (cell = 0; cell < 16; ++cell) {
        if (board[cell] == 'x') {
            ++dark;
        } else if (board[cell] == 'o') {
            ++light;
        }
    }
    printf("dark %d light %d length %u\n", dark, light, (unsigned)strlen(board));
    return 0;
}
```

<!-- output: ch06a -->
```text
dark 4 light 4 length 16
```

Strings written next to each other are joined into one.

## 2. Richer dots

<!-- project: ch06 cellar-chase+gfx dos-8088-hercules -->
<!-- edit: src/maze_engine.h -->
```c
            else score += 10;
```
```c
            else score += 15;
```

## 3. Reverse a string

<!-- program: ch06b/reverse.c -->
```c
#include <stdio.h>
#include <string.h>

static void reverse(char *text)
{
    int left = 0;
    int right = (int)strlen(text) - 1;
    char keep;

    while (left < right) {
        keep = text[left];
        text[left] = text[right];
        text[right] = keep;
        ++left;
        --right;
    }
}

int main(void)
{
    char word[] = "DOS";

    reverse(word);
    printf("%s\n", word);
    return 0;
}
```

<!-- output: ch06b -->
```text
SOD
```

`word` must be an array. A string constant such as `"DOS"` itself may not be changed.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
