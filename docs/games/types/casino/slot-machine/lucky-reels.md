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

## Sound

A bright bouncy tune, a click for the bet, a tick for a held reel, a rising whirr while the reels spin, a stop sound for each reel, a win blip, and jingles for three of a kind, the jackpot target and running out of credits. Sound is on in the graphical editions of the Mac, Amiga, DOS and Commodore 64 builds; **M** mutes and unmutes it. The Apple II editions are silent (the program has no room for the sound code), and so are the text editions. The tune and the effects are the game's sound document `assets/sound/reels.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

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

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

Up or B changes the bet, A spins, Left, Down and Right hold the three reels and Start shows the pay table. Speed on the NES: full speed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Lucky Reels on the NES](../../../../images/platforms/nes-lucky-reels.png)

## Game Boy and Game Boy Color

A spins, up and B change the bet and left, down and right hold a reel. See the [Game Boy guide](../../../../platforms/gameboy.md).

![Lucky Reels on the Game Boy](../../../../images/platforms/gameboy-lucky-reels-result.png)
![Lucky Reels on the Game Boy Color](../../../../images/platforms/gameboy-color-lucky-reels-result.png)

## Sega Master System and Game Gear

Up or button 2 raises the bet, button 1 spins, Left, Down and Right hold reels, Start shows the pay table. On a Master System, Start is the Pause button. Speed in Mesen: about 35 game steps a second on the Master System, 38 on the Game Gear. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Lucky Reels on the Master System](../../../../images/platforms/sms-lucky-reels.png)

![Lucky Reels on the Game Gear](../../../../images/platforms/gamegear-lucky-reels.png)

## Atari Lynx

Up or B set the bet, A spins, Left, Down and Right hold a reel and Pause shows the pay table. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

![lucky-reels on the Mega Drive](../../../../images/platforms/megadrive-lucky-reels-play.png)

## Hercules and compact Macintosh

On these screens Lucky Reels runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **reels_herc.cmsprites** (cells of 22 x 14 pixels) and **reels_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and its instructions on the 80-column screen; F5 and F7
turn the pages. It needs a 16 MB REU and runs from its cartridge image. Edit the pages in `assets/manual/manual.cmmanual`
and, for the C128DCR bitmap pages, the pictures in `assets/sprites/manual_art.cmsprites` (see the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr)).
