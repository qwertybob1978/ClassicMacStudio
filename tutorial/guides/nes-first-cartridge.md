# Your first NES cartridge

This guide builds a game as a NES cartridge and runs it in Mesen. No ROMs are needed. The
[NES guide](../../docs/platforms/nes.md) lists the cartridge layout and limits.

## 1. Set up

Install the `cc65` and `mesen` components with the [tool installer](../../docs/installing-tools.md), or set the folders
under **Tool options**. Start Mesen once on its own, answer its setup questions and map controller 1.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **Nintendo NES**, the hardware **NES / Famicom (NTSC)**, **Game** and
   **Depot Shift (graphics)**.
3. Name it `Depot`.

## 3. Change a colour

Open `assets/data/nes.cmdata` in the **Data** editor. In the table `colours` change the `nes` value of `orange` from 39
to 22 (a red). Save the project: the build writes the new colours to `src/nes_palette.h`.

## 4. Build and run

Choose **Build & Run**. The cartridge is written to `build/depot.nes` and Mesen opens it. A on the controller starts;
the pad pushes the crates, B undoes a move and Select restarts the level.

## 5. Burn files

`build/eprom/` holds the PRG-ROM image without its header and a burn sheet. Read the
[EPROM export notes](../../docs/platforms/nes.md#eprom-export) before using them: they have not been tried on hardware.
