# Your first Game Boy cartridge

This guide builds a game as a Game Boy cartridge and runs it in SameBoy. No Nintendo ROMs are needed. The
[Game Boy guide](../../docs/platforms/gameboy.md) lists the controls and limits.

## 1. Set up

Install the `gbdk` and `sameboy` components with the [tool installer](../../docs/installing-tools.md), or set the
folders under **Tools > Options > Tool directories**.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **Game Boy**, the hardware **Game Boy**, **Game** and **Depot Shift**.
3. Name it `Depot`.

## 3. Change the game

Open the **Sprites** editor and `depot.cmsprites`, change a few pixels of the worker and save. The **Data** editor holds
the levels (`depot.cmdata`).

## 4. Build and run

For colour, choose the hardware **Game Boy Color** in step 2 instead; the **Palette** editor then changes the colours.

Choose **Build & Run**. The cartridge is written to `build/depot.gb` and SameBoy opens. Use the arrows to walk, `X`
(button A) to start and `Z` (button B) to undo. Push both crates onto the marks: the next level is saved in the
cartridge RAM, and the title screen then offers **B FROM LEVEL 2**.

## 5. The EPROM files

`build/eprom` holds the padded image, a programming manifest and a burn sheet. Read the sheet before you use them; no
ClassicStudio image has been burned to a chip.
