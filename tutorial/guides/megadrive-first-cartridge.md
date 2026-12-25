# Your first Mega Drive cartridge

This guide builds a game as a Sega Mega Drive cartridge ROM and runs it in BlastEm. No console ROMs are needed. The
[Mega Drive guide](../../docs/platforms/megadrive.md) lists the profiles and limits.

## 1. Set up

Install the `sgdk` and `blastem` components with the [tool installer](../../docs/installing-tools.md), or set their
folders under **Tool options > Sega Mega Drive**.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **Sega Mega Drive / Genesis**, the hardware **Mega Drive / Genesis (NTSC)**, **Game** and
   **Depot Shift (graphics)**.
3. Name it `Depot`.

## 3. Change a colour

Open `assets/data/md.cmdata` in the **Data** editor. In the table `colours`, row `orange`, set `green` from 4 to 1.
Save the project: the build writes the new colours to `src/md_palette.h`.

## 4. Build and run

Choose **Build & Run**. The cartridge is written to `build/depot.bin` and BlastEm opens it. The arrows push the crates,
**S** (button B) undoes a move, **D** (button C) restarts the level and **Enter** goes on to the next level.

## Next: a program against SGDK

1. Install the `java` component with the tool installer (SGDK's resource compiler is a Java program).
2. **File > New Project...**, platform **Sega Mega Drive / Genesis**, **Game**, template **SGDK program**, name `Walker`.
3. Open `assets/sprites/hero.cmsprites` in **Sprites**, change a pixel and save.
4. **Build & Run**. The build writes `res/hero.png`, runs rescomp and links `libmd.a`. The arrows walk the figure,
   **A** (button A) plays the effect and **Enter** stops and starts the tune.
5. Read `src/main.c`: `SPR_addSprite` shows the resource, `JOY_readJoypad` reads the pad and `PSG_setFrequency` plays the
   notes of `src/tune.h`.

The [Mega Drive guide](../../docs/platforms/megadrive.md#sgdk-programs) lists the files.
