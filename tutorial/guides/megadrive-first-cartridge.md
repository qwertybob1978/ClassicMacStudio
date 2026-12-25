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
