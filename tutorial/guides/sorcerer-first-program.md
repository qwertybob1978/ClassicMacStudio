# Your first Exidy Sorcerer program

This guide draws with your own characters on an Exidy Sorcerer and runs the program in MAME. You need your own
Sorcerer ROMs; the [Sorcerer guide](../../docs/platforms/exidy-sorcerer.md) lists the files and limits. A ready-made
copy of the project is [samples/sorcerer-hello](../samples/sorcerer-hello/SorcererHello.cmideproj).

## 1. Set up

Install the `z88dk` and `mame` components with the [tool installer](../../docs/installing-tools.md), or set the folders
under **Tools > Options > Tool directories**. Copy your ROMs into MAME's `roms` folder.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **Exidy Sorcerer**, the hardware **Exidy Sorcerer (48 KB)**, **Desktop** and
   **Text screen program**.
3. Name it `SorcererHello`.

## 3. Draw a character

Open **Charset**. Codes 192-255 are yours; `src/main.c` calls them `GLYPH(0)` to `GLYPH(63)`. Draw something on a blank
one (the seventeenth, `GLYPH(16)`) and save.

## 4. Use it

In `src/main.c`, before the loop that waits for a key, add:

```c
sorc_put(16, 16, GLYPH(16));
sorc_print(18, 16, "MADE BY ME");
```

## 5. Build and run

Choose **Build & Run**. MAME opens in a small window and loads the program at once. `build/` also holds
`sorcererhello.srr` (the cassette file) and `sorcererhello.wav` (its audio); the Sorcerer guide shows how to load the
tape with the monitor's `LOG` command. The machine has no sound of its own, so there is none to add.
