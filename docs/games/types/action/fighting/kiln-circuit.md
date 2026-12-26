# Kiln Circuit

Ochre and Basalt compete on a brick furnace floor. Win two heats to take the circuit. At the end of a heat, a knockout or the higher remaining health wins. A tie replays the heat.

![Kiln Circuit on the host graphics backend](../../../../images/games/kiln-circuit.png)

## Play

On the opening screen **M** switches between one player against the CPU and two local players. **H** steps through the five CPU boxers (Easy, Normal, Hard, Champion and Kiln Master; the last two also block the blows they see coming) and **E** starts. **Q** quits from either screen.

| Action | Ochre | Basalt |
|---|---|---|
| Move left or right | A / D | J / L |
| Punch | E | U |
| Kick | F | I |
| Block | G | O |
| Spark | R | P |

The punch starts quickly, the kick reaches farther and each fighter gets two sparks per heat. Blocks absorb part of an incoming strike. Attack boxes can connect once per move. Health and heat counts appear above the stage.

## Edit, run and test

1. Select **File > New**, choose a graphical hardware profile, then choose **Game > Kiln Circuit (graphics)**.
2. Open **game.cmdata** in Data to adjust competitor health, move bonuses, block strength and CPU cadence and guard rates. Save the table. The stage tiles and both fighters' poses are in **cast.cmsprites**. Pick a sprite and frame, paint, then choose **Save dataset**.
3. Open **rig.cmanim** in Animation. Edit the duration and boxes of the idle, punch, kick, block and special states. Save to apply the boxes and timings to both fighters. Each fighter mirrors the same authored rig.
4. Open **kiln_circuit.cmsound** in the Music designer to change the furnace loop and the UI, hit and ending cues. Save as **kiln_circuit**. Save changes to default CPU difficulty, mode, bindings and sound in **controls.cmcfg**.
5. Use **Build & Run** to compile and play. Open **Window > Editors > Tests** and run **win**, **lose** and **quit**.

The C64 and enhanced Apple IIe retain the same collision rules and use their native colour limits.

## Sound

Open `kiln_circuit.cmsound` in the Music designer to preview or edit the **Firing Line** loop, the effects and the three ending jingles. Save the document under the same name. The next **Build & Run** regenerates `src/game_sound.h`. Menu changes, landed hits, the start of a fresh heat and the final seconds of the clock each have a cue. Victory, defeat and quitting each play a jingle.

Press **V** in a graphical edition to toggle mute. **Sound** in Config sets the initial state. The Mac, DOS, Amiga and C64 graphical editions play the loop and cues. The Apple II speaker plays the cues.

**Full music edition.** On the Amiga the tune plays on three channels with one channel kept for effects; on the Commodore 64 it plays three tune tracks (bass, lead and arpeggio or echo) on the SID, with effects on the shared voice. The Commodore 64 Ultimate may use more SIDs through the song's SID count (see the [voice budget](../../../../developerManual.md#music-and-voice-budget)). The tunes are original and arranged by the Music designer's arranger; they are not measured on hardware.

## Atari 8-bit and ZX Spectrum

Offered on the Spectrum 48K and 128K and on the Atari 800 and 800XL. See [Atari 8-bit](../../../../platforms/atari-8bit.md) and [ZX Spectrum](../../../../platforms/zx-spectrum.md).

## Nintendo NES

The pad moves, A hits, B kicks, Down blocks, Up is the special, Select changes the mode and Start the difficulty. One controller is read, so there is no second human player. Speed on the NES: not timed. The art and colours are edited as on the other platforms; the four NES palettes are in `assets/data/nes.cmdata`. See the [NES guide](../../../../platforms/nes.md) for what has been tried.

![Kiln Circuit on the NES](../../../../images/platforms/nes-kiln-circuit.png)

## Sega Master System

Pad moves, button 1 hits, button 2 kicks, Down blocks, Up is the special, button 1 with Pause changes the mode and Pause the difficulty. One pad is read, so there is no second human player. Speed in Mesen: about 11 game steps a second. The stage is wider than the Game Gear screen, so there is no Game Gear edition. The colours are in `assets/palettes/palette.cmspal` (**Palette** editor). See the [Sega guide](../../../../platforms/sega.md).

![Kiln Circuit on the Master System](../../../../images/platforms/sms-kiln-circuit.png)

## Sega Mega Drive

Played with the three-button controller; the buttons and what has been tried are in the [Mega Drive guide](../../../../platforms/megadrive.md). The art is shared with the other platforms and the colours are in `assets/data/md.cmdata`.

## Hercules and compact Macintosh

On these screens Kiln Circuit runs on the whole native 1-bit screen (720 x 348 and 512 x 342) with pictures of its own.
Edit them in **kiln_herc.cmsprites** (cells of 22 x 14 pixels) and **kiln_mac.cmsprites** (16 x 14); 0 is black,
1 is lit and 2 is transparent.

## Commodore 128D and 128DCR, two screens

The dual screen edition shows the game on the 40-column screen and its instructions on the 80-column screen; F5 and F7
turn the pages. It needs a 16 MB REU and runs from its cartridge image. Edit the pages in `assets/manual/manual.cmmanual`
and, for the C128DCR bitmap pages, the pictures in `assets/sprites/manual_art.cmsprites` (see the
[user manual](../../../../userManual.md#dual-screen-c128d-and-c128dcr)).
