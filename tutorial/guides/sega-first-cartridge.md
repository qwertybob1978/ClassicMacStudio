# Your first Sega cartridge

This guide builds a game as a Game Gear cartridge and runs it in Mesen. A Master System project works the same way. No
ROMs are needed. The [Sega guide](../../docs/platforms/sega.md) lists the cartridge layout and limits.

## 1. Set up

Install the `z88dk` and `mesen` components with the [tool installer](../../docs/installing-tools.md), or set the folders
under **Tool options**. Start Mesen once on its own, answer its setup questions and map the controller.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **Sega Game Gear**, **Game** and **Depot Shift (graphics)**.
3. Name it `Depot`.

## 3. Change a colour

Open `assets/palettes/palette.cmspal` in the **Palette** editor, select the orange entry (number 8) and make it red. Save
the project: the build writes the new colours to `src/sega_palette.h`.

## 4. Build and run

Choose **Build & Run**. The cartridge is written to `build/depot.gg` and Mesen opens it after the compile, which takes
about half a minute to a minute. The pad pushes the crates, button 2 undoes a move and button 1 with Start restarts the
level.

## 5. Burn files

`build/eprom/` holds the chip image and a burn sheet. Read the
[EPROM export notes](../../docs/platforms/sega.md#eprom-export) before using them: they have not been tried on hardware.
