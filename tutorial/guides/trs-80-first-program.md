# Your first TRS-80 Model 4 program

This guide builds a text program with block graphics on its own boot disk and runs it in trs80gp. The emulator has the
TRS-80 ROMs built in, so you need none of your own. The [TRS-80 guide](../../docs/platforms/trs-80.md) lists the
functions and limits. The finished project is in [samples/trs80-first-program](../samples/trs80-first-program/).

## 1. Set up

Install Z88DK and trs80gp with the [tool installer](../../docs/installing-tools.md) (`-Components z88dk,trs80gp`), or
set their folders under **Tools > Options > Tool directories**.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **TRS-80 Model 4 and 4P**, the hardware **TRS-80 Model 4**, **Desktop** and **Text screen
   program**.
3. Name it `FirstProgram`.

## 3. Change the program

Open `src/main.c`. The screen is 80 columns by 24 rows. `m4_text` writes at a column and row, `m4_plot` sets one of
160 x 72 block-graphics pixels and `m4_wait_key` waits for a key. Add a line before `m4_wait_key`:

```c
m4_text(0, 2, "MADE BY ME", 0);
```

## 4. Build and run

Choose **Build & Run**. The build writes the bootable disk `build/FirstProgram.jv3` and the same program as
`build/FirstProgram.cmd`, and trs80gp starts from the disk. You see the greeting, a triangle wave and `PRESS A KEY`.
Press a key: the speaker sounds and the last line says to press reset.

![The starter program on a Model 4](../../docs/images/platforms/trs80-text-program.png)

## 5. Try the Model 4P and a game

Change the hardware to **TRS-80 Model 4P** to start it on the portable. The same disk boots on both. Then start a new
**Game** project: the games use 40 columns of wide characters, and their maps and rules are in the editors.

## If something goes wrong

- **The build says the program is too large.** About 48 KB is free for code and data.
- **`fopen` does not work.** No DOS is running; use `m4_disk_read` and `m4_disk_write`.
- **Keys give capitals.** That is intended; hold Shift for small letters.
