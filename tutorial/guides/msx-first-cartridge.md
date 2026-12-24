# Your first MSX cartridge

This guide builds a text program as an MSX cartridge and runs it in openMSX. No MSX ROMs of your own are needed: the
emulator's C-BIOS machines start the cartridge. The [MSX guide](../../docs/platforms/msx.md) lists the profiles and
limits.

## 1. Set up

Install the `z88dk` and `openmsx` components with the [tool installer](../../docs/installing-tools.md), or set the
folders under **Tool options**.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **MSX1 / MSX2**, the hardware **MSX1 (cartridge)**, **Desktop** and **Text screen program**.
3. Name it `Hello`.

## 3. Change the program

Open `src/main.c`. The screen is 40 columns by 24 rows; `retro_text` writes at a column and row, `retro_poll_key`
returns the key pressed (0 for none) and `retro_wait_frame` waits for the next screen refresh. Add a line before the
loop that waits for a key:

```c
retro_text(2, 9, "MADE BY ME");
```

## 4. Build and run

Choose **Build & Run**. The cartridge is written to `build/hello.rom` and openMSX opens in a small window. After the
C-BIOS logo the program appears; press a key and it says goodbye.

## 5. Try MSX2 and a game

Change the hardware to **MSX2 (cartridge)** to build for the V9938, or start a new **Game** project to get a graphical
game with its sprites, tiles and levels in the editors.
