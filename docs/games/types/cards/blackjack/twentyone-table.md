# Blackjack-style card game

**Twenty-One Table** is an original blackjack-style card game (the public-domain Twenty-One). Get closer to 21 than the dealer
without going over. Number cards count their value, J, Q and K count 10, an ace counts 11 or 1. You start with a bankroll of
chips, bet before every hand and try to reach the goal bankroll before you go broke.

Choose **Game > Twenty-One Table** (or **Twenty-One Table (graphics)**) in New Project, then **Build & Run**.

- Betting: **A** lowers and **D** raises the bet by `bet_step`; **space** deals.
- Playing: **H** hit, **S** stand, **D** double down (one more card, double bet, then the dealer plays).
- After a hand **space** deals the next one. When the session is over (goal reached or bankrupt) **R** starts a new game.
  **Q** quits at any time.
- A natural (21 on the first two cards) pays `natural_num / natural_den` (3:2). The dealer draws to 17 and stands.
  Ties push (the bet is returned).

## Shuffling

The deck is shuffled with a small 32-bit linear congruential generator (`table_rng.h`). The seed is the number of idle frames
counted on the title screen before the first key plus the rules-pack `seed`, so every session differs, while a fixed
`seed` with a scripted key sequence is fully reproducible (the tests rely on it). The deck is reshuffled when fewer than
`reshuffle_below` cards are left.

## Edit the rules

`twentyone.cmrules` (a Cards rules pack) holds the 52-card deck and the values `start_chips`, `min_bet`, `max_bet`,
`bet_step`, `target_chips`, `natural_num`, `natural_den`, `dealer_stands`, `double_down`, `reshuffle_below` and `seed`.
Validate, save and **Export C** to refresh `twentyone_rules.h`. Card art is `twentyone.cmsprites` (the four suits and the card
back); ranks are drawn as text.

## Sound

A light lounge tune in C, a card sound for every dealt card, a chip for each bet change, and a different ending for a push, a loss and a bust, plus jingles for a win, a natural 21, reaching the chip goal and going broke. Sound is on in the graphical editions of the Mac, Amiga, DOS and Commodore 64 builds; **M** mutes and unmutes it. The Apple II editions are silent (the program has no room for the sound code), and so are the text editions. The tune and the effects are the game's sound document `assets/sound/twentyone.cmsound`: open it in the Music designer to change the notes, then choose **Game sound** in the export drop-down and press Export, which rewrites `src/game_sound.h` before the next build. Sound is silent on the Game Test host. The tempo is counted in screen frames (written for 50 Hz), so a 60 Hz screen plays it about 20 % faster. No audio was heard when this was written: the data were checked by rendering tests and the code by compiling, not by listening.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The Commodore 64 edition keeps the classic single-voice tune because the program has too little room left below `$8800` (or the game is silent there). Original tunes only; not measured on hardware.

## Screenshots

| | |
|---|---|
| ![Twenty-One Table on a Commodore 64](../../../../images/games/twentyone-table-c64.png)<br>Commodore 64 (VICE) | ![Twenty-One Table on an Amiga 1200](../../../../images/games/twentyone-table-amiga.png)<br>Amiga 1200 (WinUAE) |
| ![Twenty-One Table on an Apple IIe](../../../../images/games/twentyone-table-apple2.png)<br>Apple IIe (AppleWin) | ![Twenty-One Table on a Macintosh Plus](../../../../images/games/twentyone-table-mac-plus.png)<br>Macintosh Plus (Mini vMac) |
| ![Twenty-One Table on DOS VGA](../../../../images/games/twentyone-table-dos-vga.png)<br>MS-DOS, VGA (DOSBox-X) | |

Text targets show cards as `10H` (`??` for the dealer's hole card).

## Endings and test scripts

| Ending | How the generated script reaches it |
|---|---|
| `win` | A recorded sequence under a fixed seed that grows the bankroll to the goal. |
| `lose` | A recorded sequence under a fixed seed that loses all chips. |
| `quit` | Deal a hand, then `Q`. |

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

Left and right set the bet, A deals, B hits, Down stands and Right doubles. Speed on the NES: full speed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Twentyone Table on the NES](../../../../images/platforms/nes-twentyone-table.png)

## Game Boy and Game Boy Color

Left and right change the bet, A hits, B stands and up doubles; the chips are kept in cartridge RAM. See the [Game Boy guide](../../../../platforms/gameboy.md).

![Twenty-One Table on the Game Boy](../../../../images/platforms/gameboy-twentyone-table-play.png)
![Twenty-One Table on the Game Boy Color](../../../../images/platforms/gameboy-color-twentyone-table-play.png)

## Sega Master System and Game Gear

Left and Right set the bet, button 1 deals, button 2 hits, Down stands, Right doubles. On a Master System, Start is the Pause button. Speed in Mesen: about 43 game steps a second on the Master System, 43 on the Game Gear. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Twenty-One Table on the Master System](../../../../images/platforms/sms-twentyone-table.png)

![Twenty-One Table on the Game Gear](../../../../images/platforms/gamegear-twentyone-table.png)

## Atari Lynx

Left and right set the bet, A deals, B hits, Down stands, Right doubles and Option 2 starts a new game. Colours are in `assets/palettes/palette.cmspal`. See the [Lynx guide](../../../../platforms/lynx.md) for what has been tried.

![Twenty-One Table on the Atari Lynx](../../../../images/platforms/lynx-twentyone-table.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

![twentyone-table on the Mega Drive](../../../../images/platforms/megadrive-twentyone-table-play.png)

## Hercules and compact Macintosh

On these screens Twenty-One Table runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **twentyone_herc.cmsprites** (cells of 22 x 14 pixels) and **twentyone_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and this game's instructions on the 80-column screen; F5 and
F7 turn the pages. It needs a 16 MB REU and runs from its cartridge image. See the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr); edit the pages in `assets/manual/manual.cmmanual`. On the
C128DCR the pages are 640 x 200 bitmaps with the pictures of `assets/sprites/manual_art.cmsprites`.
