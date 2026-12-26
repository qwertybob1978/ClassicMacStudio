# Solutions for chapter 1

[Back to the chapter](../01-first-build.md)

The blocks below show the text to find and the text to put in its place, in a new copy of **Depot Shift (graphics)**.

## 1. Your name

In `src/depot_gfx.h`:

<!-- project: ch01 depot-shift+gfx dos-8088-hercules -->
<!-- edit: src/depot_gfx.h -->
```c
    gfx_line(1, 20, 30, RETRO_LIGHT_GREY, "Q QUIT");
```
```c
    gfx_line(1, 20, 30, RETRO_LIGHT_GREY, "Q QUIT   PLAYED BY SAM");
```

The number `30` is the longest line that fits. Longer text is cut off.

## 2. A new title

<!-- edit: src/depot_gfx.h -->
```c
    gfx_line(1, 0, 30, RETRO_YELLOW, "DEPOT SHIFT");
```
```c
    gfx_line(1, 0, 30, RETRO_YELLOW, "CRATE MASTER");
```

On a Hercules screen there is only one colour, so `RETRO_YELLOW` shows as light.

## 3. Break it, then mend it

The compiler names the file and the line where it noticed the problem, for example `main.c(12): Error!`. The real
mistake is often on that line or just above it. Always read the **first** error. Later errors are often results of the
first one.

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../../LICENSE.md).*
