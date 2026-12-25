# Your first Lynx cartridge

This guide builds a game as a Lynx cartridge and runs it in Handy. No ROMs are needed. The
[Lynx guide](../../docs/platforms/lynx.md) lists the controls and limits.

## 1. Set up

Install the `cc65` and `retroarch` components with the [tool installer](../../docs/installing-tools.md), or set the
folders under **Tool options**.

## 2. Start a project

1. **File > New Project...**
2. Choose the platform **Atari Lynx**, **Game** and **Depot Shift (graphics)**.
3. Name it `Depot`.

## 3. Change a colour

Open `assets/palettes/palette.cmspal` in the **Palette** editor and change colour 8 (orange, the crates) to a red. Save
the project: the build writes the new colours to `src/lynx_palette.h`.

## 4. Build and run

Choose **Build & Run**. The cartridge is written to `build/depot.lnx` and RetroArch opens it. The pad (arrow keys)
pushes the crates, B (the Z key) undoes a move and Option 2 (the W key) resets the level.

## 5. Files for a cartridge board

`build/eprom/depot.lyx` is the ROM without its header. It has not been tried on hardware; see
[cartridge image for hardware](../../docs/platforms/lynx.md#cartridge-image-for-hardware).
