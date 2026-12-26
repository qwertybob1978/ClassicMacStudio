# 9. Memory under DOS: segments, near and far

## Goal

At the end you can explain how a 16-bit program addresses memory, and read the code that puts a picture on the screen.

## Words you need

- **Segment**: a block of memory of 64 KB (65,536 bytes) that starts at an address set by a segment number.
- **Offset**: the position inside a segment.
- **Near pointer**: a 16-bit offset. **Far pointer**: a segment and an offset, 32 bits.
- **Memory model**: the compiler's choice of how to use segments.

## One megabyte in pieces of 64 KB

The first PC processor can address 1 MB. Its registers hold only 16 bits, which count to 64 KB. So an address is made
from two 16-bit numbers:

```
address = segment x 16 + offset
```

It is written `segment:offset`, in hexadecimal (base 16, written with `0x` in C). `0xB800:0x0010` is address `0xB8010`.

<!-- program: address/address.c -->
```c
#include <stdio.h>

static unsigned long linear(unsigned int segment, unsigned int offset)
{
    return (unsigned long)segment * 16uL + offset;
}

int main(void)
{
    printf("%lX\n", linear(0xB800u, 0x0010u));
    printf("%lX\n", linear(0xB801u, 0x0000u));
    return 0;
}
```

<!-- output: address -->
```text
B8010
B8010
```

Two different pairs can name the same byte.

## Near and far

A near pointer stays inside one segment and is small and fast. A far pointer can reach any address. In Open Watcom, the
word `__far` makes a pointer far.

<!-- program: sizes9/sizes9.c dos -->
```c
#include <stdio.h>

int main(void)
{
    char *near_one = 0;
    char __far *far_one = 0;

    printf("%u %u\n", (unsigned)sizeof near_one, (unsigned)sizeof far_one);
    return 0;
}
```

<!-- output: sizes9 -->
```text
2 4
```

## Memory models

| Option | Name | Code | Data |
|---|---|---|---|
| `-ms` | small | near | near |
| `-ml` | large | far | far |

In the small model all ordinary data must fit in one 64 KB segment together with the stack. The ClassicStudio DOS builds
use `-ml`, the large model. Even then, one plain array cannot be larger than 64 KB.

## The screen is memory

The graphics card has its own memory, at fixed segments:

| Screen | Segment |
|---|---|
| VGA mode 13h, 320 x 200, 256 colours | `0xA000` |
| Hercules | `0xB000` |
| Colour text | `0xB800` |

Writing a byte there changes the picture. This program writes a letter on a colour text screen and reads it back. Each
character on a text screen uses two bytes: the character and its colour.

<!-- program: screen/screen.c dos -->
```c
#include <i86.h>
#include <stdio.h>

int main(void)
{
    unsigned char __far *screen = (unsigned char __far *)MK_FP(0xB800u, 0);
    unsigned char old = screen[0];
    unsigned char seen;

    screen[0] = 'A';
    seen = screen[0];
    screen[0] = old;
    printf("read back %c\n", seen);
    return 0;
}
```

<!-- output: screen -->
```text
read back A
```

`MK_FP` (make far pointer) builds a far pointer from a segment and an offset. Run it in DOSBox with its normal VGA
setting, not Hercules.

## In the games

The graphics code of the DOS games keeps a picture in ordinary memory, and copies the changed parts to the screen. This
is the copy for VGA:

<!-- quote: src/ClassicMacIde.Core/Platforms/Source/Games/retro_gfx_dos.c -->
```c
        _fmemcpy(MK_FP(0xA000, (unsigned)(y + GFX_VERTICAL_OFFSET) * 320u + 32u + left * 8u),
                 gfx_fb + (unsigned)y * RETRO_GFX_WIDTH + left * 8u, (right - left) * 8u);
```

`_fmemcpy` is `memcpy` for far pointers. The offset is row times 320 (bytes in a screen row), plus 32 to centre the
256-dot picture, plus the column. Chapter 13 looks at drawing more closely.

## Follow along

1. Build the programs above with `wcl -bt=dos -ms`, and run them in DOSBox.
2. In `screen.c`, do not restore the old character. Run it again. Where do you see the `A`?

## Exercises

1. **Another pair.** Find a second segment:offset pair for the address `0xA0000` and print both with the program above.
   *Check:* two equal lines.
2. **A row of stars.** Fill the first text row (80 characters) with `*`, then count how many of them you can read back.
   *Check:* `80`.
3. **Too big.** Add `static char a[40000]; static char b[40000];` to a small-model program and use both. What does the
   build say? Why?

[Solutions](solutions/09-dos-memory.md)

## Common mistakes

- Using a near pointer for video memory.
- `y * 320` in an `int`: 199 x 320 is 63,680, more than 32,767. Use `unsigned`.
- Forgetting that a PC program has no such tricks: Windows protects memory, DOS does not.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
