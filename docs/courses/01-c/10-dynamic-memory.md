# 10. Allocating and releasing memory

## Goal

At the end you can ask for memory while the program runs, give it back, and choose between fixed and requested memory.

## Words you need

- **Heap**: the part of memory from which a program can ask for blocks.
- **Allocate**: ask for a block. **Release** (or free): give it back.
- **Leak**: memory that is never released.

## The calls

```c
#include <stdlib.h>

int *numbers = malloc(100 * sizeof *numbers);

if (numbers == NULL) {
    /* no memory: stop or do something else */
}
free(numbers);
numbers = NULL;
```

Three rules:

1. **Always check** for `NULL`.
2. **Release each block exactly once.**
3. **Do not use a block after releasing it.**

In a 16-bit program, `malloc` works in the data segment of the memory model. `_fmalloc` and `_ffree` allocate far blocks.

## A list that grows

<!-- program: grow/grow.c -->
```c
#include <stdio.h>
#include <stdlib.h>

int main(void)
{
    int *list = NULL;
    int *bigger;
    int size = 0;
    int used = 0;
    int i;

    for (i = 0; i < 10; ++i) {
        if (used == size) {
            size = size == 0 ? 4 : size * 2;
            bigger = realloc(list, (size_t)size * sizeof *list);
            if (bigger == NULL) {
                free(list);
                return 1;
            }
            list = bigger;
        }
        list[used] = i * i;
        ++used;
    }
    printf("%d of %d, last %d\n", used, size, list[used - 1]);
    free(list);
    return 0;
}
```

<!-- output: grow -->
```text
10 of 16, last 81
```

`realloc` may move the block. That is why the result goes into `bigger` first. If it fails, the old block is still
there, and the program can release it.

## The word processor chooses fixed memory

The word processor keeps its document in a structure that **points to** a text buffer:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Apps/wp_core.h -->
```c
typedef struct wp_doc {
    char *text;                 /* the characters; '\n' ends a paragraph */
    unsigned char *style;       /* one style byte per character, or 0 when the platform shows no styles */
    unsigned int len;
    unsigned int cap;
```

The core does not allocate. The program that uses it gives it the buffers:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Apps/wp_dos_text.c -->
```c
    wp_init(&doc, text_store, style_store, WP_CAPACITY);
```

`text_store` is a fixed array of `WP_CAPACITY` bytes. This is a choice:

- a fixed buffer cannot fail while you type, and cannot leak;
- it limits the size of a document;
- the same core works on machines without a usable heap.

Because the core takes pointers, a different program could give it allocated memory without any change to the core.

## All or nothing

The DOS graphics code needs two large buffers. If it gets only one, it releases it again:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/retro_gfx_dos.c -->
```c
    screen = (unsigned char __far *)GFX_FAR_ALLOC(NAT_SIZE);
    out = (unsigned char __far *)GFX_FAR_ALLOC(NAT_SIZE);
```

Read the lines after them in the file: the program uses the buffers only when both calls succeeded.

## Follow along

1. Create a **Word processor (text mode)** project with the Hercules profile. Build, type, and look at `Free` in the
   status line.
2. Open `src/wp_config.h`. It sets `WP_CAPACITY`.

## Exercises

1. **A tiny document.** Set the capacity to 1000 characters. Build and type.
   *Check:* `Free` starts below 1000, and typing stops when it reaches 0.
2. **A safe copy.** Write `char *copy_text(const char *text)` that returns an allocated copy, or `NULL`. Print the copy
   and release it.
   *Check:* the program prints the text once.
3. **Find the leak.** In this code, which line leaks, and how do you repair it?

   ```c
   char *line = malloc(80);
   line = malloc(160);
   free(line);
   ```

[Solutions](solutions/10-dynamic-memory.md)

## Common mistakes

- `malloc(strlen(s))`: one byte too small. Add 1 for `'\0'`.
- `sizeof list` when `list` is a pointer. It gives the size of the pointer, not of the block.
- Releasing memory that was not allocated, such as an array.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
