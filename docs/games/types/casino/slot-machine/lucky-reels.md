# Slot machine

**Lucky Reels** is an original three-reel slot machine. Choose a bet, spin, and win when the symbols on the payline match.
You start with `start_credits`, win by reaching the `target` credits (the jackpot goal) and lose when you cannot pay the
smallest bet.

Choose **Game > Lucky Reels** (or **Lucky Reels (graphics)**) in New Project, then **Build & Run**.

- **W / S** raise or lower the bet (`bet_min` to `bet_max`), **space** spins, **P** shows the pay table.
- **1 / 2 / 3** hold a reel for the next spin (not twice in a row, not before the first spin; `hold_enabled` turns it off).
- **R** restarts after the game is over, **Q** quits.

## Pay table and odds

The symbols are cherry, lemon, grape, bell, bar, seven and star. Each reel is a 16-stop strip. Three of a kind pays the
symbol's `three` multiplier times the bet; for the cherry (and any symbol with values set) `two` and `one` pay when two or
one reel on the left show it. The default table (three of a kind): cherry 6, lemon 8, grape 10, bell 20, bar 30, star 60,
seven 150, with cherry also paying 4 for two and 2 for one. The return to player is about 92 percent and a test
keeps it between 85 and 98 percent. Reels are driven by the same seeded generator as the card game (seed = idle frames on the
title screen plus `seed`).

## Edit the tables

`reels.cmdata` is open in the **Data** tab. `symbols` names the symbols and their letters, `strips` lists the 16 stops of
each reel (references to `symbols`), `pays` is the pay table and `tuning` holds `start_credits`, `bet_min`, `bet_max`,
`target`, `seed`, `hold_enabled` and `spin_frames` (the length of the spin animation). Validate, save and **Export C** to
refresh `reels_data.h`. Art is `reels.cmsprites` in the **Sprites** tab.

## Screenshots

| | |
|---|---|
| ![Lucky Reels on a Commodore 64](../../../../images/games/lucky-reels-c64.png)<br>Commodore 64 (VICE) | ![Lucky Reels on an Amiga 1200](../../../../images/games/lucky-reels-amiga.png)<br>Amiga 1200 (WinUAE) |
| ![Lucky Reels on an Apple IIe](../../../../images/games/lucky-reels-apple2.png)<br>Apple IIe (AppleWin) | ![Lucky Reels on a Macintosh Plus](../../../../images/games/lucky-reels-mac-plus.png)<br>Macintosh Plus (Mini vMac) |
| ![Lucky Reels on DOS VGA](../../../../images/games/lucky-reels-dos-vga.png)<br>MS-DOS, VGA (DOSBox-X) | |

## Endings and test scripts

| Ending | How the generated script reaches it |
|---|---|
| `win` | A recorded sequence under a fixed seed that reaches the target credits. |
| `lose` | A recorded sequence under a fixed seed that spends all credits. |
| `quit` | Spin once, then `Q`. |
