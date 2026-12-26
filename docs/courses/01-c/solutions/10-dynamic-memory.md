# Solutions for chapter 10

[Back to the chapter](../10-dynamic-memory.md)

## 1. A tiny document

<!-- project: ch10 word-processor-text dos-8088-hercules -->
<!-- edit: src/wp_config.h -->
```c
#define WP_CAPACITY 20000
```
```c
#define WP_CAPACITY 1000
```

The welcome text of the program already uses part of the space.

## 2. A safe copy

<!-- program: ch10/copy.c -->
```c
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static char *copy_text(const char *text)
{
    size_t size = strlen(text) + 1;
    char *copy = malloc(size);

    if (copy != NULL) {
        memcpy(copy, text, size);
    }
    return copy;
}

int main(void)
{
    char *mine = copy_text("Depot");

    if (mine == NULL) {
        return 1;
    }
    printf("%s\n", mine);
    free(mine);
    return 0;
}
```

<!-- output: ch10 -->
```text
Depot
```

The caller owns the block and must release it. Say so in a comment at the function.

## 3. Find the leak

The second `malloc` replaces the only pointer to the first block, so the first block can never be released. Release it
first (`free(line);`), or use `realloc` to enlarge it. Also check both results for `NULL`.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
