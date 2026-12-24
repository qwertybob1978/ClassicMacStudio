# Logic games

Switchboard is a turn-based logic puzzle. Each move toggles the chosen light
and its neighbours directly above, below, left and right. Lights at the edge
have fewer neighbours. The goal is to turn every light off.

## Build and play on C128 CP/M

1. In New Project, select **CP/M (Z80)**, choose the C128 under **CP/M 3.0
   (Plus)**, then select **Game** and **Switchboard puzzle**. Name the project
   `Switch`.
2. Build the project with Z88DK. With a C128 CP/M system disk configured,
   Build & Run starts VICE with the generated data disk in drive B. At the CP/M
   prompt, type `B:` and then `SWITCH`.
3. Use WASD to move and Space to toggle lights. Use R to restart and Q to
   return to CP/M. A star is a lit cell, a dot is an unlit cell, and brackets
   mark the cursor.

The wizard copies the example pack's `puzzle_level.h` into `src`. To make a new
puzzle, change the mask in that header. Number the board cells 0 through 15 in
row order, starting at the top left. For each set bit, the game makes one
legal move on an initially dark board. Repeating those moves solves the
resulting puzzle, because a second toggle reverses the first. Set at least
one bit and check that your chosen moves produce a board with lit cells.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. Switchboard also runs on every VIC-20 memory configuration. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).
